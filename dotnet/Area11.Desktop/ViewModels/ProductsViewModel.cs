using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Catalog screen. A modal editor creates or edits one product; the full-width grid is
/// the live list. All rules (permission, validation, audit, partial update) live in
/// ProductService — this class only moves text between the screen and that service.
/// </summary>
public sealed partial class ProductsViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(
        _lastProductLoadSucceeded && Items.Count == 0,
        "Products",
        searched: SearchText.Trim().Length > 0 || HasFilter);

    private readonly PostingAttemptGuard _recordSave = new();
    private readonly PostingAttemptGuard _quickCatalogSave = new();
    private readonly AppServices _services;
    private readonly User _user;

    private Product? _selectedProduct;
    private Product? _editingProduct;

    private bool _showAsBoxes;
    private bool _showClosedProducts;
    private int? _editingId;
    private bool _editorAccessLost;
    private bool _lastProductLoadSucceeded;

    private string _searchText = string.Empty;
    private string _searchNote = string.Empty;
    private bool _isSearchGuessing;
    private string _name = string.Empty;
    private string _generic = string.Empty;
    private string _brand = string.Empty;
    private string _barcode = string.Empty;
    private string _rackNo = string.Empty;
    private string _room = string.Empty;
    private string _packSizeLabel = string.Empty;
    private string _baseUnit = "tablet";
    private string _strengthText = string.Empty;
    private string _strengthUnit = "ml";
    private string _strengthFilter = string.Empty;
    private int? _categoryFilter;
    private int? _companyFilter;
    private int? _supplierFilter;
    private bool _lowStockOnly;
    // Point G: expiry tracking is now on the form - it was readable and writable in the database
    // and the patch, but no screen ever set it, so the owner could not turn it off.
    private bool _trackExpiry = true;
    private bool _isPrescription;
    private string _boxStripsText = "0";
    private string _stripTabletsText = "0";
    private string _costText = "0";
    private string _retailText = "0";
    private string _vipText = "0";
    private string _doctorText = "0";
    private string _reorderText = "0";
    private Category? _selectedCategory;
    private Company? _selectedCompany;
    private string _newCategoryName = string.Empty;
    private string _newCompanyName = string.Empty;
    private GenericFormula? _selectedFormula;
    private BrandDefinition? _selectedBrand;
    private string _newFormulaName = string.Empty;
    private string _newBrandName = string.Empty;
    private Supplier? _selectedPreferredSupplier;
    private string _preferredSupplierHint = string.Empty;
    private string _supplierHistoryText = string.Empty;
    private int? _preferredSupplierId;
    private bool _clearPreferredSupplier;
    private string _formulaLinkHint = string.Empty;
    private string _brandLinkHint = string.Empty;
    private int? _formulaLinkId;
    private int? _brandLinkId;
    private bool _unlinkFormula;
    private bool _unlinkBrand;
    private bool _fillingLink;
    private string _statusMessage = "Select a product to edit, or start a new one.";
    private bool _isStatusError;
    private Action? _backToAlerts;
    private Action<int>? _productCreatedCallback;
    private bool _closeEditorAfterProductCreated;

    public ProductsViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        SaveCommand = new RelayCommand(Save);
        NewCommand = new RelayCommand(BeginNewProduct);
        EditCommand = new RelayCommand(BeginEditProduct);
        DeleteCommand = new RelayCommand(DeactivateSelected);
        ToggleClosedProductsCommand = new RelayCommand(ToggleClosedProducts);
        ToggleSelectedProductStateCommand = new RelayCommand(ToggleSelectedProductState);
        RefreshCommand = new RelayCommand(Load);
        AddCategoryCommand = new RelayCommand(AddCategory);
        AddCompanyCommand = new RelayCommand(AddCompany);
        AddFormulaCommand = new RelayCommand(AddFormula);
        AddBrandCommand = new RelayCommand(AddBrand);
        ClearPreferredSupplierCommand = new RelayCommand(ClearPreferredSupplier);
        UnlinkFormulaCommand = new RelayCommand(UnlinkFormula);
        UnlinkBrandCommand = new RelayCommand(UnlinkBrand);
        ManageCatalogCommand = new RelayCommand(ManageCatalog);
        ManageUnitsCommand = new RelayCommand(ManageUnits);
        ClearFilterCommand = new RelayCommand(ClearFilter);
        BackToAlertsCommand = new RelayCommand(BackToAlerts);
        OpenCategoryFilterCommand = new RelayCommand<int>(id => ApplyFilter(categoryId: id));
        OpenCompanyFilterCommand = new RelayCommand<int>(id => ApplyFilter(companyId: id));
        OpenProductPhotoCommand = new RelayCommand<int>(OpenProductPhoto);
        PhotosCommand = new RelayCommand(OpenPhotos);
        BarcodesCommand = new RelayCommand(OpenBarcodes);
        HistoryCommand = new RelayCommand(OpenHistory);
        ReceiveInPurchaseCommand = new RelayCommand(ReceiveInPurchase);
        OpenProductDetailCommand = new RelayCommand<int>(OpenProductDetail);
        BoxViewCommand = new RelayCommand(() => ShowAsBoxes = true);
        ListViewCommand = new RelayCommand(() => ShowAsBoxes = false);
        CloseProductCommand = new RelayCommand<Product>(ToggleProductClosed);
        AssignLocationCommand = new RelayCommand<Product>(OpenLocations);
        ClearSortCommand = new RelayCommand(ClearSort);
        InitializeLocationCommands();
        UpdateSortOrderLabels();

        Editor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Product, saveWithParent: true);

        // The saved view (Settings > Stock): the table unless the owner chose boxes. Read BEFORE the
        // first Load, so the page never draws the table and then jumps.
        _showAsBoxes = string.Equals(_services.Settings.GetString("stock.view"), "boxes",
            StringComparison.OrdinalIgnoreCase);

        LoadLookups();
        Load();
    }

    /// <summary>The editor window title carries the shop's app name (v0.69.0, de-workshop).</summary>
    public string WindowTitle => AppDisplayName + " — Product editor";

    private string AppDisplayName
    {
        get
        {
            var name = _services.Settings.GetString("brand.appName").Trim();
            return name.Length == 0 ? "Area11" : name;
        }
    }

    public ObservableCollection<Product> Items { get; } = new();

    public RelayCommand ToggleClosedProductsCommand { get; }

    public RelayCommand ToggleSelectedProductStateCommand { get; }

    public bool ShowClosedProducts => _showClosedProducts;

    public string ClosedProductsButtonText => _showClosedProducts ? "Active products" : "Closed products";

    public string ListModeLabel => _showClosedProducts ? "All closed medicines" : "All active medicines";

    public string SelectedProductStateButtonText => SelectedProduct?.Active == false ? "Reopen selected" : "Close selected";

    public bool CanToggleSelectedProductState => _user.IsOwner && SelectedProduct is not null;
    public bool CanCloseProduct => _user.IsOwner;
    public bool CanAssignLocation => _user.CanManage;
    public bool CanToggleClosed => _user.IsOwner && _editingId is not null;
    public string CloseProductButtonText => (_editingProduct ?? SelectedProduct)?.Active == false
        ? "Open Product (history kept)"
        : "Close Product (history kept)";

    public ObservableCollection<Category> Categories { get; } = new();

    public ObservableCollection<Company> Companies { get; } = new();

    public ObservableCollection<GenericFormula> Formulas { get; } = new();

    public ObservableCollection<BrandDefinition> Brands { get; } = new();

    public ObservableCollection<Supplier> Suppliers { get; } = new();

    public ObservableCollection<ProductSupplierOption> SupplierFilterOptions { get; } = new();

    /// <summary>Active managed units; the service validates the same names again on save.</summary>
    public ObservableCollection<string> BaseUnits { get; } = new();

    public ObservableCollection<CategoryTagOption> CategoryTagOptions { get; } = new();

    public bool CanEditCurrentProduct => _editingProduct is not { Active: false };
    public bool CanSaveEditor => !_editorAccessLost && CanEditCurrentProduct;
    public bool AuthenticationValid => _services.Auth.CheckSession(_user).Ok;

    public RelayCommand SaveCommand { get; }

    public RelayCommand NewCommand { get; }

    public RelayCommand EditCommand { get; }

    /// <summary>Closes the editor after an existing product has been put away.</summary>
    public event Action? EditorSaved;

    /// <summary>The shell uses this saved id to open Stock-in with that product already selected.</summary>
    public event Action<int>? PurchaseRequested;

    public RelayCommand DeleteCommand { get; }

    public RelayCommand<Product> CloseProductCommand { get; }

    public RelayCommand<Product> AssignLocationCommand { get; }

    public RelayCommand ReceiveInPurchaseCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand AddCategoryCommand { get; }

    /// <summary>The photo gallery of the selected medicine (F-41).</summary>
    public RelayCommand PhotosCommand { get; }

    /// <summary>The several printed codes of this medicine (F-43). Needs a saved product.</summary>
    public RelayCommand BarcodesCommand { get; }

    /// <summary>Portion 13: every purchase and sale of the medicine on the form.</summary>
    public RelayCommand HistoryCommand { get; }

    /// <summary>"Show me everything about this medicine" - the box's double-click target.</summary>
    public RelayCommand<int> OpenProductDetailCommand { get; }

    /// <summary>The two halves of the table/box switch.</summary>
    public RelayCommand BoxViewCommand { get; }

    public RelayCommand ListViewCommand { get; }

    /// <summary>The owner's own questions for a medicine (F-42) - drawn only if he made any.</summary>
    public CustomFieldsEditorViewModel Editor { get; }

    public RelayCommand AddCompanyCommand { get; }

    /// <summary>E-04: rename, order, put away and restore catalog rows in one small window.</summary>
    public RelayCommand AddFormulaCommand { get; }

    public RelayCommand AddBrandCommand { get; }

    public RelayCommand UnlinkFormulaCommand { get; }

    public RelayCommand UnlinkBrandCommand { get; }

    public RelayCommand ClearPreferredSupplierCommand { get; }

    public RelayCommand ManageCatalogCommand { get; }

    public RelayCommand ManageUnitsCommand { get; }

    public RelayCommand ClearFilterCommand { get; }

    /// <summary>Point 2: the top bar's button that returns to the alert board.</summary>
    public RelayCommand BackToAlertsCommand { get; }

    public RelayCommand<int> OpenCategoryFilterCommand { get; }

    public RelayCommand<int> OpenCompanyFilterCommand { get; }

    public RelayCommand<int> OpenProductPhotoCommand { get; }

    public string HeaderText => _editingId is null ? "New product" : "Editing product";

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                EndAlertVisit();
                Load();
            }
        }
    }

    public Product? SelectedProduct
    {
        get => _selectedProduct;
        set
        {
            if (SetProperty(ref _selectedProduct, value))
            {
                OnPropertyChanged(nameof(SelectedProductStateButtonText));
                OnPropertyChanged(nameof(CanToggleSelectedProductState));
                OnPropertyChanged(nameof(CloseProductButtonText));
            }
        }
    }

    /// <summary>
    /// The owner, 2026-11-30: "the stock list is cards; let Settings switch it to boxes, and the box
    /// should nearly say everything about the medicine". So the SAME rows are shown two ways - the
    /// table the page has always had, and a wall of boxes - and this is the switch. The owner's
    /// standing rule is that a setting never hides data: the table keeps every column it had.
    ///
    /// The choice is stored in Settings (`stock.view`), so it survives a restart; the default is the
    /// table, because that is what every existing user already knows.
    /// </summary>
    public bool ShowAsBoxes
    {
        get => _showAsBoxes;
        set
        {
            if (value == _showAsBoxes) return;

            // Only a freshly confirmed active owner may overwrite the durable preference. Other
            // roles get this session's Cards/List choice without writing or changing Settings.
            // A stale owner object is not enough: refuse the toggle instead of silently failing
            // to save, and leave the previous view in place.
            if (_user.IsOwner)
            {
                if (!_services.Auth.CheckStaffAccess(_user).Ok)
                {
                    SetStatus("Current owner access could not be confirmed. The Cards/List choice was not changed.", true);
                    return;
                }
                var saved = _services.Settings.Set("stock.view", value ? "boxes" : "list", _user);
                if (!saved.Ok)
                {
                    SetStatus("The owner's Cards/List choice was not saved: " + (saved.Error ?? "try again."), true);
                    return;
                }
            }

            if (SetProperty(ref _showAsBoxes, value)) OnPropertyChanged(nameof(ShowAsList));
        }
    }

    /// <summary>The other half of the choice, for a two-button switch in XAML.</summary>
    public bool ShowAsList => !_showAsBoxes;

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Generic
    {
        get => _generic;
        set
        {
            if (!SetProperty(ref _generic, value))
            {
                return;
            }

            if (_fillingLink)
            {
                return;
            }

            // Retyping away from the picked spelling silently unlinks; Core drops the stale
            // link on save as well, so the text can never disagree with its link.
            if (_formulaLinkId is not null && !LinkTextMatches(SelectedFormula?.Name, value))
            {
                _formulaLinkId = null;
                SelectedFormula = null;
                UpdateFormulaHint();
            }
        }
    }

    public string Brand
    {
        get => _brand;
        set
        {
            if (!SetProperty(ref _brand, value))
            {
                return;
            }

            if (_fillingLink)
            {
                return;
            }

            if (_brandLinkId is not null && !LinkTextMatches(SelectedBrand?.Name, value))
            {
                _brandLinkId = null;
                SelectedBrand = null;
                UpdateBrandHint();
            }
        }
    }

    public string Barcode
    {
        get => _barcode;
        set => SetProperty(ref _barcode, value);
    }

    public string RackNo
    {
        get => _rackNo;
        set => SetProperty(ref _rackNo, value);
    }

    public string Room
    {
        get => _room;
        set => SetProperty(ref _room, value);
    }

    /// <summary>Point G: on by default, like a medicine; off for an item that has no expiry.</summary>
    public bool TrackExpiry
    {
        get => _trackExpiry;
        set => SetProperty(ref _trackExpiry, value);
    }

    /// <summary>Only product-master marked lines earn Doctor points; this is separate from buyer loyalty.</summary>
    public bool IsPrescription
    {
        get => _isPrescription;
        set => SetProperty(ref _isPrescription, value);
    }

    /// <summary>Optional descriptive pack/variant text; never a stock quantity or conversion.</summary>
    public string PackSizeLabel
    {
        get => _packSizeLabel;
        set => SetProperty(ref _packSizeLabel, value);
    }

    public string BaseUnit
    {
        get => _baseUnit;
        set => SetProperty(ref _baseUnit, value);
    }

    public string StrengthText
    {
        get => _strengthText;
        set => SetProperty(ref _strengthText, value);
    }

    public string StrengthUnit
    {
        get => _strengthUnit;
        set => SetProperty(ref _strengthUnit, value);
    }

    /// <summary>Optional exact strength filter, e.g. 50 ml; it does not change stock quantities.</summary>
    public string StrengthFilter
    {
        get => _strengthFilter;
        set
        {
            if (SetProperty(ref _strengthFilter, value))
            {
                Load();
            }
        }
    }

    public string FilterText
    {
        get
        {
            var parts = new List<string>();
            if (_categoryFilter is int categoryId)
            {
                parts.Add("category: " + (Categories.FirstOrDefault(row => row.Id == categoryId)?.Name ?? categoryId.ToString()));
            }
            if (_companyFilter is int companyId)
            {
                parts.Add("company: " + (Companies.FirstOrDefault(row => row.Id == companyId)?.Name ?? companyId.ToString()));
            }
            if (_supplierFilter is int supplierId)
            {
                parts.Add("supplier: " + (SupplierFilterOptions.FirstOrDefault(row => row.SupplierId == supplierId)?.Name ?? supplierId.ToString()));
            }
            if (_lowStockOnly)
            {
                parts.Add("low stock");
            }
            if (_productFilter != ProductCatalogFilter.AllProducts)
            {
                parts.Add(SelectedProductFilter);
            }
            if (!string.IsNullOrWhiteSpace(_strengthFilter))
            {
                parts.Add("strength: " + _strengthFilter);
            }
            var mode = _productFilter == ProductCatalogFilter.ClosedProducts ? "All closed medicines" : "All active medicines";
            return parts.Count == 0 ? mode : "Filtered — " + string.Join(" · ", parts);
        }
    }

    public bool HasFilter => _categoryFilter.HasValue || _companyFilter.HasValue || _supplierFilter.HasValue
        || _lowStockOnly || _productFilter != ProductCatalogFilter.AllProducts || !string.IsNullOrWhiteSpace(_strengthFilter);

    public string BoxStripsText
    {
        get => _boxStripsText;
        set => SetProperty(ref _boxStripsText, value);
    }

    public string StripTabletsText
    {
        get => _stripTabletsText;
        set => SetProperty(ref _stripTabletsText, value);
    }

    public string CostText
    {
        get => _costText;
        set => SetProperty(ref _costText, value);
    }

    public string RetailText
    {
        get => _retailText;
        set => SetProperty(ref _retailText, value);
    }

    public string VipText
    {
        get => _vipText;
        set => SetProperty(ref _vipText, value);
    }

    public string DoctorText
    {
        get => _doctorText;
        set => SetProperty(ref _doctorText, value);
    }

    public string ReorderText
    {
        get => _reorderText;
        set => SetProperty(ref _reorderText, value);
    }

    /// <summary>
    /// The grid filter used by the shell header. This is deliberately separate from SelectedCategory,
    /// which belongs to the product editor and must never change when the list is filtered.
    /// </summary>
    public int? CategoryFilterId => _categoryFilter;

    public Category? SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    public Company? SelectedCompany
    {
        get => _selectedCompany;
        set => SetProperty(ref _selectedCompany, value);
    }

    public string NewCategoryName
    {
        get => _newCategoryName;
        set => SetProperty(ref _newCategoryName, value);
    }

    public string NewCompanyName
    {
        get => _newCompanyName;
        set => SetProperty(ref _newCompanyName, value);
    }

    public GenericFormula? SelectedFormula
    {
        get => _selectedFormula;
        set
        {
            if (!SetProperty(ref _selectedFormula, value))
            {
                return;
            }

            if (value is null)
            {
                _formulaLinkId = null;
                return;
            }

            // An explicit pick links and fills the canonical spelling. Typing never links.
            _formulaLinkId = value.Id;
            _unlinkFormula = false;
            _fillingLink = true;
            Generic = value.Name;
            _fillingLink = false;
            UpdateFormulaHint();
        }
    }

    public BrandDefinition? SelectedBrand
    {
        get => _selectedBrand;
        set
        {
            if (!SetProperty(ref _selectedBrand, value))
            {
                return;
            }

            if (value is null)
            {
                _brandLinkId = null;
                return;
            }

            _brandLinkId = value.Id;
            _unlinkBrand = false;
            _fillingLink = true;
            Brand = value.Name;
            _fillingLink = false;
            UpdateBrandHint();
        }
    }

    public string NewFormulaName
    {
        get => _newFormulaName;
        set => SetProperty(ref _newFormulaName, value);
    }

    public string NewBrandName
    {
        get => _newBrandName;
        set => SetProperty(ref _newBrandName, value);
    }

    public string FormulaLinkHint
    {
        get => _formulaLinkHint;
        private set => SetProperty(ref _formulaLinkHint, value);
    }

    public string BrandLinkHint
    {
        get => _brandLinkHint;
        private set => SetProperty(ref _brandLinkHint, value);
    }

    public Supplier? SelectedPreferredSupplier
    {
        get => _selectedPreferredSupplier;
        set
        {
            if (!SetProperty(ref _selectedPreferredSupplier, value))
            {
                return;
            }

            _preferredSupplierId = value?.Id;
            if (value is not null)
            {
                _clearPreferredSupplier = false;
            }

            UpdatePreferredHint();
        }
    }

    public string PreferredSupplierHint
    {
        get => _preferredSupplierHint;
        private set => SetProperty(ref _preferredSupplierHint, value);
    }

    public ProductSupplierOption? SelectedSupplierFilter
    {
        get => SupplierFilterOptions.FirstOrDefault(option => option.SupplierId == _supplierFilter);
        set => ApplyFilter(supplierId: value?.SupplierId);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    /// <summary>The "did you mean" sentence under the search box (F-50); empty for an exact search.</summary>
    public string SearchNote
    {
        get => _searchNote;
        private set => SetProperty(ref _searchNote, value);
    }

    /// <summary>True while the grid below is a typo suggestion rather than a result.</summary>
    public bool IsSearchGuessing
    {
        get => _isSearchGuessing;
        private set => SetProperty(ref _isSearchGuessing, value);
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        private set => SetProperty(ref _isStatusError, value);
    }

    private void LoadLookups()
    {
        var selectedTags = CategoryTagOptions.Where(row => row.IsSelected).Select(row => row.Id).ToHashSet();
        var categories = _services.Products.GetCategories();
        Categories.Clear();
        if (categories.Ok && categories.Value is not null)
        {
            foreach (var category in categories.Value)
            {
                Categories.Add(category);
            }
        }

        // A category put away in the management window cannot remain an invisible active filter.
        // Clear it here as well as in the header, so "All categories" never hides an old category id.
        if (_categoryFilter is not null && Categories.All(row => row.Id != _categoryFilter))
        {
            _categoryFilter = null;
            OnPropertyChanged(nameof(CategoryFilterId));
            OnPropertyChanged(nameof(HasFilter));
        }

        CategoryTagOptions.Clear();
        foreach (var category in Categories)
        {
            CategoryTagOptions.Add(new CategoryTagOption(category.Id, category.Name, selectedTags.Contains(category.Id)));
        }

        var companies = _services.Products.GetCompanies();
        Companies.Clear();
        if (companies.Ok && companies.Value is not null)
        {
            foreach (var company in companies.Value)
            {
                Companies.Add(company);
            }
        }

        var formulaId = _formulaLinkId;
        var formulas = _services.Products.GetFormulas();
        Formulas.Clear();
        if (formulas.Ok && formulas.Value is not null)
        {
            foreach (var formula in formulas.Value)
            {
                Formulas.Add(formula);
            }
        }

        var brandId = _brandLinkId;
        var brands = _services.Products.GetBrands();
        Brands.Clear();
        if (brands.Ok && brands.Value is not null)
        {
            foreach (var brand in brands.Value)
            {
                Brands.Add(brand);
            }
        }

        // A row just put away can no longer be linked by this form; Core already unlinked it.
        SelectedFormula = Formulas.FirstOrDefault(c => c.Id == formulaId);
        SelectedBrand = Brands.FirstOrDefault(c => c.Id == brandId);
        if (SelectedFormula is null)
        {
            _formulaLinkId = null;
            _unlinkFormula = false;
        }

        if (SelectedBrand is null)
        {
            _brandLinkId = null;
            _unlinkBrand = false;
        }

        UpdateFormulaHint();
        UpdateBrandHint();

        var preferredId = _preferredSupplierId;
        var suppliers = _services.Partners.GetSuppliers(_user);
        Suppliers.Clear();
        if (suppliers.Ok && suppliers.Value is not null)
        {
            foreach (var supplier in suppliers.Value)
            {
                Suppliers.Add(supplier);
            }
        }

        SelectedPreferredSupplier = Suppliers.FirstOrDefault(row => row.Id == preferredId);
        if (SelectedPreferredSupplier is null)
        {
            _preferredSupplierId = null;
        }

        var options = _services.Products.GetProductSupplierOptions();
        SupplierFilterOptions.Clear();
        if (options.Ok && options.Value is not null)
        {
            foreach (var option in options.Value)
            {
                SupplierFilterOptions.Add(option);
            }
        }

        OnPropertyChanged(nameof(SelectedSupplierFilter));
        UpdatePreferredHint();

        var units = _services.Products.GetUnits();
        BaseUnits.Clear();
        if (units.Ok && units.Value is not null)
        {
            foreach (var unit in units.Value)
            {
                BaseUnits.Add(unit.Name);
            }
        }
        if (BaseUnits.Count > 0 && !BaseUnits.Contains(BaseUnit))
        {
            BaseUnit = BaseUnits[0];
        }
        if (BaseUnits.Count > 0 && !BaseUnits.Contains(StrengthUnit))
        {
            StrengthUnit = BaseUnits.Contains("ml") ? "ml" : BaseUnits[0];
        }
        OnPropertyChanged(nameof(FilterText));
    }

    private void ToggleClosedProducts()
    {
        SelectedProductFilter = _productFilter == ProductCatalogFilter.ClosedProducts
            ? "All Products"
            : "Closed Products";
    }

    private void Load()
    {
        _lastProductLoadSucceeded = false;
        var selectedId = SelectedProduct?.Id;
        // F-50: exact first; when nothing matches, the closest medicines with a sentence saying so.
        // The directory adds only the independent Stock filter and the owner-selected ordering;
        // counter and Purchase searches retain their original active-only path.
        var result = _services.Products.CatalogDirectory(_user, SearchText, _categoryFilter, _companyFilter,
            _lowStockOnly, _strengthFilter, _supplierFilter, _productFilter, _sortField, _sortDirection);

        if (!result.Ok || result.Value is null)
        {
            Items.Clear();
            _selectedProduct = null;
            OnPropertyChanged(nameof(SelectedProduct));
            OnPropertyChanged(nameof(EmptyHint));
            SetStatus(result.Error ?? "The product list could not be loaded.", true);
            return;
        }

        _lastProductLoadSucceeded = true;
        Items.Clear();

        Product? selected = null;
        foreach (var product in result.Value.Items)
        {
            product.PhotoPath = ResolvePhotoPath(product);
            Items.Add(product);
            if (selectedId == product.Id) selected = product;
        }
        // A filter or sort may hide the old row. Do not leave that stale object selected merely
        // because Items.Clear() cannot clear the view-model property by itself.
        SelectedProduct = selected;

        OnPropertyChanged(nameof(FilterText));
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(EmptyHint));
        SearchNote = result.Value.IsFuzzy ? result.Value.NoteLabel : string.Empty;
        IsSearchGuessing = result.Value.IsFuzzy;

        SetStatus(result.Value.SummaryLabel, result.Value.IsEmpty && !result.Value.IsFuzzy);
    }

    private void BeginNewProduct() => BeginNewProduct(null, false);

    /// <summary>Open the normal product editor for a separate, durable product save in Purchase.</summary>
    public void ShowNewProductForPurchase(Action<int> productCreatedCallback)
    {
        if (productCreatedCallback is null) throw new ArgumentNullException(nameof(productCreatedCallback));
        BeginNewProduct(productCreatedCallback, closeAfterProductCreated: true);
    }

    private void BeginNewProduct(Action<int>? productCreatedCallback, bool closeAfterProductCreated)
    {
        _productCreatedCallback = null;
        _closeEditorAfterProductCreated = false;
        if (!_recordSave.Ready || !_quickCatalogSave.Ready)
        {
            SetStatus("Verify the previous product save before reopening this page. Do not repeat the save.", true);
            return;
        }
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can edit products.", true);
            return;
        }

        var access = _services.Products.CheckEditorAccess(_user);
        if (!access.Ok) { InvalidateEditor(access.Error ?? "Current product access is required."); return; }
        LoadLookups();
        NewProduct();
        _productCreatedCallback = productCreatedCallback;
        _closeEditorAfterProductCreated = closeAfterProductCreated;
        ProductEditorDoor.Show(this);
    }

    private EditVersion? _editVersion;

    /// <summary>Portion 3: durable identity of the create attempt this fresh editor represents.</summary>
    private string _operationId = Guid.NewGuid().ToString("N");

    private void BeginEditProduct() => BeginEditProduct(openLocations: false);

    private void BeginEditProduct(bool openLocations)
    {
        _productCreatedCallback = null;
        _closeEditorAfterProductCreated = false;
        if (!_recordSave.Ready || !_quickCatalogSave.Ready)
        {
            SetStatus("Verify the previous product save before reopening this page. Do not repeat the save.", true);
            return;
        }
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can edit products.", true);
            return;
        }

        var product = SelectedProduct;
        if (product is null)
        {
            SetStatus("Select a medicine first, then choose Edit product.", true);
            return;
        }

        var access = _services.Products.CheckEditorAccess(_user, product.Id);
        if (!access.Ok) { InvalidateEditor(access.Error ?? "Current product editor access is required."); return; }
        _editorAccessLost = false;
        OnPropertyChanged(nameof(CanSaveEditor));
        LoadLookups();

        // Search rows carry display text but not CategoryTagIds. Fetch the complete record before
        // editing; otherwise an ordinary save would silently replace its existing tags with none.
        var full = _services.Products.LoadEditForm(_user, product.Id);
        if (!full.Ok || full.Value is null || (!full.Value.Record.Active && !_user.IsOwner))
        {
            InvalidateEditor(full.Error ?? "That medicine could not be read. Refresh and try again.");
            return;
        }
        if (full.Value.Record.Active && !full.Value.Record.CostKnown)
        {
            InvalidateEditor("View Purchase Cost permission and the main financial visibility switch are required to edit stored cost. No values were changed.");
            return;
        }

        LoadForm(full.Value.Record);
        _editVersion = full.Value.Version;
        Editor.LoadPrepared(full.Value.Record.Id, full.Value.Extra);
        if (!Editor.LoadedSuccessfully)
        {
            InvalidateEditor("Extra fields could not be loaded. Reopen the product editor.");
            return;
        }
        if (!RefreshEditorAccess()) return;
        ProductEditorDoor.Show(this, openLocations);
    }

    private void NewProduct(bool loadFields = true)
    {
        _productCreatedCallback = null;
        _closeEditorAfterProductCreated = false;
        _editorAccessLost = !loadFields;
        _editingId = null;
        _editingProduct = null;
        OnPropertyChanged(nameof(CanEditCurrentProduct));
        OnPropertyChanged(nameof(CanSaveEditor));
        OnPropertyChanged(nameof(CanToggleClosed));
        OnPropertyChanged(nameof(CloseProductButtonText));
        NotifyLocationAccess();
        _operationId = Guid.NewGuid().ToString("N");
        _editVersion = null;
        _selectedProduct = null;
        OnPropertyChanged(nameof(SelectedProduct));
        if (loadFields) Editor.LoadNew();
        else Editor.Load(0);
        LoadLocationEditor(loadFields ? 0 : null);

        Name = string.Empty;
        Generic = string.Empty;
        Brand = string.Empty;
        Barcode = string.Empty;
        RackNo = string.Empty;
        Room = string.Empty;
        TrackExpiry = true;
        IsPrescription = false;
        PackSizeLabel = string.Empty;
        BaseUnit = BaseUnits.Contains("tablet") ? "tablet" : BaseUnits.FirstOrDefault() ?? "tablet";
        StrengthText = string.Empty;
        StrengthUnit = BaseUnits.Contains("ml") ? "ml" : BaseUnits.FirstOrDefault() ?? "ml";
        foreach (var option in CategoryTagOptions)
        {
            option.IsSelected = false;
        }
        BoxStripsText = "0";
        StripTabletsText = "0";
        CostText = "0";
        RetailText = "0";
        VipText = "0";
        DoctorText = "0";
        ReorderText = "0";
        SelectedCategory = Categories.FirstOrDefault();
        SelectedCompany = Companies.FirstOrDefault();
        _formulaLinkId = null;
        _brandLinkId = null;
        _unlinkFormula = false;
        _unlinkBrand = false;
        SelectedFormula = null;
        SelectedBrand = null;
        UpdateFormulaHint();
        UpdateBrandHint();
        _preferredSupplierId = null;
        _clearPreferredSupplier = false;
        _supplierHistoryText = string.Empty;
        SelectedPreferredSupplier = null;
        UpdatePreferredHint();

        OnPropertyChanged(nameof(HeaderText));
        SetStatus("New product — fill the name and rates.", false);
    }

    private void LoadForm(Product product)
    {
        _editingId = product.Id;
        _editingProduct = product;
        OnPropertyChanged(nameof(CanEditCurrentProduct));
        OnPropertyChanged(nameof(CanSaveEditor));
        OnPropertyChanged(nameof(CanToggleClosed));
        OnPropertyChanged(nameof(CloseProductButtonText));
        NotifyLocationAccess();

        _formulaLinkId = null;
        _brandLinkId = null;
        _unlinkFormula = false;
        _unlinkBrand = false;
        _preferredSupplierId = null;
        _clearPreferredSupplier = false;
        _supplierHistoryText = string.Empty;
        Name = product.Name;
        Generic = product.Generic ?? string.Empty;
        Brand = product.Brand ?? string.Empty;
        Barcode = product.Barcode ?? string.Empty;
        RackNo = product.RackNo ?? string.Empty;
        Room = product.Room ?? string.Empty;
        TrackExpiry = product.TrackExpiry;
        IsPrescription = product.IsPrescription;
        PackSizeLabel = product.PackSizeLabel ?? string.Empty;
        BaseUnit = product.BaseUnit;
        StrengthText = product.StrengthValue > 0 ? Qty.Edit(product.StrengthValue) : string.Empty;
        StrengthUnit = string.IsNullOrWhiteSpace(product.StrengthUnit)
            ? (BaseUnits.Contains("ml") ? "ml" : BaseUnits.FirstOrDefault() ?? "ml")
            : product.StrengthUnit;
        foreach (var option in CategoryTagOptions)
        {
            option.IsSelected = product.CategoryTagIds.Contains(option.Id);
        }
        BoxStripsText = product.BoxStrips.ToString();
        StripTabletsText = product.StripTablets.ToString();
        CostText = Money.Edit(product.CostPaisa);
        RetailText = Money.Edit(product.RetailPaisa);
        VipText = Money.Edit(product.VipPaisa);
        DoctorText = Money.Edit(product.DoctorPaisa);
        ReorderText = product.ReorderLevel.ToString("0.##");

        SelectedCategory = Categories.FirstOrDefault(c => c.Id == product.CategoryId);
        SelectedCompany = Companies.FirstOrDefault(c => c.Id == product.CompanyId);
        SelectedFormula = Formulas.FirstOrDefault(c => c.Id == product.GenericFormulaId);
        SelectedBrand = Brands.FirstOrDefault(c => c.Id == product.BrandId);
        // The setters above skip unchanged selections, so re-sync the saved link by hand.
        _formulaLinkId = SelectedFormula?.Id;
        _brandLinkId = SelectedBrand?.Id;
        _unlinkFormula = false;
        _unlinkBrand = false;
        UpdateFormulaHint();
        UpdateBrandHint();
        SelectedPreferredSupplier = Suppliers.FirstOrDefault(row => row.Id == product.PreferredSupplierId);
        _preferredSupplierId = SelectedPreferredSupplier?.Id;
        _clearPreferredSupplier = false;
        LoadSupplierHistory(product.Id);
        UpdatePreferredHint();
        LoadLocationEditor(product.Id);

        OnPropertyChanged(nameof(HeaderText));
        SetStatus($"Editing {product.Name}.", false);
    }

    private void Save()
    {
        if (!RefreshEditorAccess()) return;
        if (!CanEditCurrentProduct)
        {
            SetStatus("This product is closed. Use Open Product before editing its fields or locations.", true);
            return;
        }
        if (!_quickCatalogSave.Ready)
        {
            SetStatus("Verify the previous quick catalog creation before reopening this page. Do not repeat the save.", true);
            return;
        }
        if (!_recordSave.TryBegin())
        {
            SetStatus("Verify the previous product save before reopening this page. Do not repeat the save.", true);
            return;
        }
        var writeStarted = false;
        try
        {
            if (!Money.TryParse(CostText, out var cost) || !Money.TryParse(RetailText, out var retail)
                || !Money.TryParse(VipText, out var vip) || !Money.TryParse(DoctorText, out var doctor))
            {
                SetStatus("Rates must be numbers in rupees (for example 245.50).", true);
                return;
            }

            if (!int.TryParse(BoxStripsText, out var boxStrips) || !int.TryParse(StripTabletsText, out var stripTablets))
            {
                SetStatus("The pack formula must be whole numbers.", true);
                return;
            }

            if (!double.TryParse(ReorderText, out var reorder))
            {
                reorder = 0;
            }

            if (!Qty.TryParse(StrengthText, out var strength) || !double.IsFinite(strength) || strength < 0)
            {
                SetStatus("Strength must be a number of zero or more, for example 50 with unit ml.", true);
                return;
            }
            if (strength > 0 && string.IsNullOrWhiteSpace(StrengthUnit))
            {
                SetStatus("Choose a managed unit for the strength.", true);
                return;
            }

            if (!TryBuildLocationInputs(out var locationInputs)) return;

            var patch = new ProductPatch
            {
                Locations = locationInputs,
                Name = Name,
                Generic = Generic,
                Brand = Brand,
                Barcode = Barcode,
                CategoryId = SelectedCategory?.Id,
                CategoryTagIds = CategoryTagOptions.Where(option => option.IsSelected && option.Id != SelectedCategory?.Id)
                    .Select(option => option.Id).Distinct().ToList(),
                CompanyId = SelectedCompany?.Id,
                GenericFormulaId = _formulaLinkId,
                BrandId = _brandLinkId,
                ClearGenericFormula = _unlinkFormula,
                ClearBrand = _unlinkBrand,
                PreferredSupplierId = _preferredSupplierId,
                ClearPreferredSupplier = _clearPreferredSupplier,
                RackNo = RackNo,
                Room = Room,
                PackSizeLabel = PackSizeLabel,
                BaseUnit = BaseUnit,
                StrengthValue = strength,
                StrengthUnit = strength > 0 ? StrengthUnit : string.Empty,
                BoxStrips = boxStrips,
                StripTablets = stripTablets,
                CostPaisa = Money.ToPaisa(cost),
                RetailPaisa = Money.ToPaisa(retail),
                VipPaisa = Money.ToPaisa(vip),
                DoctorPaisa = Money.ToPaisa(doctor),
                ReorderLevel = reorder,
                TrackExpiry = TrackExpiry,
                IsPrescription = IsPrescription
            };

            if (!Editor.LoadedSuccessfully)
            {
                SetStatus("Extra fields could not be loaded. Reopen the editor before saving.", true);
                return;
            }
            // Warn-once (v0.70.0, owner's word): the necessary fields are named, and saving anyway
            // stays one press. This asks on every Save press - never more than once per press.
            var missing = _services.Products.MissingRequiredLabels(patch);
            if (missing.Count > 0)
            {
                var answer = MessageBox.Show(
                    "These are marked necessary in Settings, Fields: " + string.Join(", ", missing)
                    + ".\n\nSave anyway?",
                    AppDisplayName, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes)
                {
                    SetStatus("Not saved - fill the necessary fields, or press Save and choose Save anyway.", false);
                    return;
                }
            }

            if (!RefreshEditorAccess()) return;
            var answers = Editor.AnswerValues();
            var isNew = _editingId is null;
            if (isNew && _productCreatedCallback is not null)
            {
                // Purchase's inline product door must warn before a duplicate is committed. The
                // purchase line lives in another view model, so declining here changes nothing there.
                var similar = _services.Products.PreviewSameNameWarnings(Name);
                if (similar.Count > 0)
                {
                    var duplicateAnswer = MessageBox.Show(
                        "A similar product name already exists:\n" + string.Join("\n", similar)
                        + "\n\nCreate this as a separate product anyway?",
                        AppDisplayName, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                    if (duplicateAnswer != MessageBoxResult.Yes)
                    {
                        SetStatus("Not saved - choose an existing product or confirm that this is a separate variant. The purchase line was not changed.", false);
                        return;
                    }
                }
            }
            IReadOnlyList<string> saveWarnings = Array.Empty<string>();
            if (isNew)
            {
                writeStarted = true;
                // Portion 3: this editor holds one durable identity for the create in progress.
                var created = _services.Products.Create(_user, patch, answers, Editor.StagedPhotoForSave(), _operationId);
                saveWarnings = created.Warnings;
                if (!created.Ok || created.Value <= 0)
                {
                    if (!created.Ok) _recordSave.ObserveFailure(created);
                    else _recordSave.ObserveException(); // Malformed success is not a safe retry.
                    if (!RefreshEditorAccess()) return;
                    SetStatus(created.Error ?? "The product could not be saved.", true);
                    return;
                }
                _recordSave.AcknowledgeCommit();
                _editingId = created.Value;
                _editingProduct = new Product { Id = created.Value, Active = true };
                OnPropertyChanged(nameof(CanEditCurrentProduct));
                OnPropertyChanged(nameof(CanSaveEditor));
                OnPropertyChanged(nameof(CanToggleClosed));
                OnPropertyChanged(nameof(CloseProductButtonText));
                NotifyLocationAccess();
                // The committed ID is pinned before attempting any UI refresh. Purchase's inline
                // door returns only after this separate product save has committed.
                var createdProductId = created.Value;
                var productCreatedCallback = _productCreatedCallback;
                _productCreatedCallback = null;
                try
                {
                    productCreatedCallback?.Invoke(createdProductId);
                }
                catch (Exception exception)
                {
                    // A callback/UI failure must never turn a committed product into a retryable
                    // create or erase the purchase line that is waiting for this product.
                    _services.Log.Error("Product was saved but the purchase handoff did not finish.", exception);
                    SetStatus("SAVED. The product was created; verify the purchase line before trying again.", true);
                }
                finally
                {
                    if (_closeEditorAfterProductCreated)
                    {
                        _closeEditorAfterProductCreated = false;
                        EditorSaved?.Invoke();
                    }
                }
                // The committed ID is pinned before attempting any UI refresh.
            }
            else
            {
                writeStarted = true;
                var updated = _services.Products.Update(_user, _editingId!.Value, patch, answers, _editVersion);
                if (!updated.Ok)
                {
                    _recordSave.ObserveFailure(updated);
                    if (!RefreshEditorAccess()) return;
                    SetStatus(updated.Error ?? "The product could not be saved.", true);
                    return;
                }
                _recordSave.AcknowledgeCommit();
            }

            try
            {
                Editor.Load(_editingId!.Value);
                LoadLocationEditor(_editingId.Value);
                OnPropertyChanged(nameof(HeaderText));
                Load();
                if (!RefreshEditorAccess())
                {
                    SetStatus("SAVED. Product changes were stored, but current editor access changed. Close, refresh and reopen; do not repeat the save.", true);
                    return;
                }
                var warningText = saveWarnings.Count > 0 ? " ⚠ " + string.Join(" ", saveWarnings) : string.Empty;
                if (!Editor.LoadedSuccessfully || !_lastProductLoadSucceeded || !_locationEditorLoaded)
                {
                    InvalidateEditor("SAVED. Product, extra fields and location changes were stored, but the editor could not fully refresh. Do not repeat the save; close, refresh and reopen.");
                    return;
                }
                SetStatus("Product, extra fields and locations saved." + warningText, saveWarnings.Count > 0);
                _recordSave.CompleteReset();
            }
            catch (Exception exception)
            {
                _services.Log.Error("Product was saved but its editor could not refresh.", exception);
                InvalidateEditor("SAVED. Product changes were stored, but could not refresh. Do not repeat the save; close, refresh and reopen.");
            }
        }
        catch (Exception exception)
        {
            _recordSave.ObserveException();
            _services.Log.Error("Product save did not finish its UI flow.", exception);
            SetStatus(_recordSave.WasAcknowledged
                ? "SAVED. Product changes were stored, but the editor did not finish. Verify the record before reopening this page; do not repeat the save."
                : "Product save outcome is unconfirmed. Verify records and gallery before reopening this page; do not repeat the save.", true);
        }
        finally
        {
            if (!writeStarted && _recordSave.InFlight) _recordSave.CancelBeforeWrite();
        }
    }

    /// <summary>Modal access checks; after denial discard edits and require explicit reopen.</summary>
    public bool RefreshEditorAccess()
    {
        if (_editorAccessLost) return false;
        var access = _services.Products.CheckEditorAccess(_user, _editingId);
        if (access.Ok)
        {
            // A closed row is readable only for the owner's deliberate Open Product action. Keep
            // the form's save/location state aligned with the stored row instead of trusting a
            // stale Active value after another window changed it.
            if (_editingId is int id && _editingProduct is not null)
            {
                var current = _services.Products.Get(_user, id);
                if (current.Ok && current.Value is not null && current.Value.Active != _editingProduct.Active)
                {
                    _editingProduct = current.Value;
                    OnPropertyChanged(nameof(CanEditCurrentProduct));
                    OnPropertyChanged(nameof(CanSaveEditor));
                    OnPropertyChanged(nameof(CanToggleClosed));
                    OnPropertyChanged(nameof(CloseProductButtonText));
                    NotifyLocationAccess();
                }
            }
            return true;
        }
        InvalidateEditor(access.Error ?? "Current product editor access is required. Close, refresh and reopen.");
        return false;
    }

    private void InvalidateEditor(string error)
    {
        NewProduct(loadFields: false);
        CostText = RetailText = VipText = DoctorText = string.Empty;
        BaseUnit = StrengthUnit = string.Empty;
        SelectedCategory = null;
        SelectedCompany = null;
        Categories.Clear();
        Companies.Clear();
        Formulas.Clear();
        Brands.Clear();
        Suppliers.Clear();
        SupplierFilterOptions.Clear();
        CategoryTagOptions.Clear();
        BaseUnits.Clear();
        NewCategoryName = NewCompanyName = NewFormulaName = NewBrandName = string.Empty;
        SearchNote = string.Empty;
        IsSearchGuessing = false;
        Items.Clear();
        _lastProductLoadSucceeded = false;
        OnPropertyChanged(nameof(EmptyHint));
        SetStatus(error + " Unsaved editor values were discarded; close, refresh and reopen before another action.", true);
    }

    public void ApplyFilter(
        int? categoryId = null,
        int? companyId = null,
        bool lowStockOnly = false,
        string? strength = null,
        int? supplierId = null)
    {
        _categoryFilter = categoryId is > 0 ? categoryId : null;
        _companyFilter = companyId is > 0 ? companyId : null;
        _supplierFilter = supplierId is > 0 ? supplierId : null;
        _lowStockOnly = lowStockOnly;
        _strengthFilter = (strength ?? string.Empty).Trim();
        _searchText = string.Empty;
        EndAlertVisit();
        OnPropertyChanged(nameof(CategoryFilterId));
        OnPropertyChanged(nameof(SelectedSupplierFilter));
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(FilterText));
        OnPropertyChanged(nameof(HasFilter));
        Load();
    }

    /// <summary>
    /// Any other way into this page - the menu, a category link, a search - is not an alert visit,
    /// so the "Back to alert" bar goes away and a later alert visit can hang its own way back.
    /// </summary>
    private void EndAlertVisit()
    {
        if (_backToAlerts is null)
        {
            return;
        }

        _backToAlerts = null;
        OnPropertyChanged(nameof(ShowBackToAlerts));
    }

    private void ClearFilter()
    {
        _productFilter = ProductCatalogFilter.AllProducts;
        _showClosedProducts = false;
        OnPropertyChanged(nameof(SelectedProductFilter));
        OnPropertyChanged(nameof(ShowClosedProducts));
        OnPropertyChanged(nameof(ClosedProductsButtonText));
        OnPropertyChanged(nameof(ListModeLabel));
        ApplyFilter();
    }

    /// <summary>
    /// Point 2, first correction: opens the medicines an alert stands for - five shelves running
    /// out, several batches nearing expiry - **all of them**, in the alert's own order (worst
    /// first), with the worst one selected and scrolled to. The earlier door opened one medicine
    /// and left the rest of the group invisible; the owner rejected that.
    ///
    /// The filters are cleared first, so an old search or category can never hide the group. A
    /// medicine that is no longer in the active list is left out and counted in the sentence -
    /// never silently claimed as shown. Nothing here writes to a product or a stock number.
    /// </summary>
    public void FocusProductGroup(IReadOnlyList<int> productIds, Action backToAlerts)
    {
        // ApplyFilter is also an ordinary door (it clears the alert visit), so the visit is marked
        // after the list has been rebuilt, not before it. Clear the independent directory filter too,
        // otherwise a previous Closed Products/Near Expiry choice can hide the requested alert rows.
        ClearFilter();

        _backToAlerts = backToAlerts;
        OnPropertyChanged(nameof(ShowBackToAlerts));

        var wanted = productIds.Where(id => id > 0).Distinct().ToList();
        var found = wanted.Select(id => Items.FirstOrDefault(product => product.Id == id))
                          .Where(product => product is not null)
                          .Select(product => product!)
                          .ToList();

        if (found.Count == 0)
        {
            SetStatus("The medicines named by the alert are not in the active list now - they may have been changed or put away. Use Clear filter to widen the list.", true);
            return;
        }

        // The whole group moves to the top, in the alert's own order (worst first), so the owner
        // sees all of them at once - the earlier door showed one row and left the rest out of sight.
        // Nothing is removed: the rest of the list stays below and Clear filter restores its order.
        var rank = 0;
        foreach (var product in found)
        {
            var index = Items.IndexOf(product);
            if (index > rank)
            {
                Items.Move(index, rank);
            }

            rank++;
        }

        SelectedProduct = found[0];

        var missing = wanted.Count - found.Count;
        SetStatus(
            found.Count == 1
                ? "Showing the medicine named by the alert. \"Back to alert\" at the top returns to the board."
                : "Showing the " + found.Count + " medicines named by this alert, worst first - they are at the top, and the worst one is selected."
                  + (missing > 0 ? " " + missing + " of them are no longer in the active list." : string.Empty)
                  + " \"Back to alert\" at the top returns to the board.",
            false);
    }

    /// <summary>True while this page was opened from the alert board (Point 2).</summary>
    public bool ShowBackToAlerts => _backToAlerts is not null;

    private void BackToAlerts()
    {
        var back = _backToAlerts;
        _backToAlerts = null;
        OnPropertyChanged(nameof(ShowBackToAlerts));
        back?.Invoke();
    }

    private void ManageUnits()
    {
        var access = _services.Products.CheckCatalogAccess(_user);
        if (!access.Ok) { InvalidateEditor(access.Error ?? "Current Products access is required."); return; }
        var selected = BaseUnit;
        UnitWindowDoor.Show(_services, _user);
        if (_editorAccessLost) return;
        access = _services.Products.CheckCatalogAccess(_user);
        if (!access.Ok) { InvalidateEditor(access.Error ?? "Current Products access is required."); return; }
        if (_editingId is not null && !RefreshEditorAccess()) return;
        LoadLookups();
        BaseUnit = BaseUnits.Contains(selected) ? selected : BaseUnits.FirstOrDefault() ?? selected;
        Load();
        SetStatus("Managed units refreshed; stock quantities were not changed.", false);
    }

    private void OpenProductPhoto(int productId)
    {
        var product = Items.FirstOrDefault(row => row.Id == productId);
        if (product is null)
        {
            SetStatus("That medicine is no longer in the filtered list. Refresh and try again.", true);
            return;
        }
        PhotoWindow.Show(_services, _user, PhotoEntity.Product, product.Id, product.Name);
        Load();
    }

    private void ManageCatalog()
    {
        var access = _services.Products.CheckCatalogAccess(_user);
        if (!access.Ok) { InvalidateEditor(access.Error ?? "Current Products access is required."); return; }
        var categoryId = SelectedCategory?.Id;
        var companyId = SelectedCompany?.Id;

        CatalogWindowDoor.Show(_services, _user);
        if (_editorAccessLost) return;
        access = _services.Products.CheckCatalogAccess(_user);
        if (!access.Ok) { InvalidateEditor(access.Error ?? "Current Products access is required."); return; }
        if (_editingId is not null && !RefreshEditorAccess()) return;

        // Keep every other unsaved form field exactly as the person left it. A renamed id is
        // selected again; a row just put away can no longer be linked by this form.
        LoadLookups();
        SelectedCategory = Categories.FirstOrDefault(row => row.Id == categoryId);
        SelectedCompany = Companies.FirstOrDefault(row => row.Id == companyId);
        Load();
        SetStatus("Catalog lists refreshed; the product form was kept.", false);
    }

    /// <summary>The barcode list of the medicine on the form. A new, unsaved medicine has no id yet.</summary>
    private void OpenBarcodes()
    {
        if (!RefreshEditorAccess()) return;
        if (_editingId is not int id || id <= 0)
        {
            SetStatus("Save the medicine first, then add its barcodes.", true);
            return;
        }

        BarcodeWindowDoor.Show(_services, _user, id, Name);
    }

    /// <summary>
    /// "Tell me everything about this medicine" - the stock box's double-click / right-click action
    /// (owner, 2026-11-30). It reads by id, so it works whether or not the row is the selected one,
    /// and it never opens the EDITOR: looking is not changing.
    /// </summary>
    private void OpenProductDetail(int productId)
    {
        var id = productId > 0 ? productId : SelectedProduct?.Id ?? 0;

        if (id <= 0)
        {
            SetStatus("Pick a medicine first.", true);
            return;
        }

        ProductDetailDoor.Show(_services, _user, id);
    }

    /// <summary>The history of the medicine on the form. A new, unsaved medicine has no story yet.</summary>
    private void OpenHistory()
    {
        if (!RefreshEditorAccess()) return;
        if (_editingId is not int id || id <= 0)
        {
            SetStatus("Save the medicine first - a new row has no history yet.", true);
            return;
        }

        ProductHistoryDoor.Show(_services, _user, id, Name);
    }

    /// <summary>Photo gallery for the medicine on the form. A new, unsaved medicine has no id yet.</summary>
    private void OpenPhotos()
    {
        if (!RefreshEditorAccess()) return;
        if (_editingId is not int id || id <= 0)
        {
            SetStatus("Save the medicine first, then add its photos.", true);
            return;
        }

        PhotoWindow.Show(_services, _user, PhotoEntity.Product, id, Name);
    }

    private void ReceiveInPurchase()
    {
        if (!RefreshEditorAccess()) return;
        if (!CanEditCurrentProduct)
        {
            SetStatus("Open Product before receiving a new batch.", true);
            return;
        }
        if (_editingId is not int id || id <= 0)
        {
            SetStatus("Save the product first. Purchase creates the batch; Locations never creates stock.", true);
            return;
        }
        var purchaseAccess = _services.Purchases.CheckEntryAccess(_user);
        if (!purchaseAccess.Ok)
        {
            SetStatus("The product is saved, but Purchase is not available: " + (purchaseAccess.Error ?? "check current access."),
                true);
            return;
        }
        var requested = PurchaseRequested;
        if (requested is null)
        {
            SetStatus("The product is saved. Open Stock-in (PINV) to enter its batch and location.", false);
            return;
        }
        requested(id);
        EditorSaved?.Invoke();
    }

    private void ToggleSelectedProductState() => ToggleProductClosed(SelectedProduct);

    private void OpenLocations(Product? product)
    {
        if (product is null)
        {
            SetStatus("Select a product first, then choose Assign Location.", true);
            return;
        }
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can change product locations.", true);
            return;
        }
        var current = _services.Products.Get(_user, product.Id);
        if (!current.Ok || current.Value is null)
        {
            SetStatus(current.Error ?? "The product could not be read. Refresh and try again.", true);
            return;
        }
        product = current.Value;
        if (!product.Active)
        {
            SetStatus("Reopen this product with Open Product before changing its locations.", true);
            return;
        }
        SelectedProduct = product;
        BeginEditProduct(openLocations: true);
    }

    private void ToggleProductClosed(Product? product)
    {
        if (product is null)
        {
            SetStatus("Select a product first.", true);
            return;
        }
        if (!_user.IsOwner)
        {
            SetStatus("Only the owner can close or reopen a product.", true);
            return;
        }
        var current = _services.Products.Get(_user, product.Id);
        if (!current.Ok || current.Value is null)
        {
            SetStatus(current.Error ?? "The product could not be read. Refresh and try again.", true);
            return;
        }
        product = current.Value;
        var closing = product.Active;
        var message = closing
            ? "Close this product? Every active assigned bin quantity must be zero. History and old assignments are retained; Unassigned stock and Total Stock are not moved automatically."
            : "Reopen this product? Old batches and location assignments keep their own state and are not reactivated automatically.";
        if (MessageBox.Show(message, closing ? "Close product" : "Reopen product", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var result = _services.Products.SetProductActive(_user, product.Id, !closing);
        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The product state could not be changed.", true);
            Load();
            return;
        }
        SelectedProduct = null;
        Load();
        if (!_lastProductLoadSucceeded)
        {
            SetStatus("The lifecycle change was saved, but the product list could not be refreshed. Do not repeat the action; refresh the page and verify the product state.", true);
            return;
        }
        SetStatus(closing
            ? product.Name + " was closed. History is retained; no stock was moved."
            : product.Name + " was reopened. Old batches and assignments were not automatically reactivated.", false);
    }

    private void DeactivateSelected()
    {
        if (!RefreshEditorAccess()) return;
        if (_editingId is not int id || id <= 0)
        {
            SetStatus("Save or edit an existing product first.", true);
            return;
        }
        if (!_user.IsOwner)
        {
            SetStatus("Only the owner can close or reopen a product from the editor.", true);
            return;
        }

        // Read the current state instead of trusting a stale form. The same editor button is the
        // owner's deliberate Close Product and Open Product route; ordinary Update never changes
        // lifecycle state.
        var current = _services.Products.Get(_user, id);
        if (!current.Ok || current.Value is null)
        {
            SetStatus(current.Error ?? "The product state could not be read. Refresh before trying again.", true);
            return;
        }
        var closing = current.Value.Active;
        var name = current.Value.Name;
        var message = closing
            ? "Close this product? Every active assigned bin quantity must be zero. Unsaved form and extra-field changes will be discarded. History and old assignments are kept; Unassigned stock and Total Stock are not moved automatically."
            : "Open this product again? Unsaved form and extra-field changes will be discarded. Old batches and assignments stay closed until deliberately changed; no stock is moved.";
        if (MessageBox.Show(message, closing ? "Close product" : "Open product",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }
        if (!RefreshEditorAccess()) return;
        var result = _services.Products.SetProductActive(_user, id, !closing);
        if (!result.Ok)
        {
            if (!RefreshEditorAccess()) return;
            SetStatus(result.Error ?? "The product lifecycle could not be changed.", true);
            return;
        }

        try
        {
            Load();
            if (!_lastProductLoadSucceeded)
            {
                InvalidateEditor("SAVED. The product lifecycle changed, but the list could not refresh. Do not repeat the action; refresh and verify the product state.");
                return;
            }
            NewProduct();
            SetStatus(closing
                ? $"{name} was closed and hidden from the active list (history is kept; no stock was moved)."
                : $"{name} was reopened. Old batches and assignments were not automatically reactivated; no stock was moved.", false);
            EditorSaved?.Invoke();
        }
        catch (Exception exception)
        {
            _services.Log.Error("Product lifecycle changed but its editor could not refresh.", exception);
            InvalidateEditor("SAVED. The product lifecycle changed, but the editor could not refresh. Do not repeat the action; refresh and verify the product state.");
        }
    }

    private void AddCategory()
    {
        SaveQuickCatalog(() => _services.Products.AddCategory(_user, NewCategoryName), id =>
        {
            NewCategoryName = string.Empty;
            LoadLookups();
            SelectedCategory = Categories.FirstOrDefault(row => row.Id == id);
            return SelectedCategory?.Id == id;
        }, "Category");
    }

    private void AddFormula()
    {
        SaveQuickCatalog(() => _services.Products.AddFormula(_user, NewFormulaName), id =>
        {
            NewFormulaName = string.Empty;
            LoadLookups();
            SelectedFormula = Formulas.FirstOrDefault(row => row.Id == id);
            return SelectedFormula?.Id == id;
        }, "Salt");
    }

    private void AddBrand()
    {
        SaveQuickCatalog(() => _services.Products.AddBrand(_user, NewBrandName), id =>
        {
            NewBrandName = string.Empty;
            LoadLookups();
            SelectedBrand = Brands.FirstOrDefault(row => row.Id == id);
            return SelectedBrand?.Id == id;
        }, "Brand");
    }

    private void UnlinkFormula()
    {
        if (_formulaLinkId is null)
        {
            SetStatus("No salt is linked; the typed text stays as it is.", false);
            return;
        }

        _formulaLinkId = null;
        _unlinkFormula = _editingId is not null;
        SelectedFormula = null;
        UpdateFormulaHint();
        SetStatus("Salt link dropped. The typed text stays; save to keep it that way.", false);
    }

    private void UnlinkBrand()
    {
        if (_brandLinkId is null)
        {
            SetStatus("No brand is linked; the typed text stays as it is.", false);
            return;
        }

        _brandLinkId = null;
        _unlinkBrand = _editingId is not null;
        SelectedBrand = null;
        UpdateBrandHint();
        SetStatus("Brand link dropped. The typed text stays; save to keep it that way.", false);
    }

    private void UpdateFormulaHint() =>
        FormulaLinkHint = _formulaLinkId is null
            ? "Typed text — pick a salt to link it, or add a new salt below."
            : "Linked salt: " + (SelectedFormula?.Name ?? string.Empty) + ". Retyping the text drops the link.";

    private void UpdateBrandHint() =>
        BrandLinkHint = _brandLinkId is null
            ? "Typed text — pick a brand to link it, or add a new brand below."
            : "Linked brand: " + (SelectedBrand?.Name ?? string.Empty) + ". Retyping the text drops the link.";

    private static bool LinkTextMatches(string? linked, string? typed) =>
        string.Equals((linked ?? string.Empty).Trim(), (typed ?? string.Empty).Trim(),
            StringComparison.OrdinalIgnoreCase);

    private void ClearPreferredSupplier()
    {
        if (_preferredSupplierId is null && !_clearPreferredSupplier)
        {
            SetStatus("No preferred supplier is set; purchase history is untouched.", false);
            return;
        }

        _preferredSupplierId = null;
        _clearPreferredSupplier = _editingId is not null;
        SelectedPreferredSupplier = null;
        UpdatePreferredHint();
        SetStatus("Preferred supplier cleared. Purchase history is untouched; save to keep it that way.", false);
    }

    private void LoadSupplierHistory(int productId)
    {
        _supplierHistoryText = string.Empty;
        var history = _services.Products.GetProductSuppliers(productId);
        if (!history.Ok || history.Value is null)
        {
            return;
        }

        var names = history.Value
            .Where(row => !row.IsPreferred && !string.IsNullOrWhiteSpace(row.SupplierName))
            .Select(row => row.SupplierName!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (names.Count > 0)
        {
            _supplierHistoryText = " Bought before from: " + string.Join(", ", names) + ".";
        }
    }

    private void UpdatePreferredHint() =>
        PreferredSupplierHint = (_preferredSupplierId is null
            ? "No preferred supplier — pick one above. History never picks for you."
            : "Preferred supplier: " + (SelectedPreferredSupplier?.Name ?? string.Empty) + ".")
            + _supplierHistoryText;

    private void AddCompany()
    {
        SaveQuickCatalog(() => _services.Products.AddCompany(_user, NewCompanyName), id =>
        {
            NewCompanyName = string.Empty;
            LoadLookups();
            SelectedCompany = Companies.FirstOrDefault(row => row.Id == id);
            return SelectedCompany?.Id == id;
        }, "Company");
    }

    private void SaveQuickCatalog(Func<ServiceResult<int>> create, Func<int, bool> consume, string label)
    {
        if (!RefreshEditorAccess()) return;
        if (!_recordSave.Ready || !_quickCatalogSave.TryBegin())
        {
            SetStatus("Verify the previous record save before reopening this page. Do not repeat the quick creation.", true);
            return;
        }
        try
        {
            var result = create();
            if (!result.Ok)
            {
                _quickCatalogSave.ObserveFailure(result);
                SetStatus(result.Error ?? "Catalog save outcome is unconfirmed. Verify before retrying.", true);
                return;
            }
            _quickCatalogSave.AcknowledgeCommit();
            if (!consume(result.Value))
            {
                SetStatus("SAVED. " + label + " #" + result.Value + " was created, but could not be selected. Verify before reopening this page; do not add it again.", true);
                return;
            }
            SetStatus(label + " added and picked.", false);
            _quickCatalogSave.CompleteReset();
        }
        catch (Exception exception)
        {
            _quickCatalogSave.ObserveException();
            _services.Log.Error("Quick catalog creation did not finish its UI flow.", exception);
            SetStatus(_quickCatalogSave.WasAcknowledged
                ? "SAVED. The catalog record was created, but could not refresh. Verify before reopening this page; do not add it again."
                : "Catalog save outcome is unconfirmed. Verify before reopening this page; do not add it again.", true);
        }
    }

    private string? ResolvePhotoPath(Product product) =>
        // Portion 17: the one formula lives on the service; this page only points at it.
        _services.Photos.CoverPath(product.PhotoFileName);

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        IsStatusError = isError;
    }
}

/// <summary>A checkbox row for additional filter-only category tags.</summary>
public sealed class CategoryTagOption : ObservableObject
{
    private bool _isSelected;

    public CategoryTagOption(int id, string name, bool selected = false)
    {
        Id = id;
        Name = name;
        _isSelected = selected;
    }

    public int Id { get; }

    public string Name { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
