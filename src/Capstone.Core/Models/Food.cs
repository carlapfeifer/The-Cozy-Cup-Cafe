namespace Capstone.Core.Models;

public sealed class Food : MenuItem
{
    public int? WeightGrams { get; }

    public Food(
        string id,
        string displayName,
        Category category,
        Money price,
        Allergen allergens = Allergen.None,
        bool isAvailable = true,
        bool isFeatured = false,
        int preparationTimeMinutes = 5,
        string? sku = null,
        VatInfo? vat = null,
        TimeOnly? availableFrom = null,
        TimeOnly? availableUntil = null,
        IEnumerable<string>? ingredients = null,
        ItemOrigin origin = ItemOrigin.MadeInHouse,
        int? weightGrams = null)
        : base(string.IsNullOrWhiteSpace(sku) && sku is  not null
            ? throw new ArgumentException($"Sku '{sku}' is invalid.", nameof(sku))
            : sku ?? $"FOOD-{id}",
            id, displayName, category, price, allergens, isAvailable,  isFeatured,  preparationTimeMinutes, vat,
            availableFrom, availableUntil, ingredients, origin)
    {
        if (preparationTimeMinutes is < 3 or > 8)
            throw new ArgumentOutOfRangeException(
                nameof(preparationTimeMinutes),
                "Food preparation time must be between 3 and 8 minutes.");
        if (weightGrams is <= 0)
            throw new ArgumentOutOfRangeException(nameof(weightGrams), "Weight in grams must be positive.");
        WeightGrams = weightGrams;
    }

    public override int EstimatedPreparationMinutes =>
        PreparationTimeMinutes;

    public int EffectiveWeightGrams => WeightGrams ?? Category.Name.ToLowerInvariant() switch
    {
        var c when c.Contains("pastr") => 95,
        var c when c.Contains("cake") || c.Contains("dessert") => 140,
        var c when c.Contains("snack") => 75,
        var c when c.Contains("sandwich") => 240,
        var c when c.Contains("breakfast") => 280,
        var c when c.Contains("vegan") => 300,
        _ => 150
    };

    public override string PortionDisplay => $"{EffectiveWeightGrams} g";

    public override string Describe() =>
        Allergens == Allergen.None
            ? $"{Card()} · food · no allergens · {Price.Amount:0.00} {Price.Currency} · {(IsAvailable ? "available" : "unavailable")}"
            : $"{Card()} · food · contains {Allergens} · {Price.Amount:0.00} {Price.Currency} · {(IsAvailable ? "available" : "unavailable")}";

    public override MenuItem WithAvailability(bool isAvailable) =>
        new Food(Id, DisplayName, Category, Price, Allergens, isAvailable, IsFeatured, PreparationTimeMinutes, Sku, Vat,
            AvailableFrom, AvailableUntil, Ingredients, Origin, WeightGrams);

    public override MenuItem WithPrice(Money price) =>
        new Food(Id, DisplayName, Category, price, Allergens, IsAvailable, IsFeatured, PreparationTimeMinutes, Sku, Vat,
            AvailableFrom, AvailableUntil, Ingredients, Origin, WeightGrams);
}