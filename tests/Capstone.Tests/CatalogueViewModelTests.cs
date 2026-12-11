using Capstone.Core;
using Capstone.Core.Wiring;
using Capstone.Core.Currency;
using Capstone.Core.Models;
using Capstone.Core.Storage;
using Capstone.Core.ViewModels;

namespace Capstone.Tests;

public class CatalogueViewModelTests
{
    private sealed class FakeRates(decimal rate) : IExchangeRateProvider
    {
        public Task<decimal> GetRateAsync(
            string from,
            string to,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(rate);
    }

    [Fact]
    public void Order_commands_update_quantity_lines_and_total()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);

        var viewModel = (CatalogueViewModel)wiring.CreateViewModel(store);

        viewModel.AddToOrderCommand.Execute(item);
        viewModel.AddToOrderCommand.Execute(item);

        Assert.Same(item, Assert.Single(viewModel.MostOrderedItems));
        var line = Assert.Single(viewModel.OrderLines);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(20m, viewModel.OrderTotal);

        viewModel.SelectedOrderLine = line;
        viewModel.RemoveOneOrderItemCommand.Execute(null);

        line = Assert.Single(viewModel.OrderLines);
        Assert.Equal(1, line.Quantity);
        Assert.Equal(10m, viewModel.OrderTotal);
        Assert.Contains(item.DisplayName, viewModel.ReceiptPreview);

        viewModel.RemoveOrderLineCommand.Execute(null);

