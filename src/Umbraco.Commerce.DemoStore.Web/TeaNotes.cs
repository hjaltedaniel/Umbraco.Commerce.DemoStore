namespace Umbraco.Commerce.DemoStore;

public static class TeaNotes
{
    // Condensed from the demo catalogue's long descriptions.
    public static string? Get(string? sku) => sku switch
    {
        "GP001" => "Balanced whole-leaf breakfast tea",
        "GP005" => "Rich Kenyan black tea and Assam",
        "GP006" => "Fresh green leaves and sweet almond",
        "GP008" => "Bright lemon and lingering sweetness",
        "GP011" => "Peppery mint with a cool finish",
        "GP018" => "Honey, dried cherries and vanilla",
        "NM003" => "Full-bodied, malty Assam",
        "JT002" => "Delicate floral Ceylon",
        "JT007" => "Green tea scented with jasmine oil",
        "GP004" => "Fragrant Ceylon loose leaf",
        "GP007" => "Delicate jasmine and smooth green tea",
        "GP020" => "Roasted chestnut and dried fruit",
        "NM001" => "Cardamom, peppercorn and cloves",
        "NM002" => "Bergamot and cornflower",
        "JT005" => "Organic Ceylon and bergamot oil",
        _ => null
    };
}
