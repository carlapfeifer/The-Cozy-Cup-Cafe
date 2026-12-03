using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Capstone.Core.ViewModels;

public sealed class RemovableIngredientOption(string name) : INotifyPropertyChanged
{
    private bool _isRemoved;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; } = name;

    public string ChipLabel => IsRemoved ? $"No {Name}" : Name;

    public bool IsRemoved
    {
        get => _isRemoved;
        set
        {
            if (_isRemoved == value)
                return;
            _isRemoved = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ChipLabel));
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