        Assert.Empty(viewModel.OrderLines);
        Assert.Equal(0m, viewModel.OrderTotal);
    }

    [Fact]
    public void Menu_is_grouped_by_category_and_category_selection_filters_items()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);
        var menuItem = Assert.IsAssignableFrom<MenuItem>(item);

        var viewModel = (CatalogueViewModel)wiring.CreateViewModel(store);

        var section = Assert.Single(viewModel.MenuSections);
        Assert.Equal(menuItem.Category.Name, section.Name);
        Assert.Same(menuItem, Assert.Single(section.Items));

        viewModel.SelectCategoryCommand.Execute(section.Name);
        viewModel.Selected = item;

        Assert.Equal(section.Name, viewModel.CategoryFilter);
        Assert.Single(viewModel.Items);
        Assert.Equal(menuItem.Category.Name, viewModel.DetailsCategory);
        Assert.Contains(menuItem.Price.Currency, viewModel.DetailsPrice);
        Assert.Contains("Preparation:", viewModel.DetailsMore);
    }

    [Fact]
    public void Discount_command_applies_valid_discount_to_order_total()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);

        var viewModel = (CatalogueViewModel)wiring.CreateViewModel(store);
        viewModel.AddToOrderCommand.Execute(item);

        viewModel.DiscountInput = "10";

        Assert.True(viewModel.ApplyDiscountCommand.CanExecute(null));
        viewModel.ApplyDiscountCommand.Execute(null);

        Assert.Equal(9m, viewModel.OrderTotal);
        Assert.Equal(10m, viewModel.AppliedDiscountPercent);

        viewModel.DiscountInput = "101";
        Assert.False(viewModel.ApplyDiscountCommand.CanExecute(null));
        viewModel.DiscountInput = "not a number";
        Assert.False(viewModel.ApplyDiscountCommand.CanExecute(null));
    }

    [Fact]
    public async Task Currency_command_converts_order_total_without_changing_order()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);

        var viewModel = new CatalogueViewModel(store, new FakeRates(0.5m));
        viewModel.AddToOrderCommand.Execute(item);

        var command = (AsyncRelayCommand)viewModel.ConvertOrderCommand;
        command.Execute(null);
        await WaitForCommandAsync(command);

        Assert.Equal("5.00 EUR", viewModel.ConvertedOrderDisplay);
        Assert.Equal(10m, viewModel.OrderTotal);
    }

    [Fact]
    public async Task Completing_order_saves_history_and_starts_a_fresh_order()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);
        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        var historyPath = Path.Combine(folder, "completed-orders.json");
        var reportsFolder = Path.Combine(folder, "reports");

        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                historyPath,
                reportsFolder,
                Path.Combine(folder, "inventory.json"));
            viewModel.AddToOrderCommand.Execute(item);

            var command = (AsyncRelayCommand)viewModel.CompleteOrderCommand;
            command.Execute(null);
            await WaitForCommandAsync(command);

            var history = await CompletedOrderHistoryFile.LoadAsync(
                historyPath,
                TestContext.Current.CancellationToken);
            Assert.Single(history.Orders);
            Assert.Equal(10m, Assert.Single(history.Orders).Total);
            Assert.Empty(viewModel.OrderLines);
            Assert.Equal(0m, viewModel.OrderTotal);
            Assert.Contains("saved and exported", viewModel.OperationMessage);
            var reportPath = Path.Combine(
                reportsFolder,
                $"end-of-day-{DateOnly.FromDateTime(DateTime.Now):yyyy-MM-dd}.txt");
            var report = await File.ReadAllTextAsync(
                reportPath,
                TestContext.Current.CancellationToken);
            Assert.Contains(item.DisplayName, report);
            Assert.Contains("Completed orders: 1", report);

            Assert.True(viewModel.CompleteOrderCommand.CanExecute(null));
            command.Execute(null);
            await WaitForCommandAsync(command);
            history = await CompletedOrderHistoryFile.LoadAsync(
                historyPath,
                TestContext.Current.CancellationToken);
            Assert.Single(history.Orders);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Checkout_records_takeaway_payment_and_vat_on_receipt()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);
        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        var historyPath = Path.Combine(folder, "completed-orders.json");

        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                historyPath,
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));
            viewModel.SelectedServiceMode = "Takeaway";
            viewModel.SelectedPaymentMethod = "Card";
            viewModel.PaymentCurrency = "EUR";
            viewModel.AddToOrderCommand.Execute(item);

            Assert.Single(viewModel.RecentlyUsedItems);
            Assert.Contains("Service: Takeaway", viewModel.ReceiptPreview);
            Assert.Contains("Payment: Card", viewModel.ReceiptPreview);
            Assert.Contains("VAT included:", viewModel.ReceiptPreview);
            Assert.Contains("Payment currency: EUR", viewModel.ReceiptPreview);

            var command = (AsyncRelayCommand)viewModel.CheckoutCommand;
            command.Execute(null);
            await WaitForCommandAsync(command);

            var history = await CompletedOrderHistoryFile.LoadAsync(
                historyPath,
                TestContext.Current.CancellationToken);
            var paidOrder = Assert.Single(history.Orders);
            Assert.Equal(ServiceMode.Takeaway, paidOrder.ServiceMode);
            Assert.Equal(PaymentMethod.Card, paidOrder.PaymentMethod);
            Assert.Empty(viewModel.OrderLines);
            Assert.Contains("Demo payment approved", viewModel.OperationMessage);
            Assert.Contains("5.00 EUR", viewModel.OperationMessage);
            Assert.Contains("Paid: 5.00 EUR", viewModel.ReceiptPreview);
            Assert.Contains("VAT included:", viewModel.ReceiptPreview);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Checkout_cash_with_extras_and_sufficient_cash_completes_order()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);

        var folder = Path.Combine(
            Path.GetTempPath(),
            "capstone-cash-checkout-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var historyPath = Path.Combine(folder, "completed-orders.json");
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                historyPath,
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));
            viewModel.SelectedPaymentMethod = "Cash";
            viewModel.AddToOrderCommand.Execute(item);
            viewModel.AddCheckoutExtraCommand.Execute("bag");
            viewModel.CashReceivedInput = "50";

            Assert.Equal($"{50m - viewModel.OrderTotal:0.00} RON", viewModel.CashChangeDueDisplay);

            var command = (AsyncRelayCommand)viewModel.CheckoutCommand;
            command.Execute(null);
            await WaitForCommandAsync(command);

            var history = await CompletedOrderHistoryFile.LoadAsync(
                historyPath,
                TestContext.Current.CancellationToken);
            Assert.Single(history.Orders);
            Assert.Empty(viewModel.OrderLines);
            Assert.Equal(string.Empty, viewModel.CashReceivedInput);
            Assert.Contains("Demo payment approved", viewModel.OperationMessage);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Checkout_cash_with_insufficient_cash_warns_and_keeps_order()
    {
        var wiring = new Lab09Wiring();
        var store = wiring.CreateStore();
        var item = wiring.CreateSample(1);
        store.Add(item);

        var folder = Path.Combine(
            Path.GetTempPath(),
            "capstone-cash-short-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var historyPath = Path.Combine(folder, "completed-orders.json");
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                historyPath,
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));
            viewModel.SelectedPaymentMethod = "Cash";
            viewModel.AddToOrderCommand.Execute(item);
            viewModel.CashReceivedInput = "1";

            var command = (AsyncRelayCommand)viewModel.CheckoutCommand;
            command.Execute(null);
            await WaitForCommandAsync(command);

            Assert.Single(viewModel.OrderLines);
            Assert.Contains("Short by", viewModel.OperationMessage);
            Assert.False(File.Exists(historyPath));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Inventory_and_ingredients_support_search_and_sorting_by_status_and_units()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var cat = new Category("coffee", "Coffee");
        var latte = new Drink("latte", "Latte", cat, new Money(14m, "RON"), ingredients: ["Espresso", "Milk"], origin: ItemOrigin.MadeInHouse);
        var tea = new Drink("tea", "Green Tea", cat, new Money(10m, "RON"), ingredients: ["Green Tea Leaves"], origin: ItemOrigin.MadeInHouse);
        store.Add(latte);
        store.Add(tea);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-inv-sort-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            // Report Milk out of stock and search for it
            var milkRow = Assert.Single(viewModel.FilteredIngredientItems, r => r.Name == "Milk");
            viewModel.ToggleIngredientStockCommand.Execute(milkRow);

            viewModel.IngredientSearchFilter = "milk";
            Assert.Single(viewModel.FilteredIngredientItems);
            Assert.Equal("Milk", viewModel.FilteredIngredientItems[0].Name);

            viewModel.IngredientSearchFilter = "";
            viewModel.IngredientSortOption = "Status (Out of stock first)";
            Assert.Equal("Milk", viewModel.FilteredIngredientItems[0].Name);

            viewModel.InventorySortOption = "Units (Low to high)";
            Assert.Equal(2, viewModel.FilteredInventoryItems.Count);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task AddNewMenuItem_supports_all_fields_including_combo_allergens_and_exports()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var cat = new Category("coffee", "Coffee");
        var espresso = new Drink("esp", "Espresso", cat, new Money(9m, "RON"), ingredients: ["Espresso"], origin: ItemOrigin.MadeInHouse);
        store.Add(espresso);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-add-export-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var reportsDir = Path.Combine(folder, "reports");
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                reportsDir,
                Path.Combine(folder, "inventory.json"));

            // Add Drink with full options
            viewModel.NewItemKind = "Drink";
            viewModel.NewItemName = "Honey Oat Latte";
            viewModel.NewItemCategory = "Coffee";
            viewModel.NewItemPriceInput = "19.50";
            viewModel.NewItemSkuInput = "COF-HONEY";
            viewModel.NewItemVatPercentInput = "11";
            viewModel.NewItemPortionInput = "400";
            viewModel.NewItemPrepMinutesInput = "4";
            viewModel.NewItemStartingStockInput = "15";
            viewModel.NewItemAvailableFromInput = "07:00";
            viewModel.NewItemAvailableUntilInput = "19:00";
            viewModel.NewItemIsFeatured = true;
            viewModel.NewItemIsHot = true;
            viewModel.NewItemIsDecaf = true;
            viewModel.NewItemAllergenMilk = true;
            viewModel.NewItemIngredientsInput = "Decaf Espresso, Oat Milk, Honey";
            viewModel.AddNewMenuItemCommand.Execute(null);

            var addedDrink = Assert.IsType<Drink>(store.All().OfType<MenuItem>().First(i => i.Sku == "COF-HONEY"));
            Assert.True(addedDrink.IsFeatured);
            Assert.True(addedDrink.IsDecaf);
            Assert.Equal(Allergen.Milk, addedDrink.Allergens);
            Assert.Equal(400, addedDrink.VolumeMl);
            Assert.Equal(new TimeOnly(7, 0), addedDrink.AvailableFrom);

            // Add Combo
            viewModel.ShowInventoryAddItemCommand.Execute(null);
            viewModel.NewItemKind = "Combo";
            viewModel.NewItemName = "Morning Duo";
            viewModel.NewItemPriceInput = "25.00";
            viewModel.NewItemComboPartOptions[0].IsSelected = true;
            viewModel.AddNewMenuItemCommand.Execute(null);
            Assert.Contains(store.All(), i => i is Combo && i.DisplayName == "Morning Duo");

            // Export Menu CSV & JSON, Inventory JSON, Orders CSV & JSON
            var exportMenuCsv = (AsyncRelayCommand)viewModel.ExportMenuCsvCommand;
            exportMenuCsv.Execute(null);
            await WaitForCommandAsync(exportMenuCsv);

            var exportMenuJson = (AsyncRelayCommand)viewModel.ExportMenuJsonCommand;
            exportMenuJson.Execute(null);
            await WaitForCommandAsync(exportMenuJson);

            var exportInvJson = (AsyncRelayCommand)viewModel.ExportInventoryJsonCommand;
            exportInvJson.Execute(null);
            await WaitForCommandAsync(exportInvJson);

            var exportOrdersCsv = (AsyncRelayCommand)viewModel.ExportOrdersCsvCommand;
            exportOrdersCsv.Execute(null);
            await WaitForCommandAsync(exportOrdersCsv);

            var exportOrdersJson = (AsyncRelayCommand)viewModel.ExportOrdersJsonCommand;
            exportOrdersJson.Execute(null);
            await WaitForCommandAsync(exportOrdersJson);

            Assert.Single(Directory.GetFiles(reportsDir, "menu-*.csv"));
            Assert.Single(Directory.GetFiles(reportsDir, "menu-*.json"));
            Assert.Single(Directory.GetFiles(reportsDir, "inventory-*.json"));
            Assert.Single(Directory.GetFiles(reportsDir, "orders-*.csv"));
            Assert.Single(Directory.GetFiles(reportsDir, "orders-*.json"));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AddNewMenuItem_suggests_existing_ingredients_avoids_duplicates_and_saves_menu_json()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var cat = new Category("sandwiches", "Sandwiches");
        var existing = new Food("toast", "Cheese Toast", cat, new Money(18m, "RON"),
            ingredients: ["Toasted White Bread", "Cheddar Cheese"], origin: ItemOrigin.MadeInHouse);
        store.Add(existing);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-menu-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var menuPath = Path.Combine(folder, "menu.json");
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"),
                menuPath);

            viewModel.NewItemIngredientsInput = "white bread";
            Assert.Contains("Toasted White Bread", viewModel.SuggestedIngredients);

            viewModel.SelectSuggestedIngredientCommand.Execute("Toasted White Bread");
            Assert.Equal("Toasted White Bread, ", viewModel.NewItemIngredientsInput);

            viewModel.NewItemIngredientsInput += "Gruyere";
            Assert.True(viewModel.HasNewIngredientHint);

            viewModel.NewItemKind = "Food";
            viewModel.NewItemName = "Croque Monsieur";
            viewModel.NewItemCategory = "Sandwiches";
            viewModel.NewItemPriceInput = "26.00";
            viewModel.AddNewMenuItemCommand.Execute(null);

            Assert.True(File.Exists(menuPath));
            var savedJson = File.ReadAllText(menuPath);
            Assert.Contains("Croque Monsieur", savedJson);
            Assert.Single(viewModel.FilteredIngredientItems, r => string.Equals(r.Name, "Toasted White Bread", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void EditMenuItem_updates_allergens_ingredients_and_saves_menu_json()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var cat = new Category("sandwiches", "Sandwiches");
        var item = new Food(
            "san-croque",
            "Croque Monsieur",
            cat,
            new Money(24m, "RON"),
            allergens: Allergen.Gluten | Allergen.Milk | Allergen.Fish,
            ingredients: ["Toasted White Bread", "Ham"],
            origin: ItemOrigin.MadeInHouse,
            weightGrams: 240);
        store.Add(item);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-edit-item-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var menuPath = Path.Combine(folder, "menu.json");
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"),
                menuPath);

            var row = Assert.Single(viewModel.FilteredInventoryItems, r => r.Item.Id == "san-croque");
            viewModel.EditMenuItemCommand.Execute(row);

            Assert.True(viewModel.IsEditingMenuItem);
            Assert.True(viewModel.NewItemAllergenFish);

            // Remove mistaken Fish allergen and add Gruyere
            viewModel.NewItemAllergenFish = false;
            viewModel.NewItemIngredientsInput = "Toasted White Bread, Ham, Gruyere";
            viewModel.NewItemPriceInput = "26.50";
            viewModel.AddNewMenuItemCommand.Execute(null);

            Assert.False(viewModel.IsEditingMenuItem);
            Assert.Equal("Stock", viewModel.InventorySection);
            var updated = Assert.IsType<Food>(store.All().OfType<MenuItem>().First(i => i.Id == "san-croque"));
            Assert.False(updated.Allergens.HasFlag(Allergen.Fish));
            Assert.True(updated.Allergens.HasFlag(Allergen.Gluten));
            Assert.Contains("Gruyere", updated.Ingredients);
            Assert.Equal(26.50m, updated.Price.Amount);
            Assert.True(File.Exists(menuPath));
            Assert.Contains("Gruyere", File.ReadAllText(menuPath));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task SupplierOrder_lists_sold_out_supplier_items_and_ingredients_exports_and_restocks()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var pasCat = new Category("pastries", "Pastries");
        var cofCat = new Category("coffee", "Coffee");
        var soldOutPastry = new Food("pas-cin", "Cinnamon Roll", pasCat, new Money(11.9m, "RON"),
            isAvailable: false, origin: ItemOrigin.SupplierBought, weightGrams: 120);
        var latte = new Drink("cof-lat", "Latte", cofCat, new Money(14.5m, "RON"),
            ingredients: ["Espresso", "Milk"], origin: ItemOrigin.MadeInHouse);
        store.Add(soldOutPastry);
        store.Add(latte);
        store.ReportIngredientStock("Milk", true);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-supplier-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var reportsDir = Path.Combine(folder, "reports");
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                reportsDir,
                Path.Combine(folder, "inventory.json"));

            viewModel.ShowInventorySupplierOrderCommand.Execute(null);
            Assert.True(viewModel.IsInventorySupplierOrderSection);
            Assert.Contains(viewModel.SupplierOrderItems, r => r.Name == "Cinnamon Roll" && !r.IsIngredient);
            Assert.Contains(viewModel.SupplierOrderItems, r => r.Name == "Milk" && r.IsIngredient);
            Assert.DoesNotContain(viewModel.SupplierOrderItems, r => r.Name == "Latte");

            var exportCmd = (AsyncRelayCommand)viewModel.ExportSupplierOrderCommand;
            exportCmd.Execute(null);
            await WaitForCommandAsync(exportCmd);
            var exportedFile = Assert.Single(Directory.GetFiles(reportsDir, "supplier-order-*.txt"));
            var exportedText = File.ReadAllText(exportedFile);
            Assert.Contains("Cinnamon Roll", exportedText);
            Assert.Contains("Milk", exportedText);

            var receiveCmd = (AsyncRelayCommand)viewModel.ReceiveSupplierOrderCommand;
            receiveCmd.Execute(null);
            await WaitForCommandAsync(receiveCmd);

            Assert.False(store.IsIngredientOutOfStock("Milk"));
            Assert.True(store.All().OfType<MenuItem>().First(i => i.Id == "pas-cin").IsAvailable);
            Assert.Empty(viewModel.SupplierOrderItems);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Single_ingredient_made_in_house_item_with_zero_stock_marks_ingredient_out_of_stock_and_shows_low_stock_status()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coldCat = new Category("cold", "Cold Drinks");
        var appleJuice = new Drink(
            "cold-apple",
            "Apple Juice",
            coldCat,
            new Money(12.50m, "RON"),
            Size.Medium,
            isAvailable: false,
            ingredients: ["Cold Pressed Apples"],
            origin: ItemOrigin.MadeInHouse);
        store.Add(appleJuice);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-single-ing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            Assert.True(store.IsIngredientOutOfStock("Cold Pressed Apples"));
            var ingRow = Assert.Single(viewModel.FilteredIngredientItems, r => r.Name == "Cold Pressed Apples");
            Assert.True(ingRow.IsOutOfStock);
            Assert.Equal(0, ingRow.EffectiveUnits);
            Assert.Equal("OUT OF STOCK", ingRow.StatusText);

            var invRow = Assert.Single(viewModel.FilteredInventoryItems, r => r.Item.Id == "cold-apple");
            invRow.StartingQuantityInput = "3";
            var setStockCmd = (AsyncRelayCommand)viewModel.SaveStartingStockCommand;
            setStockCmd.Execute(invRow);
            await WaitForCommandAsync(setStockCmd);

            Assert.False(store.IsIngredientOutOfStock("Cold Pressed Apples"));
            var updatedIng = Assert.Single(viewModel.FilteredIngredientItems, r => r.Name == "Cold Pressed Apples");
            Assert.True(updatedIng.IsLowStock);
            Assert.Equal(3, updatedIng.EffectiveUnits);
            Assert.Equal("Low stock — only 3 left", updatedIng.StatusText);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Restocked_stock_and_availability_persist_across_app_restart()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coldCat = new Category("cold", "Cold Drinks");
        var appleJuice = new Drink(
            "cold-apple",
            "Apple Juice",
            coldCat,
            new Money(12.50m, "RON"),
            Size.Medium,
            isAvailable: false,
            ingredients: ["Cold Pressed Apples"],
            origin: ItemOrigin.MadeInHouse);
        store.Add(appleJuice);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-persist-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var inventoryPath = Path.Combine(folder, "inventory.json");
            var menuPath = Path.Combine(folder, "menu.json");
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                Path.Combine(folder, "reports"),
                inventoryPath,
                menuPath);

            var invRow = Assert.Single(viewModel.FilteredInventoryItems, r => r.Item.Id == "cold-apple");
            invRow.StartingQuantityInput = "10";
            var setStockCmd = (AsyncRelayCommand)viewModel.SaveStartingStockCommand;
            setStockCmd.Execute(invRow);
            await WaitForCommandAsync(setStockCmd);

            // Simulate app restart by reloading menu.json and inventory.json into a fresh store & VM
            var reloadedStore = (CafeStore)new Lab09Wiring().CreateStore();
            var mapper = new MenuItemMapper();
            using (var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(menuPath)))
            {
                foreach (var entry in doc.RootElement.EnumerateArray())
                    reloadedStore.Add(mapper.FromJson(entry.GetRawText())!);
            }

            var reloadedVm = new CatalogueViewModel(
                reloadedStore,
                new FakeRates(0.5m),
                Path.Combine(folder, "completed-orders.json"),
                Path.Combine(folder, "reports"),
                inventoryPath,
                menuPath);

            var reloadedRow = Assert.Single(reloadedVm.FilteredInventoryItems, r => r.Item.Id == "cold-apple");
            Assert.Equal(10, reloadedRow.RemainingQuantity);
            Assert.True(reloadedRow.Item.IsAvailable);
            Assert.False(reloadedStore.IsIngredientOutOfStock("Cold Pressed Apples"));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Inventory_setup_warns_when_stock_is_low_and_resets_at_new_day()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var item = new Food(
            "stock-item",
            "Blueberry Muffin",
            new Category("pastry", "Pastries"),
            new Money(8m, "RON"));
        store.Add(item);
        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        var inventoryPath = Path.Combine(folder, "inventory.json");

        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                inventoryPath);
            Assert.True(viewModel.IsHomePage);
            viewModel.ShowInventoryCommand.Execute(null);
            Assert.True(viewModel.IsInventoryPage);

            var row = Assert.Single(viewModel.InventoryItems, entry => entry.Item.Id == item.Id);
            row.StartingQuantityInput = "1";
            var saveCommand = (AsyncRelayCommand)viewModel.SaveStartingStockCommand;
            saveCommand.Execute(row);
            await WaitForCommandAsync(saveCommand);
            Assert.Equal(1, row.RemainingQuantity);

            viewModel.AddToOrderCommand.Execute(item);
            Assert.Equal(0, row.RemainingQuantity);
            Assert.Equal("SOLD OUT", row.StockStatus);
            viewModel.AddItemToOrder(item);
            Assert.Contains("sold out", viewModel.OperationMessage, StringComparison.OrdinalIgnoreCase);

            var savedLevels = new Dictionary<string, InventoryStockLevel>
            {
                [item.Id] = new(1, 0)
            };
            await InventoryFile.SaveAsync(
                inventoryPath,
                DateOnly.FromDateTime(DateTime.Today),
                savedLevels,
                TestContext.Current.CancellationToken);
            var tomorrow = InventoryFile.Load(
                inventoryPath,
                DateOnly.FromDateTime(DateTime.Today).AddDays(1),
                [item]);
            Assert.Equal(new InventoryStockLevel(1, 1), tomorrow[item.Id]);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Breakfast_combo_unavailability_explains_the_hours()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var part = new Food(
            "breakfast-part",
            "Croissant",
            new Category("pastry", "Pastries"),
            new Money(8m, "RON"));
        var combo = new Combo(
            "breakfast-window",
            "Breakfast Combo",
            new Category("combo", "Combos"),
            new Money(15m, "RON"),
            [part],
            availableFrom: new TimeOnly(7, 0),
            availableUntil: new TimeOnly(11, 0));
        store.Add(combo);
        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        var todayAtNoon = DateTime.Today.AddHours(12);

        viewModel.UpdateClock(todayAtNoon);
        viewModel.Selected = combo;
        viewModel.AddItemToOrder(combo);

        Assert.Equal("Not available now · available 07:00–11:00", viewModel.DetailsAvailability);
        Assert.Contains("not available now", viewModel.OperationMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("07:00–11:00", viewModel.OperationMessage);
    }

    [Fact]
    public void Lunch_combo_has_its_own_selling_window()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var lunch = new Combo(
            "lunch-window",
            "Lunch Combo",
            new Category("combo", "Combos"),
            new Money(25m, "RON"),
            [
                new Food(
                    "lunch-part",
                    "Sandwich",
                    new Category("sandwich", "Sandwiches"),
                    new Money(20m, "RON"))
            ],
            availableFrom: new TimeOnly(11, 0),
            availableUntil: new TimeOnly(15, 0));
        store.Add(lunch);
        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));

        viewModel.UpdateClock(DateTime.Today.AddHours(10));
        viewModel.Selected = lunch;
        viewModel.AddItemToOrder(lunch);

        Assert.Equal("Not available now · available 11:00–15:00", viewModel.DetailsAvailability);
        Assert.Contains("11:00–15:00", viewModel.OperationMessage);

        viewModel.UpdateClock(DateTime.Today.AddHours(12));
        Assert.Equal("Available now · 11:00–15:00", viewModel.DetailsAvailability);
    }

    [Fact]
    public void Adding_drink_with_milk_and_syrup_customizations_applies_surcharges_and_tracks_details()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffeeCategory = new Category("cof", "Coffee");
        var latte = new Drink("latte-cust", "Latte", coffeeCategory, new Money(12m, "RON"), allergens: Allergen.Milk);
        store.Add(latte);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        viewModel.Selected = latte;
        Assert.True(viewModel.CanCustomizeSelected);
        Assert.True(viewModel.CanCustomizeMilk);
        Assert.True(viewModel.CanCustomizeSyrup);

        viewModel.SelectedMilkOption = MilkOption.Oat;
        viewModel.SelectedSyrupOption = SyrupOption.Vanilla;

        viewModel.AddToOrderCommand.Execute(latte);

        var line = Assert.Single(viewModel.OrderLines);
        Assert.Equal(MilkOption.Oat, line.Milk);
        Assert.Equal(SyrupOption.Vanilla, line.Syrup);
        Assert.Equal("Oat milk, Vanilla syrup", line.CustomizationSummary);
        // 12 base + 2 oat milk + 3 vanilla syrup = 17 RON
        Assert.Equal(17m, viewModel.OrderTotal);
    }

    [Fact]
    public void Attempting_to_add_unavailable_combo_selects_it_and_shows_explanation()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var part = new Food("part-1", "Pastry", new Category("pas", "Pastries"), new Money(5m, "RON"), isAvailable: false);
        var combo = new Combo(
            "combo-test",
            "Morning Combo",
            new Category("combo", "Combos"),
            new Money(15m, "RON"),
            [part]);
        store.Add(combo);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        Assert.Null(viewModel.Selected);

        viewModel.AddItemToOrder(combo);

        Assert.Same(combo, viewModel.Selected);
        Assert.Contains("unavailable because ingredient 'Pastry' is sold out", viewModel.OperationMessage);
    }

    [Fact]
    public async Task Changing_stock_level_to_zero_marks_item_sold_out_and_restocking_marks_it_available()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var item = new Food("cookie-1", "Chocolate Cookie", new Category("pas", "Pastries"), new Money(6m, "RON"));
        store.Add(item);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        var inventoryPath = Path.Combine(folder, "inventory.json");

        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                inventoryPath);

            var row = Assert.Single(viewModel.InventoryItems, entry => entry.Item.Id == item.Id);
            
            // Set stock to 0
            row.StartingQuantityInput = "0";
            var saveCommand = (AsyncRelayCommand)viewModel.SaveStartingStockCommand;
            saveCommand.Execute(row);
            await WaitForCommandAsync(saveCommand);

            var updatedItem = store.FindById(item.Id) as MenuItem;
            Assert.NotNull(updatedItem);
            Assert.False(updatedItem.IsAvailable);

            // Re-stock item to 5
            row.StartingQuantityInput = "5";
            saveCommand.Execute(row);
            await WaitForCommandAsync(saveCommand);

            var restockedItem = store.FindById(item.Id) as MenuItem;
            Assert.NotNull(restockedItem);
            Assert.True(restockedItem.IsAvailable);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Bread_and_sugar_options_are_correctly_offered_and_added_to_order()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var sandwich = new Food(
            "san-1",
            "Ham Sandwich",
            new Category("san", "Sandwiches"),
            new Money(20m, "RON"),
            allergens: Allergen.Gluten);
        var coffee = new Drink(
            "cof-black",
            "Black Coffee",
            new Category("cof", "Coffee"),
            new Money(10m, "RON"),
            allergens: Allergen.None);
        store.Add(sandwich);
        store.Add(coffee);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));

        // Test sandwich
        viewModel.Selected = sandwich;
        Assert.False(viewModel.CanCustomizeMilk);
        Assert.False(viewModel.CanCustomizeSugar);
        Assert.True(viewModel.CanCustomizeBread);

        viewModel.SelectedBreadOption = BreadOption.Sourdough;
        viewModel.AddToOrderCommand.Execute(sandwich);

        var sandwichLine = Assert.Single(viewModel.OrderLines);
        Assert.Equal(BreadOption.Sourdough, sandwichLine.Bread);
        Assert.Equal("Sourdough bread", sandwichLine.CustomizationSummary);

        // Test coffee with sugar
        viewModel.Selected = coffee;
        Assert.False(viewModel.CanCustomizeMilk); // no milk allergen
        Assert.True(viewModel.CanCustomizeSugar);
        Assert.False(viewModel.CanCustomizeBread);

        viewModel.SelectedSugarOption = SugarOption.Brown;
        viewModel.AddToOrderCommand.Execute(coffee);

        var coffeeLine = viewModel.OrderLines.Single(l => l.Item.Id == coffee.Id);
        Assert.Equal(SugarOption.Brown, coffeeLine.Sugar);
        Assert.Equal(MilkOption.Regular, coffeeLine.Milk);
        Assert.Equal("Brown sugar", coffeeLine.CustomizationSummary);
    }

    [Fact]
    public void Items_with_availability_false_load_with_zero_inventory_and_sold_out_status()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var unavailableDrink = new Drink(
            "unavail-1",
            "Special Tea",
            new Category("tea", "Tea"),
            new Money(8m, "RON"),
            isAvailable: false);
        store.Add(unavailableDrink);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            var row = Assert.Single(viewModel.InventoryItems, entry => entry.Item.Id == unavailableDrink.Id);
            Assert.Equal("0", row.StartingQuantityInput);
            Assert.Equal(0, row.RemainingQuantity);
            Assert.Equal("SOLD OUT", row.StockStatus);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Ingredients_are_displayed_and_enable_milk_options_for_milk_ingredients()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffeeCategory = new Category("cof", "Coffee");
        var latte = new Drink(
            "latte-ing",
            "Latte",
            coffeeCategory,
            new Money(14m, "RON"),
            ingredients: ["Espresso", "Steamed Milk"]);
        var espresso = new Drink(
            "esp-ing",
            "Espresso",
            coffeeCategory,
            new Money(9m, "RON"),
            ingredients: ["Espresso Roast Coffee Beans", "Filtered Water"]);

        store.Add(latte);
        store.Add(espresso);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));

        // Latte has milk in ingredients
        viewModel.Selected = latte;
        Assert.Equal("Espresso, Steamed Milk", viewModel.DetailsIngredients);
        Assert.True(viewModel.CanCustomizeMilk);

        // Espresso has no milk allergen and no milk in ingredients
        viewModel.Selected = espresso;
        Assert.Equal("Espresso Roast Coffee Beans, Filtered Water", viewModel.DetailsIngredients);
        Assert.False(viewModel.CanCustomizeMilk);
    }

    [Fact]
    public void HoneyOptionAndSkuSearchAndInventorySkuWork()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffeeCategory = new Category("cof", "Coffee");
        var tea = new Drink(
            "tea-01",
            "Green Tea",
            coffeeCategory,
            new Money(8m, "RON"),
            ingredients: ["Green Tea Leaves", "Filtered Water"]);
        store.Add(tea);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        viewModel.Selected = tea;
        Assert.False(viewModel.CanCustomizeMilk);
        Assert.True(viewModel.CanCustomizeSugar);

        // Test Honey sugar option
        viewModel.SelectedSugarOption = SugarOption.Honey;
        viewModel.AddToOrderCommand.Execute(tea);

        var line = Assert.Single(viewModel.OrderLines);
        Assert.Equal(SugarOption.Honey, line.Sugar);
        Assert.Equal("Honey", line.CustomizationSummary);

        // Test Search by SKU
        viewModel.Filter = "tea-01";
        Assert.Contains(viewModel.Items, i => i.Id == tea.Id);

        viewModel.Filter = "non-existent-sku";
        Assert.DoesNotContain(viewModel.Items, i => i.Id == tea.Id);

        // Test Inventory row SKU
        var invRow = Assert.Single(viewModel.InventoryItems, r => r.Item.Id == tea.Id);
        Assert.Equal(tea.Sku, invRow.Sku);
        Assert.Equal("DRINK-tea-01", invRow.Sku);
    }

    [Fact]
    public void SupplierBoughtItems_CannotCustomizeMilkOrBread_AndBreakfastAvailabilityWindow()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var pastryCategory = new Category("pas", "Pastries");
        var breakfastCategory = new Category("breakfast", "Breakfast");

        var supplierCroissant = new Food(
            "croissant-sup",
            "Butter Croissant",
            pastryCategory,
            new Money(8.5m, "RON"),
            allergens: Allergen.Gluten | Allergen.Milk,
            ingredients: ["Wheat Flour", "Butter", "Milk"],
            origin: ItemOrigin.SupplierBought);

        var breakfastToast = new Food(
            "toast-house",
            "Egg and Avocado Toast",
            breakfastCategory,
            new Money(22.9m, "RON"),
            allergens: Allergen.Gluten,
            availableFrom: new TimeOnly(7, 0),
            availableUntil: new TimeOnly(11, 0),
            ingredients: ["Sourdough Toast Bread", "Avocado", "Eggs"],
            origin: ItemOrigin.MadeInHouse);

        store.Add(supplierCroissant);
        store.Add(breakfastToast);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));

        // Supplier bought item has milk & bread ingredients, but because it's supplier bought:
        viewModel.Selected = supplierCroissant;
        Assert.Equal("Supplier Bought", viewModel.DetailsOrigin);
        Assert.False(viewModel.CanCustomizeMilk);
        Assert.False(viewModel.CanCustomizeBread);

        // In-house breakfast toast allows bread customization and has breakfast combo availability
        viewModel.Selected = breakfastToast;
        Assert.Equal("Made in House", viewModel.DetailsOrigin);
        Assert.True(viewModel.CanCustomizeBread);
        Assert.Equal("07:00–11:00", breakfastToast.AvailabilityWindow);

        // Inventory row exposes Origin
        var croissantRow = Assert.Single(viewModel.InventoryItems, r => r.Item.Id == supplierCroissant.Id);
        Assert.Equal(ItemOrigin.SupplierBought, croissantRow.Origin);
        Assert.Equal("Supplier Bought", croissantRow.OriginDisplay);
    }

    [Fact]
    public void ShowCheckoutCommand_and_selection_and_order_counts_work()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var item = new Drink("latte-1", "Latte", new Category("cof", "Coffee"), new Money(12m, "RON"));
        store.Add(item);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));

        Assert.False(viewModel.HasSelectedItem);
        Assert.Equal(0, viewModel.OrderItemCount);
        Assert.False(viewModel.HasOrderItems);
        Assert.Equal("Checkout", viewModel.CheckoutButtonLabel);

        viewModel.Selected = item;
        Assert.True(viewModel.HasSelectedItem);

        viewModel.AddToOrderCommand.Execute(item);
        viewModel.AddToOrderCommand.Execute(item);
        Assert.Equal(2, viewModel.OrderItemCount);
        Assert.True(viewModel.HasOrderItems);
        Assert.Equal("Checkout (2)", viewModel.CheckoutButtonLabel);

        viewModel.ShowCheckoutCommand.Execute(null);
        Assert.True(viewModel.IsCheckoutPage);
        Assert.False(viewModel.IsOrderPage);
        Assert.False(viewModel.IsHomePage);
        Assert.False(viewModel.IsInventoryPage);
    }

    [Fact]
    public void CategoryTiles_and_picker_visibility_and_inventory_delete_work()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffee = new Category("cof", "Coffee", 11m, "coffee", "#6F4E37");
        var tea = new Category("tea", "Tea", 11m, "tea", "#78A37D");
        var latte = new Drink("cof-1", "Latte", coffee, new Money(14m, "RON"));
        var greenTea = new Drink("tea-1", "Green Tea", tea, new Money(10m, "RON"));
        store.Add(latte);
        store.Add(greenTea);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));

        // Opens on category picker; selector next to search bar is hidden
        Assert.True(viewModel.ShowCategoryPicker);
        Assert.False(viewModel.ShowMenuBrowser);
        Assert.False(viewModel.ShowCategorySelector);

        Assert.Equal(3, viewModel.CategoryTiles.Count);
        var coffeeTile = Assert.Single(viewModel.CategoryTiles, t => t.Name == "Coffee");
        Assert.Equal("coffee", coffeeTile.Icon);
        Assert.Equal("#6F4E37", coffeeTile.DisplayColor);
        Assert.Equal(1, coffeeTile.ItemCount);
        Assert.False(coffeeTile.IsAllCategories);

        var allTile = Assert.Single(viewModel.CategoryTiles, t => t.IsAllCategories);
        Assert.Equal("All categories", allTile.Name);
        Assert.Equal(2, allTile.ItemCount);

        // Selecting a category tile opens its menu and shows selector beside search bar
        viewModel.SelectCategoryTileCommand.Execute(coffeeTile);
        Assert.False(viewModel.ShowCategoryPicker);
        Assert.True(viewModel.ShowMenuBrowser);
        Assert.True(viewModel.ShowCategorySelector);
        Assert.Equal("Coffee", viewModel.CategoryFilter);
        Assert.Same(latte, Assert.Single(viewModel.Items));

        // Selecting All categories tile shows full menu and selector
        viewModel.ShowCategoriesCommand.Execute(null);
        Assert.True(viewModel.ShowCategoryPicker);
        Assert.False(viewModel.ShowCategorySelector);

        viewModel.SelectCategoryTileCommand.Execute(allTile);
        Assert.False(viewModel.ShowCategoryPicker);
        Assert.True(viewModel.ShowMenuBrowser);
        Assert.True(viewModel.ShowCategorySelector);
        Assert.Equal("All categories", viewModel.CategoryFilter);
        Assert.Equal(2, viewModel.Items.Count());

        // Inventory row selection + RemoveCommand deletes item
        viewModel.ShowInventoryCommand.Execute(null);
        var row = Assert.Single(viewModel.InventoryItems, r => r.Item.Id == greenTea.Id);
        viewModel.SelectedInventoryRow = row;
        Assert.Same(greenTea, viewModel.Selected);
        Assert.True(viewModel.RemoveCommand.CanExecute(null));
        viewModel.RemoveCommand.Execute(null);

        Assert.Null(store.FindById(greenTea.Id));
        Assert.Null(viewModel.SelectedInventoryRow);
    }

    [Fact]
    public void Order_line_shows_addon_prices_and_selecting_it_shows_item_details()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var latte = new Drink(
            "latte-addon",
            "Latte",
            new Category("cof", "Coffee"),
            new Money(14m, "RON"),
            ingredients: ["Espresso", "Steamed Milk"]);
        var tea = new Drink("tea-addon", "Green Tea", new Category("tea", "Tea"), new Money(8m, "RON"));
        store.Add(latte);
        store.Add(tea);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        viewModel.Selected = latte;
        viewModel.SelectedMilkOption = MilkOption.Oat;
        viewModel.SelectedSyrupOption = SyrupOption.Vanilla;
        viewModel.SelectedSugarOption = SugarOption.Honey;
        viewModel.AddToOrderCommand.Execute(latte);

        var line = Assert.Single(viewModel.OrderLines);
        Assert.Equal(5m, line.CustomizationSurcharge);
        Assert.Contains("Oat milk  +2.00", line.AddonDetails);
        Assert.Contains("Vanilla syrup  +3.00", line.AddonDetails);
        Assert.Contains("Honey  (free)", line.AddonDetails);
        Assert.True(line.HasAddonCharge);
        Assert.Equal("Add-ons +5.00 per item", line.AddonTotalText);
        Assert.Equal(19m, viewModel.OrderTotal);

        // Selecting the order line shows the same details as pressing the menu item
        viewModel.Selected = tea;
        viewModel.SelectedOrderLine = line;
        Assert.Same(latte, viewModel.Selected);
        Assert.Equal(MilkOption.Oat, viewModel.SelectedMilkOption);
        Assert.Equal(SyrupOption.Vanilla, viewModel.SelectedSyrupOption);

        Assert.Contains("Oat milk  +2.00", viewModel.ReceiptPreview);
        Assert.Contains("Vanilla syrup  +3.00", viewModel.ReceiptPreview);
    }

    [Fact]
    public void Breakfast_item_moves_to_unavailable_section_outside_hours_and_raises_warning()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var breakfast = new Category("breakfast", "Breakfast");
        var toast = new Food(
            "breakfast-001",
            "Egg and Avocado Toast",
            breakfast,
            new Money(22.90m, "RON"),
            availableFrom: new TimeOnly(7, 0),
            availableUntil: new TimeOnly(11, 0));
        store.Add(toast);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));

        // Inside 07:00-11:00 -> in Breakfast section
        viewModel.UpdateClock(DateTime.Today.AddHours(9));
        viewModel.Selected = toast;
        Assert.False(viewModel.IsSelectedUnavailable);
        var section = Assert.Single(viewModel.MenuSections);
        Assert.Equal("Breakfast", section.Name);
        Assert.False(section.IsSoldOutSection);

        // Outside 07:00-11:00 -> moves to Sold Out / Unavailable section
        viewModel.UpdateClock(DateTime.Today.AddHours(12));
        Assert.True(viewModel.IsSelectedUnavailable);
        var unavailableSection = Assert.Single(viewModel.MenuSections);
        Assert.Equal("Sold Out / Unavailable", unavailableSection.Name);
        Assert.True(unavailableSection.IsSoldOutSection);

        viewModel.AddItemToOrder(toast);
        Assert.True(viewModel.HasOperationMessage);
        Assert.True(viewModel.IsWarningMessage);
    }

    [Fact]
    public void Preset_order_discount_applies_to_entire_order()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var drink = new Drink("d1", "Latte", new Category("cof", "Coffee"), new Money(20m, "RON"));
        var food = new Food("f1", "Croissant", new Category("pas", "Pastries"), new Money(10m, "RON"));
        store.Add(drink);
        store.Add(food);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        viewModel.UpdateClock(DateTime.Today.AddHours(12));
        viewModel.AddItemToOrder(drink);
        viewModel.AddItemToOrder(food);

        Assert.Equal(30m, viewModel.OrderTotal);
        Assert.True(viewModel.ApplyPresetDiscountCommand.CanExecute("10"));

        viewModel.ApplyPresetDiscountCommand.Execute("10");
        Assert.Equal(10m, viewModel.AppliedDiscountPercent);
        Assert.Equal(27m, viewModel.OrderTotal);

        viewModel.ApplyPresetDiscountCommand.Execute("0");
        Assert.Equal(0m, viewModel.AppliedDiscountPercent);
        Assert.Equal(30m, viewModel.OrderTotal);
    }

    [Fact]
    public async Task Line_discount_details_price_labels_and_reports_page_work()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var largeLatte = new Drink("d-lg", "Large Latte", new Category("cof", "Coffee"), new Money(10m, "RON"), Size.Large);
        var cake = new Food("f-ck", "Cheesecake", new Category("cake", "Cakes"), new Money(20m, "RON"));
        store.Add(largeLatte);
        store.Add(cake);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            // Separate DetailsPrice labels
            viewModel.UpdateClock(DateTime.Today.AddHours(12));
            viewModel.Selected = largeLatte;
            Assert.Equal("12.00 RON (Large size +20%)", viewModel.DetailsPrice);

            viewModel.UpdateClock(DateTime.Today.AddHours(19));
            viewModel.Selected = cake;
            Assert.Equal("10.00 RON (50% off after 18:00)", viewModel.DetailsPrice);

            // Reset to noon for order test
            viewModel.UpdateClock(DateTime.Today.AddHours(12));
            viewModel.AddItemToOrder(largeLatte); // 12.00
            viewModel.AddItemToOrder(cake);       // 20.00
            Assert.Equal(32.00m, viewModel.OrderTotal);

            // Apply 50% discount to cake line only
            viewModel.SelectedOrderLine = viewModel.OrderLines.Single(l => l.Item.Id == cake.Id);
            viewModel.DiscountInput = "50";
            Assert.True(viewModel.ApplyLineDiscountCommand.CanExecute(null));
            viewModel.ApplyLineDiscountCommand.Execute(null);

            Assert.Equal(50m, viewModel.SelectedOrderLine.DiscountPercent);
            Assert.Equal(22.00m, viewModel.OrderTotal);
            Assert.Contains("Item discount: -50%", viewModel.ReceiptPreview);

            // Checkout updates Today's takings & Reports
            var checkoutCmd = (AsyncRelayCommand)viewModel.CheckoutCommand;
            checkoutCmd.Execute(null);
            await WaitForCommandAsync(checkoutCmd);

            Assert.Equal("22.00 RON", viewModel.TodaysTakingsDisplay);
            Assert.Equal(1, viewModel.TodaysOrderCount);
            Assert.Contains("22.00 RON", viewModel.DailyReportText);

            viewModel.ShowReportsCommand.Execute(null);
            Assert.True(viewModel.IsReportsPage);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Drink_and_food_expose_portion_display_in_ml_and_grams()
    {
        var coffee = new Category("cof", "Coffee");
        var pastries = new Category("pas", "Pastries");
        var drink = new Drink("d-1", "Flat White", coffee, new Money(14m, "RON"), Size.Medium, volumeMl: 280);
        var defaultDrink = new Drink("d-2", "Espresso", coffee, new Money(10m, "RON"), Size.Small);
        var food = new Food("f-1", "Butter Croissant", pastries, new Money(11m, "RON"), weightGrams: 110);
        var defaultFood = new Food("f-2", "Pain au Chocolat", pastries, new Money(12m, "RON"));

        Assert.Equal("280 ml", drink.PortionDisplay);
        Assert.Equal("250 ml", defaultDrink.PortionDisplay);
        Assert.Equal("110 g", food.PortionDisplay);
        Assert.Equal("95 g", defaultFood.PortionDisplay);
    }

    [Fact]
    public void UpgradeToLarge_adds_medium_drink_as_large_with_20_percent_markup()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var mediumLatte = new Drink("d-med", "Latte", new Category("cof", "Coffee"), new Money(10m, "RON"), Size.Medium);
        store.Add(mediumLatte);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            viewModel.Selected = mediumLatte;
            Assert.True(viewModel.CanUpgradeToLarge);
            viewModel.UpgradeToLarge = true;
            Assert.Equal("12.00 RON (Upgrade to Large +20%)", viewModel.DetailsPrice);

            viewModel.AddToOrderCommand.Execute(mediumLatte);

            var line = Assert.Single(viewModel.OrderLines);
            var orderedDrink = Assert.IsType<Drink>(line.Item);
            Assert.Equal(Size.Large, orderedDrink.Size);
            Assert.Equal(12.00m, viewModel.OrderTotal);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Reporting_ingredient_out_of_stock_raises_event_disables_made_in_house_items_and_restores_on_restock()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var cafeStore = Assert.IsType<Capstone.Core.CafeStore>(store);
        var coffee = new Category("cof", "Coffee");
        var houseLatte = new Drink(
            "d-latte",
            "House Latte",
            coffee,
            new Money(15m, "RON"),
            ingredients: ["Espresso", "Steamed Milk"],
            origin: ItemOrigin.MadeInHouse);
        var bottledJuice = new Drink(
            "d-juice",
            "Bottled Juice",
            coffee,
            new Money(12m, "RON"),
            ingredients: ["Steamed Milk"],
            origin: ItemOrigin.SupplierBought);
        cafeStore.Add(houseLatte);
        cafeStore.Add(bottledJuice);

        Capstone.Core.IngredientStockChangedChange? capturedEvent = null;
        cafeStore.IngredientStockChanged += (_, change) => capturedEvent = change;

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                cafeStore,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            var milkRow = viewModel.IngredientItems.Single(r => r.Name == "Steamed Milk");
            viewModel.ToggleIngredientStockCommand.Execute(milkRow);

            Assert.NotNull(capturedEvent);
            Assert.True(capturedEvent!.IsOutOfStock);
            Assert.Equal("Steamed Milk", capturedEvent.IngredientName);
            Assert.False(cafeStore.All().OfType<MenuItem>().Single(i => i.Id == "d-latte").IsAvailable);
            Assert.True(cafeStore.All().OfType<MenuItem>().Single(i => i.Id == "d-juice").IsAvailable);
            Assert.True(viewModel.HasOutOfStockIngredients);
            Assert.Contains("Steamed Milk", viewModel.OutOfStockIngredientsAlert);
            Assert.Contains("House Latte", viewModel.OutOfStockIngredientsAlert);

            // Restock
            var updatedMilkRow = viewModel.IngredientItems.Single(r => r.Name == "Steamed Milk");
            viewModel.ToggleIngredientStockCommand.Execute(updatedMilkRow);

            Assert.True(cafeStore.All().OfType<MenuItem>().Single(i => i.Id == "d-latte").IsAvailable);
            Assert.False(viewModel.HasOutOfStockIngredients);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AddNewMenuItemCommand_adds_new_drink_to_menu_and_inventory()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffee = new Category("cof", "Coffee");
        store.Add(new Drink("d-1", "Espresso", coffee, new Money(10m, "RON")));

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            viewModel.NewItemName = "Caramel Cortado";
            viewModel.NewItemCategory = "Coffee";
            viewModel.NewItemKind = "Drink";
            viewModel.NewItemPriceInput = "16.50";
            viewModel.NewItemSize = Size.Small;
            viewModel.NewItemPortionInput = "180";
            viewModel.NewItemOrigin = "Made in House";
            viewModel.NewItemIngredientsInput = "Espresso, Caramel";

            viewModel.AddNewMenuItemCommand.Execute(null);

            var added = store.All().OfType<Drink>().SingleOrDefault(d => d.DisplayName == "Caramel Cortado");
            Assert.NotNull(added);
            Assert.Equal(16.50m, added!.Price.Amount);
            Assert.Equal("180 ml", added.PortionDisplay);
            Assert.Contains(viewModel.InventoryItems, row => row.Item.Id == added.Id);
            Assert.Contains(viewModel.IngredientItems, row => row.Name == "Caramel");
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Inline_quantity_commands_allergen_badges_low_stock_and_quick_picks_work()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffee = new Category("cof", "Coffee");
        var latte = new Drink("d-1", "House Latte", coffee, new Money(15m, "RON"), allergens: Allergen.Milk | Allergen.Nuts, isFeatured: true);
        store.Add(latte);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            // Empty states before any orders
            Assert.False(viewModel.HasRecentItems);
            Assert.False(viewModel.HasMostOrderedItems);
            Assert.Single(viewModel.QuickPickItems);
            Assert.Equal("1 categories · 1 menu items", viewModel.OrderFooterStatus);

            // Select item -> allergen badges & low stock hidden when stock >= 5
            viewModel.Selected = latte;
            Assert.True(viewModel.HasSelectedAllergens);
            Assert.Equal(new[] { "Milk", "Nuts" }, viewModel.SelectedAllergenBadges);
            Assert.False(viewModel.ShowLowStockWarning);

            // Set stock to 4 -> ShowLowStockWarning becomes true
            var row = viewModel.InventoryItems.Single(r => r.Item.Id == latte.Id);
            row.StartingQuantityInput = "4";
            var saveCmd = (AsyncRelayCommand)viewModel.SaveStartingStockCommand;
            saveCmd.Execute(row);
            await WaitForCommandAsync(saveCmd);
            Assert.True(viewModel.ShowLowStockWarning);

            // Add and adjust quantity via inline + / - commands
            viewModel.AddToOrderCommand.Execute(latte);
            var line = Assert.Single(viewModel.OrderLines);
            Assert.Equal(1, line.Quantity);
            Assert.True(viewModel.HasRecentItems);
            Assert.True(viewModel.HasMostOrderedItems);

            viewModel.IncrementOrderLineCommand.Execute(line);
            line = Assert.Single(viewModel.OrderLines);
            Assert.Equal(2, line.Quantity);

            viewModel.DecrementOrderLineCommand.Execute(line);
            line = Assert.Single(viewModel.OrderLines);
            Assert.Equal(1, line.Quantity);

            viewModel.DecrementOrderLineCommand.Execute(line);
            Assert.Empty(viewModel.OrderLines);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Adding_multiple_different_food_items_creates_separate_order_lines()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var snacks = new Category("snk", "Snacks");
        var cookie = new Food("f-cookie", "Oat Cookie", snacks, new Money(6.75m, "RON"));
        var fruitCup = new Food("f-fruit", "Seasonal Fruit Cup", snacks, new Money(9.50m, "RON"));
        store.Add(cookie);
        store.Add(fruitCup);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));
            viewModel.UpdateClock(DateTime.Today.AddHours(12));

            viewModel.AddItemToOrder(cookie);
            viewModel.AddItemToOrder(fruitCup);
            viewModel.AddItemToOrder(fruitCup);

            Assert.Equal(2, viewModel.OrderLines.Count);
            Assert.Equal(1, viewModel.OrderLines.Single(l => l.Item.Id == cookie.Id).Quantity);
            Assert.Equal(2, viewModel.OrderLines.Single(l => l.Item.Id == fruitCup.Id).Quantity);
            Assert.Equal(25.75m, viewModel.OrderTotal);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Receipt_shows_total_in_selected_payment_currency_before_and_after_checkout()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffee = new Category("cof", "Coffee");
        var latte = new Drink("d-latte", "Latte", coffee, new Money(20m, "RON"));
        store.Add(latte);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(0.20m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            viewModel.AddItemToOrder(latte);
            viewModel.PaymentCurrency = "EUR";
            for (var i = 0; i < 40 && !viewModel.ReceiptPreview.Contains("TOTAL (EUR): 4.00 EUR"); i++)
                await Task.Delay(50, TestContext.Current.CancellationToken);

            Assert.Contains("TOTAL: 20.00 RON", viewModel.ReceiptPreview);
            Assert.Contains("TOTAL (EUR): 4.00 EUR", viewModel.ReceiptPreview);

            var checkoutCmd = (AsyncRelayCommand)viewModel.CheckoutCommand;
            checkoutCmd.Execute(null);
            await WaitForCommandAsync(checkoutCmd);

            Assert.Contains("TOTAL (EUR): 4.00 EUR", viewModel.ReceiptPreview);
            Assert.Contains("Paid: 4.00 EUR", viewModel.ReceiptPreview);
            Assert.Null(viewModel.Selected);
            Assert.False(viewModel.HasSelectedItem);

            viewModel.SelectServiceModeCommand.Execute("Takeaway");
            Assert.True(viewModel.IsTakeawaySelected);
            Assert.False(viewModel.IsDineInSelected);

            viewModel.SelectPaymentMethodCommand.Execute("Mobile wallet");
            Assert.True(viewModel.IsMobileWalletSelected);
            Assert.False(viewModel.IsCashSelected);

            viewModel.ShowCheckoutCommand.Execute(null);
            viewModel.BackToOrderCommand.Execute(null);
            Assert.Equal("", viewModel.OperationMessage);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Cash_tender_inventory_search_chips_and_structured_reports_work()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffee = new Category("cof", "Coffee");
        var latte = new Drink("d-latte", "Latte", coffee, new Money(15m, "RON"));
        var tea = new Drink("d-tea", "Green Tea", new Category("tea", "Tea"), new Money(10m, "RON"));
        store.Add(latte);
        store.Add(tea);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                Path.Combine(folder, "orders.json"),
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            // Open drawer & use chip commands
            viewModel.OpenDetailsForItemCommand.Execute(latte);
            Assert.True(viewModel.IsDetailsDrawerOpen);
            viewModel.SelectMilkOptionCommand.Execute(MilkOption.Oat);
            Assert.Equal(MilkOption.Oat, viewModel.SelectedMilkOption);

            // Add latte (15.00 RON)
            viewModel.AddToOrderCommand.Execute(latte);
            Assert.Equal(15.00m, viewModel.OrderTotal);

            // Cash tender & change due
            viewModel.CashReceivedInput = "10";
            Assert.True(viewModel.IsCashInsufficient);
            Assert.Contains("Short by 5.00 RON", viewModel.CashChangeDueDisplay);

            viewModel.SetCashAmountCommand.Execute("50");
            Assert.False(viewModel.IsCashInsufficient);
            Assert.Equal("35.00 RON", viewModel.CashChangeDueDisplay);

            viewModel.SetCashExactCommand.Execute(null);
            Assert.Contains("Exact amount", viewModel.CashChangeDueDisplay);

            // Checkout & check structured reports
            var checkoutCmd = (AsyncRelayCommand)viewModel.CheckoutCommand;
            checkoutCmd.Execute(null);
            await WaitForCommandAsync(checkoutCmd);

            Assert.True(viewModel.HasTodayOrders);
            Assert.Single(viewModel.HourlyRevenueBars);
            Assert.Single(viewModel.PaymentBreakdownRows);
            Assert.Single(viewModel.TopReportItems);
            Assert.Single(viewModel.ReportOrderRows);

            // Inventory search & changed-only Set stock
            viewModel.InventorySearchFilter = "tea";
            var filteredRow = Assert.Single(viewModel.FilteredInventoryItems);
            Assert.Equal("Green Tea", filteredRow.DisplayName);
            Assert.False(filteredRow.HasStartingQuantityChanged);
            filteredRow.StartingQuantityInput = "25";
            Assert.True(filteredRow.HasStartingQuantityChanged);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task QuickPicks_prioritize_todays_top_sellers_then_yesterdays_best_sellers_skipping_unavailable()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffee = new Category("cof", "Coffee");
        var latte = new Drink("d-latte", "Latte", coffee, new Money(14m, "RON"));
        var mocha = new Drink("d-mocha", "Mocha", coffee, new Money(16m, "RON"), isAvailable: true);
        var flatWhite = new Drink("d-fw", "Flat White", coffee, new Money(15m, "RON"));
        var espresso = new Drink("d-esp", "Espresso", coffee, new Money(9m, "RON"));
        store.Add(latte);
        store.Add(mocha);
        store.Add(flatWhite);
        store.Add(espresso);

        var folder = Path.Combine(Path.GetTempPath(), "cozycup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var ordersPath = Path.Combine(folder, "orders.json");
        try
        {
            // Seed yesterday's orders: Mocha (5), Flat White (3), Latte (1)
            var yesterday = DateTime.Today.AddDays(-1).AddHours(10);
            var history = new CompletedOrderHistory();
            var yOrder1 = new Order("RON", yesterday);
            yOrder1.Add(mocha, 5);
            yOrder1.Add(flatWhite, 3);
            yOrder1.Add(latte, 1);
            history.Record(yOrder1);
            await CompletedOrderHistoryFile.SaveAsync(history, ordersPath, TestContext.Current.CancellationToken);

            // Today Mocha is sold out / unavailable
            ((Capstone.Core.CafeStore)store).SetAvailability(mocha.Id, false);

            var viewModel = new CatalogueViewModel(
                store,
                new FakeRates(1m),
                ordersPath,
                Path.Combine(folder, "reports"),
                Path.Combine(folder, "inventory.json"));

            await viewModel.RefreshReportsAsync();

            // Morning before today's sales: Flat White is #1 (Mocha skipped because unavailable), Latte is #2
            Assert.Equal("Flat White", viewModel.QuickPickItems[0].DisplayName);
            Assert.Equal("Latte", viewModel.QuickPickItems[1].DisplayName);
            Assert.DoesNotContain(viewModel.QuickPickItems, i => i.Id == mocha.Id);

            // Today's orders push Espresso to the top
            viewModel.AddItemToOrder(espresso);
            viewModel.AddItemToOrder(espresso);
            Assert.Equal("Espresso", viewModel.QuickPickItems[0].DisplayName);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void MadeInHouse_items_allow_removing_ingredients_while_SupplierBought_items_do_not()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var sandwiches = new Category("snd", "Sandwiches");
        var houseSandwich = new Food(
            "f-house",
            "Club Sandwich",
            sandwiches,
            new Money(22m, "RON"),
            ingredients: ["Chicken", "Tomatoes", "Onions"],
            origin: ItemOrigin.MadeInHouse);
        var supplierBar = new Food(
            "f-bar",
            "Granola Bar",
            sandwiches,
            new Money(8m, "RON"),
            ingredients: ["Oats", "Honey"],
            origin: ItemOrigin.SupplierBought);
        store.Add(houseSandwich);
        store.Add(supplierBar);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        viewModel.UpdateClock(DateTime.Today.AddHours(12));

        // Supplier bought -> cannot remove ingredients
        viewModel.Selected = supplierBar;
        Assert.False(viewModel.CanRemoveIngredients);
        Assert.Empty(viewModel.RemovableIngredients);

        // Made in house -> can remove ingredients
        viewModel.Selected = houseSandwich;
        Assert.True(viewModel.CanRemoveIngredients);
        Assert.Equal(3, viewModel.RemovableIngredients.Count);

        // Add normal sandwich
        viewModel.AddToOrderCommand.Execute(houseSandwich);

        // Remove Onions & Tomatoes and add customized sandwich -> creates separate line
        viewModel.RemovableIngredients.Single(r => r.Name == "Onions").IsRemoved = true;
        viewModel.RemovableIngredients.Single(r => r.Name == "Tomatoes").IsRemoved = true;
        viewModel.AddToOrderCommand.Execute(houseSandwich);

        Assert.Equal(2, viewModel.OrderLines.Count);
        var customLine = viewModel.OrderLines.Single(l => l.RemovedIngredients.Count == 2);
        Assert.Contains("No Onions", customLine.AddonDetailsText);
        Assert.Contains("No Tomatoes", customLine.AddonDetailsText);
        Assert.Contains("No Onions, No Tomatoes", viewModel.ReceiptPreview);
    }

    [Fact]
    public void Large_upgrade_rules_whipped_cream_bread_rules_and_checkout_extras_work()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var coffee = new Category("cof", "Coffee");
        var seasonal = new Category("season", "Seasonal Specials");
        var pastries = new Category("pas", "Pastries");
        var cappuccino = new Drink("cof-cap", "Cappuccino", coffee, new Money(14m, "RON"), Size.Medium);
        var flatWhite = new Drink("cof-fw", "Flat White", coffee, new Money(15m, "RON"), Size.Medium);
        var espresso = new Drink("cof-esp", "Espresso", coffee, new Money(9m, "RON"), Size.Small);
        var hotChoc = new Drink("sea-hc", "Hot Chocolate", seasonal, new Money(15m, "RON"), Size.Medium);
        var almondCroissant = new Food("pas-alm", "Almond Croissant", pastries, new Money(11m, "RON"), origin: ItemOrigin.SupplierBought);
        store.Add(cappuccino);
        store.Add(flatWhite);
        store.Add(espresso);
        store.Add(hotChoc);
        store.Add(almondCroissant);

        var viewModel = new CatalogueViewModel(store, new FakeRates(1m));
        viewModel.UpdateClock(DateTime.Today.AddHours(12));

        // Cappuccino can upgrade to large (450 ml), Flat White & Espresso cannot
        viewModel.Selected = cappuccino;
        Assert.True(viewModel.CanUpgradeToLarge);
        Assert.Equal("Upgrade to Large (450 ml)", viewModel.UpgradeToLargeLabel);
        viewModel.UpgradeToLarge = true;
        Assert.Equal("16.80 RON", viewModel.AddPriceLabel);
        Assert.Contains("Large size (+20%)", viewModel.DetailsMore);

        viewModel.Selected = flatWhite;
        Assert.False(viewModel.CanUpgradeToLarge);
        viewModel.Selected = espresso;
        Assert.False(viewModel.CanUpgradeToLarge);

        // Almond Croissant cannot change bread
        viewModel.Selected = almondCroissant;
        Assert.False(viewModel.CanCustomizeBread);

        // Hot Chocolate supports Whipped Cream (+2.50)
        viewModel.Selected = hotChoc;
        Assert.True(viewModel.CanAddWhippedCream);
        viewModel.AddWhippedCream = true;
        viewModel.AddToOrderCommand.Execute(hotChoc);
        Assert.Equal(17.50m, viewModel.OrderTotal);
        Assert.Contains("Whipped cream", viewModel.ReceiptPreview);

        // Checkout extras: Paper Bag (+0.50) & To-Go Cup (+1.00)
        viewModel.AddCheckoutExtraCommand.Execute("bag");
        viewModel.AddCheckoutExtraCommand.Execute("cup");
        Assert.Equal(19.00m, viewModel.OrderTotal);
    }

    [Fact]
    public void Combos_disallow_ingredient_removal_juices_and_teas_disallow_syrup_and_coffee_beans_disable_espresso_drinks()
    {
        var store = (CafeStore)new Lab09Wiring().CreateStore();
        var cafeStore = Assert.IsType<Capstone.Core.CafeStore>(store);
        var coffee = new Category("cof", "Coffee");
        var tea = new Category("tea", "Tea");
        var juice = new Category("juice", "Fresh Juices");
        var combos = new Category("combo", "Combos");
        var pastries = new Category("pas", "Pastries");

        var espresso = new Drink("cof-esp", "Espresso", coffee, new Money(9m, "RON"), Size.Small, ingredients: ["Espresso Roast Coffee Beans", "Filtered Water"], origin: ItemOrigin.MadeInHouse);
        var latte = new Drink("cof-lat", "Latte", coffee, new Money(14m, "RON"), Size.Medium, ingredients: ["Espresso", "Steamed Milk"], origin: ItemOrigin.MadeInHouse);
        var decaf = new Drink("cof-dec", "Decaf Latte", coffee, new Money(14m, "RON"), Size.Medium, isDecaf: true, ingredients: ["Decaf Espresso", "Steamed Milk"], origin: ItemOrigin.MadeInHouse);
        var mintTea = new Drink("tea-mint", "Mint Tea", tea, new Money(10m, "RON"), Size.Medium, ingredients: ["Fresh Mint"], origin: ItemOrigin.MadeInHouse);
        var orangeJuice = new Drink("jui-org", "Orange Juice", juice, new Money(12m, "RON"), Size.Medium, ingredients: ["Oranges"], origin: ItemOrigin.MadeInHouse);
        var croissant = new Food("pas-cro", "Butter Croissant", pastries, new Money(8.5m, "RON"), origin: ItemOrigin.SupplierBought);
        var breakfastCombo = new Combo("cmb-1", "Breakfast Combo", combos, new Money(20m, "RON"), [croissant, latte], ingredients: ["Butter Croissant", "Latte"], origin: ItemOrigin.MadeInHouse);

        cafeStore.Add(espresso);
        cafeStore.Add(latte);
        cafeStore.Add(decaf);
        cafeStore.Add(mintTea);
        cafeStore.Add(orangeJuice);
        cafeStore.Add(breakfastCombo);

        var viewModel = new CatalogueViewModel(cafeStore, new FakeRates(1m));

        // Combo cannot remove ingredients
        viewModel.Selected = breakfastCombo;
        Assert.False(viewModel.CanRemoveIngredients);

        // Tea & Fresh Juices cannot add syrup; Coffee can
        viewModel.Selected = mintTea;
        Assert.False(viewModel.CanCustomizeSyrup);
        viewModel.Selected = orangeJuice;
        Assert.False(viewModel.CanCustomizeSyrup);
        viewModel.Selected = latte;
        Assert.True(viewModel.CanCustomizeSyrup);

        // Out-of-stock coffee beans disables Espresso, Latte, and Breakfast Combo, but not Decaf Latte
        cafeStore.ReportIngredientStock("Espresso Roast Coffee Beans", true);
        var updatedEspresso = (MenuItem)cafeStore["cof-esp"]!;
        var updatedLatte = (MenuItem)cafeStore["cof-lat"]!;
        Assert.False(updatedEspresso.IsAvailable);
        Assert.Equal("Missing ingredient - Espresso Roast Coffee Beans", updatedEspresso.AvailabilityBadge);
        Assert.False(updatedLatte.IsAvailable);
        Assert.Equal("Missing ingredient - Espresso Roast Coffee Beans", updatedLatte.AvailabilityBadge);
        Assert.False(((MenuItem)cafeStore["cmb-1"]!).IsAvailable);
        Assert.True(((MenuItem)cafeStore["cof-dec"]!).IsAvailable);

        viewModel.Selected = updatedLatte;
        Assert.Equal("Missing ingredient - Espresso Roast Coffee Beans", viewModel.DetailsAvailability);

        // Restocking coffee beans restores them
        cafeStore.ReportIngredientStock("Espresso Roast Coffee Beans", false);
        Assert.True(((MenuItem)cafeStore["cof-esp"]!).IsAvailable);
        Assert.Equal("Available", ((MenuItem)cafeStore["cof-esp"]!).AvailabilityBadge);
        Assert.True(((MenuItem)cafeStore["cof-lat"]!).IsAvailable);
        Assert.True(((MenuItem)cafeStore["cmb-1"]!).IsAvailable);

        // Food after 18:00 keeps time-based discount text on AddPriceLabel
        viewModel.UpdateClock(DateTime.Today.AddHours(19));
        viewModel.Selected = croissant;
        Assert.Equal("4.25 RON (50% off after 18:00)", viewModel.AddPriceLabel);
    }

    private static async Task WaitForCommandAsync(AsyncRelayCommand command)
    {
        var timeout = DateTime.UtcNow.AddSeconds(5);
        while (command.IsRunning && DateTime.UtcNow < timeout)
            await Task.Delay(10);

        Assert.False(command.IsRunning, "The command did not finish in time.");
    }
}