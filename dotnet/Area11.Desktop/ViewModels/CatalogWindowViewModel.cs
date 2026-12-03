using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// E-04 catalog management. This class only moves values to ProductService; all permission,
/// two-level, uniqueness, unlink and audit rules stay in Core.
/// </summary>
public sealed class CatalogWindowViewModel : ObservableObject
{
    private readonly PostingAttemptGuard _recordSave = new();
    private readonly AppServices _services;
    private readonly User _user;
    private bool _loading;
    private bool _lastLoadSucceeded;
    private bool _canEdit;
    private Category? _selectedCategory;
    private Company? _selectedCompany;
    private GenericFormula? _selectedFormula;
    private BrandDefinition? _selectedBrand;
    private Company? _selectedBrandCompany;
    private int? _brandCompanyId;
    private Category? _selectedParent;
    private string _categoryName = string.Empty;
    private string _companyName = string.Empty;
    private string _formulaName = string.Empty;
    private string _brandName = string.Empty;
    private string _categoryOrderText = "0";
    private string _companyOrderText = "0";
    private string _formulaOrderText = "0";
    private string _brandOrderText = "0";
    private string _categoryCountText = "no categories";
    private string _companyCountText = "no companies";
    private string _formulaCountText = "no salts";
    private string _brandCountText = "no brands";
    private string _statusText = "Pick a row to edit, or choose New. Nothing is deleted.";

    // ---------------- point B: this company's own reps and doctors, inside its tab ----------------
    private CompanyRepRow? _selectedCompanySheetRep;
    private CompanyDoctorRow? _selectedCompanySheetDoctor;
    private string _newCompanyRepName = string.Empty;
    private string _newCompanyRepPhone = string.Empty;
    private VisitDayOption? _newCompanyRepDay;
    private RepWeekOption? _newCompanyRepWeeks;
    private string _newCompanyRepNote = string.Empty;
    private CompanyDoctorOption? _selectedDoctorToAdd;
    private VisitDayOption? _newCompanyDoctorDay;
    private string _newCompanyDoctorNote = string.Empty;
    private string _repsSectionHint = "Pick a company to see its reps.";
    private string _doctorsSectionHint = "Pick a company to see its doctors.";
    private bool _doctorsLoaded;
    private string _sameDayRepText = string.Empty;
    private string _sameDayDoctorText = string.Empty;
    private bool _isStatusError;

    public CatalogWindowViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        NewCategoryCommand = new RelayCommand(NewCategory);
        SaveCategoryCommand = new RelayCommand(SaveCategory);
        ToggleCategoryCommand = new RelayCommand(ToggleCategory);
        NewCompanyCommand = new RelayCommand(NewCompany);
        SaveCompanyCommand = new RelayCommand(SaveCompany);
        ToggleCompanyCommand = new RelayCommand(ToggleCompany);
        NewFormulaCommand = new RelayCommand(NewFormula);
        SaveFormulaCommand = new RelayCommand(SaveFormula);
        ToggleFormulaCommand = new RelayCommand(ToggleFormula);
        NewBrandCommand = new RelayCommand(NewBrand);
        SaveBrandCommand = new RelayCommand(SaveBrand);
        ToggleBrandCommand = new RelayCommand(ToggleBrand);
        ClearBrandCompanyCommand = new RelayCommand(ClearBrandCompany);
        RefreshCommand = new RelayCommand(Refresh);
        SaveCompanySheetRepCommand = new RelayCommand(SaveCompanySheetRep);
        RemoveCompanySheetRepCommand = new RelayCommand(RemoveCompanySheetRep);
        SaveCompanySheetDoctorCommand = new RelayCommand(SaveCompanySheetDoctor);
        RemoveCompanySheetDoctorCommand = new RelayCommand(RemoveCompanySheetDoctor);

