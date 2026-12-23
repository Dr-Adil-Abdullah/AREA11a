using System.ComponentModel;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

// empty-page: delegated - only the currently allowed tab may supply its empty hint.
/// <summary>D-50 container: current own-module tab visibility; business rules stay in child services.</summary>
public sealed class PartnersViewModel : ObservableObject, IEmptyPage
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly Action? _onChanged;
    private PartnerAccess _access = new();
    private int _selectedTab = -1;
    private CustomersViewModel? _customers;
    private RecoveryViewModel? _recovery;
    private SuppliersViewModel? _suppliers;
    private DoctorsViewModel? _doctors;

    public PartnersViewModel(AppServices services, User user, Action? onChanged = null)
    {
        _services = services;
        _user = user;
        _onChanged = onChanged;
        RefreshAccess();
    }

    public CustomersViewModel? Customers => _customers;
    public RecoveryViewModel? Recovery => _recovery;
    public SuppliersViewModel? Suppliers => _suppliers;
    public DoctorsViewModel? Doctors => _doctors;
    public bool HasCustomers => _access.Customers && Customers is not null;
    public bool HasRecovery => _access.Customers && Recovery is not null;
    public bool HasSuppliers => _access.Suppliers && Suppliers is not null;
    public bool HasDoctorsAndReps => Doctors is { } doctors && (doctors.CanSeeDoctors || doctors.CanSeeReps);
    public bool HasCustomerProfit => Doctors?.CanSeeProfit == true;

    /// <summary>One permission-filtered selection across all five sections of the People hub.</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            // Native TabControl may send -1 during binding churn. Never accept a denied tab index.
            if (SetProperty(ref _selectedTab, SelectAllowedTab(value)))
            {
                OnPropertyChanged(nameof(SelectedEmptyHint));
                OnPropertyChanged(nameof(EmptyHint));
            }
        }
    }

    private bool IsTabAllowed(int index) => index switch
    {
        0 => HasCustomers,
        1 => HasRecovery,
        2 => HasSuppliers,
        3 => HasDoctorsAndReps,
        4 => HasCustomerProfit,
        _ => false
    };

    private int SelectAllowedTab(int requested)
    {
        if (IsTabAllowed(requested)) return requested;
        if (HasCustomers) return 0;
        if (HasRecovery) return 1;
        if (HasSuppliers) return 2;
        if (HasDoctorsAndReps) return 3;
        if (HasCustomerProfit) return 4;
        return -1;
    }

    public EmptyHint? EmptyHint => SelectedEmptyHint;
    public EmptyHint? SelectedEmptyHint => SelectedTab switch
    {
        0 when HasCustomers => Customers?.EmptyHint,
        1 when HasRecovery => Recovery?.EmptyHint,
        2 when HasSuppliers => Suppliers?.EmptyHint,
        _ => null
    };

    public void RefreshAccess()
    {
        var result = _services.PartnerAccess.Read(_user);
        var next = result.Ok && result.Value is not null ? result.Value : new PartnerAccess();
        // A revoked branch is actively checked before it is detached. Detached objects are not
        // recallable capabilities; their own services still gate subsequent operations.
        if (!next.Customers && (_customers is not null || _recovery is not null))
        {
            _customers?.RefreshAccess();
            _recovery?.RefreshAccess();
            Unwatch(_customers);
            Unwatch(_recovery);
            _customers = null;
            _recovery = null;
        }
        if (!next.Suppliers && _suppliers is not null)
        {
            _suppliers.RefreshAccess();
            Unwatch(_suppliers);
            _suppliers = null;
        }
        _access = next;
        if (next.Customers)
        {
            if (_customers is null)
            {
                _customers = new CustomersViewModel(_services, _user, _onChanged);
                Watch(_customers);
            }
            if (_recovery is null)
            {
                _recovery = new RecoveryViewModel(_services, _user);
                Watch(_recovery);
            }
        }
        if (next.Suppliers && _suppliers is null)
        {
            _suppliers = new SuppliersViewModel(_services, _user, _onChanged);
            Watch(_suppliers);
        }
        if (_doctors is null)
        {
            // DoctorsViewModel resolves Customers, Products and Profit independently. Its service
            // checks remain the authority for every read/write; these flags only decide which tabs
            // to show alongside the partner tabs.
            _doctors = new DoctorsViewModel(_services, _user);
            Watch(_doctors);
        }
        else
        {
            _doctors.RefreshAccess();
        }
        OnPropertyChanged(nameof(Customers));
        OnPropertyChanged(nameof(Recovery));
        OnPropertyChanged(nameof(Suppliers));
        OnPropertyChanged(nameof(Doctors));
        OnPropertyChanged(nameof(HasCustomers));
        OnPropertyChanged(nameof(HasRecovery));
        OnPropertyChanged(nameof(HasSuppliers));
        OnPropertyChanged(nameof(HasDoctorsAndReps));
        OnPropertyChanged(nameof(HasCustomerProfit));
        SelectedTab = _selectedTab;
        OnPropertyChanged(nameof(SelectedEmptyHint));
        OnPropertyChanged(nameof(EmptyHint));
    }

    private void Watch(INotifyPropertyChanged child) => child.PropertyChanged += ChildChanged;
    private void Unwatch(INotifyPropertyChanged? child)
    {
        if (child is not null) child.PropertyChanged -= ChildChanged;
    }
    private void ChildChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasDoctorsAndReps));
        OnPropertyChanged(nameof(HasCustomerProfit));
        OnPropertyChanged(nameof(SelectedEmptyHint));
        OnPropertyChanged(nameof(EmptyHint));
    }
}
