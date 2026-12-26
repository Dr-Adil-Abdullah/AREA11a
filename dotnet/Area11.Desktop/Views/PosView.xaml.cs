using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

public partial class PosView : UserControl
{
    private readonly DispatcherTimer _parkedAccessTimer;
    private PosViewModel? _layoutViewModel;

    public PosView()
    {
        InitializeComponent();
        SetGridZoom(1);
        _parkedAccessTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _parkedAccessTimer.Tick += (_, _) => CheckParkedAccess();
        Loaded += (_, _) =>
        {
            CheckParkedAccess();
            _parkedAccessTimer.Start();
            AttachSearchLayout();
        };
        Unloaded += (_, _) => _parkedAccessTimer.Stop();
        Unloaded += (_, _) => DetachSearchLayout();
    }

    private int _gridZoom;
    private void SetGridZoom(int step)
    {
        _gridZoom = Math.Clamp(step, 0, 2);
        Resources["SearchCardWidth"] = 260d + 40d * _gridZoom;
        Resources["SearchCardHeight"] = 208d + 44d * _gridZoom;
        Resources["SearchCardExtras"] = _gridZoom == 0 ? Visibility.Collapsed : Visibility.Visible;
        ZoomLabel.Text = new[] { "Small", "Normal", "Large" }[_gridZoom];
        ZoomOutButton.IsEnabled = _gridZoom > 0;
        ZoomInButton.IsEnabled = _gridZoom < 2;
    }

