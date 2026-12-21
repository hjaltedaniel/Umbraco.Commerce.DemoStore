using System.Net.Mail;
using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Umbraco.Forms.Core;
using Umbraco.Forms.Core.Attributes;
using Umbraco.Forms.Core.Enums;

namespace Umbraco.Commerce.DemoStore;

public sealed class RelewiseEmailWorkflow : WorkflowType
{
    public RelewiseEmailWorkflow()
    {
        Id = new Guid("d6b3b0d1-6ba8-4a81-8222-b929dbaaad9c");
        Name = "Send visitor email to Relewise";
        Description = "Add the selected email address to the current guest's Relewise profile on submission.";
        Icon = "icon-user";
        Group = "Relewise";
    }

    [Setting("Email field", View = "Forms.PropertyEditorUi.TextWithFieldPicker", IsMandatory = true,
        Description = "Choose Select field and pick the field containing the visitor's email address.")]
    public string EmailField { get; set; } = "";

    public override List<Exception> ValidateSettings() =>
        EmailField is ['{', _, .., '}'] ? [] : [new Exception("Select an email field from this form.")];

    public override async Task<WorkflowExecutionStatus> ExecuteAsync(WorkflowExecutionContext context)
    {
        if (context.State != FormState.Submitted || context.HttpContext is not { } http ||
            !HttpMethods.IsPost(http.Request.Method) || !http.Request.HasFormContentType ||
            !Guid.TryParse(http.Request.Form["FormId"], out var formId) || formId != context.Form.Id)
        {
            return WorkflowExecutionStatus.SkippedDueToConditions;
        }

        var services = http.RequestServices;
        var logger = services.GetRequiredService<ILogger<RelewiseEmailWorkflow>>();
        try
        {
            if (!EngageProfileSync.CanSync(http) ||
                context.Record.GetRecordFieldByAlias(EmailField.Trim('{', '}'))?.Values.FirstOrDefault() is not string value ||
                !MailAddress.TryCreate(value.Trim(), out var email) || email.Address != value.Trim())
            {
                return WorkflowExecutionStatus.SkippedDueToConditions;
            }

            var visitor = await services.GetRequiredService<IRelewiseUserLocator>().GetUserAsync();
            if (visitor.AuthenticatedId != null || string.IsNullOrEmpty(visitor.TemporaryId))
            {
                return WorkflowExecutionStatus.SkippedDueToConditions;
            }

            // A reply address is not proof of account ownership.
            var user = User.ByTemporaryId(visitor.TemporaryId);
            user.Email = email.Address;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            var tracker = services.GetRequiredService<ITracker>();
            await tracker.TrackAsync(new UserUpdate(user), timeout.Token).WaitAsync(timeout.Token);
            logger.LogInformation("Relewise accepted the email update for Forms record {RecordId}.", context.Record.UniqueId);
            return WorkflowExecutionStatus.Completed;
        }
        catch (Exception exception)
        {
            logger.LogWarning("Could not sync the visitor email to Relewise ({ErrorType}).", exception.GetType().Name);
            return WorkflowExecutionStatus.Failed;
        }
    }
}
