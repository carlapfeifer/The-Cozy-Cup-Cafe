using SharpQuest.Contracts;
using Capstone.Core.Reflection;

namespace Capstone.Core.Models;

public sealed class Drink : MenuItem
{
    [Show("Size", Order = 5)]
    public Size Size { get; }
    public bool IsHot { get; }
    public int? VolumeMl { get; }

    public Drink(
        string id,
        string displayName,
        Category category,
        Money price,
        Size size = Size.Medium,
        Allergen allergens = Allergen.None,
        bool isAvailable = true,
        bool isFeatured = false,
        bool isHot = true,
        int preparationTimeMinutes = 5,
        string? sku = null,
        VatInfo? vat = null,
        bool isDecaf = false,
        TimeOnly? availableFrom = null,
        TimeOnly? availableUntil = null,
        IEnumerable<string>? ingredients = null,
        ItemOrigin origin = ItemOrigin.MadeInHouse,
        int? volumeMl = null)
        : base(string.IsNullOrWhiteSpace(sku) && sku is not null 
            ? throw new  ArgumentException($"Sku '{sku}' is invalid.", nameof(sku))
            : sku ?? $"DRINK-{id}",
            id, displayName, category, price, allergens, isAvailable, isFeatured, preparationTimeMinutes, vat,
            availableFrom, availableUntil, ingredients, origin)
    {
        if (!Enum.IsDefined(size))
            throw new ArgumentOutOfRangeException(nameof(size), "Unknown size");
        if (volumeMl is <= 0)
            throw new ArgumentOutOfRangeException(nameof(volumeMl), "Volume in ml must be positive.");
        Size = size;
        IsHot = isHot;
        IsDecaf = isDecaf;
        VolumeMl = volumeMl;
    }

    public bool IsDecaf { get; }

    public override int EstimatedPreparationMinutes => IsHot ? 2 : 1;

    public int EffectiveVolumeMl => VolumeMl ?? Size switch
    {
        Size.Small => 250,
        Size.Medium => 350,
        Size.Large => 450,
        _ => 350
    };

    public override string PortionDisplay => $"{EffectiveVolumeMl} ml";

    public Drink WithSize(Size size) =>
        new(Id, DisplayName, Category, Price, size, Allergens, IsAvailable, IsFeatured, IsHot,
            PreparationTimeMinutes, Sku, Vat, IsDecaf, AvailableFrom, AvailableUntil, Ingredients, Origin, VolumeMl);

    public override string Describe() =>
        $"{Card()} · {Size} drink · {Price.Amount:0.00} {Price.Currency} · {(IsAvailable ? "available" : "unavailable")}";

    public override MenuItem WithAvailability(bool isAvailable) =>
        new Drink(Id, DisplayName, Category, Price, Size, Allergens, isAvailable, IsFeatured, IsHot,
            PreparationTimeMinutes, Sku, Vat, IsDecaf, AvailableFrom, AvailableUntil, Ingredients, Origin, VolumeMl);

    public override MenuItem WithPrice(Money price) =>
        new Drink(Id, DisplayName, Category, price, Size, Allergens, IsAvailable, IsFeatured, IsHot,
            PreparationTimeMinutes, Sku, Vat, IsDecaf, AvailableFrom, AvailableUntil, Ingredients, Origin, VolumeMl);
}