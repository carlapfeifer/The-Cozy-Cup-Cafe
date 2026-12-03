using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Capstone.Core.ViewModels;

public sealed class SupplierOrderRow : INotifyPropertyChanged
{
    private bool _includeInOrder;
    private string _orderQuantityInput;

    public SupplierOrderRow(
        string id,
        string name,
        string kindLabel,
        string detail,
        string currentStatus,
        bool isUrgent,
        bool isIngredient,
        int defaultOrderQuantity)
    {
        Id = id;
        Name = name;
        KindLabel = kindLabel;
        Detail = detail;
        CurrentStatus = currentStatus;
        IsUrgent = isUrgent;
        IsIngredient = isIngredient;
        _includeInOrder = isUrgent;
        _orderQuantityInput = (isUrgent ? Math.Max(1, defaultOrderQuantity) : defaultOrderQuantity).ToString();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; }
    public string Name { get; }
    public string KindLabel { get; }
    public string Detail { get; }
    public string CurrentStatus { get; }
    public bool IsUrgent { get; }
    public bool IsIngredient { get; }

    public bool IncludeInOrder
    {
        get => _includeInOrder;
        set
        {
            if (_includeInOrder == value)
                return;
            _includeInOrder = value;
            OnPropertyChanged();
        }
    }

    public string OrderQuantityInput
    {
        get => _orderQuantityInput;
        set
        {
            var next = value ?? "";
            if (_orderQuantityInput == next)
                return;
            _orderQuantityInput = next;
            OnPropertyChanged();
            if (int.TryParse(next.Trim(), out var qty) && qty > 0 && !_includeInOrder)
                IncludeInOrder = true;
        }
    }

    public int ParsedOrderQuantity =>
        int.TryParse(_orderQuantityInput.Trim(), out var qty) && qty > 0 ? qty : 0;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
