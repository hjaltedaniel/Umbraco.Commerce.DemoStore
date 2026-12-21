using System.Text.Json;
using Microsoft.Data.SqlClient;
using Umbraco.Cms.Core.Events;

namespace Umbraco.Commerce.DemoStore;

internal sealed record Interest(Guid Category, DateTime ReceivedUtc, int Views);

internal sealed class TriggerStore(IConfiguration configuration, IHttpContextAccessor accessor)
    : INotificationAsyncHandler<CategoryInterestReceived>
{
    private readonly string _connection = configuration.GetConnectionString("umbracoDbDSN")!;
    private readonly Guid _dataset = configuration.GetValue<Guid>("Relewise:DatasetId");

    public async Task InitializeAsync()
    {
        using var db = new SqlConnection(_connection);
        await db.OpenAsync();
        using var command = new SqlCommand("""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @lock int;
            EXEC @lock = sp_getapplock @Resource='RelewiseTriggerSchema', @LockMode='Exclusive';
            IF @lock < 0 THROW 51000, 'Could not initialize Relewise trigger storage', 1;
            IF OBJECT_ID('dbo.RelewiseCategoryInterest') IS NULL
            BEGIN
                CREATE TABLE dbo.RelewiseCategoryInterest (
                    datasetId uniqueidentifier NOT NULL,
                    visitorId bigint NOT NULL,
                    configurationId uniqueidentifier NOT NULL,
                    categoryId uniqueidentifier NOT NULL,
                    receivedUtc datetime2 NOT NULL,
                    views int NOT NULL,
                    PRIMARY KEY (datasetId, visitorId, categoryId, configurationId, receivedUtc)
                );
                CREATE INDEX IX_RelewiseInterestDate ON dbo.RelewiseCategoryInterest(receivedUtc);
            END
            COMMIT;
            """, db);
        await command.ExecuteNonQueryAsync();
    }

    public async Task HandleAsync(CategoryInterestReceived notification, CancellationToken token)
    {
        using var db = new SqlConnection(_connection);
        await db.OpenAsync(token);
        // Id identifies a configuration, not an execution. Suppress rapid repeats of the same signal.
        using var command = new SqlCommand("""
            SET XACT_ABORT ON;
            DECLARE @now datetime2 = SYSUTCDATETIME();
            DECLARE @visitor bigint = (SELECT id FROM umbracoEngageAnalyticsVisitor
                WHERE externalId = @externalId AND visitorType = 0);
            IF @visitor IS NULL BEGIN SELECT 0; RETURN; END
            BEGIN TRANSACTION;
            INSERT dbo.RelewiseCategoryInterest (datasetId,visitorId,configurationId,categoryId,receivedUtc,views)
            SELECT @dataset,@visitor,@configuration,n.uniqueId,@now,CONVERT(int,c.[value])
            FROM OPENJSON(@categories) c
            JOIN umbracoNode n ON n.uniqueId = CONVERT(uniqueidentifier,c.[key])
            JOIN umbracoContent u ON u.nodeId = n.id
            JOIN cmsContentType t ON t.nodeId = u.contentTypeId
            WHERE t.alias = 'categoryPage' AND n.trashed = 0 AND NOT EXISTS (
                SELECT 1 FROM dbo.RelewiseCategoryInterest WITH (UPDLOCK,HOLDLOCK)
                WHERE datasetId=@dataset AND visitorId=@visitor AND categoryId=n.uniqueId
                  AND configurationId=@configuration AND views=CONVERT(int,c.[value])
                  AND receivedUtc > DATEADD(minute,-5,@now));
            DECLARE @stored int = @@ROWCOUNT;
            COMMIT;
            DELETE FROM dbo.RelewiseCategoryInterest WHERE receivedUtc < DATEADD(day,-90,@now);
            SELECT @stored;
            """, db);
        command.Parameters.AddWithValue("@dataset", _dataset);
        command.Parameters.AddWithValue("@externalId", notification.Visitor);
        command.Parameters.AddWithValue("@configuration", notification.ConfigurationId);
        command.Parameters.AddWithValue("@categories", JsonSerializer.Serialize(notification.Categories));
        notification.Stored = (int)(await command.ExecuteScalarAsync(token))!;
    }

    // Engage evaluates segment rules synchronously, sometimes several times in the same request.
    public IReadOnlyList<Interest> Read(Guid visitor)
    {
        var context = accessor.HttpContext;
        var key = (typeof(TriggerStore), visitor);
        if (context?.Items[key] is List<Interest> cached)
        {
            return cached;
        }

        using var db = new SqlConnection(_connection);
        db.Open();
        using var command = new SqlCommand("""
            SELECT i.categoryId,i.receivedUtc,i.views FROM dbo.RelewiseCategoryInterest i
            JOIN umbracoEngageAnalyticsVisitor v ON v.id=i.visitorId
            WHERE i.datasetId=@dataset AND v.externalId=@visitor AND v.visitorType=0
              AND i.receivedUtc >= DATEADD(day,-90,SYSUTCDATETIME())
            ORDER BY i.receivedUtc DESC
            """, db);
        command.Parameters.AddWithValue("@dataset", _dataset);
        command.Parameters.AddWithValue("@visitor", visitor);
        using var rows = command.ExecuteReader();
        var result = new List<Interest>();
        while (rows.Read())
        {
            result.Add(new(rows.GetGuid(0), DateTime.SpecifyKind(rows.GetDateTime(1), DateTimeKind.Utc), rows.GetInt32(2)));
        }
        if (context != null)
        {
            context.Items[key] = result;
        }
        return result;
    }

    public async Task<Dictionary<Guid, string>> CategoriesAsync(CancellationToken token)
    {
        using var db = new SqlConnection(_connection);
        await db.OpenAsync(token);
        using var command = new SqlCommand("""
            SELECT n.uniqueId,n.text FROM umbracoNode n
            JOIN umbracoContent c ON c.nodeId=n.id JOIN cmsContentType t ON t.nodeId=c.contentTypeId
            WHERE t.alias='categoryPage' AND n.trashed=0 ORDER BY n.text
            """, db);
        using var rows = await command.ExecuteReaderAsync(token);
        var categories = new Dictionary<Guid, string>();
        while (await rows.ReadAsync(token))
        {
            categories.Add(rows.GetGuid(0), rows.GetString(1));
        }
        return categories;
    }
}