    private void ZoomOut(object sender, RoutedEventArgs e) => SetGridZoom(_gridZoom - 1);
    private void ZoomIn(object sender, RoutedEventArgs e) => SetGridZoom(_gridZoom + 1);
    private void ZoomGridWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0 || FindParent<ScrollBar>(e.OriginalSource as DependencyObject) != null) return;
        SetGridZoom(_gridZoom + Math.Sign(e.Delta));
        e.Handled = true;
    }

    private void AttachSearchLayout()
    {
        DetachSearchLayout();
        if (DataContext is not PosViewModel model)
        {
            return;
        }

        _layoutViewModel = model;
        model.PropertyChanged += OnLayoutPropertyChanged;
        model.SearchLayoutChanged += ApplySearchLayout;
        model.PaymentReviewRequested += OnPaymentReviewRequested;
        model.CashReceivedRequested += OnCashReceivedRequested;
        ApplySearchLayout();
    }

    private void DetachSearchLayout()
    {
        if (_layoutViewModel is null)
        {
            return;
        }

        _layoutViewModel.PropertyChanged -= OnLayoutPropertyChanged;
        _layoutViewModel.SearchLayoutChanged -= ApplySearchLayout;
        _layoutViewModel.PaymentReviewRequested -= OnPaymentReviewRequested;
        _layoutViewModel.CashReceivedRequested -= OnCashReceivedRequested;
        _layoutViewModel.DetachSearchLayout();
        _layoutViewModel = null;
    }

    private void OnPaymentReviewRequested()
    {
        if (!IsLoaded || !IsVisible) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!IsLoaded || !IsVisible || DataContext is not PosViewModel model || model.IsBlocked) return;
            CompleteSaleButton.BringIntoView();
            CompleteSaleButton.Focus();
        }));
    }

    private void OnCashReceivedRequested()
    {
        if (!IsLoaded || !IsVisible) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!IsLoaded || !IsVisible || DataContext is not PosViewModel model || model.IsBlocked) return;
            CashReceivedBox.BringIntoView();
            if (!CashReceivedBox.IsEnabled) return;
            SystemSounds.Beep.Play();
            CashReceivedBox.Focus();
            CashReceivedBox.SelectAll();
        }));
    }

    private void OnLayoutPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PosViewModel.IsSearchResultsOpen) or nameof(PosViewModel.SearchLayout))
        {
            ApplySearchLayout();
        }
    }

    private string CurrentLayout()
        => (DataContext as PosViewModel)?.SearchLayout ?? "side";

    /// <summary>
    /// One view, three placements. The reserved side pane and the two top-search overlays never
    /// co-exist; the cart itself is never rebuilt, so an in-flight bill survives a layout change.
    /// The static column definitions stay as they shipped; the runtime Width/Visibility below are
    /// what a non-default saved choice switches to.
    /// </summary>
    private void ApplySearchLayout()
    {
        var layout = CurrentLayout();
        var side = layout == "side";
        var resultsOpen = (_layoutViewModel ?? DataContext as PosViewModel)?.IsSearchResultsOpen == true;

        SearchColumn.MinWidth = side ? 200 : 0;
        SearchColumn.Width = side ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        WorkspaceGapColumn.Width = side ? new GridLength(8) : new GridLength(0);
        SearchResultsPanel.Visibility = side ? Visibility.Visible : Visibility.Collapsed;

        // The host's 50/50 rows give the dropdown card the top half of the cart; both are hidden
        // together so the card can never draw at full height (the 50% Length crash, 2026-12-02).
        SearchDropdownHost.Visibility = !side && layout == "dropdown" && resultsOpen
            ? Visibility.Visible
            : Visibility.Collapsed;
        SearchDropdownPanel.Visibility = SearchDropdownHost.Visibility;
        SearchFullscreenPanel.Visibility = !side && layout == "fullscreen" && resultsOpen
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    /// <summary>First button bound to a medicine row/card - never the panel's Close button.</summary>
    private static Button? FindFirstResultButton(DependencyObject? root)
    {
        if (root is null)
        {
            return null;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is Button { DataContext: Area11.Core.Models.Product } match)
            {
                return match;
            }

            var nested = FindFirstResultButton(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static bool FocusFirstResult(Border panel)
    {
        var button = FindFirstResultButton(panel);
        return button is not null && button.Focus();
    }

    private bool FocusOverlayFirstResult()
    {
        var panel = SearchDropdownPanel.Visibility == Visibility.Visible
            ? SearchDropdownPanel
            : SearchFullscreenPanel;
        if (panel.Visibility != Visibility.Visible)
        {
            return false;
        }

        var model = DataContext as PosViewModel;
        if (model is not null && model.SelectedProduct is null && model.Products.Count > 0)
        {
            model.SelectedProduct = model.Products[0];
        }

        return FocusFirstResult(panel);
    }

    private bool IsFocusWithinSearchOverlay()
        => SearchDropdownPanel.IsKeyboardFocusWithin || SearchFullscreenPanel.IsKeyboardFocusWithin;

    private void OnOverlayRowClick(object sender, RoutedEventArgs e)
    {
        // A row IS the Add gesture in the two full-cart layouts - one guarded AddCommand path,
        // the same one the Add button and Barcode Enter use.
        if (DataContext is PosViewModel viewModel && sender is FrameworkElement { DataContext: Area11.Core.Models.Product product })
        {
            viewModel.SelectedProduct = product;
            if (viewModel.AddCommand.CanExecute(null))
            {
                viewModel.AddCommand.Execute(null);
                FocusSearchAfterAdd();
            }
        }
    }
    private void CheckParkedAccess()
    {
        if (DataContext is PosViewModel model) { model.RefreshCurrentAccess(); model.RefreshParkedAccess(); }
    }

    private void OnCounterLoaded(object sender, RoutedEventArgs e)
    {
        // Only this view's load, not a child's. Never refocus on every property/selection change.
        if (!ReferenceEquals(e.OriginalSource, this)) return;
        if (DataContext is PosViewModel model) model.RefreshPricingDefaults();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (IsVisible && DataContext is PosViewModel { IsBlocked: false }
                && Window.GetWindow(this)?.IsActive == true)
                MedicineSearchBox.Focus();
        }));
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        // Command clears the text; the caret goes straight back into the box for the next scan.
        FocusSearchAfterAdd();
    }

    private void OnAddToCartClick(object sender, RoutedEventArgs e)
    {
        // The command runs after Click. A successful add clears SearchText; a refusal does not.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(FocusSearchAfterAdd));
    }

    private void FocusSearchAfterAdd()
    {
        if (!IsLoaded || !IsVisible || DataContext is not PosViewModel viewModel
            || viewModel.IsBlocked || viewModel.SearchText.Length != 0
            || Window.GetWindow(this)?.IsActive != true) return;
        MedicineSearchBox.Focus();
    }

    private void AddFocusedSearchMatch()
    {
        if (SearchMatchesGrid.SelectedItem is null
            || DataContext is not PosViewModel viewModel || viewModel.IsBlocked) return;
        if (viewModel.AddCommand.CanExecute(null))
        {
            // Same validation/stock/permissions path as the existing Add button, never a new sale path.
            viewModel.AddCommand.Execute(null);
            FocusSearchAfterAdd();
        }
    }

    private void OnSearchMatchDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        // Headers, scrollbars, empty space and photo-gallery buttons are not Add gestures.
        var row = FindParent<DataGridRow>(source);
        if (row is null || !ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(row), SearchMatchesGrid)
            || FindParent<ButtonBase>(source) is not null) return;
        e.Handled = true;
        SearchMatchesGrid.SelectedItem = row.Item;
        AddFocusedSearchMatch();
    }

    private void OnCartLineDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        var row = FindParent<DataGridRow>(source);
        if (row?.Item is not PosCartLine line || FindParent<ButtonBase>(source) is not null
            || FindParent<TextBox>(source) is not null
            || !ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(row), CartGrid)) return;
        e.Handled = true;
        if (DataContext is PosViewModel viewModel) viewModel.EditCartLine(line);
    }

    private static PosCartLine? LineUnder(DependencyObject element)
        => (element as FrameworkElement)?.DataContext as PosCartLine;

    private void OnCartQtyMinus(object sender, RoutedEventArgs e)
    {
        if (DataContext is PosViewModel viewModel)
        {
            viewModel.DecreaseLineQuantity(LineUnder((DependencyObject)sender));
        }
    }

    private void OnCartQtyPlus(object sender, RoutedEventArgs e)
    {
        if (DataContext is PosViewModel viewModel)
        {
            viewModel.IncreaseLineQuantity(LineUnder((DependencyObject)sender));
        }
    }

    private void OnCartQtyKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not PosViewModel viewModel) return;
        var line = LineUnder((DependencyObject)sender);
        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                viewModel.CommitLineQuantityFromEditor(line, interactive: true);
                break;
            case Key.Escape:
                e.Handled = true;
                viewModel.RevertLineQuantityEditor(line);
                break;
        }
    }

    private void OnCartQtyLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is PosViewModel viewModel)
        {
            // A typed 0 must not pop a dialog just because focus moved; revert and explain instead.
            viewModel.CommitLineQuantityFromEditor(LineUnder((DependencyObject)sender), interactive: false);
        }
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T match) return match;
            // ComboBox choices live in a Popup visual tree; retain their owning input for Escape/navigation.
            if (child is ComboBoxItem item && ItemsControl.ItemsControlFromItemContainer(item) is ComboBox owner)
                child = owner;
            else
                child = child is Visual ? VisualTreeHelper.GetParent(child) : LogicalTreeHelper.GetParent(child);
        }
        return null;
    }

    private static DataGridCell? FirstGridCell(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is DataGridCell cell) return cell;
            var nested = FirstGridCell(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static bool FocusGrid(DataGrid grid)
    {
        if (!grid.IsVisible || !grid.IsEnabled) return false;
        if (grid.Items.Count == 0) return grid.Focus();
        if (grid.SelectedItem is null) grid.SelectedIndex = 0;
        grid.ScrollIntoView(grid.SelectedItem);
        if (grid.Columns.Count > 0)
            grid.CurrentCell = new DataGridCellInfo(grid.SelectedItem, grid.Columns[0]);
        grid.UpdateLayout();
        var row = grid.ItemContainerGenerator.ContainerFromItem(grid.SelectedItem) as DataGridRow;
        // Focus the cell, not the card's photo button; Enter on the row must Add, not open photos.
        return (row is not null && FirstGridCell(row)?.Focus() == true) || grid.Focus();
    }

    private bool FocusSection(FrameworkElement section)
    {
        if (ReferenceEquals(section, SearchEntryPanel)) return MedicineSearchBox.Focus();
        if (ReferenceEquals(section, SearchResultsPanel)) return FocusGrid(SearchMatchesGrid);
        if (ReferenceEquals(section, CartPanel)) return FocusGrid(CartGrid);
        if (ReferenceEquals(section, CheckoutFields)) return CustomerSearchBox.Focus();
        if (ReferenceEquals(section, CheckoutMoney))
            return CashReceivedBox.IsEnabled ? CashReceivedBox.Focus() : CompleteSaleButton.Focus();
        return section.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private FrameworkElement[] CounterSections() => [SearchEntryPanel, SearchResultsPanel, CartPanel,
        CheckoutDetailsPanel, ParkedCartsPanel, CheckoutFields, CheckoutMoney, CounterActions];

    private bool MoveCounterSection(Key key)
    {
        // Stable reading order. Collapsed details and empty/hidden matches are skipped.
        var sections = CounterSections();
        var combo = FindParent<ComboBox>(Keyboard.FocusedElement as DependencyObject);
        var current = Array.FindIndex(sections, section => section.IsKeyboardFocusWithin
            || (combo is not null && section.IsAncestorOf(combo)));
        if (current < 0) return false; // Do not hijack another window or the application's shell.
        if (CartGrid.IsKeyboardFocusWithin
            && (!CartGrid.CommitEdit(DataGridEditingUnit.Cell, true)
                || !CartGrid.CommitEdit(DataGridEditingUnit.Row, true))) return true;
        // Leave a ComboBox cleanly: subsequent arrows must not keep editing its old popup.
        if (combo is not null) combo.IsDropDownOpen = false;
        var step = key is Key.Up or Key.Left ? -1 : 1;
        for (var index = current + step; index >= 0 && index < sections.Length; index += step)
        {
            var section = sections[index];
            if (!section.IsVisible || !section.IsEnabled) continue;
            if (ReferenceEquals(section, SearchResultsPanel)
                && (!SearchMatchesGrid.IsVisible || SearchMatchesGrid.Items.Count == 0)) continue;
            if (FocusSection(section)) return true;
        }
        return true; // At the boundary, stay in this section instead of selecting textbox text.
    }

    private void OnCounterPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is PosViewModel { IsBlocked: true }) return;
        var source = e.OriginalSource as DependencyObject;
        var arrow = e.Key is Key.Up or Key.Down or Key.Left or Key.Right;
        if (arrow && Keyboard.Modifiers == ModifierKeys.Shift)
        {
            e.Handled = MoveCounterSection(e.Key);
            return;
        }
        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            if (e.Key == Key.Down && MedicineSearchBox.IsKeyboardFocusWithin)
            {
                if (CurrentLayout() != "side" && SearchMatchesGrid.Items.Count > 0)
                {
                    e.Handled = FocusOverlayFirstResult();
                    return;
                }
                if (SearchMatchesGrid.IsVisible && SearchMatchesGrid.Items.Count > 0)
                {
                    e.Handled = FocusGrid(SearchMatchesGrid);
                    return;
                }
            }
            if (e.Key == Key.Enter && SearchMatchesGrid.IsKeyboardFocusWithin
                && FindParent<ButtonBase>(source) is null)
            {
                e.Handled = true;
                if (!e.IsRepeat) AddFocusedSearchMatch();
                return;
            }
            if (e.Key == Key.Enter && IsFocusWithinSearchOverlay()
                && FindParent<ButtonBase>(source) is null
                && DataContext is PosViewModel overlayModel)
            {
                e.Handled = true;
                if (!e.IsRepeat)
                {
                    if (overlayModel.SelectedProduct is null && overlayModel.Products.Count > 0)
                    {
                        overlayModel.SelectedProduct = overlayModel.Products[0];
                    }

                    if (overlayModel.AddCommand.CanExecute(null))
                    {
                        overlayModel.AddCommand.Execute(null);
                        FocusSearchAfterAdd();
                    }
                }

                return;
            }
            if (e.Key == Key.Enter && CartGrid.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                if (!e.IsRepeat && CartGrid.SelectedItem is PosCartLine line
                    && DataContext is PosViewModel cartModel) cartModel.EditCartLine(line);
                return;
            }
            // Native TextBox caret, ComboBox choices and DataGrid cell/row arrows are untouched.
            // Buttons/checks have no inner choices, so arrows may move to the next visible control.
            if (arrow && FindParent<ButtonBase>(source) is ButtonBase button)
            {
                var direction = e.Key switch
                {
                    Key.Up => FocusNavigationDirection.Up,
                    Key.Down => FocusNavigationDirection.Down,
                    Key.Left => FocusNavigationDirection.Left,
                    _ => FocusNavigationDirection.Right
                };
                var section = Array.Find(CounterSections(), candidate => candidate.IsKeyboardFocusWithin);
                if (section is not null && button.PredictFocus(direction) is UIElement target
                    && section.IsAncestorOf(target)) target.Focus();
                e.Handled = true; // Use Shift+arrow (or Tab) to leave this section.
                return;
            }
            if (e.Key == Key.Enter && FindParent<CheckBox>(source) is CheckBox checkBox)
            {
                e.Handled = true;
                if (!e.IsRepeat) checkBox.IsChecked = checkBox.IsChecked != true;
                return;
            }
        }
        // Escape first belongs to an open unit/payment list, then the customer-name matches.
        if (e.Key == Key.Escape && FindParent<ComboBox>(source) is ComboBox { IsDropDownOpen: true }) return;
        if (e.Key == Key.Escape && DataContext is PosViewModel customerModel && customerModel.IsCustomerSearchOpen)
        {
            customerModel.CloseCustomerSearchResultsCommand.Execute(null);
            CustomerSearchBox.Focus();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && DataContext is PosViewModel searchModel && searchModel.IsSearchResultsOpen)
        {
            var returnToSearch = SearchMatchesGrid.IsKeyboardFocusWithin || IsFocusWithinSearchOverlay();
            searchModel.CloseSearchResultsCommand.Execute(null);
            if (returnToSearch) MedicineSearchBox.Focus();
            e.Handled = true;
            return;
        }
        // Preview catches F4 and Shift+Enter before a focused ComboBox uses either key.
        // Both are only shortcuts to the same guarded command, never another save path.
        var completeShortcut = (e.Key == Key.F4 && Keyboard.Modifiers == ModifierKeys.None)
            || (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Shift);
        if (!completeShortcut)
        {
            return;
        }
        e.Handled = true;
        if (e.IsRepeat || DataContext is not PosViewModel viewModel)
        {
            return;
        }
        if (!CartGrid.CommitEdit(DataGridEditingUnit.Cell, true)
            || !CartGrid.CommitEdit(DataGridEditingUnit.Row, true))
        {
            return;
        }
        if (viewModel.CompleteCommand.CanExecute(null))
        {
            viewModel.CompleteCommand.Execute(null);
        }
    }
}
