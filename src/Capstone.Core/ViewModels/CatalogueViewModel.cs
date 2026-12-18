using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Runtime.CompilerServices;
using SharpQuest.Contracts;
using Capstone.Core.Currency;
using Capstone.Core.Models;
using Capstone.Core.Payments;
using Capstone.Core.Storage;

namespace Capstone.Core.ViewModels;

public sealed class CatalogueViewModel : ICatalogueViewModel
{
    private static readonly HttpClient SharedExchangeHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly CafeStore _store;
    private readonly ObservableCollection<IItem> _items = [];
    private readonly ObservableCollection<MenuCategorySection> _menuSections = [];
    private readonly RelayCommand _removeCommand;
    private readonly RelayCommand _selectMenuItemCommand;
    private readonly RelayCommand _applyDiscountCommand;
    private readonly RelayCommand _applyLineDiscountCommand;
    private readonly RelayCommand _applyPresetDiscountCommand;
    private readonly AsyncRelayCommand _convertOrderCommand;
    private readonly AsyncRelayCommand _checkoutCommand;
    private readonly AsyncRelayCommand _completeOrderCommand;
    private readonly AsyncRelayCommand _refreshReportsCommand;
    private readonly AsyncRelayCommand _exportMenuCsvCommand;
    private readonly AsyncRelayCommand _exportMenuJsonCommand;
    private readonly AsyncRelayCommand _exportInventoryJsonCommand;
    private readonly AsyncRelayCommand _exportOrdersJsonCommand;
    private readonly AsyncRelayCommand _exportOrdersCsvCommand;
    private readonly AsyncRelayCommand _saveStartingStockCommand;
    private readonly CurrencyConverter _currencyConverter;
    private readonly string _completedOrdersPath;
    private readonly string _reportsDirectory;
    private readonly string _inventoryPath;
    private readonly string? _menuPath;
    private DateOnly _businessDate;
    private readonly Dictionary<string, InventoryStockLevel> _inventoryLevels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _reservedQuantities = new(StringComparer.Ordinal);
    private readonly ObservableCollection<InventoryItemRow> _inventoryItems = [];
    private readonly ObservableCollection<IngredientStatusRow> _ingredientItems = [];
    private readonly RelayCommand _toggleIngredientStockCommand;
    private readonly RelayCommand _addNewMenuItemCommand;
    private readonly RelayCommand _editMenuItemCommand;
    private readonly RelayCommand _cancelEditMenuItemCommand;
    private readonly RelayCommand _resetNewItemFormCommand;
    private readonly RelayCommand _selectSuggestedIngredientCommand;
    private readonly ObservableCollection<string> _suggestedIngredients = [];
    private string? _editingMenuItemId;
    private readonly RelayCommand _showInventoryStockCommand;
    private readonly RelayCommand _showInventoryIngredientsCommand;
    private readonly RelayCommand _showInventoryAddItemCommand;
    private string _inventorySection = "Stock";
    private string _newItemName = "";
    private string _newItemCategory = "Coffee";
    private string _newItemKind = "Drink";
    private string _newItemPriceInput = "12.00";
    private string _newItemSkuInput = ""1;
    private string _newItemVatPercentInput = "";
    private Size _newItemSize = Size.Medium;
    private string _newItemPortionInput = "";
    private string _newItemPrepMinutesInput = "";
    private string _newItemStartingStockInput = "20";
    private string _newItemOrigin = "Made in House";
    private string _newItemIngredientsInput = "";
    private string _newItemAvailableFromInput = "";
    private string _newItemAvailableUntilInput = "";
    private bool _newItemIsAvailable = true;
    private bool _newItemIsFeatured;
    private bool _newItemIsHot = true;
    private bool _newItemIsDecaf;
    private bool _newItemAllergenGluten;
    private bool _newItemAllergenMilk;
    private bool _newItemAllergenEggs;
    private bool _newItemAllergenNuts;
    private bool _newItemAllergenSoy;
    private bool _newItemAllergenFish;
    private bool _newItemAllergenSesame;
    private readonly ObservableCollection<ComboPartOption> _newItemComboPartOptions = [];
    private readonly RelayCommand _showHomeCommand;
    private readonly RelayCommand _showOrderCommand;
    private readonly RelayCommand _backToOrderCommand;
    private readonly RelayCommand _showCategoriesCommand;
    private readonly RelayCommand _showCheckoutCommand;
    private readonly RelayCommand _showInventoryCommand;
    private readonly RelayCommand _showReportsCommand;
    private readonly RelayCommand _selectCategoryCommand;
    private readonly RelayCommand _selectCategoryTileCommand;
    private bool _isCategoryPickerVisible = true;
    private string _filter = "";
    private string _categoryFilter = "All categories";
    private string _originFilter = "All";
    private IItem? _selected;
    private Order _order = new("RON");
    private readonly ObservableCollection<OrderLine> _orderLines = [];
    private readonly RelayCommand _addToOrderCommand;
    private readonly RelayCommand _removeOrderLineCommand;
    private OrderLine? _selectedOrderLine;
    private InventoryItemRow? _selectedInventoryRow;
    private readonly RelayCommand _removeOneOrderItemCommand;
    private readonly RelayCommand _incrementOrderLineCommand;
    private readonly RelayCommand _decrementOrderLineCommand;
    private readonly RelayCommand _selectServiceModeCommand;
    private readonly RelayCommand _selectPaymentMethodCommand;
    private readonly RecentlyUsed<MenuItem> _recentlyUsed = new(4);
    private readonly ObservableCollection<MenuItem> _recentItems = [];
    private readonly ObservableCollection<MenuItem> _mostOrderedItems = [];
    private readonly ObservableCollection<MenuItem> _quickPickItems = [];
    private readonly Dictionary<string, int> _orderCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _todayHistoryOrderCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _yesterdayOrderCounts = new(StringComparer.Ordinal);
    private readonly object _quickPicksSync = new();
    private readonly SemaphoreSlim _reportsRefreshLock = new(1, 1);
    private string _discountInput = "0";
    private string _targetCurrency = "EUR";
    private string _paymentCurrency = "RON";
    private Money? _convertedOrderTotal;
    private Money? _paymentCurrencyTotal;
    private string _operationMessage = "";
    private string _selectedServiceMode = "Dine-in";
    private string _selectedPaymentMethod = "Cash";
    private string? _lastCompletedReceipt;
    private DateTime _currentTime = DateTime.Now;
    private TimeOnly? _lastMenuRefreshTime;
    private string _currentPage = "Home";
    private bool _currentOrderStockCommitted;
    private decimal _todaysTakingsAmount;
    private int _todaysOrderCount;
    private string _reportsBestSeller = "No sales yet today";
    private string _reportsBusiestHour = "No sales yet today";
    private string _dailyReportText = "No completed orders for today yet.";
    private bool _isDetailsDrawerOpen;
    private string _cashReceivedInput = "";
    private string _inventorySearchFilter = "";
    private string _inventorySortOption = "Name (A–Z)";
    private string _ingredientSearchFilter = "";
    private string _ingredientSortOption = "Name (A–Z)";
    private readonly ObservableCollection<InventoryItemRow> _filteredInventoryItems = [];
    private readonly ObservableCollection<IngredientStatusRow> _filteredIngredientItems = [];
    private readonly ObservableCollection<SupplierOrderRow> _supplierOrderItems = [];
    private string _supplierOrderSearchFilter = "";
    private bool _supplierOrderOnlyUrgent = true;
    private readonly RelayCommand _showInventorySupplierOrderCommand;
    private readonly AsyncRelayCommand _exportSupplierOrderCommand;
    private readonly AsyncRelayCommand _receiveSupplierOrderCommand;
    private readonly ObservableCollection<HourlyRevenueBar> _hourlyRevenueBars = [];
    private readonly ObservableCollection<PaymentBreakdownRow> _paymentBreakdownRows = [];
    private readonly ObservableCollection<TopReportItemRow> _topReportItems = [];
    private readonly ObservableCollection<ReportOrderRow> _reportOrderRows = [];
    private readonly RelayCommand _toggleDetailsDrawerCommand;
    private readonly RelayCommand _openDetailsForItemCommand;
    private readonly RelayCommand _selectMilkOptionCommand;
    private readonly RelayCommand _selectSyrupOptionCommand;
    private readonly RelayCommand _selectSugarOptionCommand;
    private readonly RelayCommand _selectBreadOptionCommand;
    private readonly RelayCommand _setCashExactCommand;
    private readonly RelayCommand _setCashAmountCommand;

    private MilkOption _selectedMilkOption = MilkOption.Regular;
    private SyrupOption _selectedSyrupOption = SyrupOption.None;
    private SugarOption _selectedSugarOption = SugarOption.None;
    private BreadOption _selectedBreadOption = BreadOption.Standard;
    private bool _upgradeToLarge;
    private bool _addWhippedCream;
    private readonly RelayCommand _selectPaymentCurrencyCommand;
    private readonly RelayCommand _addCheckoutExtraCommand;

    public IReadOnlyList<MilkOption> AvailableMilkOptions { get; } = Enum.GetValues<MilkOption>();
    public IReadOnlyList<SyrupOption> AvailableSyrupOptions { get; } = Enum.GetValues<SyrupOption>();
    public IReadOnlyList<SugarOption> AvailableSugarOptions { get; } = Enum.GetValues<SugarOption>();
    public IReadOnlyList<BreadOption> AvailableBreadOptions { get; } = Enum.GetValues<BreadOption>();
    private readonly ObservableCollection<RemovableIngredientOption> _removableIngredients = [];
    public ObservableCollection<RemovableIngredientOption> RemovableIngredients => _removableIngredients;

    public MilkOption SelectedMilkOption
    {
        get => _selectedMilkOption;
        set
        {
            if (_selectedMilkOption == value)
                return;
            _selectedMilkOption = value;
            OnPropertyChanged();
        }
    }

    public SyrupOption SelectedSyrupOption
    {
        get => _selectedSyrupOption;
        set
        {
            if (_selectedSyrupOption == value)
                return;
            _selectedSyrupOption = value;
            OnPropertyChanged();
        }
    }

    public SugarOption SelectedSugarOption
    {
        get => _selectedSugarOption;
        set
        {
            if (_selectedSugarOption == value)
                return;
            _selectedSugarOption = value;
            OnPropertyChanged();
        }
    }

    public BreadOption SelectedBreadOption
    {
        get => _selectedBreadOption;
        set
        {
            if (_selectedBreadOption == value)
                return;
            _selectedBreadOption = value;
            OnPropertyChanged();
        }
    }

