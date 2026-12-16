using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Relewise.Integrations.Umbraco.Infrastructure.Extensions;
using Umbraco.Cms.Core.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

internal sealed class CommerceMediaConverter : IAsyncRelewisePropertyValueConverter
{
    public bool CanHandle(RelewisePropertyConverterContext context) =>
        context.Property.PropertyType.EditorAlias is "Umbraco.MediaPicker3" or "Umbraco.MediaPicker.Single";

    public ValueTask ConvertAsync(RelewisePropertyConverterContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = context.Property.GetValue<object>(context.Culture);
        if (value is MediaWithCrops media)
        {
            context.Add(context.Property.Alias, new DataValue(media.Content.Url()));
        }
        else if (value is IEnumerable<MediaWithCrops> images)
        {
            context.Add(context.Property.Alias, new DataValue(images.Select(image => image.Content.Url()).ToList()));
        }

        return ValueTask.CompletedTask;
    }
}
