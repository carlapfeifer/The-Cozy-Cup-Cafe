using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Capstone.Core.ViewModels;

public sealed class IngredientStatusRow(string name, string affectedItemsSummary, int minItemUnits = 0) : INotifyPropertyChanged
{
    private bool _isOutOfStock;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; } = name;
    public string AffectedItemsSummary { get; } = affectedItemsSummary;
    public int MinItemUnits { get; } = minItemUnits;
    public int EffectiveUnits => IsOutOfStock ? 0 : MinItemUnits;
    public bool IsLowStock => !IsOutOfStock && MinItemUnits is > 0 and <= 5;
    public string UnitsDisplay => $"{EffectiveUnits} units";
    public string UnitsSummary => IsOutOfStock ? "0 units (out of stock)" : $"Min {MinItemUnits} units in stock";

    public bool IsOutOfStock
    {
        get => _isOutOfStock;
        set
        {
            if (_isOutOfStock == value)
                return;
            _isOutOfStock = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectiveUnits));
            OnPropertyChanged(nameof(IsLowStock));
            OnPropertyChanged(nameof(UnitsDisplay));
            OnPropertyChanged(nameof(UnitsSummary));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(ActionButtonText));
        }
    }

    public string StatusText => IsOutOfStock
        ? "OUT OF STOCK"
        : MinItemUnits switch
        {
            0 => "OUT OF STOCK",
            <= 2 => $"Almost out — only {MinItemUnits} left",
            <= 5 => $"Low stock — only {MinItemUnits} left",
            _ => $"{MinItemUnits} in stock"
        };
    public string ActionButtonText => IsOutOfStock ? "Mark restocked" : "Report out of stock";

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