        Load();
    }

    /// <summary>The window title carries the shop's app name (v0.69.0, de-workshop).</summary>
    public string WindowTitle => AppDisplayName + " — Catalogs";

    private string AppDisplayName
    {
        get
        {
            var name = _services.Settings.GetString("brand.appName").Trim();
            return name.Length == 0 ? "Area11" : name;
        }
    }

    public ObservableCollection<Category> Categories { get; } = new();

    public ObservableCollection<Category> ParentOptions { get; } = new();

    public ObservableCollection<Company> Companies { get; } = new();

    public ObservableCollection<GenericFormula> Formulas { get; } = new();

    public ObservableCollection<BrandDefinition> Brands { get; } = new();

    public ObservableCollection<Company> ActiveCompanies { get; } = new();

    /// <summary>The picked company's medical reps (B3), shown inside the Companies tab (point B).</summary>
    public ObservableCollection<CompanyRepRow> CompanySheetReps { get; } = new();

    /// <summary>The picked company's doctors - a doctor is a customer with category Doctor.</summary>
    public ObservableCollection<CompanyDoctorRow> CompanySheetDoctors { get; } = new();

    /// <summary>Every doctor on the customer list, to pick one for this company's sheet.</summary>
    public ObservableCollection<CompanyDoctorOption> DoctorOptions { get; } = new();

    public IReadOnlyList<VisitDayOption> DayOptions { get; } = VisitDays.Options();

    public IReadOnlyList<RepWeekOption> WeekOptions { get; } = RepWeeks.Options();

    public RelayCommand NewCategoryCommand { get; }

    public RelayCommand SaveCategoryCommand { get; }

    public RelayCommand ToggleCategoryCommand { get; }

    public RelayCommand NewCompanyCommand { get; }

    public RelayCommand SaveCompanyCommand { get; }

    public RelayCommand ToggleCompanyCommand { get; }

    public RelayCommand NewFormulaCommand { get; }

    public RelayCommand SaveFormulaCommand { get; }

    public RelayCommand ToggleFormulaCommand { get; }

    public RelayCommand NewBrandCommand { get; }

    public RelayCommand SaveBrandCommand { get; }

    public RelayCommand ToggleBrandCommand { get; }

    public RelayCommand ClearBrandCompanyCommand { get; }

    /// <summary>Point B: add (or update by the same name) a rep of the picked company.</summary>
    public RelayCommand SaveCompanySheetRepCommand { get; }

    /// <summary>Point B: take a rep off the list - deactivated, never deleted.</summary>
    public RelayCommand RemoveCompanySheetRepCommand { get; }

    /// <summary>Point B: put a doctor on this company's sheet, with his visit day.</summary>
    public RelayCommand SaveCompanySheetDoctorCommand { get; }

    /// <summary>Point B: take a doctor off this company's sheet - he stays a customer.</summary>
    public RelayCommand RemoveCompanySheetDoctorCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public bool CanEdit
    {
        get => _canEdit;
        private set
        {
            if (!SetProperty(ref _canEdit, value)) return;
            OnPropertyChanged(nameof(IsReadOnly));
            OnPropertyChanged(nameof(CanToggleCategory));
            OnPropertyChanged(nameof(CanToggleCompany));
            OnPropertyChanged(nameof(CanToggleFormula));
            OnPropertyChanged(nameof(CanToggleBrand));
        }
    }

    public bool IsReadOnly => !CanEdit;

    public Category? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (!_loading && value is not null && (!RefreshAccess() || !_lastLoadSucceeded || !Categories.Contains(value))) return;
            if (!SetProperty(ref _selectedCategory, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanToggleCategory));
            OnPropertyChanged(nameof(CategoryActionLabel));
            if (_loading)
            {
                return;
            }

            FillCategoryEditor(value);
        }
    }

    public Company? SelectedCompany
    {
        get => _selectedCompany;
        set
        {
            if (!_loading && value is not null && (!RefreshAccess() || !_lastLoadSucceeded || !Companies.Contains(value))) return;
            if (!SetProperty(ref _selectedCompany, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanToggleCompany));
            OnPropertyChanged(nameof(CompanyActionLabel));
            if (_loading)
            {
                return;
            }

            FillCompanyEditor(value);
        }
    }

    public GenericFormula? SelectedFormula
    {
        get => _selectedFormula;
        set
        {
            if (!_loading && value is not null && (!RefreshAccess() || !_lastLoadSucceeded || !Formulas.Contains(value))) return;
            if (!SetProperty(ref _selectedFormula, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanToggleFormula));
            OnPropertyChanged(nameof(FormulaActionLabel));
            if (_loading)
            {
                return;
            }

            FillFormulaEditor(value);
        }
    }

    public BrandDefinition? SelectedBrand
    {
        get => _selectedBrand;
        set
        {
            if (!_loading && value is not null && (!RefreshAccess() || !_lastLoadSucceeded || !Brands.Contains(value))) return;
            if (!SetProperty(ref _selectedBrand, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanToggleBrand));
            OnPropertyChanged(nameof(BrandActionLabel));
            if (_loading)
            {
                return;
            }

            FillBrandEditor(value);
        }
    }

    public Company? SelectedBrandCompany
    {
        get => _selectedBrandCompany;
        set => SetProperty(ref _selectedBrandCompany, value);
    }

    public Category? SelectedParent
    {
        get => _selectedParent;
        set => SetProperty(ref _selectedParent, value);
    }

    public string CategoryName
    {
        get => _categoryName;
        set => SetProperty(ref _categoryName, value);
    }

    public string CompanyName
    {
        get => _companyName;
        set => SetProperty(ref _companyName, value);
    }

    public string FormulaName
    {
        get => _formulaName;
        set => SetProperty(ref _formulaName, value);
    }

    public string BrandName
    {
        get => _brandName;
        set => SetProperty(ref _brandName, value);
    }

    public string CategoryOrderText
    {
        get => _categoryOrderText;
        set => SetProperty(ref _categoryOrderText, value);
    }

    public string CompanyOrderText
    {
        get => _companyOrderText;
        set => SetProperty(ref _companyOrderText, value);
    }

    public string FormulaOrderText
    {
        get => _formulaOrderText;
        set => SetProperty(ref _formulaOrderText, value);
    }

    public string BrandOrderText
    {
        get => _brandOrderText;
        set => SetProperty(ref _brandOrderText, value);
    }

    public string CategoryCountText
    {
        get => _categoryCountText;
        private set => SetProperty(ref _categoryCountText, value);
    }

    public string CompanyCountText
    {
        get => _companyCountText;
        private set => SetProperty(ref _companyCountText, value);
    }

    public string FormulaCountText
    {
        get => _formulaCountText;
        private set => SetProperty(ref _formulaCountText, value);
    }

    public string BrandCountText
    {
        get => _brandCountText;
        private set => SetProperty(ref _brandCountText, value);
    }

    // ===== point B: the two lists and their little forms, all read/written through RepService =====
    public CompanyRepRow? SelectedCompanySheetRep
    {
        get => _selectedCompanySheetRep;
        set
        {
            if (!SetProperty(ref _selectedCompanySheetRep, value)) return;
            // Picking a row names the person who shares his day - the same sentence Core produces.
            SameDayRepText = value is null
                ? string.Empty
                : RepService.SameDayWarningForRep(CompanySheetReps, value);
        }
    }

    public CompanyDoctorRow? SelectedCompanySheetDoctor
    {
        get => _selectedCompanySheetDoctor;
        set
        {
            if (!SetProperty(ref _selectedCompanySheetDoctor, value)) return;
            SameDayDoctorText = value is null
                ? string.Empty
                : RepService.SameDayWarningForDoctor(CompanySheetDoctors, value);
        }
    }

    public string NewCompanyRepName
    {
        get => _newCompanyRepName;
        set
        {
            if (!SetProperty(ref _newCompanyRepName, value)) return;
            UpdateSameDayRepPreview();
        }
    }

    public string NewCompanyRepPhone
    {
        get => _newCompanyRepPhone;
        set => SetProperty(ref _newCompanyRepPhone, value);
    }

    /// <summary>0 = no fixed day, which the service stores as NULL. The list is never emptied.</summary>
    public VisitDayOption? NewCompanyRepDay
    {
        get => _newCompanyRepDay;
        set
        {
            if (value is null || !SetProperty(ref _newCompanyRepDay, value)) return;
            UpdateSameDayRepPreview();
        }
    }

    /// <summary>"not set" (0) stays a real choice; only a null from the drop-down is ignored.</summary>
    public RepWeekOption? NewCompanyRepWeeks
    {
        get => _newCompanyRepWeeks;
        set
        {
            if (value is not null) SetProperty(ref _newCompanyRepWeeks, value);
        }
    }

    public string NewCompanyRepNote
    {
        get => _newCompanyRepNote;
        set => SetProperty(ref _newCompanyRepNote, value);
    }

    public CompanyDoctorOption? SelectedDoctorToAdd
    {
        get => _selectedDoctorToAdd;
        set
        {
            if (!SetProperty(ref _selectedDoctorToAdd, value)) return;
            SameDayDoctorText = SameDayDoctorPreview();
        }
    }

    /// <summary>True when the shop has no doctor at all yet - the picker then explains the way in.</summary>
    public bool HasNoDoctorOptions => _doctorsLoaded && DoctorOptions.Count == 0;

    public VisitDayOption? NewCompanyDoctorDay
    {
        get => _newCompanyDoctorDay;
        set
        {
            if (!SetProperty(ref _newCompanyDoctorDay, value)) return;
            SameDayDoctorText = SameDayDoctorPreview();
        }
    }

    public string NewCompanyDoctorNote
    {
        get => _newCompanyDoctorNote;
        set => SetProperty(ref _newCompanyDoctorNote, value);
    }

    /// <summary>"Pick a company…" or "3 reps" - the line above the rep list.</summary>
    public string RepsSectionHint
    {
        get => _repsSectionHint;
        private set => SetProperty(ref _repsSectionHint, value);
    }

    public string DoctorsSectionHint
    {
        get => _doctorsSectionHint;
        private set => SetProperty(ref _doctorsSectionHint, value);
    }

    /// <summary>The non-blocking "both come on Monday" sentence, after a rep is typed or saved.</summary>
    public string SameDayRepText
    {
        get => _sameDayRepText;
        private set => SetProperty(ref _sameDayRepText, value);
    }

    /// <summary>The same sentence for doctors - shown while typing and kept after the save.</summary>
    public string SameDayDoctorText
    {
        get => _sameDayDoctorText;
        private set => SetProperty(ref _sameDayDoctorText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        private set => SetProperty(ref _isStatusError, value);
    }

    public bool HasNoCategories => _lastLoadSucceeded && Categories.Count == 0;

    public bool HasNoCompanies => _lastLoadSucceeded && Companies.Count == 0;

    public bool HasNoFormulas => _lastLoadSucceeded && Formulas.Count == 0;

    public bool HasNoBrands => _lastLoadSucceeded && Brands.Count == 0;

    public bool CanToggleCategory => CanEdit && SelectedCategory is not null;

    public bool CanToggleCompany => CanEdit && SelectedCompany is not null;

    public bool CanToggleFormula => CanEdit && SelectedFormula is not null;

    public bool CanToggleBrand => CanEdit && SelectedBrand is not null;

    public string CategoryActionLabel => SelectedCategory is { Active: false } ? "Bring back" : "Put away";

    public string CompanyActionLabel => SelectedCompany is { Active: false } ? "Bring back" : "Put away";

    public string FormulaActionLabel => SelectedFormula is { Active: false } ? "Bring back" : "Put away";

    public string BrandActionLabel => SelectedBrand is { Active: false } ? "Bring back" : "Put away";

    private bool Load(int? selectCategory = null, int? selectCompany = null, int? selectFormula = null, int? selectBrand = null)
    {
        if (!RefreshAccess()) return false;
        var categoryResult = _services.Products.GetCategories(activeOnly: false);
        if (!categoryResult.Ok || categoryResult.Value is null)
        {
            ClearManager(categoryResult.Error ?? "Categories could not be loaded.");
            return false;
        }

        var companyResult = _services.Products.GetCompanies(activeOnly: false);
        if (!companyResult.Ok || companyResult.Value is null)
        {
            ClearManager(companyResult.Error ?? "Companies could not be loaded.");
            return false;
        }

        var formulaResult = _services.Products.GetFormulas(activeOnly: false);
        if (!formulaResult.Ok || formulaResult.Value is null)
        {
            ClearManager(formulaResult.Error ?? "Salts could not be loaded.");
            return false;
        }

        var brandResult = _services.Products.GetBrands(activeOnly: false);
        if (!brandResult.Ok || brandResult.Value is null)
        {
            ClearManager(brandResult.Error ?? "Brands could not be loaded.");
            return false;
        }

        if (!RefreshAccess()) return false;
        _loading = true;
        try
        {
            var categoryId = selectCategory ?? SelectedCategory?.Id;
            var companyId = selectCompany ?? SelectedCompany?.Id;
            var formulaId = selectFormula ?? SelectedFormula?.Id;
            var brandId = selectBrand ?? SelectedBrand?.Id;

            ParentOptions.Clear();
            ParentOptions.Add(new Category { Id = 0, Name = "Top level", Active = true });
            foreach (var row in categoryResult.Value.Where(row => row.ParentId is null))
            {
                ParentOptions.Add(row);
            }

            Categories.Clear();
            foreach (var row in categoryResult.Value)
            {
                Categories.Add(row);
            }

            Companies.Clear();
            foreach (var row in companyResult.Value)
            {
                Companies.Add(row);
            }

            Formulas.Clear();
            foreach (var row in formulaResult.Value)
            {
                Formulas.Add(row);
            }

            Brands.Clear();
            foreach (var row in brandResult.Value)
            {
                Brands.Add(row);
            }

            ActiveCompanies.Clear();
            foreach (var row in companyResult.Value.Where(row => row.Active))
            {
                ActiveCompanies.Add(row);
            }

            SelectedCategory = Categories.FirstOrDefault(row => row.Id == categoryId)
                               ?? Categories.FirstOrDefault();
            SelectedCompany = Companies.FirstOrDefault(row => row.Id == companyId)
                              ?? Companies.FirstOrDefault();
            SelectedFormula = Formulas.FirstOrDefault(row => row.Id == formulaId)
                              ?? Formulas.FirstOrDefault();
            SelectedBrand = Brands.FirstOrDefault(row => row.Id == brandId)
                            ?? Brands.FirstOrDefault();
        }
        finally
        {
            _loading = false;
        }

        _lastLoadSucceeded = true;
        if (!RefreshAccess()) return false;
        // The selection was assigned while loading, so fill the editors once after the guard lifts.
        FillCategoryEditor(SelectedCategory);
        FillCompanyEditor(SelectedCompany);
        FillFormulaEditor(SelectedFormula);
        FillBrandEditor(SelectedBrand);
        CategoryCountText = CountLabel(Categories.Count, Categories.Count(row => !row.Active), "category");
        CompanyCountText = CountLabel(Companies.Count, Companies.Count(row => !row.Active), "company");
        FormulaCountText = CountLabel(Formulas.Count, Formulas.Count(row => !row.Active), "salt");
        BrandCountText = CountLabel(Brands.Count, Brands.Count(row => !row.Active), "brand");
        OnPropertyChanged(nameof(HasNoCategories));
        OnPropertyChanged(nameof(HasNoCompanies));
        OnPropertyChanged(nameof(HasNoFormulas));
        OnPropertyChanged(nameof(HasNoBrands));
        return true;
    }

    private void FillCategoryEditor(Category? value)
    {
        CategoryName = value?.Name ?? string.Empty;
        CategoryOrderText = value?.SortOrder.ToString() ?? "0";
        SelectedParent = ParentOptions.FirstOrDefault(row => row.Id == (value?.ParentId ?? 0))
                         ?? ParentOptions.FirstOrDefault();
    }

    private void FillCompanyEditor(Company? value)
    {
        CompanyName = value?.Name ?? string.Empty;
        CompanyOrderText = value?.SortOrder.ToString() ?? "0";
        LoadCompanySheet();
    }

    // ============================ point B: the company sheet ============================

    /// <summary>
    /// Loads this company's reps and doctors and the roll of every doctor the shop knows. Read-only:
    /// both lists come from RepService, so the tab cannot show a number the rest of the app lacks.
    /// </summary>
    private void LoadCompanySheet()
    {
        var previousRepId = _selectedCompanySheetRep?.Id;
        CompanySheetReps.Clear();
        CompanySheetDoctors.Clear();
        DoctorOptions.Clear();
        // These setters re-read the same two lists this method is rebuilding, so the fields are
        // cleared directly and the page is told once, after the lists are whole.
        _selectedCompanySheetRep = null;
        _selectedCompanySheetDoctor = null;
        SameDayRepText = string.Empty;
        SameDayDoctorText = string.Empty;
        OnPropertyChanged(nameof(SelectedCompanySheetRep));
        OnPropertyChanged(nameof(SelectedCompanySheetDoctor));

        var company = SelectedCompany;
        if (company is null)
        {
            RepsSectionHint = "Pick a company above to see its reps.";
            DoctorsSectionHint = "Pick a company above to see its doctors.";
            _doctorsLoaded = false;
            OnPropertyChanged(nameof(HasNoDoctorOptions));
            return;
        }

        var reps = _services.Reps.ListCompanyReps(_user);
        if (reps.Ok && reps.Value is not null)
        {
            // One call reads every company's reps; this tab shows only the picked company's.
            foreach (var row in reps.Value.Where(row => row.CompanyId == company.Id)) CompanySheetReps.Add(row);
            RepsSectionHint = CompanySheetReps.Count switch
            {
                0 => "Nobody written down for " + company.Name + " yet - add the first rep below.",
                1 => "1 rep of " + company.Name + ".",
                _ => CompanySheetReps.Count + " reps of " + company.Name + "; each has his own day."
            };
        }
        else
        {
            RepsSectionHint = reps.Error ?? "This company's reps could not be loaded.";
        }

        var doctors = _services.Reps.ListCompanyDoctors(_user, company.Id);
        if (doctors.Ok && doctors.Value is not null)
        {
            foreach (var row in doctors.Value) CompanySheetDoctors.Add(row);
            DoctorsSectionHint = CompanySheetDoctors.Count == 0
                ? "No doctor on " + company.Name + "'s sheet yet."
                : CompanySheetDoctors.Count + " on " + company.Name + "'s sheet.";
        }
        else
        {
            DoctorsSectionHint = doctors.Error ?? "This company's doctors could not be loaded.";
        }

        // The picker offers every doctor the shop already has, so this tab never invents a person.
        var customers = _services.Partners.GetCustomers(null, _user);
        if (customers.Ok && customers.Value is not null)
        {
            foreach (var person in customers.Value.Where(row =>
                         string.Equals(row.Category, "doctor", StringComparison.OrdinalIgnoreCase)))
            {
                DoctorOptions.Add(new CompanyDoctorOption(person.Id, person.Name, person.Phone));
            }
        }

        _doctorsLoaded = true;
        // A save or a take-off reloads the same company; the owner's row stays picked where it can.
        if (previousRepId is int keepId)
        {
            _selectedCompanySheetRep = CompanySheetReps.FirstOrDefault(row => row.Id == keepId);
            OnPropertyChanged(nameof(SelectedCompanySheetRep));
        }

        _selectedDoctorToAdd = DoctorOptions.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedDoctorToAdd));
        OnPropertyChanged(nameof(HasNoDoctorOptions));
        UpdateSameDayRepPreview();
    }

    private string SameDayDoctorPreview()
    {
        if (SelectedCompanySheetDoctor is not null || SelectedDoctorToAdd is null) return string.Empty;
        var day = NewCompanyDoctorDay?.Day;
        // A doctor already on this sheet is one line, not a twin - his own name is never "another".
        var others = CompanySheetDoctors
            .Where(row => row.DoctorId != SelectedDoctorToAdd.Id)
            .Select(row => row.Name);
        return SameDayWords.ForDoctor(day, others);
    }

    private void UpdateSameDayRepPreview()
    {
        var selected = CompanySheetReps.FirstOrDefault(row =>
            string.Equals(row.Name.Trim(), NewCompanyRepName.Trim(), StringComparison.OrdinalIgnoreCase));
        var others = CompanySheetReps
            .Where(row => selected is null || row.Id != selected.Id)
            .Select(row => row.Name);
        SameDayRepText = SameDayWords.ForRep(NewCompanyRepDay?.Day, others);
    }

    private void SaveCompanySheetRep()
    {
        if (!RequireEdit()) return;
        var company = SelectedCompany;
        if (company is null)
        {
            SetStatus("Pick a company above first - the rep belongs to that company.", true);
            return;
        }

        // Warning, never a refusal (U-30): the clash is said out loud and the save goes on.
        var typedName = NewCompanyRepName.Trim();
        var clash = SameDayWords.ForRep(
            NewCompanyRepDay?.Day,
            CompanySheetReps
                .Where(row => !string.Equals(row.Name.Trim(), typedName, StringComparison.OrdinalIgnoreCase))
                .Select(row => row.Name));

        var weeks = NewCompanyRepWeeks is null || NewCompanyRepWeeks.Weeks == 0 ? (int?)null : NewCompanyRepWeeks.Weeks;
        var saved = _services.Reps.SaveCompanyRep(
            _user, company.Id, NewCompanyRepName, NewCompanyRepPhone, NewCompanyRepDay?.Day, weeks, NewCompanyRepNote);

        if (!saved.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(saved.Error ?? "The rep could not be saved.", true);
            return;
        }

        var name = NewCompanyRepName.Trim();
        var schedule = (NewCompanyRepDay?.Label ?? "no fixed day") + " · " + (NewCompanyRepWeeks?.Label ?? "not set");
        NewCompanyRepName = string.Empty;
        NewCompanyRepPhone = string.Empty;
        NewCompanyRepNote = string.Empty;
        NewCompanyRepDay = DayOptions[0];
        NewCompanyRepWeeks = WeekOptions[0];
        LoadCompanySheet();
        // The reload clears the line; the clash is re-read from the list as it now stands, so the
        // owner sees it beside the row he just saved instead of losing it with the old list.
        var savedLine = CompanySheetReps.FirstOrDefault(row =>
            string.Equals(row.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
        if (savedLine is not null) SameDayRepText = RepService.SameDayWarningForRep(CompanySheetReps, savedLine);
        SetStatus("Saved: " + company.Name + " · " + name + " · " + schedule + ".", false);
    }

    private void RemoveCompanySheetRep()
    {
        if (!RequireEdit()) return;
        var picked = SelectedCompanySheetRep;
        if (picked is null)
        {
            SetStatus("Pick a rep in this company's list first.", true);
            return;
        }

        var removed = _services.Reps.RemoveCompanyRep(_user, picked.Id);
        if (!removed.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(removed.Error ?? "The rep could not be taken off.", true);
            return;
        }

        var name = picked.Name;
        LoadCompanySheet();
        SetStatus("Taken off " + picked.CompanyName + "'s sheet: " + name + ". The black box keeps the old line.", false);
    }

    private void SaveCompanySheetDoctor()
    {
        if (!RequireEdit()) return;
        var company = SelectedCompany;
        if (company is null)
        {
            SetStatus("Pick a company above first - the doctor belongs to that company's sheet.", true);
            return;
        }

        if (SelectedDoctorToAdd is null)
        {
            SetStatus("Pick a doctor from the list. If none is shown, add him as a customer with category Doctor first.", true);
            return;
        }

        var saved = _services.Reps.SaveCompanyDoctor(
            _user, company.Id, SelectedDoctorToAdd.Id, NewCompanyDoctorDay?.Day, NewCompanyDoctorNote);

        if (!saved.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(saved.Error ?? "The doctor could not be put on the sheet.", true);
            return;
        }

        var name = SelectedDoctorToAdd.Name;
        var doctorId = SelectedDoctorToAdd.Id;
        var day = NewCompanyDoctorDay?.Label ?? "no fixed day";
        NewCompanyDoctorNote = string.Empty;
        LoadCompanySheet();
        var savedLine = CompanySheetDoctors.FirstOrDefault(row => row.DoctorId == doctorId);
        if (savedLine is not null) SameDayDoctorText = RepService.SameDayWarningForDoctor(CompanySheetDoctors, savedLine);
        SetStatus("On " + company.Name + "'s sheet: " + name + " · " + day + ".", false);
    }

    private void RemoveCompanySheetDoctor()
    {
        if (!RequireEdit()) return;
        var picked = SelectedCompanySheetDoctor;
        if (picked is null)
        {
            SetStatus("Pick a doctor in this company's list first.", true);
            return;
        }

        var removed = _services.Reps.RemoveCompanyDoctor(_user, picked.Id);
        if (!removed.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(removed.Error ?? "The doctor could not be taken off the sheet.", true);
            return;
        }

        var name = picked.Name;
        LoadCompanySheet();
        SetStatus("Taken off the sheet: " + name + ". He is still a customer - the Customers page did not change.", false);
    }

    private void FillFormulaEditor(GenericFormula? value)
    {
        FormulaName = value?.Name ?? string.Empty;
        FormulaOrderText = value?.SortOrder.ToString() ?? "0";
    }

    private void FillBrandEditor(BrandDefinition? value)
    {
        BrandName = value?.Name ?? string.Empty;
        BrandOrderText = value?.SortOrder.ToString() ?? "0";
        _brandCompanyId = value?.CompanyId;
        SelectedBrandCompany = ActiveCompanies.FirstOrDefault(row => row.Id == _brandCompanyId);
    }

    private void Refresh()
    {
        if (Load())
        {
            SetStatus("The catalog lists are up to date.", false);
        }
    }

    private void NewCategory()
    {
        if (!RequireEdit()) return;
        SelectedCategory = null;
        CategoryName = string.Empty;
        SelectedParent = ParentOptions.FirstOrDefault();
        CategoryOrderText = NextOrder(Categories.Select(row => row.SortOrder));
        SetStatus("New category: enter a name, optional parent and order, then Save.", false);
    }

    private void SaveCategory()
    {
        if (!RequireEdit()) return;
        if (!TryOrder(CategoryOrderText, out var order))
        {
            SetStatus("Category order must be a whole number.", true);
            return;
        }

        int? parentId = SelectedParent is { Id: > 0 } ? (int?)SelectedParent.Id : null;
        if (!_recordSave.TryBegin())
        {
            SetStatus("Verify the previous catalog save before reopening this window. Do not repeat the save.", true);
            return;
        }
        try
        {
            int id;
            if (SelectedCategory is null)
            {
                var added = _services.Products.AddCategory(_user, CategoryName, parentId, order);
                if (!added.Ok)
                {
                    _recordSave.ObserveFailure(added);
                    if (!RefreshAccess()) return;
                    SetStatus(added.Error ?? "The category could not be saved.", true);
                    return;
                }

                _recordSave.AcknowledgeCommit();
                id = added.Value;
            }
            else
            {
                id = SelectedCategory.Id;
                var updated = _services.Products.UpdateCategory(_user, id, CategoryName, parentId, order, SelectedCategory.EditVersion);
                if (!updated.Ok)
                {
                    _recordSave.ObserveFailure(updated);
                    if (!RefreshAccess()) return;
                    SetStatus(updated.Error ?? "The category could not be saved.", true);
                    return;
                }
                _recordSave.AcknowledgeCommit();
            }

            if (ReloadAfterWrite(id, null, null, null))
            {
                SetStatus("Category saved. Product and report reads use the current name.", false);
                _recordSave.CompleteReset();
            }
        }
        catch (Exception exception)
        {
            _recordSave.ObserveException();
            _services.Log.Error("Catalog save did not finish its UI flow.", exception);
            SetStatus(_recordSave.WasAcknowledged
                ? "SAVED. The catalog change was stored, but the form did not finish. Verify before reopening this window; do not repeat the save."
                : "Catalog save outcome is unconfirmed. Verify before reopening this window; do not repeat the save.", true);
        }
    }

    private void ToggleCategory()
    {
        if (!RequireEdit()) return;
        if (SelectedCategory is null)
        {
            SetStatus("Pick a category first.", true);
            return;
        }

        var id = SelectedCategory.Id;
        var name = SelectedCategory.Name;
        var bringBack = !SelectedCategory.Active;
        var result = _services.Products.SetCategoryActive(_user, id, bringBack);
        if (!result.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(result.Error ?? "The category could not be changed.", true);
            return;
        }

        if (ReloadAfterWrite(id, null, null, null))
        {
            SetStatus(bringBack
                ? name + " is back. Former product links were not recreated."
                : name + " is put away. Its direct product links were removed; history and children remain.", false);
        }
    }

    private void NewCompany()
    {
        if (!RequireEdit()) return;
        SelectedCompany = null;
        CompanyName = string.Empty;
        CompanyOrderText = NextOrder(Companies.Select(row => row.SortOrder));
        SetStatus("New company: enter a name and order, then Save.", false);
    }

    private void SaveCompany()
    {
        if (!RequireEdit()) return;
        if (!TryOrder(CompanyOrderText, out var order))
        {
            SetStatus("Company order must be a whole number.", true);
            return;
        }

        if (!_recordSave.TryBegin())
        {
            SetStatus("Verify the previous catalog save before reopening this window. Do not repeat the save.", true);
            return;
        }
        try
        {
            int id;
            if (SelectedCompany is null)
            {
                var added = _services.Products.AddCompany(_user, CompanyName, order);
                if (!added.Ok)
                {
                    _recordSave.ObserveFailure(added);
                    if (!RefreshAccess()) return;
                    SetStatus(added.Error ?? "The company could not be saved.", true);
                    return;
                }

                _recordSave.AcknowledgeCommit();
                id = added.Value;
            }
            else
            {
                id = SelectedCompany.Id;
                var updated = _services.Products.UpdateCompany(_user, id, CompanyName, order, SelectedCompany.EditVersion);
                if (!updated.Ok)
                {
                    _recordSave.ObserveFailure(updated);
                    if (!RefreshAccess()) return;
                    SetStatus(updated.Error ?? "The company could not be saved.", true);
                    return;
                }
                _recordSave.AcknowledgeCommit();
            }

            if (ReloadAfterWrite(null, id, null, null))
            {
                SetStatus("Company saved. Phone, notes and medical-rep fields were not rewritten.", false);
                _recordSave.CompleteReset();
            }
        }
        catch (Exception exception)
        {
            _recordSave.ObserveException();
            _services.Log.Error("Catalog save did not finish its UI flow.", exception);
            SetStatus(_recordSave.WasAcknowledged
                ? "SAVED. The catalog change was stored, but the form did not finish. Verify before reopening this window; do not repeat the save."
                : "Catalog save outcome is unconfirmed. Verify before reopening this window; do not repeat the save.", true);
        }
    }

    private void ToggleCompany()
    {
        if (!RequireEdit()) return;
        if (SelectedCompany is null)
        {
            SetStatus("Pick a company first.", true);
            return;
        }

        var id = SelectedCompany.Id;
        var name = SelectedCompany.Name;
        var bringBack = !SelectedCompany.Active;
        var result = _services.Products.SetCompanyActive(_user, id, bringBack);
        if (!result.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(result.Error ?? "The company could not be changed.", true);
            return;
        }

        if (ReloadAfterWrite(null, id, null, null))
        {
            SetStatus(bringBack
                ? name + " is back. Former product links were not recreated."
                : name + " is put away. Product links were removed; every historical record remains.", false);
        }
    }

    private void NewFormula()
    {
        if (!RequireEdit()) return;
        SelectedFormula = null;
        FormulaName = string.Empty;
        FormulaOrderText = NextOrder(Formulas.Select(row => row.SortOrder));
        SetStatus("New salt: enter a name and order, then Save.", false);
    }

    private void SaveFormula()
    {
        if (!RequireEdit()) return;
        if (!TryOrder(FormulaOrderText, out var order))
        {
            SetStatus("Salt order must be a whole number.", true);
            return;
        }

        if (!_recordSave.TryBegin())
        {
            SetStatus("Verify the previous catalog save before reopening this window. Do not repeat the save.", true);
            return;
        }
        try
        {
            int id;
            if (SelectedFormula is null)
            {
                var added = _services.Products.AddFormula(_user, FormulaName, order);
                if (!added.Ok)
                {
                    _recordSave.ObserveFailure(added);
                    if (!RefreshAccess()) return;
                    SetStatus(added.Error ?? "The salt could not be saved.", true);
                    return;
                }

                _recordSave.AcknowledgeCommit();
                id = added.Value;
            }
            else
            {
                id = SelectedFormula.Id;
                var updated = _services.Products.UpdateFormula(_user, id, FormulaName, order, SelectedFormula.EditVersion);
                if (!updated.Ok)
                {
                    _recordSave.ObserveFailure(updated);
                    if (!RefreshAccess()) return;
                    SetStatus(updated.Error ?? "The salt could not be saved.", true);
                    return;
                }
                _recordSave.AcknowledgeCommit();
            }

            if (ReloadAfterWrite(null, null, id, null))
            {
                SetStatus("Salt saved. Linked products show the current spelling; typed text elsewhere was not rewritten.", false);
                _recordSave.CompleteReset();
            }
        }
        catch (Exception exception)
        {
            _recordSave.ObserveException();
            _services.Log.Error("Catalog save did not finish its UI flow.", exception);
            SetStatus(_recordSave.WasAcknowledged
                ? "SAVED. The catalog change was stored, but the form did not finish. Verify before reopening this window; do not repeat the save."
                : "Catalog save outcome is unconfirmed. Verify before reopening this window; do not repeat the save.", true);
        }
    }

    private void ToggleFormula()
    {
        if (!RequireEdit()) return;
        if (SelectedFormula is null)
        {
            SetStatus("Pick a salt first.", true);
            return;
        }

        var id = SelectedFormula.Id;
        var name = SelectedFormula.Name;
        var bringBack = !SelectedFormula.Active;
        var result = _services.Products.SetFormulaActive(_user, id, bringBack);
        if (!result.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(result.Error ?? "The salt could not be changed.", true);
            return;
        }

        if (ReloadAfterWrite(null, null, id, null))
        {
            SetStatus(bringBack
                ? name + " is back. Former product links were not recreated."
                : name + " is put away. Product links were removed; typed salt text was kept.", false);
        }
    }

    private void NewBrand()
    {
        if (!RequireEdit()) return;
        SelectedBrand = null;
        _brandCompanyId = null;
        SelectedBrandCompany = null;
        BrandName = string.Empty;
        BrandOrderText = NextOrder(Brands.Select(row => row.SortOrder));
        SetStatus("New brand: enter a name and order, then Save.", false);
    }

    private void SaveBrand()
    {
        if (!RequireEdit()) return;
        if (!TryOrder(BrandOrderText, out var order))
        {
            SetStatus("Brand order must be a whole number.", true);
            return;
        }

        if (!_recordSave.TryBegin())
        {
            SetStatus("Verify the previous catalog save before reopening this window. Do not repeat the save.", true);
            return;
        }
        try
        {
            int id;
            EditVersion? brandVersion;
            if (SelectedBrand is null)
            {
                var added = _services.Products.AddBrand(_user, BrandName, order);
                if (!added.Ok)
                {
                    _recordSave.ObserveFailure(added);
                    if (!RefreshAccess()) return;
                    SetStatus(added.Error ?? "The brand could not be saved.", true);
                    return;
                }

                _recordSave.AcknowledgeCommit();
                id = added.Value;
                brandVersion = added.EditVersion;
            }
            else
            {
                id = SelectedBrand.Id;
                var updated = _services.Products.UpdateBrand(_user, id, BrandName, order, SelectedBrand.EditVersion);
                if (!updated.Ok)
                {
                    _recordSave.ObserveFailure(updated);
                    if (!RefreshAccess()) return;
                    SetStatus(updated.Error ?? "The brand could not be saved.", true);
                    return;
                }
                _recordSave.AcknowledgeCommit();
                brandVersion = updated.EditVersion;
            }

            var wantCompanyId = SelectedBrandCompany?.Id;
            if (wantCompanyId != _brandCompanyId)
            {
                var linked = _services.Products.SetBrandCompany(_user, id, wantCompanyId, brandVersion);
                if (!linked.Ok)
                {
                    if (ReloadAfterWrite(null, null, null, id))
                    {
                        SetStatus(linked.NoCommitConfirmed
                            ? "SAVED. Brand saved, but the company link failed: " + (linked.Error ?? "unknown error")
                            : "SAVED. Brand saved; the company link outcome is unconfirmed. Verify the name and link before reopening this window; do not repeat the whole save.", true);
                    }
                    else
                    {
                        SetStatus("SAVED. Brand saved; the company link and lists need verification. Do not repeat the whole save; close, refresh and review the name and link separately.", true);
                    }

                    return;
                }
            }

            if (ReloadAfterWrite(null, null, null, id))
            {
                SetStatus("Brand saved. Linked products show the current spelling; typed text elsewhere was not rewritten.", false);
                _recordSave.CompleteReset();
            }
        }
        catch (Exception exception)
        {
            _recordSave.ObserveException();
            _services.Log.Error("Catalog save did not finish its UI flow.", exception);
            SetStatus(_recordSave.WasAcknowledged
                ? "SAVED. The catalog change was stored, but the form did not finish. Verify before reopening this window; do not repeat the save."
                : "Catalog save outcome is unconfirmed. Verify before reopening this window; do not repeat the save.", true);
        }
    }

    private void ClearBrandCompany()
    {
        if (!RequireEdit()) return;
        SelectedBrandCompany = null;
        SetStatus("Company cleared from this form. Save the brand to keep it that way.", false);
    }

    private void ToggleBrand()
    {
        if (!RequireEdit()) return;
        if (SelectedBrand is null)
        {
            SetStatus("Pick a brand first.", true);
            return;
        }

        var id = SelectedBrand.Id;
        var name = SelectedBrand.Name;
        var bringBack = !SelectedBrand.Active;
        var result = _services.Products.SetBrandActive(_user, id, bringBack);
        if (!result.Ok)
        {
            if (!RefreshAccess()) return;
            SetStatus(result.Error ?? "The brand could not be changed.", true);
            return;
        }

        if (ReloadAfterWrite(null, null, null, id))
        {
            SetStatus(bringBack
                ? name + " is back. Former product links were not recreated."
                : name + " is put away. Product links were removed; typed brand text was kept.", false);
        }
    }

    /// <summary>Periodic access-only check; never reload/overwrite an allowed authored edit.</summary>
    public bool RefreshAccess()
    {
        var access = _services.Products.CheckCatalogAccess(_user);
        if (!access.Ok)
        {
            ClearManager(access.Error ?? "Current Products access is required.");
            return false;
        }
        CanEdit = _lastLoadSucceeded && access.Value;
        return true;
    }

    private bool RequireEdit()
    {
        if (!_recordSave.Ready)
        {
            SetStatus("Verify the previous catalog save before reopening this window. Do not repeat the save.", true);
            return false;
        }
        if (!RefreshAccess()) return false;
        if (CanEdit) return true;
        SetStatus("Current Products Owner/Manager access and an explicit successful Refresh are required before editing.", true);
        return false;
    }

    private void ClearManager(string error)
    {
        CanEdit = false;
        _lastLoadSucceeded = false;
        _loading = true;
        try
        {
            SelectedCategory = null;
            SelectedCompany = null;
            SelectedFormula = null;
            SelectedBrand = null;
            SelectedParent = null;
            SelectedBrandCompany = null;
            _brandCompanyId = null;
            Categories.Clear(); ParentOptions.Clear(); Companies.Clear();
            Formulas.Clear(); Brands.Clear(); ActiveCompanies.Clear();
            CategoryName = CompanyName = FormulaName = BrandName = string.Empty;
            CategoryOrderText = CompanyOrderText = FormulaOrderText = BrandOrderText = string.Empty;
            CategoryCountText = CompanyCountText = FormulaCountText = BrandCountText = "Catalogs not loaded";
            OnPropertyChanged(nameof(HasNoCategories));
            OnPropertyChanged(nameof(HasNoCompanies));
            OnPropertyChanged(nameof(HasNoFormulas));
            OnPropertyChanged(nameof(HasNoBrands));
        }
        finally { _loading = false; }
        SetStatus(error + " Unsaved catalog inputs were discarded. Refresh and review before editing.", true);
    }

    private bool ReloadAfterWrite(int? categoryId, int? companyId, int? formulaId, int? brandId)
    {
        try
        {
            if (Load(categoryId, companyId, formulaId, brandId)
                && (categoryId is null || SelectedCategory?.Id == categoryId)
                && (companyId is null || SelectedCompany?.Id == companyId)
                && (formulaId is null || SelectedFormula?.Id == formulaId)
                && (brandId is null || SelectedBrand?.Id == brandId)) return true;
            ClearManager("The saved catalog selection could not be reloaded.");
        }
        catch (Exception exception)
        {
            _services.Log.Error("Catalog change was saved but could not reload.", exception);
            ClearManager("The saved catalog could not be reloaded.");
        }
        SetStatus("SAVED. The catalog change was stored, but could not reload. Do not repeat the action; refresh and review first.", true);
        return false;
    }

    private static string NextOrder(IEnumerable<int> values)
    {
        var maximum = values.DefaultIfEmpty(0).Max();
        return maximum <= 999_999_990 ? (maximum + 10).ToString() : "0";
    }

    private static bool TryOrder(string text, out int order) => int.TryParse(text, out order) && order >= 0;

    private static string CountLabel(int total, int hidden, string singular)
    {
        var rows = total + " " + (total == 1 ? singular : singular + " rows");
        return hidden > 0 ? rows + " · " + hidden + " put away" : rows;
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText = text;
        IsStatusError = isError;
    }
}
