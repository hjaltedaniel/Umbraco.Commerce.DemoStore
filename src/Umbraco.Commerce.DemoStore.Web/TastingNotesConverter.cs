using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Relewise.Integrations.Umbraco.Infrastructure.Extensions;

namespace Umbraco.Commerce.DemoStore;

internal sealed class TastingNotesConverter : IAsyncRelewisePropertyValueConverter
{
    public bool CanHandle(RelewisePropertyConverterContext context) =>
        context.Property.Alias == "tastingNotes";

    public ValueTask ConvertAsync(RelewisePropertyConverterContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var notes = context.Property.GetValue<IEnumerable<string>>(context.Culture)?.ToArray();
        if (notes is { Length: > 0 })
        {
            context.Add(context.Property.Alias, new DataValue(notes));
        }

        return ValueTask.CompletedTask;
    }
}
