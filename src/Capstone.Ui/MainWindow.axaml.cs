using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Capstone.Core.ViewModels;
using CafeMenuItem = Capstone.Core.Models.MenuItem;

namespace Capstone.Ui;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clockTimer.Tick += (_, _) =>
        {
            if (DataContext is CatalogueViewModel viewModel)
                viewModel.UpdateClock(DateTime.Now);
        };
        clockTimer.Start();
        Closed += (_, _) => clockTimer.Stop();
    }

    private void AddMenuItem_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CafeMenuItem item }
            && DataContext is CatalogueViewModel viewModel)
        {
            viewModel.AddItemToOrder(item);
        }
    }

    private void CustomizeMenuItem_Click(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { DataContext: CafeMenuItem item }
            && DataContext is CatalogueViewModel viewModel)
        {
            viewModel.OpenDetailsForItemCommand.Execute(item);
        }
    }

    private void MenuItemCard_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled)
            return;

        if (sender is Border { DataContext: CafeMenuItem item }
            && DataContext is CatalogueViewModel viewModel
            && e.GetCurrentPoint((Control)sender).Properties.IsLeftButtonPressed)
        {
            viewModel.SelectMenuItemCommand.Execute(item);
        }
    }

    private void SelectCategoryTile_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CategoryTile tile }
            && DataContext is CatalogueViewModel viewModel)
        {
            viewModel.SelectCategoryTileCommand.Execute(tile);
        }
    }

    private void SaveStartingStock_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: InventoryItemRow row }
            && DataContext is CatalogueViewModel viewModel)
        {
            viewModel.SaveStartingStockCommand.Execute(row);
        }
    }
}