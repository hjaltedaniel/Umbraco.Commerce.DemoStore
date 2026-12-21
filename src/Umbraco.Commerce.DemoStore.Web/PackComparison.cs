using System.Text.RegularExpressions;
using Umbraco.Commerce.Core.Models;
using Umbraco.Commerce.Extensions;

namespace Umbraco.Commerce.DemoStore;

public static class PackComparison
{
    private static readonly Regex Size = new(
        @"^(?:Loose Leaf Pouch / )?(?<count>\d+)(?<unit>kg|g| tea bags)(?: Pouch \(\d+ Cups?\))?$", RegexOptions.IgnoreCase);

    public static string? Format(string name)
    {
        var match = Size.Match(name);
        if (!match.Success) return null;
        return match.Groups["unit"].Value.Equals(" tea bags", StringComparison.OrdinalIgnoreCase) ? "Tea bags" : "Loose leaf";
    }

    public static async Task<string?> UnitPriceAsync(string name, IPrice price)
    {
        var match = Size.Match(name);
        if (!match.Success || !int.TryParse(match.Groups["count"].Value, out var count) || count == 0) return null;

        var unit = match.Groups["unit"].Value.ToLowerInvariant();
        var bags = unit == " tea bags";
        var grams = unit == "kg" ? 1000 : 1;
        var amount = new Amount(price.WithTax / count * (bags ? 1m : 100m / grams), price.CurrencyId);
        return $"{await amount.FormattedAsync()}/{(bags ? "bag" : "100g")}";
    }
}