    public bool UpgradeToLarge
    {
        get => _upgradeToLarge;
        set
        {
            if (_upgradeToLarge == value)
                return;
            _upgradeToLarge = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DetailsPortion));
            OnPropertyChanged(nameof(DetailsPrice));
            OnPropertyChanged(nameof(AddPriceLabel));
            OnPropertyChanged(nameof(DetailsMore));
        }
    }

    public bool AddWhippedCream
    {
        get => _addWhippedCream;
        set
        {
            if (_addWhippedCream == value)
                return;
            _addWhippedCream = value;
            OnPropertyChanged();
        }
    }

    public bool CanAddWhippedCream => Selected is Drink drink
        && (drink.DisplayName.Contains("hot chocolate", StringComparison.OrdinalIgnoreCase)
            || drink.DisplayName.Contains("mocha", StringComparison.OrdinalIgnoreCase)
            || drink.DisplayName.Contains("viennese", StringComparison.OrdinalIgnoreCase));

    public bool CanUpgradeToLarge
    {
        get
        {
            if (Selected is not Drink drink || drink.Size == Size.Large)
                return false;

            if (drink.Category.Name.Contains("coffee", StringComparison.OrdinalIgnoreCase))
            {
                return drink.DisplayName.Contains("cappuccino", StringComparison.OrdinalIgnoreCase)
                    || drink.DisplayName.Contains("latte", StringComparison.OrdinalIgnoreCase)
                    || drink.DisplayName.Contains("mocha", StringComparison.OrdinalIgnoreCase);
            }

            return true;
        }
    }

    public string UpgradeToLargeLabel => Selected is Drink drink && drink.Size != Size.Large
        ? $"Upgrade to Large ({drink.WithSize(Size.Large).EffectiveVolumeMl} ml)"
        : "Upgrade to Large";

    public bool CanRemoveIngredients => Selected is MenuItem item
        && item is not Combo
        && item.Origin == ItemOrigin.MadeInHouse
        && item.Ingredients.Count > 0;

    public bool CanCustomizeSelected => CanCustomizeMilk || CanCustomizeSyrup || CanCustomizeSugar || CanCustomizeBread || CanUpgradeToLarge || CanRemoveIngredients || CanAddWhippedCream;

    public bool CanCustomizeMilk => Selected is MenuItem item
        && item.Origin != ItemOrigin.SupplierBought
        && ((item.Ingredients.Any(i => i.Contains("milk", StringComparison.OrdinalIgnoreCase)
                                   || i.Contains("dairy", StringComparison.OrdinalIgnoreCase)
                                   || i.Contains("cream", StringComparison.OrdinalIgnoreCase)))
            || (item.Ingredients.Count == 0 && item.Allergens.HasFlag(Allergen.Milk)));

    public bool CanCustomizeSyrup => Selected is Drink drink
        && !drink.Category.Name.Contains("juice", StringComparison.OrdinalIgnoreCase)
        && !drink.Category.Name.Contains("tea", StringComparison.OrdinalIgnoreCase);

    public bool CanCustomizeSugar => Selected is Drink;

    public bool CanCustomizeBread => Selected is MenuItem item
        && item.Origin != ItemOrigin.SupplierBought
        && IsBreadItem(item);

    private static bool IsBreadItem(MenuItem item)
    {
        if (item is Combo combo)
            return combo.Parts.Any(IsBreadItem);

        var name = item.DisplayName;
        var category = item.Category.Name;

        return name.Contains("sandwich", StringComparison.OrdinalIgnoreCase)
            || name.Contains("toast", StringComparison.OrdinalIgnoreCase)
            || name.Contains("bagel", StringComparison.OrdinalIgnoreCase)
            || name.Contains("panini", StringComparison.OrdinalIgnoreCase)
            || name.Contains("wrap", StringComparison.OrdinalIgnoreCase)
            || name.Contains("bread", StringComparison.OrdinalIgnoreCase)
            || category.Contains("sandwich", StringComparison.OrdinalIgnoreCase);
    }

    public CatalogueViewModel(
        IItemStore store,
        IExchangeRateProvider? exchangeRateProvider = null,
        string? completedOrdersPath = null,
        string? reportsDirectory = null,
        string? inventoryPath = null,
        string? menuPath = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store as CafeStore
            ?? throw new ArgumentException("The catalogue requires a CafeStore.", nameof(store));
        _currencyConverter = new CurrencyConverter(
            exchangeRateProvider
            ?? new FrankfurterRateProvider(SharedExchangeHttpClient));
        _completedOrdersPath = completedOrdersPath
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TheCozyCupCafe",
                "completed-orders.json");
        _reportsDirectory = reportsDirectory
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "TheCozyCupCafe",
                "Reports");
        _inventoryPath = inventoryPath
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TheCozyCupCafe",
                "inventory.json");
        _menuPath = menuPath;
        _businessDate = DateOnly.FromDateTime(DateTime.Now);
        _inventoryLevels = InventoryFile.Load(
            _inventoryPath,
            _businessDate,
            _store.All().OfType<MenuItem>());

        _showHomeCommand = new RelayCommand(_ => CurrentPage = "Home");
        _showOrderCommand = new RelayCommand(_ =>
        {
            CurrentPage = "Order";
            if (_orderLines.Count == 0)
                ShowCategories();
        });
        _backToOrderCommand = new RelayCommand(_ => CurrentPage = "Order");
        _showCategoriesCommand = new RelayCommand(_ => ShowCategories());
        _showCheckoutCommand = new RelayCommand(_ => CurrentPage = "Checkout");
        _showInventoryCommand = new RelayCommand(_ => CurrentPage = "Inventory");
        _showInventoryStockCommand = new RelayCommand(_ => InventorySection = "Stock");
        _showInventoryIngredientsCommand = new RelayCommand(_ => InventorySection = "Ingredients");
        _showInventorySupplierOrderCommand = new RelayCommand(_ =>
        {
            RefreshSupplierOrderRows();
            InventorySection = "SupplierOrder";
        });
        _exportSupplierOrderCommand = new AsyncRelayCommand(_ => ExportSupplierOrderAsync());
        _receiveSupplierOrderCommand = new AsyncRelayCommand(_ => ReceiveSupplierOrderAsync());
        _exportSupplierOrderCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not export supplier order: {exception.Message}";
        _receiveSupplierOrderCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not restock supplier order: {exception.Message}";
        _showInventoryAddItemCommand = new RelayCommand(_ =>
        {
            if (IsEditingMenuItem)
                ResetNewItemForm();
            RefreshNewItemComboPartOptions();
            InventorySection = "AddItem";
        });
        _toggleIngredientStockCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is IngredientStatusRow row)
                    _store.ReportIngredientStock(row.Name, !row.IsOutOfStock);
            });
        _addNewMenuItemCommand = new RelayCommand(_ => AddNewMenuItem());
        _editMenuItemCommand = new RelayCommand(
            parameter => BeginEditMenuItem(parameter is InventoryItemRow row ? row.Item : SelectedInventoryRow?.Item),
            parameter => parameter is InventoryItemRow || SelectedInventoryRow is not null);
        _cancelEditMenuItemCommand = new RelayCommand(_ =>
        {
            ResetNewItemForm();
            InventorySection = "Stock";
        });
        _resetNewItemFormCommand = new RelayCommand(_ => ResetNewItemForm());
        _selectSuggestedIngredientCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string ingredient)
                    SelectSuggestedIngredient(ingredient);
            });
        _showReportsCommand = new RelayCommand(_ =>
        {
            CurrentPage = "Reports";
            _ = RefreshReportsAsync();
        });
        _removeCommand = new RelayCommand(
            _ => RemoveSelected(),
            _ => Selected is not null);
        _selectMenuItemCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is MenuItem item)
                    Selected = item;
            });
        _selectCategoryCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string category && Categories.Contains(category))
                {
                    CategoryFilter = category;
                    IsCategoryPickerVisible = false;
                }
            });
        _selectCategoryTileCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is CategoryTile tile)
                    SelectCategoryTile(tile);
            });
        _applyDiscountCommand = new RelayCommand(
            _ => ApplyDiscount(),
            parameter => _orderLines.Count > 0 && TryGetDiscountInput(out _));
        _applyLineDiscountCommand = new RelayCommand(
            _ => ApplyLineDiscount(),
            parameter => SelectedOrderLine is not null && TryGetDiscountInput(out _));
        _applyPresetDiscountCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string percentText)
                {
                    DiscountInput = percentText;
                    ApplyDiscount();
                }
            },
            _ => _orderLines.Count > 0);
        _convertOrderCommand = new AsyncRelayCommand(
            _ => ConvertOrderAsync(),
            _ => _orderLines.Count > 0);
        _checkoutCommand = new AsyncRelayCommand(
            _ => CheckoutAsync(),
            _ => _orderLines.Count > 0);
        _completeOrderCommand = new AsyncRelayCommand(
            _ => CompleteOrderAsync());
        _refreshReportsCommand = new AsyncRelayCommand(
            _ => RefreshReportsAsync());
        _exportMenuCsvCommand = new AsyncRelayCommand(
            _ => ExportMenuCsvAsync());
        _exportMenuJsonCommand = new AsyncRelayCommand(
            _ => ExportMenuJsonAsync());
        _exportInventoryJsonCommand = new AsyncRelayCommand(
            _ => ExportInventoryJsonAsync());
        _exportOrdersJsonCommand = new AsyncRelayCommand(
            _ => ExportOrdersJsonAsync());
        _exportOrdersCsvCommand = new AsyncRelayCommand(
            _ => ExportOrdersCsvAsync());
        _saveStartingStockCommand = new AsyncRelayCommand(
            SetStartingStockAsync,
            parameter => parameter is InventoryItemRow row
                         && !_orderLines.Any(line => line.Item.Id == row.Item.Id));
        _convertOrderCommand.ExecutionFailed += exception =>
            OperationMessage = $"Currency conversion failed: {exception.Message}";
        _checkoutCommand.ExecutionFailed += exception =>
            OperationMessage = $"Checkout failed: {exception.Message}";
        _completeOrderCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not save or export the end-of-day report: {exception.Message}";
        _exportMenuCsvCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not export menu CSV: {exception.Message}";
        _exportMenuJsonCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not export menu JSON: {exception.Message}";
        _exportInventoryJsonCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not export inventory JSON: {exception.Message}";
        _exportOrdersJsonCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not export orders JSON: {exception.Message}";
        _exportOrdersCsvCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not export orders CSV: {exception.Message}";
        _saveStartingStockCommand.ExecutionFailed += exception =>
            OperationMessage = $"Could not save inventory: {exception.Message}";
        _addToOrderCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is MenuItem item)
                {
                    AddItemToOrder(item, SelectedMilkOption, SelectedSyrupOption, SelectedSugarOption, SelectedBreadOption);
                }
            },
            parameter => parameter is MenuItem);
        _removeOrderLineCommand = new RelayCommand(
            _ => RemoveSelectedOrderLine(),
            _ => SelectedOrderLine is not null);
        _removeOneOrderItemCommand = new RelayCommand(
            _ => RemoveOneFromSelectedOrderLine(),
            _ => SelectedOrderLine is not null);
        _incrementOrderLineCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is OrderLine line)
                    IncrementOrderLine(line);
            },
            parameter => parameter is OrderLine);
        _decrementOrderLineCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is OrderLine line)
                    DecrementOrderLine(line);
            },
            parameter => parameter is OrderLine);
        _selectServiceModeCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string mode)
                    SelectedServiceMode = mode;
            });
        _selectPaymentMethodCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string method)
                    SelectedPaymentMethod = method;
            });
        _toggleDetailsDrawerCommand = new RelayCommand(_ => IsDetailsDrawerOpen = !IsDetailsDrawerOpen);
        _openDetailsForItemCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is MenuItem item)
                {
                    Selected = item;
                    IsDetailsDrawerOpen = true;
                }
            });
        _selectMilkOptionCommand = new RelayCommand(
            parameter => { if (parameter is MilkOption m) SelectedMilkOption = m; });
        _selectSyrupOptionCommand = new RelayCommand(
            parameter => { if (parameter is SyrupOption s) SelectedSyrupOption = s; });
        _selectSugarOptionCommand = new RelayCommand(
            parameter => { if (parameter is SugarOption s) SelectedSugarOption = s; });
        _selectBreadOptionCommand = new RelayCommand(
            parameter => { if (parameter is BreadOption b) SelectedBreadOption = b; });
        _setCashExactCommand = new RelayCommand(_ => CashReceivedInput = OrderTotal.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        _setCashAmountCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string amountText)
                    CashReceivedInput = amountText;
            });
        _selectPaymentCurrencyCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string currency)
                    PaymentCurrency = currency;
            });
        _addCheckoutExtraCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is string extraKey)
                    AddCheckoutExtra(extraKey);
            });

        AddCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is IItem item)
                    _store.Add(item);
            });

        _store.ItemAdded += OnItemAdded;
        _store.ItemRemoved += OnItemRemoved;
        _store.ItemUpdated += OnItemUpdated;
        _store.AvailabilityChanged += OnItemAvailabilityChanged;
        _store.IngredientStockChanged += OnIngredientStockChanged;

        foreach (var item in _store.All())
        {
            if (Matches(item))
                _items.Add(item);

            if (item is MenuItem menuItem
                && _inventoryLevels.TryGetValue(menuItem.Id, out var level))
            {
                var row = new InventoryItemRow(menuItem, level.StartingQuantity);
                row.UpdateStock(level.RemainingQuantity, level.StartingQuantity);
                _inventoryItems.Add(row);
            }
        }

        foreach (var item in _store.All().OfType<MenuItem>().ToArray())
            SyncSingleIngredientAvailability(item, AvailableStock(item), item.IsAvailable);
        _operationMessage = "";

        RefreshFilteredInventory();
        RefreshMenuSections();
        RefreshMostOrderedItems();
        RefreshIngredientRows();
        if (File.Exists(_completedOrdersPath))
            _ = RefreshReportsAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IEnumerable<IItem> Items => _items;
    public ObservableCollection<InventoryItemRow> InventoryItems => _inventoryItems;
    public ObservableCollection<InventoryItemRow> FilteredInventoryItems => _filteredInventoryItems;
    public ObservableCollection<IngredientStatusRow> IngredientItems => _ingredientItems;
    public ObservableCollection<IngredientStatusRow> FilteredIngredientItems => _filteredIngredientItems;
    public IReadOnlyList<string> InventorySortOptions { get; } =
    [
        "Name (A–Z)",
        "Status (Out of stock first)",
        "Status (In stock first)",
        "Units (Low to high)",
        "Units (High to low)"
    ];
    public ObservableCollection<HourlyRevenueBar> HourlyRevenueBars => _hourlyRevenueBars;
    public ObservableCollection<PaymentBreakdownRow> PaymentBreakdownRows => _paymentBreakdownRows;
    public ObservableCollection<TopReportItemRow> TopReportItems => _topReportItems;
    public ObservableCollection<ReportOrderRow> ReportOrderRows => _reportOrderRows;
    public bool HasTodayOrders => _reportOrderRows.Count > 0;
    public int LowStockCount => _inventoryItems.Count(r => r.IsLowStock || r.IsOutOfStock);

    public string InventorySearchFilter
    {
        get => _inventorySearchFilter;
        set
        {
            var next = value ?? "";
            if (_inventorySearchFilter == next)
                return;
            _inventorySearchFilter = next;
            OnPropertyChanged();
            RefreshFilteredInventory();
        }
    }

    public string InventorySortOption
    {
        get => _inventorySortOption;
        set
        {
            var next = string.IsNullOrWhiteSpace(value) ? "Name (A–Z)" : value;
            if (_inventorySortOption == next)
                return;
            _inventorySortOption = next;
            OnPropertyChanged();
            RefreshFilteredInventory();
        }
    }

    public string IngredientSearchFilter
    {
        get => _ingredientSearchFilter;
        set
        {
            var next = value ?? "";
            if (_ingredientSearchFilter == next)
                return;
            _ingredientSearchFilter = next;
            OnPropertyChanged();
            RefreshFilteredIngredients();
        }
    }

    public string IngredientSortOption
    {
        get => _ingredientSortOption;
        set
        {
            var next = string.IsNullOrWhiteSpace(value) ? "Name (A–Z)" : value;
            if (_ingredientSortOption == next)
                return;
            _ingredientSortOption = next;
            OnPropertyChanged();
            RefreshFilteredIngredients();
        }
    }

    public bool IsDetailsDrawerOpen
    {
        get => _isDetailsDrawerOpen;
        set
        {
            if (_isDetailsDrawerOpen == value)
                return;
            _isDetailsDrawerOpen = value;
            OnPropertyChanged();
        }
    }

    public System.Windows.Input.ICommand ToggleDetailsDrawerCommand => _toggleDetailsDrawerCommand;
    public System.Windows.Input.ICommand OpenDetailsForItemCommand => _openDetailsForItemCommand;
    public System.Windows.Input.ICommand SelectMilkOptionCommand => _selectMilkOptionCommand;
    public System.Windows.Input.ICommand SelectSyrupOptionCommand => _selectSyrupOptionCommand;
    public System.Windows.Input.ICommand SelectSugarOptionCommand => _selectSugarOptionCommand;
    public System.Windows.Input.ICommand SelectBreadOptionCommand => _selectBreadOptionCommand;
    public System.Windows.Input.ICommand SetCashExactCommand => _setCashExactCommand;
    public System.Windows.Input.ICommand SetCashAmountCommand => _setCashAmountCommand;
    public System.Windows.Input.ICommand SelectPaymentCurrencyCommand => _selectPaymentCurrencyCommand;
    public System.Windows.Input.ICommand AddCheckoutExtraCommand => _addCheckoutExtraCommand;

    public bool IsRonPaymentSelected => string.Equals(_paymentCurrency, "RON", StringComparison.OrdinalIgnoreCase);
    public bool IsEurPaymentSelected => string.Equals(_paymentCurrency, "EUR", StringComparison.OrdinalIgnoreCase);
    public bool IsUsdPaymentSelected => string.Equals(_paymentCurrency, "USD", StringComparison.OrdinalIgnoreCase);

    public string CashReceivedInput
    {
        get => _cashReceivedInput;
        set
        {
            var next = value ?? "";
            if (_cashReceivedInput == next)
                return;
            _cashReceivedInput = next;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CashChangeDueDisplay));
            OnPropertyChanged(nameof(IsCashInsufficient));
        }
    }

    public bool IsCashInsufficient
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_cashReceivedInput))
                return false;
            return TryParseCashReceived(out var received) && received < OrderTotal;
        }
    }

    public string CashChangeDueDisplay
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_cashReceivedInput))
                return $"Enter cash received (Due: {OrderTotal:0.00} {OrderCurrency})";
            if (!TryParseCashReceived(out var received) || received < 0m)
                return "Enter a valid cash amount";
            var diff = Math.Round(received - OrderTotal, 2, MidpointRounding.AwayFromZero);
            if (diff < 0m)
                return $"Short by {Math.Abs(diff):0.00} {OrderCurrency}";
            return diff == 0m
                ? $"Exact amount (0.00 {OrderCurrency} change)"
                : $"{diff:0.00} {OrderCurrency}";
        }
    }

    private bool TryParseCashReceived(out decimal amount) =>
        decimal.TryParse(
            _cashReceivedInput.Trim().Replace(',', '.'),
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out amount);

    public string InventorySection
    {
        get => _inventorySection;
        private set
        {
            if (_inventorySection == value)
                return;
            _inventorySection = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsInventoryStockSection));
            OnPropertyChanged(nameof(IsInventoryIngredientsSection));
            OnPropertyChanged(nameof(IsInventorySupplierOrderSection));
            OnPropertyChanged(nameof(IsInventoryAddItemSection));
        }
    }

    public bool IsInventoryStockSection => InventorySection == "Stock";
    public bool IsInventoryIngredientsSection => InventorySection == "Ingredients";
    public bool IsInventorySupplierOrderSection => InventorySection == "SupplierOrder";
    public bool IsInventoryAddItemSection => InventorySection == "AddItem";
    public ObservableCollection<SupplierOrderRow> SupplierOrderItems => _supplierOrderItems;
    public bool HasSupplierOrderItems => _supplierOrderItems.Count > 0;

    public System.Windows.Input.ICommand ShowInventoryStockCommand => _showInventoryStockCommand;
    public System.Windows.Input.ICommand ShowInventoryIngredientsCommand => _showInventoryIngredientsCommand;
    public System.Windows.Input.ICommand ShowInventorySupplierOrderCommand => _showInventorySupplierOrderCommand;
    public System.Windows.Input.ICommand ExportSupplierOrderCommand => _exportSupplierOrderCommand;
    public System.Windows.Input.ICommand ReceiveSupplierOrderCommand => _receiveSupplierOrderCommand;
    public System.Windows.Input.ICommand ShowInventoryAddItemCommand => _showInventoryAddItemCommand;

    public string SupplierOrderSearchFilter
    {
        get => _supplierOrderSearchFilter;
        set
        {
            var next = value ?? "";
            if (_supplierOrderSearchFilter == next)
                return;
            _supplierOrderSearchFilter = next;
            OnPropertyChanged();
            RefreshSupplierOrderRows();
        }
    }

    public bool SupplierOrderOnlyUrgent
    {
        get => _supplierOrderOnlyUrgent;
        set
        {
            if (_supplierOrderOnlyUrgent == value)
                return;
            _supplierOrderOnlyUrgent = value;
            OnPropertyChanged();
            RefreshSupplierOrderRows();
        }
    }
    public System.Windows.Input.ICommand ToggleIngredientStockCommand => _toggleIngredientStockCommand;
    public System.Windows.Input.ICommand AddNewMenuItemCommand => _addNewMenuItemCommand;
    public System.Windows.Input.ICommand EditMenuItemCommand => _editMenuItemCommand;
    public System.Windows.Input.ICommand CancelEditMenuItemCommand => _cancelEditMenuItemCommand;
    public System.Windows.Input.ICommand ResetNewItemFormCommand => _resetNewItemFormCommand;
    public bool IsEditingMenuItem => _editingMenuItemId is not null;
    public string AddOrEditItemHeading => IsEditingMenuItem ? "Edit Menu Item" : "Add New Menu Item";
    public string SaveMenuItemButtonLabel => IsEditingMenuItem ? "Save changes" : "Add item to menu";
    public System.Windows.Input.ICommand SelectSuggestedIngredientCommand => _selectSuggestedIngredientCommand;
    public ObservableCollection<string> SuggestedIngredients => _suggestedIngredients;
    public bool HasSuggestedIngredients => _suggestedIngredients.Count > 0;
    public string NewIngredientHint
    {
        get
        {
            var token = GetCurrentIngredientToken();
            if (string.IsNullOrWhiteSpace(token) || _suggestedIngredients.Count > 0)
                return "";
            return $"No existing match for \"{token}\" — keep typing or add ',' to create it as a new ingredient.";
        }
    }
    public bool HasNewIngredientHint => !string.IsNullOrEmpty(NewIngredientHint);
    public System.Windows.Input.ICommand ExportMenuCsvCommand => _exportMenuCsvCommand;
    public System.Windows.Input.ICommand ExportMenuJsonCommand => _exportMenuJsonCommand;
    public System.Windows.Input.ICommand ExportInventoryJsonCommand => _exportInventoryJsonCommand;
    public System.Windows.Input.ICommand ExportOrdersJsonCommand => _exportOrdersJsonCommand;
    public System.Windows.Input.ICommand ExportOrdersCsvCommand => _exportOrdersCsvCommand;

    public bool HasOutOfStockIngredients => _store.OutOfStockIngredients.Count > 0;

    public string OutOfStockIngredientsAlert
    {
        get
        {
            if (_store.OutOfStockIngredients.Count == 0)
                return "";

            var missing = string.Join(", ", _store.OutOfStockIngredients.OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            var affected = _store.All()
                .OfType<MenuItem>()
                .Where(item => _store.IsItemAffectedByOutOfStockIngredient(item))
                .Select(item => item.DisplayName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return affected.Length > 0
                ? $"⚠️ Out of stock ingredients: {missing} — unavailable items: {string.Join(", ", affected)}"
                : $"⚠️ Out of stock ingredients: {missing}";
        }
    }

    public IReadOnlyList<string> NewItemKinds { get; } = ["Drink", "Food", "Combo"];
    public IReadOnlyList<Size> NewItemSizes { get; } = Enum.GetValues<Size>();
    public IReadOnlyList<string> NewItemOrigins { get; } = ["Made in House", "Supplier Bought"];
    public ObservableCollection<ComboPartOption> NewItemComboPartOptions => _newItemComboPartOptions;

    public IReadOnlyList<string> EditableCategories =>
        _store.All()
            .OfType<MenuItem>()
            .Select(item => item.Category.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public string NewItemName
    {
        get => _newItemName;
        set { if (_newItemName != value) { _newItemName = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemCategory
    {
        get => _newItemCategory;
        set { if (_newItemCategory != value) { _newItemCategory = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemKind
    {
        get => _newItemKind;
        set
        {
            if (_newItemKind != value)
            {
                _newItemKind = value ?? "Drink";
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNewItemDrink));
                OnPropertyChanged(nameof(IsNewItemFood));
                OnPropertyChanged(nameof(IsNewItemCombo));
                OnPropertyChanged(nameof(IsNewItemPortionVisible));
            }
        }
    }

    public bool IsNewItemDrink => string.Equals(NewItemKind, "Drink", StringComparison.OrdinalIgnoreCase);
    public bool IsNewItemFood => string.Equals(NewItemKind, "Food", StringComparison.OrdinalIgnoreCase);
    public bool IsNewItemCombo => string.Equals(NewItemKind, "Combo", StringComparison.OrdinalIgnoreCase);
    public bool IsNewItemPortionVisible => IsNewItemDrink || IsNewItemFood;

    public string NewItemPriceInput
    {
        get => _newItemPriceInput;
        set { if (_newItemPriceInput != value) { _newItemPriceInput = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemSkuInput
    {
        get => _newItemSkuInput;
        set { if (_newItemSkuInput != value) { _newItemSkuInput = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemVatPercentInput
    {
        get => _newItemVatPercentInput;
        set { if (_newItemVatPercentInput != value) { _newItemVatPercentInput = value ?? ""; OnPropertyChanged(); } }
    }

    public Size NewItemSize
    {
        get => _newItemSize;
        set { if (_newItemSize != value) { _newItemSize = value; OnPropertyChanged(); } }
    }

    public string NewItemPortionInput
    {
        get => _newItemPortionInput;
        set { if (_newItemPortionInput != value) { _newItemPortionInput = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemPrepMinutesInput
    {
        get => _newItemPrepMinutesInput;
        set { if (_newItemPrepMinutesInput != value) { _newItemPrepMinutesInput = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemStartingStockInput
    {
        get => _newItemStartingStockInput;1
        set { if (_newItemStartingStockInput != value) { _newItemStartingStockInput = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemOrigin
    {
        get => _newItemOrigin;
        set { if (_newItemOrigin != value) { _newItemOrigin = value ?? "Made in House"; OnPropertyChanged(); } }
    }

    public string NewItemIngredientsInput
    {
        get => _newItemIngredientsInput;
        set
        {
            var next = value ?? "";
            if (_newItemIngredientsInput != next)
            {
                _newItemIngredientsInput = next;
                OnPropertyChanged();
                RefreshSuggestedIngredients();
            }
        }
    }

    public string NewItemAvailableFromInput
    {
        get => _newItemAvailableFromInput;
        set { if (_newItemAvailableFromInput != value) { _newItemAvailableFromInput = value ?? ""; OnPropertyChanged(); } }
    }

    public string NewItemAvailableUntilInput
    {
        get => _newItemAvailableUntilInput;
        set { if (_newItemAvailableUntilInput != value) { _newItemAvailableUntilInput = value ?? ""; OnPropertyChanged(); } }
    }

    public bool NewItemIsAvailable
    {
        get => _newItemIsAvailable;
        set { if (_newItemIsAvailable != value) { _newItemIsAvailable = value; OnPropertyChanged(); } }
    }

    public bool NewItemIsFeatured
    {
        get => _newItemIsFeatured;
        set { if (_newItemIsFeatured != value) { _newItemIsFeatured = value; OnPropertyChanged(); } }
    }

    public bool NewItemIsHot
    {
        get => _newItemIsHot;
        set { if (_newItemIsHot != value) { _newItemIsHot = value; OnPropertyChanged(); } }
    }

    public bool NewItemIsDecaf
    {
        get => _newItemIsDecaf;
        set { if (_newItemIsDecaf != value) { _newItemIsDecaf = value; OnPropertyChanged(); } }
    }

    public bool NewItemAllergenGluten
    {
        get => _newItemAllergenGluten;
        set { if (_newItemAllergenGluten != value) { _newItemAllergenGluten = value; OnPropertyChanged(); } }
    }

    public bool NewItemAllergenMilk
    {
        get => _newItemAllergenMilk;
        set { if (_newItemAllergenMilk != value) { _newItemAllergenMilk = value; OnPropertyChanged(); } }
    }

    public bool NewItemAllergenEggs
    {
        get => _newItemAllergenEggs;
        set { if (_newItemAllergenEggs != value) { _newItemAllergenEggs = value; OnPropertyChanged(); } }
    }

    public bool NewItemAllergenNuts
    {
        get => _newItemAllergenNuts;
        set { if (_newItemAllergenNuts != value) { _newItemAllergenNuts = value; OnPropertyChanged(); } }
    }

    public bool NewItemAllergenSoy
    {
        get => _newItemAllergenSoy;
        set { if (_newItemAllergenSoy != value) { _newItemAllergenSoy = value; OnPropertyChanged(); } }
    }

    public bool NewItemAllergenFish
    {
        get => _newItemAllergenFish;
        set { if (_newItemAllergenFish != value) { _newItemAllergenFish = value; OnPropertyChanged(); } }
    }

    public bool NewItemAllergenSesame
    {
        get => _newItemAllergenSesame;
        set { if (_newItemAllergenSesame != value) { _newItemAllergenSesame = value; OnPropertyChanged(); } }
    }

    public string CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (_currentPage == value)
                return;
            _currentPage = value;
            OperationMessage = "";
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsHomePage));
            OnPropertyChanged(nameof(IsOrderPage));
            OnPropertyChanged(nameof(IsCheckoutPage));
            OnPropertyChanged(nameof(IsInventoryPage));
            OnPropertyChanged(nameof(IsReportsPage));
        }
    }

    public bool IsHomePage => CurrentPage == "Home";
    public bool IsOrderPage => CurrentPage == "Order";
    public bool IsCheckoutPage => CurrentPage == "Checkout";
    public bool IsInventoryPage => CurrentPage == "Inventory";
    public bool IsReportsPage => CurrentPage == "Reports";

    public string Filter
    {
        get => _filter;
        set
        {
            var next = value ?? "";
            if (_filter == next)
                return;

            _filter = next;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowCategoryPicker));
            OnPropertyChanged(nameof(ShowMenuBrowser));
            OnPropertyChanged(nameof(ShowCategorySelector));
            OnPropertyChanged(nameof(OrderFooterStatus));
            Refill();
        }
    }

    public bool IsCategoryPickerVisible
    {
        get => _isCategoryPickerVisible;
        private set
        {
            if (_isCategoryPickerVisible == value)
                return;

            _isCategoryPickerVisible = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowCategoryPicker));
            OnPropertyChanged(nameof(ShowMenuBrowser));
            OnPropertyChanged(nameof(ShowCategorySelector));
            OnPropertyChanged(nameof(OrderFooterStatus));
        }
    }

    public bool ShowCategoryPicker => IsCategoryPickerVisible && string.IsNullOrWhiteSpace(_filter);
    public bool ShowMenuBrowser => !ShowCategoryPicker;
    public bool ShowCategorySelector => !ShowCategoryPicker;

    public IReadOnlyList<CategoryTile> CategoryTiles
    {
        get
        {
            var menuItems = _store.All().OfType<MenuItem>().ToList();
            var categoryTiles = menuItems
                .GroupBy(item => item.Category.Name, StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var firstCategory = group.First().Category;
                    return new CategoryTile(
                        firstCategory.Name,
                        firstCategory.Icon,
                        firstCategory.DisplayColor,
                        group.Count(),
                        IsAllCategories: false);
                });

            return categoryTiles
                .Append(new CategoryTile(
                    "All categories",
                    "all",
                    "#8D6E63",
                    menuItems.Count,
                    IsAllCategories: true))
                .ToArray();
        }
    }

    public IReadOnlyList<string> Categories =>
        new[] { "All categories" }
            .Concat(_store.All()
                .OfType<MenuItem>()
                .Select(item => item.Category.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
            .ToArray();

    public ObservableCollection<MenuItem> MostOrderedItems => _mostOrderedItems;

    public ObservableCollection<MenuItem> QuickPickItems => _quickPickItems;

    public int TotalMenuCount => _store.All().OfType<MenuItem>().Count();

    public string ActiveCategoryTileName =>
        string.IsNullOrWhiteSpace(_categoryFilter) ? "All categories" : _categoryFilter;

    public string TakePaymentButtonLabel =>
        $"Take payment · {OrderTotal:0.00} {OrderCurrency}";

    public string OrderFooterStatus => ShowCategoryPicker
        ? $"{Math.Max(0, CategoryTiles.Count - 1)} categories · {TotalMenuCount} menu items"
        : $"{Count} menu items showing";

    public ObservableCollection<MenuCategorySection> MenuSections => _menuSections;

    public System.Windows.Input.ICommand SelectMenuItemCommand =>
        _selectMenuItemCommand;

    public System.Windows.Input.ICommand SelectCategoryCommand =>
        _selectCategoryCommand;

    public System.Windows.Input.ICommand SelectCategoryTileCommand =>
        _selectCategoryTileCommand;

    public System.Windows.Input.ICommand ShowCategoriesCommand =>
        _showCategoriesCommand;

    public System.Windows.Input.ICommand BackToOrderCommand =>
        _backToOrderCommand;

    public IReadOnlyList<string> OriginFilters { get; } = ["All", "Made in House", "Supplier Bought"];

    public string OriginFilter
    {
        get => _originFilter;
        set
        {
            var next = string.IsNullOrWhiteSpace(value) ? "All" : value;
            if (_originFilter == next)
                return;

            _originFilter = next;
            OnPropertyChanged();
            Refill();
        }
    }

    public string CategoryFilter
    {
        get => _categoryFilter;
        set
        {
            var next = string.IsNullOrWhiteSpace(value) ? "All categories" : value;
            if (_categoryFilter == next)
                return;

            _categoryFilter = next;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ActiveCategoryTileName));
            Refill();
        }
    }

    public IItem? Selected
    {
        get => _selected;
        set
        {
            if (ReferenceEquals(_selected, value))
                return;

            _selected = value;
            _upgradeToLarge = false;
            _addWhippedCream = false;
            _removableIngredients.Clear();
            if (value is MenuItem selectedMenuItem && selectedMenuItem is not Combo && selectedMenuItem.Origin == ItemOrigin.MadeInHouse)
            {
                foreach (var ingredient in selectedMenuItem.Ingredients)
                    _removableIngredients.Add(new RemovableIngredientOption(ingredient));
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedItem));
            OnPropertyChanged(nameof(UpgradeToLarge));
            OnPropertyChanged(nameof(AddWhippedCream));
            OnPropertyChanged(nameof(CanAddWhippedCream));
            OnPropertyChanged(nameof(CanUpgradeToLarge));
            OnPropertyChanged(nameof(UpgradeToLargeLabel));
            OnPropertyChanged(nameof(AddPriceLabel));
            OnPropertyChanged(nameof(CanRemoveIngredients));
            OnPropertyChanged(nameof(CanCustomizeSelected));
            OnPropertyChanged(nameof(CanCustomizeMilk));
            OnPropertyChanged(nameof(CanCustomizeSyrup));
            OnPropertyChanged(nameof(CanCustomizeSugar));
            OnPropertyChanged(nameof(CanCustomizeBread));
            OnPropertyChanged(nameof(Details));
            OnPropertyChanged(nameof(DetailsCategory));
            OnPropertyChanged(nameof(DetailsOrigin));
            OnPropertyChanged(nameof(DetailsPortion));
            OnPropertyChanged(nameof(DetailsPrice));
            OnPropertyChanged(nameof(DetailsAvailability));
            OnPropertyChanged(nameof(IsSelectedUnavailable));
            OnPropertyChanged(nameof(ShowLowStockWarning));
            OnPropertyChanged(nameof(DetailsStockStatus));
            OnPropertyChanged(nameof(HasSelectedAllergens));
            OnPropertyChanged(nameof(SelectedAllergenBadges));
            OnPropertyChanged(nameof(DetailsAllergens));
            OnPropertyChanged(nameof(DetailsPrepTime));
            OnPropertyChanged(nameof(DetailsIngredients));
            OnPropertyChanged(nameof(DetailsMore));
            _removeCommand.RaiseCanExecuteChanged();
        }
    }

    public bool HasSelectedItem => Selected is not null;

    public int OrderItemCount => _orderLines.Sum(line => line.Quantity);

    public bool HasOrderItems => _orderLines.Count > 0;

    public string CheckoutButtonLabel => OrderItemCount > 0
        ? $"Checkout ({OrderItemCount})"
        : "Checkout";

    public string Details => Selected is null
        ? "No item selected"
        : Selected is MenuItem item
            ? DescribeMenuItem(item)
            : Selected.DisplayName;

    public string DetailsCategory => Selected is MenuItem item
        ? item.Category.Name
        : "Choose a menu item";

    public string DetailsOrigin => Selected is MenuItem item
        ? item.Origin == ItemOrigin.SupplierBought ? "Supplier Bought" : "Made in House"
        : "—";

    public string DetailsPortion => Selected is MenuItem item
        ? (item is Drink drink && drink.Size != Size.Large && UpgradeToLarge
            ? drink.WithSize(Size.Large).PortionDisplay
            : item.PortionDisplay)
        : "—";

    public string AddPriceLabel
    {
        get
        {
            if (Selected is not MenuItem item)
                return "0.00 RON";

            var time = TimeOnly.FromDateTime(_currentTime);
            if (item is Drink drink && drink.Size != Size.Large && UpgradeToLarge)
            {
                var upgradedPrice = drink.WithSize(Size.Large).FinalPrice(time);
                return $"{upgradedPrice:0.00} {item.Price.Currency}";
            }

            var finalPrice = item.FinalPrice(time);
            if (item is Food && finalPrice != item.Price.Amount)
                return $"{finalPrice:0.00} {item.Price.Currency} (50% off after 18:00)";

            return $"{finalPrice:0.00} {item.Price.Currency}";
        }
    }

    public string DetailsPrice
    {
        get
        {
            if (Selected is not MenuItem item)
                return "—";

            var time = TimeOnly.FromDateTime(_currentTime);
            if (item is Drink drink && drink.Size != Size.Large && UpgradeToLarge)
            {
                var upgradedPrice = drink.WithSize(Size.Large).FinalPrice(time);
                return $"{upgradedPrice:0.00} {item.Price.Currency} (Upgrade to Large +20%)";
            }

            var finalPrice = item.FinalPrice(time);
            if (finalPrice == item.Price.Amount)
                return $"{item.Price.Amount:0.00} {item.Price.Currency}";

            var reason = item switch
            {
                Drink { Size: Size.Large } => "Large size +20%",
                Food => "50% off after 18:00",
                _ => "time-based price"
            };
            return $"{finalPrice:0.00} {item.Price.Currency} ({reason})";
        }
    }

    public string DetailsAvailability => Selected is MenuItem item
        ? !item.IsAvailable
            ? (item.MissingIngredients.Count > 0
                ? $"Missing ingredient - {string.Join(", ", item.MissingIngredients)}"
                : "Sold out")
            : item.IsAvailableAt(TimeOnly.FromDateTime(_currentTime))
                ? item.AvailabilityWindow.Length == 0
                    ? "Available"
                    : $"Available now · {item.AvailabilityWindow}"
                : item.AvailabilityWindow.Length == 0
                    ? "Unavailable"
                    : $"Not available now · available {item.AvailabilityWindow}"
        : "—";

    public bool IsSelectedUnavailable => Selected is MenuItem item
        && (!item.IsAvailable
            || !item.IsAvailableAt(TimeOnly.FromDateTime(_currentTime))
            || AvailableStock(item) <= 0);

    public bool ShowLowStockWarning => Selected is MenuItem item
        && AvailableStock(item) < 5;

    public string DetailsStockStatus => Selected is MenuItem item
        ? GetStockStatus(AvailableStock(item))
        : "—";

    public IReadOnlyList<string> SelectedAllergenBadges => Selected is MenuItem item && item.Allergens != Allergen.None
        ? Enum.GetValues<Allergen>()
            .Where(flag => flag != Allergen.None && item.Allergens.HasFlag(flag))
            .Select(flag => flag.ToString())
            .ToArray()
        : Array.Empty<string>();

    public bool HasSelectedAllergens => SelectedAllergenBadges.Count > 0;

    public string DetailsAllergens => Selected is MenuItem item
        ? item.Allergens == Allergen.None ? "None" : item.Allergens.ToString()
        : "—";

    public string DetailsPrepTime => Selected is MenuItem item
        ? $"~{item.EstimatedPreparationMinutes} min"
        : "—";

    public string DetailsIngredients => Selected is MenuItem item && item.Ingredients.Count > 0
        ? string.Join(", ", item.Ingredients)
        : "None specified";

    public string DetailsMore => Selected is MenuItem item
        ? string.Join(Environment.NewLine, new[]
        {
            $"SKU: {item.Sku}",
            $"Preparation: {item.EstimatedPreparationMinutes} min",
            $"Origin: {(item.Origin == ItemOrigin.SupplierBought ? "Supplier Bought" : "Made in House")}",
            item.IsFeatured ? "Featured" : null,
            item is Drink drink
                ? $"Size: {(UpgradeToLarge && drink.Size != Size.Large ? Size.Large : drink.Size)} · {(drink.IsHot ? "Hot" : "Cold")}{(drink.IsDecaf ? " · Decaf" : "")}{(drink.Size == Size.Large || (UpgradeToLarge && drink.Size != Size.Large) ? " · Large size (+20%)" : "")}"
                : null,
            item is Combo combo
                ? $"Includes: {string.Join(", ", combo.Parts.Select(part => part.DisplayName))}"
                : null
        }.Where(line => line is not null))
        : "";

    private static string DescribeMenuItem(MenuItem item)
    {
        var lines = new List<string>
        {
            item.DisplayName,
            $"Category: {item.Category.Name}",
            $"Origin: {(item.Origin == ItemOrigin.SupplierBought ? "Supplier Bought" : "Made in House")}",
            $"Price: {item.Price.Amount:0.00} {item.Price.Currency}",
            $"Availability: {(item.IsAvailable ? "Available" : "Sold out")}",
            $"Allergens: {(item.Allergens == Allergen.None ? "None" : item.Allergens.ToString())}",
            $"Ingredients: {(item.Ingredients.Count > 0 ? string.Join(", ", item.Ingredients) : "None specified")}",
            $"SKU: {item.Sku}",
            $"Preparation: {item.PreparationTimeMinutes} min"
        };

        if (item.IsFeatured)
            lines.Add("Featured");

        if (item is Drink drink)
        {
            lines.Add($"Size: {drink.Size}");
            lines.Add($"Temperature: {(drink.IsHot ? "Hot" : "Cold")}");
            if (drink.IsDecaf)
                lines.Add("Decaf");
        }

        if (item is Combo combo)
            lines.Add($"Includes: {string.Join(", ", combo.Parts.Select(part => part.DisplayName))}");

        return string.Join(Environment.NewLine, lines);
    }

    public int Count => _items.Count;
    public ObservableCollection<OrderLine> OrderLines => _orderLines;
    public ObservableCollection<MenuItem> RecentlyUsedItems => _recentItems;
    public bool HasRecentItems => _recentItems.Count > 0;
    public bool HasMostOrderedItems => _mostOrderedItems.Count > 0;

    public IReadOnlyList<string> ServiceModes { get; } = ["Dine-in", "Takeaway"];
    public IReadOnlyList<string> PaymentMethods { get; } = ["Cash", "Card", "Mobile wallet"];

    public System.Windows.Input.ICommand SelectServiceModeCommand => _selectServiceModeCommand;
    public System.Windows.Input.ICommand SelectPaymentMethodCommand => _selectPaymentMethodCommand;

    public bool IsDineInSelected => _selectedServiceMode == "Dine-in";
    public bool IsTakeawaySelected => _selectedServiceMode == "Takeaway";
    public bool IsCashSelected => _selectedPaymentMethod == "Cash";
    public bool IsCardSelected => _selectedPaymentMethod == "Card";
    public bool IsMobileWalletSelected => _selectedPaymentMethod == "Mobile wallet";

    public string SelectedServiceMode
    {
        get => _selectedServiceMode;
        set
        {
            var mode = value switch
            {
                "Dine-in" => ServiceMode.DineIn,
                "Takeaway" => ServiceMode.Takeaway,
                _ => throw new ArgumentException("Choose a supported service mode.", nameof(value))
            };
            if (_selectedServiceMode == value)
                return;

            _selectedServiceMode = value;
            _order.SetServiceDetails(mode, ParsePaymentMethod(_selectedPaymentMethod));
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDineInSelected));
            OnPropertyChanged(nameof(IsTakeawaySelected));
            OnPropertyChanged(nameof(ReceiptPreview));
            OnPropertyChanged(nameof(OrderVatTotal));
        }
    }

    public string SelectedPaymentMethod
    {
        get => _selectedPaymentMethod;
        set
        {
            var method = ParsePaymentMethod(value);
            if (_selectedPaymentMethod == value)
                return;

            _selectedPaymentMethod = value;
            _order.SetServiceDetails(ParseServiceMode(_selectedServiceMode), method);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCashSelected));
            OnPropertyChanged(nameof(IsCardSelected));
            OnPropertyChanged(nameof(IsMobileWalletSelected));
            OnPropertyChanged(nameof(ReceiptPreview));
        }
    }

    public decimal OrderTotal => _order.Total;

    public string OrderCurrency => _order.Currency;

    public decimal OrderVatTotal => _order.VatTotal;

    public decimal AppliedDiscountPercent => _order.DiscountPercent;

    public string DiscountInput
    {
        get => _discountInput;
        set
        {
            var next = value ?? "";
            if (_discountInput == next)
                return;

            _discountInput = next;
            OnPropertyChanged();
            _applyDiscountCommand.RaiseCanExecuteChanged();
            _applyLineDiscountCommand.RaiseCanExecuteChanged();
        }
    }

    public IReadOnlyList<string> SupportedCurrencies { get; } = ["RON", "EUR", "USD"];

    public string TargetCurrency
    {
        get => _targetCurrency;
        set
        {
            if (!SupportedCurrencies.Contains(value, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a supported currency.", nameof(value));

            var next = value.ToUpperInvariant();
            if (_targetCurrency == next)
                return;

            _targetCurrency = next;
            OnPropertyChanged();
            ClearConvertedTotal();
        }
    }

    public string PaymentCurrency
    {
        get => _paymentCurrency;
        set
        {
            if (!SupportedCurrencies.Contains(value, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a supported payment currency.", nameof(value));

            var next = value.ToUpperInvariant();
            if (_paymentCurrency == next)
                return;

            _paymentCurrency = next;
            _paymentCurrencyTotal = null;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsRonPaymentSelected));
            OnPropertyChanged(nameof(IsEurPaymentSelected));
            OnPropertyChanged(nameof(IsUsdPaymentSelected));
            OnPropertyChanged(nameof(ReceiptPreview));
            if (_orderLines.Count > 0 && !string.Equals(_paymentCurrency, _order.Currency, StringComparison.OrdinalIgnoreCase))
                _ = RefreshPaymentCurrencyTotalAsync();
        }
    }

    public string ConvertedOrderDisplay => _convertedOrderTotal is { } amount
        ? $"{amount.Amount:0.00} {amount.Currency}"
        : "Not converted";

    public string ReceiptPreview => _orderLines.Count == 0 && _lastCompletedReceipt is not null
        ? _lastCompletedReceipt
        : $"{CafeReportFormatter.FormatReceipt(_order, GetReceiptCurrencyTotal())}Payment currency: {PaymentCurrency}{Environment.NewLine}";

    private Money? GetReceiptCurrencyTotal()
    {
        if (string.Equals(PaymentCurrency, _order.Currency, StringComparison.OrdinalIgnoreCase))
            return null;

        if (_paymentCurrencyTotal is not null
            && string.Equals(_paymentCurrencyTotal.Currency, PaymentCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return _paymentCurrencyTotal;
        }

        if (_convertedOrderTotal is not null
            && string.Equals(_convertedOrderTotal.Currency, PaymentCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return _convertedOrderTotal;
        }

        return null;
    }

    public string EndOfDayExportPath => Path.Combine(
        _reportsDirectory,
        $"end-of-day-{DateOnly.FromDateTime(DateTime.Now):yyyy-MM-dd}.txt");

    public string OperationMessage
    {
        get => _operationMessage;
        private set
        {
            if (_operationMessage == value)
                return;

            _operationMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasOperationMessage));
            OnPropertyChanged(nameof(IsWarningMessage));
        }
    }

    public bool HasOperationMessage => !string.IsNullOrWhiteSpace(OperationMessage);

    public bool IsWarningMessage =>
        OperationMessage.Contains("sold out", StringComparison.OrdinalIgnoreCase)
        || OperationMessage.Contains("unavailable", StringComparison.OrdinalIgnoreCase)
        || OperationMessage.Contains("not available", StringComparison.OrdinalIgnoreCase)
        || OperationMessage.Contains("low stock", StringComparison.OrdinalIgnoreCase)
        || OperationMessage.Contains("declined", StringComparison.OrdinalIgnoreCase)
        || OperationMessage.Contains("failed", StringComparison.OrdinalIgnoreCase)
        || OperationMessage.Contains("not enough", StringComparison.OrdinalIgnoreCase);

    public string CurrentTimeDisplay =>
        _currentTime.ToString("dddd, HH:mm:ss", CultureInfo.CurrentCulture);

    public System.Windows.Input.ICommand ShowHomeCommand => _showHomeCommand;
    public System.Windows.Input.ICommand ShowOrderCommand => _showOrderCommand;
    public System.Windows.Input.ICommand ShowCheckoutCommand => _showCheckoutCommand;
    public System.Windows.Input.ICommand ShowInventoryCommand => _showInventoryCommand;
    public System.Windows.Input.ICommand ShowReportsCommand => _showReportsCommand;
    public System.Windows.Input.ICommand RefreshReportsCommand => _refreshReportsCommand;
    public System.Windows.Input.ICommand SaveStartingStockCommand => _saveStartingStockCommand;

    public string TodaysTakingsDisplay => $"{_todaysTakingsAmount:0.00} {_order.Currency}";
    public int TodaysOrderCount => _todaysOrderCount;
    public string ReportsBestSeller => _reportsBestSeller;
    public string ReportsBusiestHour => _reportsBusiestHour;
    public string DailyReportText => _dailyReportText;

    public void UpdateClock(DateTime currentTime)
    {
        _currentTime = currentTime;
        var currentDate = DateOnly.FromDateTime(currentTime);
        if (currentDate != _businessDate && _orderLines.Count == 0)
        {
            _businessDate = currentDate;
            var freshLevels = InventoryFile.Load(
                _inventoryPath,
                _businessDate,
                _store.All().OfType<MenuItem>());
            _inventoryLevels.Clear();
            foreach (var pair in freshLevels)
                _inventoryLevels.Add(pair.Key, pair.Value);
            RefreshInventoryRows();
            OnPropertyChanged(nameof(InventoryBusinessDate));
        }
        OnPropertyChanged(nameof(CurrentTimeDisplay));
        OnPropertyChanged(nameof(DetailsAvailability));
        OnPropertyChanged(nameof(IsSelectedUnavailable));
        OnPropertyChanged(nameof(DetailsStockStatus));
        OnPropertyChanged(nameof(DetailsPrice));
        if (_lastMenuRefreshTime is null
            || _lastMenuRefreshTime.Value.Hour != currentTime.Hour
            || _lastMenuRefreshTime.Value.Minute != currentTime.Minute)
        {
            _lastMenuRefreshTime = TimeOnly.FromDateTime(currentTime);
            RefreshMenuSections();
        }
        _addToOrderCommand.RaiseCanExecuteChanged();
    }

    public System.Windows.Input.ICommand AddToOrderCommand => _addToOrderCommand;

    public System.Windows.Input.ICommand AddCommand { get; }

    public System.Windows.Input.ICommand RemoveCommand => _removeCommand;
    public System.Windows.Input.ICommand ApplyDiscountCommand => _applyDiscountCommand;
    public System.Windows.Input.ICommand ApplyLineDiscountCommand => _applyLineDiscountCommand;
    public System.Windows.Input.ICommand ApplyPresetDiscountCommand => _applyPresetDiscountCommand;
    public System.Windows.Input.ICommand ConvertOrderCommand => _convertOrderCommand;
    public System.Windows.Input.ICommand CheckoutCommand => _checkoutCommand;
    public System.Windows.Input.ICommand CompleteOrderCommand => _completeOrderCommand;

    public string InventoryBusinessDate =>
        $"Starting stock for {_businessDate:dddd, MMMM d}";

    public void AddItemToOrder(MenuItem item) =>
        AddItemToOrder(item, MilkOption.Regular, SyrupOption.None, SugarOption.None, BreadOption.Standard);

    public void AddItemToOrder(MenuItem item, MilkOption milk, SyrupOption syrup) =>
        AddItemToOrder(item, milk, syrup, SugarOption.None, BreadOption.Standard);

    public void AddItemToOrder(
        MenuItem item,
        MilkOption milk,
        SyrupOption syrup,
        SugarOption sugar,
        BreadOption bread,
        IEnumerable<string>? removedIngredients = null,
        bool? whippedCream = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_currentOrderStockCommitted)
        {
            OperationMessage = "This order has already reduced inventory. Finish it before adding more items.";
            return;
        }

        if (item is Combo combo)
        {
            if (!combo.IsAvailable || !combo.IsAvailableAt(TimeOnly.FromDateTime(_currentTime)))
            {
                Selected = combo;
                var unavailablePart = combo.Parts.FirstOrDefault(p => !p.IsAvailable);
                if (unavailablePart is not null)
                {
                    OperationMessage = $"{combo.DisplayName} is unavailable because ingredient '{unavailablePart.DisplayName}' is sold out.";
                }
                else if (!combo.IsAvailableAt(TimeOnly.FromDateTime(_currentTime)))
                {
                    OperationMessage = combo.AvailabilityWindow.Length == 0
                        ? $"{combo.DisplayName} is unavailable."
                        : $"{combo.DisplayName} is not available now. Available {combo.AvailabilityWindow}.";
                }
                else
                {
                    OperationMessage = $"{combo.DisplayName} is unavailable.";
                }
                return;
            }
        }

        if (!item.IsAvailable)
        {
            Selected = item;
            OperationMessage = item.MissingIngredients.Count > 0
                ? $"{item.DisplayName} is unavailable (missing ingredient - {string.Join(", ", item.MissingIngredients)})."
                : $"{item.DisplayName} is sold out.";
            return;
        }

        if (!item.IsAvailableAt(TimeOnly.FromDateTime(_currentTime)))
        {
            Selected = item;
            OperationMessage = item.AvailabilityWindow.Length == 0
                ? $"{item.DisplayName} is unavailable."
                : $"{item.DisplayName} is not available now. Available {item.AvailabilityWindow}.";
            return;
        }

        if (AvailableStock(item) <= 0)
        {
            Selected = item;
            OperationMessage = $"{item.DisplayName} is sold out for today.";
            RefreshInventoryRows();
            return;
        }

        if (!string.Equals(item.Price.Currency, _order.Currency, StringComparison.OrdinalIgnoreCase))
        {
            OperationMessage = $"{item.DisplayName} is priced in {item.Price.Currency}, but this order uses {_order.Currency}.";
            return;
        }

        if (_orderLines.Count == 0)
            _order = CreateNewOrder(_currentTime);

        var actualMilk = CanCustomizeMilk ? milk : MilkOption.Regular;
        var canSyrup = item is Drink drinkForSyrup
            && !drinkForSyrup.Category.Name.Contains("juice", StringComparison.OrdinalIgnoreCase)
            && !drinkForSyrup.Category.Name.Contains("tea", StringComparison.OrdinalIgnoreCase);
        var actualSyrup = canSyrup ? syrup : SyrupOption.None;
        var actualSugar = item is Drink ? sugar : SugarOption.None;
        var actualBread = (item.Origin != ItemOrigin.SupplierBought && IsBreadItem(item)) ? bread : BreadOption.Standard;
        var orderItem = item is Drink selectedDrink && selectedDrink.Size != Size.Large && UpgradeToLarge && ReferenceEquals(Selected, item)
            ? selectedDrink.WithSize(Size.Large)
            : item;
        var actualRemoved = item.Origin == ItemOrigin.MadeInHouse
            ? (removedIngredients ?? (ReferenceEquals(Selected, item)
                ? _removableIngredients.Where(r => r.IsRemoved).Select(r => r.Name)
                : Array.Empty<string>()))
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToArray()
            : Array.Empty<string>();
        var actualWhippedCream = whippedCream ?? (ReferenceEquals(Selected, item) && CanAddWhippedCream && AddWhippedCream);
        var removedKey = string.Join("|", actualRemoved);

        _order.Add(orderItem, 1, actualMilk, actualSyrup, actualSugar, actualBread, actualRemoved, actualWhippedCream);
        _reservedQuantities[item.Id] = _reservedQuantities.GetValueOrDefault(item.Id) + 1;
        _lastCompletedReceipt = null;
        _orderCounts[item.Id] = _orderCounts.GetValueOrDefault(item.Id) + 1;
        _recentlyUsed.Push(item);
        RefreshRecentlyUsedItems();

        var updatedLine = _order.Lines.First(line =>
            line.Item.Id == orderItem.Id
            && (line.Item as Drink)?.Size == (orderItem as Drink)?.Size
            && line.Milk == actualMilk
            && line.Syrup == actualSyrup
            && line.Sugar == actualSugar
            && line.Bread == actualBread
            && line.WhippedCream == actualWhippedCream
            && string.Equals(line.RemovedIngredientsKey, removedKey, StringComparison.OrdinalIgnoreCase));

        var displayedIndex = -1;
        for (var index = 0; index < _orderLines.Count; index++)
        {
            if (_orderLines[index].Item.Id == orderItem.Id
                && ((_orderLines[index].Item as Drink)?.Size == (orderItem as Drink)?.Size)
                && _orderLines[index].Milk == actualMilk
                && _orderLines[index].Syrup == actualSyrup
                && _orderLines[index].Sugar == actualSugar
                && _orderLines[index].Bread == actualBread
                && _orderLines[index].WhippedCream == actualWhippedCream
                && string.Equals(_orderLines[index].RemovedIngredientsKey, removedKey, StringComparison.OrdinalIgnoreCase))
            {
                displayedIndex = index;
                break;
            }
        }

        if (displayedIndex >= 0)
            _orderLines[displayedIndex] = updatedLine;
        else
            _orderLines.Add(updatedLine);

        RefreshInventoryRows();
        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderVatTotal));
        OnPropertyChanged(nameof(AppliedDiscountPercent));
        OnPropertyChanged(nameof(ReceiptPreview));
        OnPropertyChanged(nameof(DetailsStockStatus));
        OnPropertyChanged(nameof(ShowLowStockWarning));
        OnPropertyChanged(nameof(IsSelectedUnavailable));
        ClearConvertedTotal();
        RaiseOrderCommandsCanExecuteChanged();
        var remaining = AvailableStock(item);
        OperationMessage = remaining is > 0 and <= 5
            ? $"Low stock: only {remaining} {item.DisplayName} left."
            : "";
    }

    private void OnItemAdded(IItem item)
    {
        RefreshMostOrderedItems();
        if (item is MenuItem menuItem && !_inventoryLevels.ContainsKey(menuItem.Id))
        {
            var starting = menuItem.IsAvailable ? 20 : 0;
            var level = new InventoryStockLevel(starting, starting);
            _inventoryLevels.Add(menuItem.Id, level);
            var row = new InventoryItemRow(menuItem, level.StartingQuantity);
            row.UpdateStock(level.RemainingQuantity, level.StartingQuantity);
            _inventoryItems.Add(row);
        }
        OnPropertyChanged(nameof(EditableCategories));
        OnPropertyChanged(nameof(LowStockCount));
        RefreshFilteredInventory();
        RefreshIngredientRows();
        if (!Matches(item))
            return;

        var previousCount = Count;
        _items.Add(item);
        NotifyCountIfChanged(previousCount);
        OnPropertyChanged(nameof(Categories));
        OnPropertyChanged(nameof(CategoryTiles));
        RefreshMenuSections();
    }

    private void OnItemRemoved(IItem item)
    {
        var previousCount = Count;
        var shownItem = _items.FirstOrDefault(existing => existing.Id == item.Id);
        if (shownItem is not null)
            _items.Remove(shownItem);
        if (item is MenuItem menuItem && !_orderLines.Any(line => line.Item.Id == menuItem.Id))
        {
            var inventoryRow = _inventoryItems.FirstOrDefault(row => row.Item.Id == menuItem.Id);
            if (inventoryRow is not null)
                _inventoryItems.Remove(inventoryRow);
            _inventoryLevels.Remove(menuItem.Id);
        }

        if (Selected?.Id == item.Id)
            Selected = null;
        if (_selectedInventoryRow?.Item.Id == item.Id)
            SelectedInventoryRow = null;

        NotifyCountIfChanged(previousCount);
        OnPropertyChanged(nameof(Categories));
        OnPropertyChanged(nameof(EditableCategories));
        OnPropertyChanged(nameof(CategoryTiles));
        RefreshFilteredInventory();
        RefreshMenuSections();
        RefreshMostOrderedItems();
        RefreshIngredientRows();
        if (File.Exists(_completedOrdersPath))
            _ = RefreshReportsAsync();
    }

    private void RemoveSelected()
    {
        if (Selected is not { } selected)
            return;

        _store.Remove(selected.Id);
        Selected = null;
        SaveMenuToDisk();
    }
    private void RemoveSelectedOrderLine()
    {
        if (SelectedOrderLine is not { } line)
            return;

        _order.RemoveLine(line);
        ReleaseReservedStock(line.Item.Id, line.Quantity);
        _orderLines.Remove(line);
        SelectedOrderLine = null;
        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderVatTotal));
        OnPropertyChanged(nameof(AppliedDiscountPercent));
        OnPropertyChanged(nameof(ReceiptPreview));
        OnPropertyChanged(nameof(DetailsStockStatus));
        OnPropertyChanged(nameof(ShowLowStockWarning));
        OnPropertyChanged(nameof(IsSelectedUnavailable));
        RefreshInventoryRows();
        ClearConvertedTotal();
        RaiseOrderCommandsCanExecuteChanged();
    }

    private void Refill()
    {
        var previousCount = Count;
        _items.Clear();

        foreach (var item in _store.All())
        {
            if (Matches(item))
                _items.Add(item);
        }

        RefreshMenuSections();
        NotifyCountIfChanged(previousCount);
    }
    public OrderLine? SelectedOrderLine
    {
        get => _selectedOrderLine;
        set
        {
            if (ReferenceEquals(_selectedOrderLine, value))
                return;

            _selectedOrderLine = value;
            OnPropertyChanged();
            _removeOrderLineCommand.RaiseCanExecuteChanged();
            _removeOneOrderItemCommand.RaiseCanExecuteChanged();
            _applyLineDiscountCommand.RaiseCanExecuteChanged();

            // Pressing a line in the current order shows its details on the right, like pressing a menu item.
            if (value is not null)
            {
                Selected = value.Item;
                SelectedMilkOption = value.Milk;
                SelectedSyrupOption = value.Syrup;
                SelectedSugarOption = value.Sugar;
                SelectedBreadOption = value.Bread;
                AddWhippedCream = value.WhippedCream;
                foreach (var opt in _removableIngredients)
                    opt.IsRemoved = value.RemovedIngredients.Contains(opt.Name, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    public InventoryItemRow? SelectedInventoryRow
    {
        get => _selectedInventoryRow;
        set
        {
            if (ReferenceEquals(_selectedInventoryRow, value))
                return;

            _selectedInventoryRow = value;
            OnPropertyChanged();
            if (value is not null)
                Selected = value.Item;
            else if (IsInventoryPage)
                Selected = null;
        }
    }

    public System.Windows.Input.ICommand RemoveOrderLineCommand =>
        _removeOrderLineCommand;
    public System.Windows.Input.ICommand RemoveOneOrderItemCommand =>
        _removeOneOrderItemCommand;
    public System.Windows.Input.ICommand IncrementOrderLineCommand =>
        _incrementOrderLineCommand;
    public System.Windows.Input.ICommand DecrementOrderLineCommand =>
        _decrementOrderLineCommand;
    private bool Matches(IItem item)
    {
        var textMatches =
            string.IsNullOrWhiteSpace(_filter)
            || item.DisplayName.Contains(_filter, StringComparison.OrdinalIgnoreCase)
            || (item is MenuItem menuItem
                && (menuItem.Category.Name.Contains(_filter, StringComparison.OrdinalIgnoreCase)
                    || menuItem.Sku.Contains(_filter, StringComparison.OrdinalIgnoreCase)
                    || (menuItem.Origin == ItemOrigin.SupplierBought && "supplier bought".Contains(_filter, StringComparison.OrdinalIgnoreCase))
                    || (menuItem.Origin == ItemOrigin.MadeInHouse && "made in house".Contains(_filter, StringComparison.OrdinalIgnoreCase))));

        var categoryMatches =
            _categoryFilter == "All categories"
            || item is MenuItem categorizedItem
            && string.Equals(
                categorizedItem.Category.Name,
                _categoryFilter,
                StringComparison.OrdinalIgnoreCase);

        var originMatches =
            _originFilter == "All"
            || (item is MenuItem originItem && (
                (_originFilter == "Made in House" && originItem.Origin == ItemOrigin.MadeInHouse) ||
                (_originFilter == "Supplier Bought" && originItem.Origin == ItemOrigin.SupplierBought)));

        return textMatches && categoryMatches && originMatches;
    }
    private void RemoveOneFromSelectedOrderLine()
    {
        if (SelectedOrderLine is { } selected)
            DecrementOrderLine(selected);
    }

    private void IncrementOrderLine(OrderLine line)
    {
        if (line.Item.Id.StartsWith("extra-", StringComparison.Ordinal))
        {
            AddExtraLineItem(line.Item);
            return;
        }
        AddItemToOrder(line.Item, line.Milk, line.Syrup, line.Sugar, line.Bread, line.RemovedIngredients, line.WhippedCream);
    }

    private void AddCheckoutExtra(string extraKey)
    {
        var extrasCategory = new Category("extras", "Extras", VatPercent: 21m, Icon: "combo", DisplayColor: "#8D6E63");
        var extraItem = extraKey.ToLowerInvariant() switch
        {
            "bag" => new Food("extra-paper-bag", "Paper Bag", extrasCategory, new Money(0.50m, "RON"), preparationTimeMinutes: 3, origin: ItemOrigin.SupplierBought),
            "cup" => new Food("extra-togo-cup", "To-Go Cup", extrasCategory, new Money(1.00m, "RON"), preparationTimeMinutes: 3, origin: ItemOrigin.SupplierBought),
            "cutlery" => new Food("extra-cutlery", "Wooden Cutlery", extrasCategory, new Money(0.50m, "RON"), preparationTimeMinutes: 3, origin: ItemOrigin.SupplierBought),
            _ => null
        };
        if (extraItem is not null)
            AddExtraLineItem(extraItem);
    }

    private void AddExtraLineItem(MenuItem extraItem)
    {
        if (_orderLines.Count == 0)
            _order = CreateNewOrder(_currentTime);

        _order.Add(extraItem, 1);
        _lastCompletedReceipt = null;
        var updatedLine = _order.Lines.First(line => line.Item.Id == extraItem.Id);
        var displayedIndex = _orderLines.ToList().FindIndex(line => line.Item.Id == extraItem.Id);
        if (displayedIndex >= 0)
            _orderLines[displayedIndex] = updatedLine;
        else
            _orderLines.Add(updatedLine);

        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderVatTotal));
        OnPropertyChanged(nameof(AppliedDiscountPercent));
        OnPropertyChanged(nameof(ReceiptPreview));
        ClearConvertedTotal();
        RaiseOrderCommandsCanExecuteChanged();
    }

    private void DecrementOrderLine(OrderLine selected)
    {
        var index = _orderLines.IndexOf(selected);
        if (index < 0 || !_order.RemoveOneFromLine(selected))
            return;

        var wasSelected = ReferenceEquals(SelectedOrderLine, selected);
        var updatedLine = _order.Lines.FirstOrDefault(
            line => line.Item.Id == selected.Item.Id
                && (line.Item as Drink)?.Size == (selected.Item as Drink)?.Size
                && line.Milk == selected.Milk
                && line.Syrup == selected.Syrup
                && line.Sugar == selected.Sugar
                && line.Bread == selected.Bread
                && line.WhippedCream == selected.WhippedCream
                && string.Equals(line.RemovedIngredientsKey, selected.RemovedIngredientsKey, StringComparison.OrdinalIgnoreCase));

        ReleaseReservedStock(selected.Item.Id, 1);

        if (updatedLine is null)
        {
            _orderLines.RemoveAt(index);
            if (wasSelected)
                SelectedOrderLine = null;
        }
        else
        {
            _orderLines[index] = updatedLine;
            if (wasSelected)
                SelectedOrderLine = updatedLine;
        }

        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderVatTotal));
        OnPropertyChanged(nameof(AppliedDiscountPercent));
        OnPropertyChanged(nameof(ReceiptPreview));
        OnPropertyChanged(nameof(DetailsStockStatus));
        OnPropertyChanged(nameof(ShowLowStockWarning));
        OnPropertyChanged(nameof(IsSelectedUnavailable));
        RefreshInventoryRows();
        ClearConvertedTotal();
        RaiseOrderCommandsCanExecuteChanged();
    }

    private void ApplyDiscount()
    {
        if (!TryGetDiscountInput(out var discountPercent))
            return;

        _order.ApplyDiscount(discountPercent);
        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderVatTotal));
        OnPropertyChanged(nameof(AppliedDiscountPercent));
        OnPropertyChanged(nameof(ReceiptPreview));
        ClearConvertedTotal();
        OperationMessage = discountPercent > 0
            ? $"Applied {discountPercent:0.#}% discount to the entire order."
            : "Order discount cleared.";
    }

    private void ApplyLineDiscount()
    {
        if (SelectedOrderLine is not { } selected || !TryGetDiscountInput(out var discountPercent))
            return;

        var index = _orderLines.IndexOf(selected);
        if (index < 0 || !_order.ApplyLineDiscount(selected, discountPercent))
            return;

        var updatedLine = _order.Lines[index];
        _orderLines[index] = updatedLine;
        SelectedOrderLine = updatedLine;
        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderVatTotal));
        OnPropertyChanged(nameof(ReceiptPreview));
        ClearConvertedTotal();
        OperationMessage = discountPercent > 0
            ? $"Applied {discountPercent:0.#}% discount to {updatedLine.Item.DisplayName}."
            : $"Cleared item discount for {updatedLine.Item.DisplayName}.";
    }

    private bool TryGetDiscountInput(out decimal discountPercent) =>
        decimal.TryParse(
            DiscountInput,
            NumberStyles.Number,
            CultureInfo.CurrentCulture,
            out discountPercent)
        && discountPercent is >= 0 and <= 100;

    private async Task ConvertOrderAsync()
    {
        var converted = await _order.ConvertTotalAsync(_currencyConverter, TargetCurrency);
        _convertedOrderTotal = converted;
        OnPropertyChanged(nameof(ConvertedOrderDisplay));
        OperationMessage = $"Order total converted to {TargetCurrency}.";
    }

    private async Task CheckoutAsync()
    {
        if (IsCashSelected && !string.IsNullOrWhiteSpace(CashReceivedInput))
        {
            if (!TryParseCashReceived(out var cashReceived) || cashReceived < 0m || cashReceived < OrderTotal)
            {
                OperationMessage = CashChangeDueDisplay;
                return;
            }
        }

        var checkout = new CheckoutService(
            _currencyConverter,
            new DemoPaymentProcessor(),
            new CompletedOrderHistory());
        var result = await checkout.CheckoutAsync(_order, PaymentCurrency);

        if (!result.IsApproved)
        {
            OperationMessage =
                $"Payment declined for {result.PaymentAmount.Amount:0.00} {result.PaymentAmount.Currency}.";
            return;
        }

        _lastCompletedReceipt =
            $"{CafeReportFormatter.FormatReceipt(_order, result.PaymentAmount)}Paid: {result.PaymentAmount.Amount:0.00} {result.PaymentAmount.Currency}{Environment.NewLine}";
        await CommitOrderStockAsync();
        var history = await CompletedOrderHistoryFile.LoadAsync(_completedOrdersPath, 10000);
        history.Record(_order);
        await CompletedOrderHistoryFile.SaveAsync(history, _completedOrdersPath);
        UpdateReportsFromHistory(history);
        UpdateReportsFromHistory(history);

        _order = CreateNewOrder();
        _currentOrderStockCommitted = false;
        _orderLines.Clear();
        SelectedOrderLine = null;
        Selected = null;
        IsDetailsDrawerOpen = false;
        CashReceivedInput = "";
        SelectedMilkOption = MilkOption.Regular;
        SelectedSyrupOption = SyrupOption.None;
        SelectedSugarOption = SugarOption.None;
        SelectedBreadOption = BreadOption.Standard;
        DiscountInput = "0";
        Filter = "";
        CategoryFilter = "All categories";
        IsCategoryPickerVisible = true;
        RefreshMostOrderedItems();
        RefreshMenuSections();
        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderVatTotal));
        OnPropertyChanged(nameof(AppliedDiscountPercent));
        OnPropertyChanged(nameof(ReceiptPreview));
        ClearConvertedTotal();
        RaiseOrderCommandsCanExecuteChanged();
        OperationMessage =
            $"Demo payment approved ({SelectedPaymentMethod}, {PaymentCurrency}): {result.PaymentAmount.Amount:0.00} {result.PaymentAmount.Currency}. No real payment was taken.";
    }

    private async Task CompleteOrderAsync()
    {
        var history = await CompletedOrderHistoryFile.LoadAsync(_completedOrdersPath, 10000);
        var hasOpenOrder = _orderLines.Count > 0;
        if (hasOpenOrder)
        {
            await CommitOrderStockAsync();
            history.Record(_order);
        }

        var report = CafeReportFormatter.FormatEndOfDay(
            history.Orders,
            DateOnly.FromDateTime(DateTime.Now));
        var reportPath = EndOfDayExportPath;
        var reportBytes = System.Text.Encoding.UTF8.GetBytes(report);

        await AtomicFile.WriteAsync(
            reportPath,
            (stream, token) => stream.WriteAsync(reportBytes, token).AsTask(),
            CancellationToken.None);
        await CompletedOrderHistoryFile.SaveAsync(history, _completedOrdersPath);
        UpdateReportsFromHistory(history);

        if (hasOpenOrder)
        {
            _order = CreateNewOrder();
            _currentOrderStockCommitted = false;
            _orderLines.Clear();
            SelectedOrderLine = null;
            DiscountInput = "0";
            OnPropertyChanged(nameof(OrderTotal));
            OnPropertyChanged(nameof(OrderVatTotal));
            OnPropertyChanged(nameof(AppliedDiscountPercent));
            OnPropertyChanged(nameof(ReceiptPreview));
            ClearConvertedTotal();
        }

        RaiseOrderCommandsCanExecuteChanged();
        OperationMessage =
            $"Day saved and exported ({history.Count} saved orders). Orders: {_completedOrdersPath}. Report: {reportPath}";
    }

    public async Task RefreshReportsAsync()
    {
        await _reportsRefreshLock.WaitAsync();
        try
        {
            var history = await CompletedOrderHistoryFile.LoadAsync(_completedOrdersPath, 10000);
            UpdateReportsFromHistory(history);
        }
        finally
        {
            _reportsRefreshLock.Release();
        }
    }

    private async Task ExportMenuCsvAsync()
    {
        var path = Path.Combine(_reportsDirectory, $"menu-{DateOnly.FromDateTime(_currentTime):yyyy-MM-dd}.csv");
        await new CsvMenuStorage().SaveAsync(_store, path);
        OperationMessage = $"Exported menu to CSV: {path}";
    }

    private async Task ExportMenuJsonAsync()
    {
        var path = Path.Combine(_reportsDirectory, $"menu-{DateOnly.FromDateTime(_currentTime):yyyy-MM-dd}.json");
        await new JsonMenuStorage().SaveAsync(_store, path);
        OperationMessage = $"Exported menu to JSON: {path}";
    }

    private async Task ExportInventoryJsonAsync()
    {
        var path = Path.Combine(_reportsDirectory, $"inventory-{DateOnly.FromDateTime(_currentTime):yyyy-MM-dd}.json");
        await InventoryFile.SaveAsync(path, _businessDate, _inventoryLevels);
        OperationMessage = $"Exported inventory to JSON: {path}";
    }

    private async Task ExportOrdersJsonAsync()
    {
        var history = await CompletedOrderHistoryFile.LoadAsync(_completedOrdersPath, 10000);
        var path = Path.Combine(_reportsDirectory, $"orders-{DateOnly.FromDateTime(_currentTime):yyyy-MM-dd}.json");
        await CompletedOrderHistoryFile.SaveAsync(history, path);
        OperationMessage = $"Exported {history.Count} orders to JSON: {path}";
    }

    private async Task ExportOrdersCsvAsync()
    {
        var history = await CompletedOrderHistoryFile.LoadAsync(_completedOrdersPath, 10000);
        var path = Path.Combine(_reportsDirectory, $"orders-{DateOnly.FromDateTime(_currentTime):yyyy-MM-dd}.csv");
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("placedAt,serviceMode,paymentMethod,currency,total,vatTotal,discountPercent,items");
        foreach (var order in history.Orders.Reverse())
        {
            var itemsSummary = string.Join("; ", order.Lines.Select(l => $"{l.Quantity}x {l.Item.DisplayName}"));
            sb.Append(EscapeCsvField(order.PlacedAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture))).Append(',')
              .Append(EscapeCsvField(order.ServiceMode.ToString())).Append(',')
              .Append(EscapeCsvField(order.PaymentMethod.ToString())).Append(',')
              .Append(EscapeCsvField(order.Currency)).Append(',')
              .Append(order.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(order.VatTotal.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(order.DiscountPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(EscapeCsvField(itemsSummary)).AppendLine();
        }
        var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
        await AtomicFile.WriteAsync(path, (stream, token) => stream.WriteAsync(bytes, token).AsTask(), CancellationToken.None);
        OperationMessage = $"Exported {history.Count} orders to CSV: {path}";
    }

    private static string EscapeCsvField(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    private void UpdateReportsFromHistory(CompletedOrderHistory history)
    {
        var today = DateOnly.FromDateTime(_currentTime);
        var todaysOrders = history.Orders
            .Where(o => DateOnly.FromDateTime(o.PlacedAt) == today)
            .ToArray();

        _todaysOrderCount = todaysOrders.Length;
        _todaysTakingsAmount = todaysOrders.Sum(o => o.Total);

        var topItem = MenuReports.SalesCountPerMenuItem(todaysOrders)
            .OrderByDescending(i => i.UnitsSold)
            .ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        _reportsBestSeller = topItem is null
            ? "No sales yet today"
            : $"{topItem.ItemName} ({topItem.UnitsSold} sold)";

        var topHour = todaysOrders
            .GroupBy(o => o.PlacedAt.Hour)
            .Select(g => new { Hour = g.Key, Revenue = g.Sum(o => o.Total), Count = g.Count() })
            .OrderByDescending(x => x.Revenue)
            .FirstOrDefault();
        _reportsBusiestHour = topHour is null
            ? "No sales yet today"
            : $"{topHour.Hour:00}:00 ({topHour.Revenue:0.00} {_order.Currency}, {topHour.Count} orders)";

        _dailyReportText = CafeReportFormatter.FormatEndOfDay(history.Orders, today);

        _hourlyRevenueBars.Clear();
        var hourlyGroups = todaysOrders
            .GroupBy(o => o.PlacedAt.Hour)
            .OrderBy(g => g.Key)
            .Select(g => new { Hour = g.Key, Revenue = g.Sum(o => o.Total), Count = g.Count() })
            .ToArray();
        var maxHourlyRevenue = hourlyGroups.Length > 0 ? hourlyGroups.Max(h => h.Revenue) : 0m;
        foreach (var h in hourlyGroups)
        {
            var barWidth = maxHourlyRevenue > 0m ? (double)(h.Revenue / maxHourlyRevenue) * 200.0 : 0.0;
            _hourlyRevenueBars.Add(new HourlyRevenueBar($"{h.Hour:00}:00", h.Revenue, h.Count, Math.Max(8.0, barWidth)));
        }

        _paymentBreakdownRows.Clear();
        foreach (var group in todaysOrders
                     .GroupBy(o => o.PaymentMethod)
                     .OrderByDescending(g => g.Sum(o => o.Total)))
        {
            var label = group.Key switch
            {
                PaymentMethod.Cash => "Cash",
                PaymentMethod.Card => "Card",
                PaymentMethod.MobileWallet => "Mobile wallet",
                _ => group.Key.ToString()
            };
            _paymentBreakdownRows.Add(new PaymentBreakdownRow(label, group.Count(), group.Sum(o => o.Total)));
        }

        _topReportItems.Clear();
        var itemRevenues = todaysOrders
            .SelectMany(o => o.Lines.Select(line => new { line.Item.DisplayName, Revenue = o.UnitPriceOf(line) * line.Quantity }))
            .GroupBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Revenue), StringComparer.OrdinalIgnoreCase);

        var rank = 1;
        foreach (var item in MenuReports.SalesCountPerMenuItem(todaysOrders)
                     .OrderByDescending(i => i.UnitsSold)
                     .ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
                     .Take(5))
        {
            itemRevenues.TryGetValue(item.ItemName, out var rev);
            _topReportItems.Add(new TopReportItemRow(rank++, item.ItemName, item.UnitsSold, rev));
        }

        _reportOrderRows.Clear();
        foreach (var ord in todaysOrders.OrderByDescending(o => o.PlacedAt))
        {
            var mode = ord.ServiceMode == ServiceMode.Takeaway ? "Takeaway" : "Dine-in";
            var method = ord.PaymentMethod switch
            {
                PaymentMethod.Cash => "Cash",
                PaymentMethod.Card => "Card",
                PaymentMethod.MobileWallet => "Mobile wallet",
                _ => ord.PaymentMethod.ToString()
            };
            var lines = ord.Lines
                .Select(l => $"{l.Quantity}x {l.Item.DisplayName} — {(ord.UnitPriceOf(l) * l.Quantity):0.00} {ord.Currency}")
                .ToArray();
            _reportOrderRows.Add(new ReportOrderRow(
                ord.PlacedAt.ToString("HH:mm"),
                mode,
                method,
                ord.Total,
                ord.Currency,
                lines));
        }

        OnPropertyChanged(nameof(TodaysTakingsDisplay));
        OnPropertyChanged(nameof(TodaysOrderCount));
        OnPropertyChanged(nameof(ReportsBestSeller));
        OnPropertyChanged(nameof(ReportsBusiestHour));
        OnPropertyChanged(nameof(DailyReportText));
        OnPropertyChanged(nameof(HasTodayOrders));

        _todayHistoryOrderCounts.Clear();
        foreach (var line in todaysOrders.SelectMany(o => o.Lines))
        {
            _todayHistoryOrderCounts[line.Item.Id] =
                _todayHistoryOrderCounts.GetValueOrDefault(line.Item.Id) + line.Quantity;
        }

        _yesterdayOrderCounts.Clear();
        var priorDates = history.Orders
            .Select(o => DateOnly.FromDateTime(o.PlacedAt))
            .Where(d => d < today)
            .ToArray();
        if (priorDates.Length > 0)
        {
            var previousDay = priorDates.Contains(today.AddDays(-1))
                ? today.AddDays(-1)
                : priorDates.Max();
            foreach (var line in history.Orders
                         .Where(o => DateOnly.FromDateTime(o.PlacedAt) == previousDay)
                         .SelectMany(o => o.Lines))
            {
                _yesterdayOrderCounts[line.Item.Id] =
                    _yesterdayOrderCounts.GetValueOrDefault(line.Item.Id) + line.Quantity;
            }
        }

        RefreshMostOrderedItems();
    }

    private void ClearConvertedTotal()
    {
        _paymentCurrencyTotal = null;
        if (_convertedOrderTotal is not null)
        {
            _convertedOrderTotal = null;
            OnPropertyChanged(nameof(ConvertedOrderDisplay));
        }

        if (_orderLines.Count > 0
            && !string.Equals(_paymentCurrency, _order.Currency, StringComparison.OrdinalIgnoreCase))
        {
            _ = RefreshPaymentCurrencyTotalAsync();
        }
    }

    private async Task RefreshPaymentCurrencyTotalAsync()
    {
        var currency = PaymentCurrency;
        if (_orderLines.Count == 0 || string.Equals(currency, _order.Currency, StringComparison.OrdinalIgnoreCase))
        {
            _paymentCurrencyTotal = null;
            OnPropertyChanged(nameof(ReceiptPreview));
            return;
        }

        try
        {
            var converted = await _order.ConvertTotalAsync(_currencyConverter, currency);
            if (string.Equals(PaymentCurrency, currency, StringComparison.OrdinalIgnoreCase) && _orderLines.Count > 0)
            {
                _paymentCurrencyTotal = converted;
                OnPropertyChanged(nameof(ReceiptPreview));
            }
        }
        catch
        {
            // Transient conversion failures should not break live order entry; CheckoutAsync reports errors explicitly.
        }
    }

    private void RaiseOrderCommandsCanExecuteChanged()
    {
        _applyDiscountCommand.RaiseCanExecuteChanged();
        _applyLineDiscountCommand.RaiseCanExecuteChanged();
        _applyPresetDiscountCommand.RaiseCanExecuteChanged();
        _convertOrderCommand.RaiseCanExecuteChanged();
        _completeOrderCommand.RaiseCanExecuteChanged();
        _checkoutCommand.RaiseCanExecuteChanged();
        _saveStartingStockCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(OrderItemCount));
        OnPropertyChanged(nameof(HasOrderItems));
        OnPropertyChanged(nameof(CheckoutButtonLabel));
        OnPropertyChanged(nameof(TakePaymentButtonLabel));
        OnPropertyChanged(nameof(CashChangeDueDisplay));
        OnPropertyChanged(nameof(IsCashInsufficient));
    }

    private int AvailableStock(MenuItem item) =>
        _inventoryLevels.TryGetValue(item.Id, out var level)
            ? Math.Max(0, level.RemainingQuantity - _reservedQuantities.GetValueOrDefault(item.Id))
            : 0;

    private static string GetStockStatus(int remaining) =>
        remaining switch
        {
            0 => "Sold out for today",
            <= 2 => $"Almost sold out — only {remaining} left",
            <= 5 => $"Low stock — only {remaining} left",
            _ => $"{remaining} pieces left"
        };

    private void ReleaseReservedStock(string itemId, int quantity)
    {
        var reserved = _reservedQuantities.GetValueOrDefault(itemId) - quantity;
        if (reserved <= 0)
            _reservedQuantities.Remove(itemId);
        else
            _reservedQuantities[itemId] = reserved;
    }

    private void RefreshInventoryRows()
    {
        foreach (var row in _inventoryItems)
        {
            if (!_inventoryLevels.TryGetValue(row.Item.Id, out var level))
                continue;
            row.UpdateStock(AvailableStock(row.Item), level.StartingQuantity);
        }

        OnPropertyChanged(nameof(DetailsStockStatus));
        OnPropertyChanged(nameof(LowStockCount));
        RefreshFilteredInventory();
        RefreshMostOrderedItems();
    }

    private void RefreshFilteredInventory()
    {
        _filteredInventoryItems.Clear();
        var term = _inventorySearchFilter.Trim();
        var matching = _inventoryItems.Where(row =>
            string.IsNullOrWhiteSpace(term)
            || row.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.Sku.Contains(term, StringComparison.OrdinalIgnoreCase));

        IEnumerable<InventoryItemRow> sorted = _inventorySortOption switch
        {
            "Status (Out of stock first)" => matching
                .OrderBy(r => r.IsOutOfStock ? 0 : r.IsLowStock ? 1 : 2)
                .ThenBy(r => r.RemainingQuantity)
                .ThenBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase),
            "Status (In stock first)" => matching
                .OrderBy(r => !r.IsOutOfStock && !r.IsLowStock ? 0 : r.IsLowStock ? 1 : 2)
                .ThenByDescending(r => r.RemainingQuantity)
                .ThenBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase),
            "Units (Low to high)" => matching
                .OrderBy(r => r.RemainingQuantity)
                .ThenBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase),
            "Units (High to low)" => matching
                .OrderByDescending(r => r.RemainingQuantity)
                .ThenBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase),
            _ => matching.OrderBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase)
        };

        foreach (var row in sorted)
            _filteredInventoryItems.Add(row);
    }

    private async Task SetStartingStockAsync(object? parameter)
    {
        if (parameter is not InventoryItemRow row)
            return;
        if (!row.HasValidStartingQuantity)
        {
            OperationMessage = "Enter a non-negative whole number for starting stock.";
            return;
        }
        if (_orderLines.Any(line => line.Item.Id == row.Item.Id))
        {
            OperationMessage = $"Finish or remove {row.Item.DisplayName} from the current order before changing its stock.";
            return;
        }

        var quantity = row.ParsedStartingQuantity;
        var next = new InventoryStockLevel(quantity, quantity);
        var updated = new Dictionary<string, InventoryStockLevel>(_inventoryLevels, StringComparer.Ordinal)
        {
            [row.Item.Id] = next
        };
        await InventoryFile.SaveAsync(_inventoryPath, _businessDate, updated);
        _inventoryLevels[row.Item.Id] = next;
        _store.SetAvailability(row.Item.Id, quantity > 0);
        SyncSingleIngredientAvailability(row.Item, quantity, quantity > 0);
        SaveMenuToDisk();
        RefreshInventoryRows();
        RefreshIngredientRows();
        RefreshMenuSections();
        RaiseOrderCommandsCanExecuteChanged();
        OperationMessage = $"Starting stock for {row.Item.DisplayName} set to {quantity}.";
    }

    private async Task CommitOrderStockAsync()
    {
        if (_orderLines.Count == 0 || _currentOrderStockCommitted)
            return;

        var updated = new Dictionary<string, InventoryStockLevel>(_inventoryLevels, StringComparer.Ordinal);
        var availabilityChanged = false;
        foreach (var line in _orderLines)
        {
            if (line.Item.Id.StartsWith("extra-", StringComparison.Ordinal) ||
                !updated.TryGetValue(line.Item.Id, out var level))
                continue;

            if (level.RemainingQuantity < line.Quantity)
                throw new InvalidOperationException(
                    $"Not enough {line.Item.DisplayName} remains in inventory to complete this order.");

            var remaining = level.RemainingQuantity - line.Quantity;
            updated[line.Item.Id] = level with
            {
                RemainingQuantity = remaining
            };
            if (remaining == 0)
            {
                _store.SetAvailability(line.Item.Id, false);
                SyncSingleIngredientAvailability(line.Item, 0, false);
                availabilityChanged = true;
            }
        }

        await InventoryFile.SaveAsync(_inventoryPath, _businessDate, updated);
        foreach (var pair in updated)
            _inventoryLevels[pair.Key] = pair.Value;
        if (availabilityChanged)
            SaveMenuToDisk();
        _reservedQuantities.Clear();
        _currentOrderStockCommitted = true;
        RefreshInventoryRows();
        RefreshIngredientRows();
        RefreshMenuSections();
    }

    private void SyncSingleIngredientAvailability(MenuItem item, int remainingQuantity, bool isItemAvailable)
    {
        if (item.Origin != ItemOrigin.MadeInHouse || item.Ingredients.Count != 1)
            return;

        var ingredient = NormalizeIngredientName(item.Ingredients[0]);
        if (string.IsNullOrWhiteSpace(ingredient))
            return;

        var shouldBeOutOfStock = remainingQuantity <= 0 || !isItemAvailable;
        if (shouldBeOutOfStock && !_store.IsIngredientOutOfStock(ingredient))
            _store.ReportIngredientStock(ingredient, true);
        else if (!shouldBeOutOfStock && _store.IsIngredientOutOfStock(ingredient))
            _store.ReportIngredientStock(ingredient, false);
    }

    private Order CreateNewOrder(DateTime? placedAt = null)
    {
        var order = new Order("RON", placedAt ?? _currentTime);
        order.SetServiceDetails(
            ParseServiceMode(_selectedServiceMode),
            ParsePaymentMethod(_selectedPaymentMethod));
        return order;
    }

    private static ServiceMode ParseServiceMode(string value) =>
        value switch
        {
            "Dine-in" => ServiceMode.DineIn,
            "Takeaway" => ServiceMode.Takeaway,
            _ => throw new ArgumentException("Choose a supported service mode.", nameof(value))
        };

    private static PaymentMethod ParsePaymentMethod(string value) =>
        value switch
        {
            "Cash" => PaymentMethod.Cash,
            "Card" => PaymentMethod.Card,
            "Mobile wallet" => PaymentMethod.MobileWallet,
            _ => throw new ArgumentException("Choose a supported payment method.", nameof(value))
        };

    private void NotifyCountIfChanged(int previousCount)
    {
        if (previousCount != Count)
            OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(TotalMenuCount));
        OnPropertyChanged(nameof(OrderFooterStatus));
    }
    private void RefreshRecentlyUsedItems()
    {
        _recentItems.Clear();

        foreach (var item in _recentlyUsed.Items())
            _recentItems.Add(item);

        OnPropertyChanged(nameof(HasRecentItems));
        RefreshMostOrderedItems();
    }

    private void RefreshMostOrderedItems()
    {
        lock (_quickPicksSync)
        {
            _mostOrderedItems.Clear();
            var now = TimeOnly.FromDateTime(_currentTime);
            var menuItems = _store.All().OfType<MenuItem>().ToArray();
            bool IsPickAvailable(MenuItem item) =>
                item.IsAvailable && item.IsAvailableAt(now) && AvailableStock(item) > 0;
            int TodayScore(MenuItem item) =>
                _todayHistoryOrderCounts.GetValueOrDefault(item.Id) + _orderCounts.GetValueOrDefault(item.Id);

            foreach (var item in menuItems
                         .Where(item => IsPickAvailable(item) && TodayScore(item) > 0)
                         .OrderByDescending(TodayScore)
                         .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
                         .Take(4))
            {
                _mostOrderedItems.Add(item);
            }

            _quickPickItems.Clear();
            var todaysRanked = menuItems
                .Where(item => IsPickAvailable(item) && TodayScore(item) > 0)
                .OrderByDescending(TodayScore)
                .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase);

            var yesterdaysRanked = menuItems
                .Where(item => IsPickAvailable(item) && _yesterdayOrderCounts.GetValueOrDefault(item.Id) > 0)
                .OrderByDescending(item => _yesterdayOrderCounts[item.Id])
                .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase);

            var fallbackRanked = menuItems
                .Where(item => IsPickAvailable(item) && item.IsFeatured)
                .Concat(menuItems.Where(IsPickAvailable));

            var quickPicks = todaysRanked
                .Concat(yesterdaysRanked)
                .Concat(fallbackRanked)
                .DistinctBy(item => item.Id)
                .Take(6)
                .ToArray();

            foreach (var item in quickPicks)
                _quickPickItems.Add(item);

            OnPropertyChanged(nameof(HasMostOrderedItems));
        }
    }

    private void RefreshMenuSections()
    {
        _menuSections.Clear();

        var now = TimeOnly.FromDateTime(_currentTime);
        var menuItems = _items.OfType<MenuItem>().ToList();
        var availableItems = menuItems
            .Where(item => item.IsAvailable && AvailableStock(item) > 0 && item.IsAvailableAt(now))
            .ToList();
        var unavailableItems = menuItems
            .Where(item => !item.IsAvailable || AvailableStock(item) <= 0 || !item.IsAvailableAt(now))
            .ToList();

        foreach (var categoryGroup in availableItems
                     .GroupBy(item => item.Category.Name, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            var section = new MenuCategorySection(categoryGroup.Key, isSoldOutSection: false);
            foreach (var item in categoryGroup.OrderBy(
                         item => item.DisplayName,
                         StringComparer.OrdinalIgnoreCase))
            {
                section.Items.Add(item);
            }

            _menuSections.Add(section);
        }

        if (unavailableItems.Count > 0)
        {
            var soldOutSection = new MenuCategorySection("Sold Out / Unavailable", isSoldOutSection: true);
            foreach (var item in unavailableItems.OrderBy(
                         item => item.DisplayName,
                         StringComparer.OrdinalIgnoreCase))
            {
                soldOutSection.Items.Add(item);
            }

            _menuSections.Add(soldOutSection);
        }
    }

    private void OnItemAvailabilityChanged(object? sender, AvailabilityChangedChange e)
    {
        Refill();
    }

    private void OnItemUpdated(object? sender, ItemUpdatedChange e)
    {
        if (e.UpdatedItem is MenuItem updatedMenuItem)
        {
            var idx = _inventoryItems.ToList().FindIndex(r => r.Item.Id == updatedMenuItem.Id);
            if (idx >= 0)
            {
                var level = _inventoryLevels.TryGetValue(updatedMenuItem.Id, out var found)
                    ? found
                    : new InventoryStockLevel(20, 20);
                var replacement = new InventoryItemRow(updatedMenuItem, level.StartingQuantity);
                replacement.UpdateStock(AvailableStock(updatedMenuItem), level.StartingQuantity);
                _inventoryItems[idx] = replacement;
            }
            if (Selected?.Id == updatedMenuItem.Id)
                Selected = updatedMenuItem;
        }
        Refill();
        RefreshFilteredInventory();
        RefreshIngredientRows();
        RefreshMostOrderedItems();
        OnPropertyChanged(nameof(Categories));
        OnPropertyChanged(nameof(EditableCategories));
        OnPropertyChanged(nameof(CategoryTiles));
    }

    private void OnIngredientStockChanged(object? sender, IngredientStockChangedChange e)
    {
        RefreshIngredientRows();
        RefreshInventoryRows();
        Refill();
        OnPropertyChanged(nameof(HasOutOfStockIngredients));
        OnPropertyChanged(nameof(OutOfStockIngredientsAlert));
        OnPropertyChanged(nameof(DetailsAvailability));
        OnPropertyChanged(nameof(DetailsStockStatus));
        OnPropertyChanged(nameof(IsSelectedUnavailable));

        if (e.IsOutOfStock)
        {
            var affectedNames = e.AffectedItems.Count > 0
                ? string.Join(", ", e.AffectedItems.Select(i => i.DisplayName))
                : "none";
            OperationMessage = $"Ingredient out of stock: {e.IngredientName} (affected: {affectedNames}).";
        }
        else
        {
            OperationMessage = $"Ingredient restocked: {e.IngredientName}.";
        }
    }

    private void RefreshIngredientRows()
    {
        _ingredientItems.Clear();

        var madeInHouseItems = _store.All()
            .OfType<MenuItem>()
            .Where(item => item.Origin == ItemOrigin.MadeInHouse)
            .ToArray();

        var ingredientGroups = madeInHouseItems
            .SelectMany(item => item.Ingredients.Select(ing => (Ingredient: NormalizeIngredientName(ing), Item: item)))
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Ingredient))
            .GroupBy(pair => pair.Ingredient, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var group in ingredientGroups)
        {
            var affectedSummary = string.Join(
                ", ",
                group.Select(p => p.Item.DisplayName)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            var minUnits = group.Min(p => AvailableStock(p.Item));
            var row = new IngredientStatusRow(group.Key, affectedSummary, minUnits);
            row.IsOutOfStock = _store.IsIngredientOutOfStock(group.Key);
            _ingredientItems.Add(row);
        }

        RefreshFilteredIngredients();
        OnPropertyChanged(nameof(HasOutOfStockIngredients));
        OnPropertyChanged(nameof(OutOfStockIngredientsAlert));
    }

    private void RefreshFilteredIngredients()
    {
        _filteredIngredientItems.Clear();
        var term = _ingredientSearchFilter.Trim();
        var matching = _ingredientItems.Where(row =>
            string.IsNullOrWhiteSpace(term)
            || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.AffectedItemsSummary.Contains(term, StringComparison.OrdinalIgnoreCase));

        IEnumerable<IngredientStatusRow> sorted = _ingredientSortOption switch
        {
            "Status (Out of stock first)" => matching
                .OrderBy(r => r.IsOutOfStock ? 0 : r.IsLowStock ? 1 : 2)
                .ThenBy(r => r.EffectiveUnits)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
            "Status (In stock first)" => matching
                .OrderBy(r => !r.IsOutOfStock && !r.IsLowStock ? 0 : r.IsLowStock ? 1 : 2)
                .ThenByDescending(r => r.EffectiveUnits)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
            "Units (Low to high)" => matching
                .OrderBy(r => r.EffectiveUnits)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
            "Units (High to low)" => matching
                .OrderByDescending(r => r.EffectiveUnits)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
            _ => matching.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
        };

        foreach (var row in sorted)
            _filteredIngredientItems.Add(row);
    }

    private void AddNewMenuItem()
    {
        var name = NewItemName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            OperationMessage = "Enter a name for the new menu item.";
            return;
        }

        var categoryName = string.IsNullOrWhiteSpace(NewItemCategory) ? "Coffee" : NewItemCategory.Trim();
        if (!decimal.TryParse(
                NewItemPriceInput.Trim().Replace(',', '.'),
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out var parsedPrice)
            || parsedPrice <= 0m)
        {
            OperationMessage = "Enter a valid positive price (e.g. 16.50).";
            return;
        }

        int? portionValue = null;
        if (IsNewItemPortionVisible && !string.IsNullOrWhiteSpace(NewItemPortionInput))
        {
            if (!int.TryParse(NewItemPortionInput.Trim(), out var parsedPortion) || parsedPortion <= 0)
            {
                OperationMessage = IsNewItemDrink
                    ? "Enter a valid positive volume in ml (e.g. 350)."
                    : "Enter a valid positive weight in grams (e.g. 120).";
                return;
            }
            portionValue = parsedPortion;
        }

        var prepMinutes = IsNewItemDrink ? 3 : 5;
        if (!string.IsNullOrWhiteSpace(NewItemPrepMinutesInput))
        {
            if (!int.TryParse(NewItemPrepMinutesInput.Trim(), out var parsedPrep) || parsedPrep < 1)
            {
                OperationMessage = "Enter a valid preparation time in minutes (at least 1).";
                return;
            }
            if (IsNewItemFood && parsedPrep is < 3 or > 8)
            {
                OperationMessage = "Food preparation time must be between 3 and 8 minutes.";
                return;
            }
            prepMinutes = parsedPrep;
        }

        VatInfo? vatInfo = null;
        if (!string.IsNullOrWhiteSpace(NewItemVatPercentInput))
        {
            if (!decimal.TryParse(
                    NewItemVatPercentInput.Trim().Replace(',', '.'),
                    System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var parsedVat)
                || parsedVat < 0m
                || parsedVat > 100m)
            {
                OperationMessage = "Enter a valid VAT percentage between 0 and 100.";
                return;
            }
            var roundedVat = Math.Round(parsedVat, 2, MidpointRounding.AwayFromZero);
            vatInfo = new VatInfo(roundedVat, roundedVat);
        }

        var startingStock = 20;
        if (!string.IsNullOrWhiteSpace(NewItemStartingStockInput))
        {
            if (!int.TryParse(NewItemStartingStockInput.Trim(), out var parsedStock) || parsedStock < 0)
            {
                OperationMessage = "Enter a valid non-negative starting stock quantity.";
                return;
            }
            startingStock = parsedStock;
        }

        TimeOnly? availableFrom = null;
        if (!string.IsNullOrWhiteSpace(NewItemAvailableFromInput))
        {
            if (!TimeOnly.TryParse(NewItemAvailableFromInput.Trim(), System.Globalization.CultureInfo.InvariantCulture, out var parsedFrom))
            {
                OperationMessage = "Enter 'Available from' time as HH:mm (e.g. 07:00).";
                return;
            }
            availableFrom = parsedFrom;
        }

        TimeOnly? availableUntil = null;
        if (!string.IsNullOrWhiteSpace(NewItemAvailableUntilInput))
        {
            if (!TimeOnly.TryParse(NewItemAvailableUntilInput.Trim(), System.Globalization.CultureInfo.InvariantCulture, out var parsedUntil))
            {
                OperationMessage = "Enter 'Available until' time as HH:mm (e.g. 12:00).";
                return;
            }
            availableUntil = parsedUntil;
        }

        var selectedComboParts = _newItemComboPartOptions
            .Where(o => o.IsSelected)
            .Select(o => o.Item)
            .ToList();
        if (IsNewItemCombo && selectedComboParts.Count == 0)
        {
            OperationMessage = "Select at least one menu item to include in the combo.";
            return;
        }

        var origin = string.Equals(NewItemOrigin, "Supplier Bought", StringComparison.OrdinalIgnoreCase)
            ? ItemOrigin.SupplierBought
            : ItemOrigin.MadeInHouse;

        var ingredients = NewItemIngredientsInput
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var allergens = Allergen.None;
        if (NewItemAllergenGluten) allergens |= Allergen.Gluten;
        if (NewItemAllergenMilk) allergens |= Allergen.Milk;
        if (NewItemAllergenEggs) allergens |= Allergen.Eggs;
        if (NewItemAllergenNuts) allergens |= Allergen.Nuts;
        if (NewItemAllergenSoy) allergens |= Allergen.Soy;
        if (NewItemAllergenFish) allergens |= Allergen.Fish;
        if (NewItemAllergenSesame) allergens |= Allergen.Sesame;

        var existingCategory = _store.All()
            .OfType<MenuItem>()
            .Select(i => i.Category)
            .FirstOrDefault(c => string.Equals(c.Name, categoryName, StringComparison.OrdinalIgnoreCase));

        var category = existingCategory ?? new Category(
            Id: categoryName.ToLowerInvariant().Replace(' ', '-'),
            Name: categoryName,
            VatPercent: vatInfo?.DineInPercent ?? 11m,
            Icon: IsNewItemDrink ? "coffee" : IsNewItemCombo ? "combo" : "croissant",
            DisplayColor: IsNewItemDrink ? "#C68B59" : IsNewItemCombo ? "#8D6E63" : "#D49B54");

        var isEditing = _editingMenuItemId is not null;
        string id;
        if (isEditing)
        {
            id = _editingMenuItemId!;
        }
        else
        {
            var slug = new string(name.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
            if (string.IsNullOrWhiteSpace(slug))
                slug = "item";

            var suffix = 1;
            var baseId = $"{category.Id}-{slug}";
            id = baseId;
            while (_store.All().Any(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                suffix++;
                id = $"{baseId}-{suffix}";
            }
        }

        var sku = string.IsNullOrWhiteSpace(NewItemSkuInput)
            ? id.ToUpperInvariant()
            : NewItemSkuInput.Trim().ToUpperInvariant();
        var price = new Money(Math.Round(parsedPrice, 2, MidpointRounding.AwayFromZero), "RON");
        var isOutOfStockByIngredient = origin == ItemOrigin.MadeInHouse
            && ingredients.Any(ing => _store.IsIngredientOutOfStock(ing));
        var isAvailable = NewItemIsAvailable && startingStock > 0 && !isOutOfStockByIngredient;

        MenuItem newItem = IsNewItemDrink
            ? new Drink(
                id: id,
                displayName: name,
                category: category,
                price: price,
                size: NewItemSize,
                allergens: allergens,
                isAvailable: isAvailable,
                isFeatured: NewItemIsFeatured,
                isHot: NewItemIsHot,
                preparationTimeMinutes: prepMinutes,
                sku: sku,
                vat: vatInfo,
                isDecaf: NewItemIsDecaf,
                availableFrom: availableFrom,
                availableUntil: availableUntil,
                ingredients: ingredients,
                origin: origin,
                volumeMl: portionValue)
            : IsNewItemCombo
                ? new Combo(
                    id: id,
                    displayName: name,
                    category: category,
                    price: price,
                    parts: selectedComboParts,
                    isAvailable: isAvailable,
                    isFeatured: NewItemIsFeatured,
                    preparationTimeMinutes: prepMinutes,
                    sku: sku,
                    vat: vatInfo,
                    availableFrom: availableFrom,
                    availableUntil: availableUntil,
                    ingredients: ingredients.Length > 0 ? ingredients : null,
                    origin: origin)
                : new Food(
                    id: id,
                    displayName: name,
                    category: category,
                    price: price,
                    allergens: allergens,
                    isAvailable: isAvailable,
                    isFeatured: NewItemIsFeatured,
                    preparationTimeMinutes: prepMinutes,
                    sku: sku,
                    vat: vatInfo,
                    availableFrom: availableFrom,
                    availableUntil: availableUntil,
                    ingredients: ingredients,
                    origin: origin,
                    weightGrams: portionValue);

        if (isEditing)
            _store.Update(newItem);
        else
            _store.Add(newItem);

        var stockLevel = new InventoryStockLevel(startingStock, startingStock);
        _inventoryLevels[newItem.Id] = stockLevel;
        _ = InventoryFile.SaveAsync(_inventoryPath, _businessDate, _inventoryLevels);
        SaveMenuToDisk();
        RefreshInventoryRows();
        RefreshNewItemComboPartOptions();
        ResetNewItemForm();
        if (isEditing)
            InventorySection = "Stock";
        var actionWord = isEditing ? "Updated" : "Added";
        OperationMessage = string.IsNullOrWhiteSpace(_menuPath)
            ? $"{actionWord} '{newItem.DisplayName}' ({newItem.PortionDisplay}, stock: {startingStock}) in {category.Name}."
            : $"{actionWord} '{newItem.DisplayName}' ({newItem.PortionDisplay}, stock: {startingStock}) in {category.Name} and saved to menu.json.";
    }

    private void BeginEditMenuItem(MenuItem? item)
    {
        if (item is null)
            return;

        _editingMenuItemId = item.Id;
        OnPropertyChanged(nameof(IsEditingMenuItem));
        OnPropertyChanged(nameof(AddOrEditItemHeading));
        OnPropertyChanged(nameof(SaveMenuItemButtonLabel));

        NewItemKind = item is Drink ? "Drink" : item is Combo ? "Combo" : "Food";
        NewItemName = item.DisplayName;
        NewItemCategory = item.Category.Name;
        NewItemPriceInput = item.Price.Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        NewItemSkuInput = item.Sku;
        NewItemVatPercentInput = item.Vat.DineInPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        NewItemOrigin = item.Origin == ItemOrigin.SupplierBought ? "Supplier Bought" : "Made in House";
        NewItemPrepMinutesInput = item.PreparationTimeMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var stockQty = _inventoryLevels.TryGetValue(item.Id, out var level) ? level.StartingQuantity : 20;
        NewItemStartingStockInput = stockQty.ToString(System.Globalization.CultureInfo.InvariantCulture);

        NewItemAvailableFromInput = item.AvailableFrom?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? "";
        NewItemAvailableUntilInput = item.AvailableUntil?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? "";
        NewItemIsAvailable = item.IsAvailable;
        NewItemIsFeatured = item.IsFeatured;
        NewItemIngredientsInput = string.Join(", ", item.Ingredients);

        NewItemAllergenGluten = item.Allergens.HasFlag(Allergen.Gluten);
        NewItemAllergenMilk = item.Allergens.HasFlag(Allergen.Milk);
        NewItemAllergenEggs = item.Allergens.HasFlag(Allergen.Eggs);
        NewItemAllergenNuts = item.Allergens.HasFlag(Allergen.Nuts);
        NewItemAllergenSoy = item.Allergens.HasFlag(Allergen.Soy);
        NewItemAllergenFish = item.Allergens.HasFlag(Allergen.Fish);
        NewItemAllergenSesame = item.Allergens.HasFlag(Allergen.Sesame);

        if (item is Drink drink)
        {
            NewItemSize = drink.Size;
            NewItemIsHot = drink.IsHot;
            NewItemIsDecaf = drink.IsDecaf;
            NewItemPortionInput = drink.VolumeMl?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        }
        else if (item is Food food)
        {
            NewItemPortionInput = food.WeightGrams?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        }
        else
        {
            NewItemPortionInput = "";
        }

        RefreshNewItemComboPartOptions();
        if (item is Combo combo)
        {
            var partIds = combo.Parts.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var opt in _newItemComboPartOptions)
                opt.IsSelected = partIds.Contains(opt.Item.Id);
        }

        InventorySection = "AddItem";
    }

    private void SaveMenuToDisk()
    {
        if (string.IsNullOrWhiteSpace(_menuPath))
            return;

        var mapper = new MenuItemMapper();
        var jsonEntries = _store.All()
            .Select(item => mapper.ToJson(item));
        var payload = "[" + Environment.NewLine + string.Join("," + Environment.NewLine, jsonEntries) + Environment.NewLine + "]" + Environment.NewLine;
        var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
        var directory = Path.GetDirectoryName(_menuPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllBytes(_menuPath, bytes);
    }

    private static string NormalizeIngredientName(string raw) =>
        string.Join(' ', (raw ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private string GetCurrentIngredientToken()
    {
        var raw = _newItemIngredientsInput;
        var lastComma = raw.LastIndexOf(',');
        return lastComma >= 0 ? raw[(lastComma + 1)..].Trim() : raw.Trim();
    }

    private void RefreshSuggestedIngredients()
    {
        _suggestedIngredients.Clear();
        var query = GetCurrentIngredientToken();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var lastComma = _newItemIngredientsInput.LastIndexOf(',');
            var priorText = lastComma >= 0 ? _newItemIngredientsInput[..lastComma] : "";
            var alreadyChosen = priorText
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(NormalizeIngredientName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var allKnown = _store.All()
                .OfType<MenuItem>()
                .SelectMany(item => item.Ingredients)
                .Select(NormalizeIngredientName)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(ing => !alreadyChosen.Contains(ing) && ing.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(ing => ing.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                .ThenBy(ing => ing, StringComparer.OrdinalIgnoreCase)
                .Take(8);

            foreach (var ing in allKnown)
                _suggestedIngredients.Add(ing);
        }

        OnPropertyChanged(nameof(HasSuggestedIngredients));
        OnPropertyChanged(nameof(NewIngredientHint));
        OnPropertyChanged(nameof(HasNewIngredientHint));
    }

    private void SelectSuggestedIngredient(string ingredient)
    {
        var normalized = NormalizeIngredientName(ingredient);
        if (string.IsNullOrWhiteSpace(normalized))
            return;

        var lastComma = _newItemIngredientsInput.LastIndexOf(',');
        var priorTokens = (lastComma >= 0 ? _newItemIngredientsInput[..lastComma] : "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalizeIngredientName)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!priorTokens.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            priorTokens.Add(normalized);

        NewItemIngredientsInput = string.Join(", ", priorTokens) + ", ";
    }

    private void ResetNewItemForm()
    {
        _editingMenuItemId = null;
        OnPropertyChanged(nameof(IsEditingMenuItem));
        OnPropertyChanged(nameof(AddOrEditItemHeading));
        OnPropertyChanged(nameof(SaveMenuItemButtonLabel));
        NewItemName = "";
        NewItemPriceInput = "12.00";
        NewItemSkuInput = "";
        NewItemVatPercentInput = "";
        NewItemPortionInput = "";
        NewItemPrepMinutesInput = "";
        NewItemStartingStockInput = "20";
        NewItemIngredientsInput = "";
        NewItemAvailableFromInput = "";
        NewItemAvailableUntilInput = "";
        NewItemIsAvailable = true;
        NewItemIsFeatured = false;
        NewItemIsHot = true;
        NewItemIsDecaf = false;
        NewItemAllergenGluten = false;
        NewItemAllergenMilk = false;
        NewItemAllergenEggs = false;
        NewItemAllergenNuts = false;
        NewItemAllergenSoy = false;
        NewItemAllergenFish = false;
        NewItemAllergenSesame = false;
        foreach (var opt in _newItemComboPartOptions)
            opt.IsSelected = false;
    }

    private void RefreshNewItemComboPartOptions()
    {
        var selectedIds = _newItemComboPartOptions
            .Where(o => o.IsSelected)
            .Select(o => o.Item.Id)
            .ToHashSet(StringComparer.Ordinal);
        _newItemComboPartOptions.Clear();
        foreach (var item in _store.All()
                     .OfType<MenuItem>()
                     .Where(i => i is not Combo)
                     .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase))
        {
            var option = new ComboPartOption(item)
            {
                IsSelected = selectedIds.Contains(item.Id)
            };
            _newItemComboPartOptions.Add(option);
        }
    }

    private void ShowCategories()
    {
        Filter = "";
        CategoryFilter = "All categories";
        IsCategoryPickerVisible = true;
    }

    private void SelectCategoryTile(CategoryTile tile)
    {
        CategoryFilter = tile.IsAllCategories ? "All categories" : tile.Name;
        IsCategoryPickerVisible = false;
    }

    private void RefreshSupplierOrderRows()
    {
        _supplierOrderItems.Clear();
        var term = _supplierOrderSearchFilter.Trim();

        var supplierRows = _inventoryItems
            .Where(r => r.Origin == ItemOrigin.SupplierBought)
            .Select(r =>
            {
                var isUrgent = r.IsOutOfStock || r.IsLowStock || !r.Item.IsAvailable;
                var status = r.IsOutOfStock || !r.Item.IsAvailable
                    ? "SOLD OUT (0 left)"
                    : r.IsLowStock
                        ? $"Low stock ({r.RemainingQuantity} left)"
                        : $"{r.RemainingQuantity} in stock";
                var defaultQty = isUrgent ? Math.Max(10, 20 - r.RemainingQuantity) : 0;
                return new SupplierOrderRow(
                    r.Item.Id,
                    r.DisplayName,
                    "Supplier Product",
                    $"{r.CategoryName} · {r.Sku}",
                    status,
                    isUrgent,
                    isIngredient: false,
                    defaultQty);
            });

        var ingredientRows = _ingredientItems
            .Select(ing => new SupplierOrderRow(
                $"ing:{ing.Name}",
                ing.Name,
                "Ingredient",
                $"Used in: {ing.AffectedItemsSummary}",
                ing.IsOutOfStock ? "OUT OF STOCK" : "In stock",
                ing.IsOutOfStock,
                isIngredient: true,
                ing.IsOutOfStock ? 10 : 0));

        var combined = supplierRows
            .Concat(ingredientRows)
            .Where(row => !_supplierOrderOnlyUrgent || row.IsUrgent)
            .Where(row => string.IsNullOrWhiteSpace(term)
                          || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || row.Detail.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || row.KindLabel.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(row => row.IsUrgent)
            .ThenBy(row => row.IsIngredient)
            .ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var row in combined)
            _supplierOrderItems.Add(row);

        OnPropertyChanged(nameof(HasSupplierOrderItems));
    }

    private async Task ExportSupplierOrderAsync()
    {
        var selected = _supplierOrderItems
            .Where(r => r.IncludeInOrder && r.ParsedOrderQuantity > 0)
            .ToList();
        if (selected.Count == 0)
        {
            OperationMessage = "Select at least one sold-out product or ingredient with a positive order quantity.";
            return;
        }

        var path = Path.Combine(_reportsDirectory, $"supplier-order-{DateOnly.FromDateTime(_currentTime):yyyy-MM-dd}.txt");
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("THE COZY CUP CAFE — SUPPLIER ORDER");
        sb.AppendLine($"Date: {_currentTime:yyyy-MM-dd HH:mm}");
        sb.AppendLine(new string('-', 56));
        foreach (var row in selected)
            sb.AppendLine($"[ ] {row.ParsedOrderQuantity,3} x {row.Name} ({row.KindLabel}) — {row.CurrentStatus}");
        sb.AppendLine(new string('-', 56));
        sb.AppendLine($"Total lines: {selected.Count} | Total units: {selected.Sum(r => r.ParsedOrderQuantity)}");

        var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
        await AtomicFile.WriteAsync(path, (stream, token) => stream.WriteAsync(bytes, token).AsTask(), CancellationToken.None);
        OperationMessage = $"Saved supplier order ({selected.Count} items) to {path}";
    }

    private async Task ReceiveSupplierOrderAsync()
    {
        var selected = _supplierOrderItems
            .Where(r => r.IncludeInOrder && r.ParsedOrderQuantity > 0)
            .ToList();
        if (selected.Count == 0)
        {
            OperationMessage = "Select at least one sold-out product or ingredient with a positive order quantity.";
            return;
        }

        var updatedInventory = new Dictionary<string, InventoryStockLevel>(_inventoryLevels, StringComparer.Ordinal);
        var inventoryChanged = false;

        foreach (var row in selected)
        {
            if (row.IsIngredient)
            {
                if (_store.IsIngredientOutOfStock(row.Name))
                    _store.ReportIngredientStock(row.Name, false);
                continue;
            }

            var current = updatedInventory.TryGetValue(row.Id, out var existing)
                ? existing
                : new InventoryStockLevel(0, 0);
            var nextRemaining = current.RemainingQuantity + row.ParsedOrderQuantity;
            var nextStarting = Math.Max(current.StartingQuantity, nextRemaining);
            updatedInventory[row.Id] = new InventoryStockLevel(nextStarting, nextRemaining);
            _store.SetAvailability(row.Id, true);
            inventoryChanged = true;
        }

        if (inventoryChanged)
        {
            await InventoryFile.SaveAsync(_inventoryPath, _businessDate, updatedInventory);
            foreach (var pair in updatedInventory)
                _inventoryLevels[pair.Key] = pair.Value;
            SaveMenuToDisk();
        }

        RefreshInventoryRows();
        RefreshIngredientRows();
        RefreshMenuSections();
        RefreshSupplierOrderRows();
        OperationMessage = $"Restocked {selected.Count} supplier order item(s).";
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class ComboPartOption(MenuItem item) : INotifyPropertyChanged
{
    private bool _isSelected;
    public event PropertyChangedEventHandler? PropertyChanged;
    public MenuItem Item { get; } = item;
    public string DisplayLabel => $"{Item.DisplayName} ({Item.Category.Name})";

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }
}