using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Can run as the original standalone page or as the Doctors/Prescriptions section in People.</summary>
public partial class DoctorsView : UserControl
{
    public static readonly DependencyProperty EmbeddedProperty = DependencyProperty.Register(
        nameof(Embedded), typeof(bool), typeof(DoctorsView),
        new PropertyMetadata(false, OnEmbeddedChanged));

    private readonly DispatcherTimer _accessTimer;

    public DoctorsView()
    {
        _accessTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        InitializeComponent();
        _accessTimer.Tick += CheckAccess;
        Loaded += OnLoaded;
        Unloaded += (_, _) => _accessTimer.Stop();
        ApplyEmbeddedLayout();
    }

    /// <summary>When true, the outer People tabs own navigation and access refresh.</summary>
    public bool Embedded
    {
        get => (bool)GetValue(EmbeddedProperty);
        set => SetValue(EmbeddedProperty, value);
    }

    private static void OnEmbeddedChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is DoctorsView view) view.ApplyEmbeddedLayout();
    }

    private void ApplyEmbeddedLayout()
    {
        if (!IsInitialized) return;
        // Keep the page's Refresh action available inside People, just as Customers and Suppliers do.
        PageHeader.Visibility = Visibility.Visible;
        HeaderSectionTabs.SetInHeader(DoctorTabs, !Embedded);
        if (Embedded)
        {
            _accessTimer.Stop();
            if (ReferenceEquals(DoctorTabs.SelectedItem, CustomerProfitTab)) DoctorTabs.SelectedIndex = 0;
        }
        else if (IsLoaded)
        {
            CheckAccess(this, EventArgs.Empty);
            _accessTimer.Start();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        ApplyEmbeddedLayout();
        if (Embedded) return;
        CheckAccess(this, EventArgs.Empty);
        _accessTimer.Start();
    }

    private void CheckAccess(object? sender, EventArgs args)
    {
        if (DataContext is DoctorsViewModel viewModel) viewModel.RefreshAccess();
    }
}
