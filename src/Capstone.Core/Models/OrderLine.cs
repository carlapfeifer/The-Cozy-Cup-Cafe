namespace Capstone.Core.Models;

/// <summary>One line of an order: a menu item and how many of it.</summary>
public sealed class OrderLine
{
    public MenuItem Item { get; }
    public int Quantity { get; }
    public MilkOption Milk { get; }
    public SyrupOption Syrup { get; }
    public SugarOption Sugar { get; }
    public BreadOption Bread { get; }
    public decimal DiscountPercent { get; }
    public IReadOnlyList<string> RemovedIngredients { get; }
    public bool WhippedCream { get; }
    public string RemovedIngredientsKey => string.Join("|", RemovedIngredients);

    public const decimal MilkAlternativeSurcharge = 2m;
    public const decimal SyrupSurcharge = 3m;
    public const decimal WhippedCreamSurcharge = 2.50m;

    public decimal CustomizationSurcharge =>
        (Milk == MilkOption.Regular ? 0m : MilkAlternativeSurcharge)
        + (Syrup == SyrupOption.None ? 0m : SyrupSurcharge)
        + (WhippedCream ? WhippedCreamSurcharge : 0m);

    public bool HasDiscount => DiscountPercent > 0m;

    public string DiscountDisplay => DiscountPercent > 0m
        ? $"Item discount: -{DiscountPercent:0.#}%"
        : "";

    /// <summary>Every add-on on this line with its price per item ("free" add-ons have no price).</summary>
    public IReadOnlyList<string> AddonDetails
    {
        get
        {
            var details = new List<string>();
            if (Milk != MilkOption.Regular)
                details.Add($"{Milk} milk  +{MilkAlternativeSurcharge:0.00}");
            if (Syrup != SyrupOption.None)
                details.Add($"{Syrup} syrup  +{SyrupSurcharge:0.00}");
            if (Sugar != SugarOption.None)
                details.Add(Sugar == SugarOption.Honey ? "Honey  (free)" : $"{Sugar} sugar  (free)");
            if (Bread != BreadOption.Standard)
                details.Add($"{Bread} bread  (free)");
            if (WhippedCream)
                details.Add($"Whipped cream  +{WhippedCreamSurcharge:0.00}");
            foreach (var removed in RemovedIngredients)
                details.Add($"No {removed}");
            return details;
        }
    }

    public bool HasAddons => AddonDetails.Count > 0;

    public string AddonDetailsText => string.Join(Environment.NewLine, AddonDetails);

    public string AddonTotalText => CustomizationSurcharge > 0m
        ? $"Add-ons +{CustomizationSurcharge:0.00} per item"
        : "";

    public bool HasAddonCharge => CustomizationSurcharge > 0m;

    /// <summary>Price of one item right now, including its paid add-ons and item discount (for display in lists).</summary>
    public decimal DisplayUnitPrice
    {
        get
        {
            var raw = Item.FinalPrice(TimeOnly.FromDateTime(DateTime.Now)) + CustomizationSurcharge;
            if (DiscountPercent <= 0m)
                return raw;

            return Math.Round(
                raw * (1m - DiscountPercent / 100m),
                2,
                MidpointRounding.AwayFromZero);
        }
    }

    public decimal DisplayLineTotal => DisplayUnitPrice * Quantity;

    public string CustomizationSummary
    {
        get
        {
            var parts = new List<string>();
            if (Milk != MilkOption.Regular)
                parts.Add($"{Milk} milk");
            if (Syrup != SyrupOption.None)
                parts.Add($"{Syrup} syrup");
            if (Sugar != SugarOption.None)
                parts.Add(Sugar == SugarOption.Honey ? "Honey" : $"{Sugar} sugar");
            if (Bread != BreadOption.Standard)
                parts.Add($"{Bread} bread");
            if (WhippedCream)
                parts.Add("Whipped cream");
            foreach (var removed in RemovedIngredients)
                parts.Add($"No {removed}");

            return string.Join(", ", parts);
        }
    }

    public OrderLine(
        MenuItem item,
        int quantity,
        MilkOption milk = MilkOption.Regular,
        SyrupOption syrup = SyrupOption.None,
        SugarOption sugar = SugarOption.None,
        BreadOption bread = BreadOption.Standard,
        decimal discountPercent = 0m,
        IEnumerable<string>? removedIngredients = null,
        bool whippedCream = false)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be at least 1.");
        if (!Enum.IsDefined(milk))
            throw new ArgumentOutOfRangeException(nameof(milk));
        if (!Enum.IsDefined(syrup))
            throw new ArgumentOutOfRangeException(nameof(syrup));
        if (!Enum.IsDefined(sugar))
            throw new ArgumentOutOfRangeException(nameof(sugar));
        if (!Enum.IsDefined(bread))
            throw new ArgumentOutOfRangeException(nameof(bread));
        if (discountPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(discountPercent), "Discount must be between 0 and 100.");

        Item = item;
        Quantity = quantity;
        Milk = milk;
        Syrup = syrup;
        Sugar = sugar;
        Bread = bread;
        DiscountPercent = discountPercent;
        WhippedCream = whippedCream;
        RemovedIngredients = removedIngredients is null
            ? Array.Empty<string>()
            : removedIngredients
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToArray();
    }
}
