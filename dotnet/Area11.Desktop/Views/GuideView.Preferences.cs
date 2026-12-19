using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Area11.Core.Utils;

namespace Area11.Desktop.Views;

public partial class GuideView
{
    private GuidePreferences _preferences = new();
    private GuidePreferenceContext? _preferenceContext;
    private bool _preferencesLoaded;
    private readonly Dictionary<string, Color> _systemGuideColors = new();

    private void InitializeGuideBrushes()
    {
        // Guide-local resources only; consumers use DynamicResource and WPF may freeze a brush.
        foreach (var key in new[] { "CanvasBrush", "SurfaceBrush", "TextBrush", "MutedBrush", "LineBrush", "BrandBrush", "BrandDarkBrush", "BrandEmphasisBrush", "BrandSoftBrush" })
        {
            if (GuideBrush(key) is not SolidColorBrush original) continue;
            _systemGuideColors[key] = original.Color;
            Resources[key] = new SolidColorBrush(original.Color);
        }
    }

    private void OnGuideLoaded(object sender, RoutedEventArgs e)
    {
        if (_preferencesLoaded) return;
        _preferencesLoaded = true;
        try
        {
            _preferenceContext = GuidePreferenceContext.Capture(this);
            var read = _preferenceContext.Store.Read();
            _preferences = read.Value;
            PreferenceNoticeText.Text = read.Warning ?? (_preferenceContext.PcFallback
                ? "قابلِ اعتماد لاگ اِن نہیں ملا؛ یہ اسی PC/Windows اکاؤنٹ کی گائیڈ پسند ہے۔" : string.Empty);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
        {
            PreferenceNoticeText.Text = "گائیڈ کی پسند دستیاب نہیں؛ عارضی اصل ترتیب ہے۔";
        }
        ApplyGuidePreferences();
        // No saved open sidebar, selected topic or business route is restored.
        ApplySidebarLayout();
        UpdateGuideMeasurements();
    }

    private void ApplyGuidePreferences()
    {
        foreach (var entry in _systemGuideColors)
        {
            var colour = entry.Value;
            if (_preferences.Theme == "Dark") colour = entry.Key switch
            {
                "CanvasBrush" => Color.FromRgb(24, 31, 35),
                "SurfaceBrush" => Color.FromRgb(32, 41, 46),
                "TextBrush" => Color.FromRgb(238, 243, 245),
                "MutedBrush" => Color.FromRgb(184, 199, 205),
                "LineBrush" => Color.FromRgb(100, 122, 133),
                "BrandBrush" or "BrandDarkBrush" => Color.FromRgb(154, 208, 225),
                "BrandSoftBrush" => Color.FromRgb(44, 66, 75),
                _ => colour
            };
            else if (_preferences.Theme == "Light") colour = entry.Key switch
            {
                "CanvasBrush" => Color.FromRgb(246, 248, 249),
                "SurfaceBrush" => Colors.White,
                "TextBrush" => Color.FromRgb(38, 49, 55),
                "MutedBrush" => Color.FromRgb(87, 105, 115),
                "LineBrush" => Color.FromRgb(164, 180, 188),
                _ => colour
            };
            // High contrast always wins over the locally chosen palette.
            if (SystemParameters.HighContrast) colour = entry.Key switch
            {
                "CanvasBrush" or "SurfaceBrush" or "BrandSoftBrush" => SystemColors.WindowColor,
                "TextBrush" or "MutedBrush" or "LineBrush" or "BrandBrush" or "BrandDarkBrush" => SystemColors.WindowTextColor,
                _ => colour
            };
            // Never mutate a resource brush: WPF templates/documents may have frozen it.
            // Replacement updates DynamicResource consumers without rebuilding their content/focus.
            Resources[entry.Key] = new SolidColorBrush(colour);
        }
        Reader.Zoom = 100.0 * _preferences.TextSize / 17;
        UpdateHomeColumns();
        GuidePreferencesButton.ToolTip = "صرف گائیڈ — کالم: " + (_preferences.Columns == 0 ? "Auto" : _preferences.Columns.ToString())
            + "، ابھی: " + RootGrid.Columns + "؛ مضمون کا متن: " + _preferences.TextSize;
    }

    private void ChangeGuidePreferences(GuidePreferences value)
    {
        _preferences = value;
        ApplyGuidePreferences();
        if (_preferenceContext is null || !_preferenceContext.CanWrite())
        {
            PreferenceNoticeText.Text = "پسند عارضی ہے؛ اصل لاگ اِن دستیاب نہیں، محفوظ نہیں کی گئی۔";
            return;
        }
        PreferenceNoticeText.Text = _preferenceContext.Store.Write(value) ?? "صرف گائیڈ کی پسند اسی PC پر محفوظ ہو گئی۔";
    }

    private void OnGuidePreferences(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft };
        var columns = new MenuItem { Header = "ہوم کے کالم — جگہ کم ہو تو عارضی کمی" };
        foreach (var count in new[] { 0, 2, 3 })
        {
            var item = new MenuItem { Header = count == 0 ? "Auto" : count.ToString(), IsCheckable = true, IsChecked = _preferences.Columns == count };
            item.Click += (_, _) => ChangeGuidePreferences(_preferences with { Columns = count });
            columns.Items.Add(item);
        }
        menu.Items.Add(columns);
        var text = new MenuItem { Header = "مضمون کا متن" };
        foreach (var size in new[] { 17, 20 })
        {
            var item = new MenuItem { Header = size == 17 ? "معمول" : "بڑا", IsCheckable = true, IsChecked = _preferences.TextSize == size };
            item.Click += (_, _) => ChangeGuidePreferences(_preferences with { TextSize = size });
            text.Items.Add(item);
        }
        menu.Items.Add(text);
        var theme = new MenuItem { Header = "صرف گائیڈ کا رنگ" };
        foreach (var name in new[] { "System", "Light", "Dark" })
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = _preferences.Theme == name };
            item.Click += (_, _) => ChangeGuidePreferences(_preferences with { Theme = name });
            theme.Items.Add(item);
        }
        menu.Items.Add(theme);
        var reset = new MenuItem { Header = "صرف گائیڈ کی پسند اصل کریں" };
        reset.Click += (_, _) => ChangeGuidePreferences(new());
        menu.Items.Add(new Separator()); menu.Items.Add(reset);
        menu.PlacementTarget = GuidePreferencesButton; menu.IsOpen = true;
    }

    private void OnOpenGuideSearch(object sender, RoutedEventArgs e) => OpenGuideSearch();

    private void OpenGuideSearch()
    {
        if (!_sidebar.IsOpen) _sidebar.Toggle();
        ApplySidebarLayout();
        if (SearchBox.IsEnabled) { SearchBox.Focus(); SearchBox.SelectAll(); }
    }

    private void OnGuideMeasurements(object sender, ToolTipEventArgs e) => UpdateGuideMeasurements();

    private void UpdateGuideMeasurements()
    {
        if (!IsLoaded) return;
        var close = CloseGuideButton.TranslatePoint(new Point(), GuideHeader);
        var back = BackButton.TranslatePoint(new Point(), GuideHeader);
        MetadataText.ToolTip = $"Actual WPF DIPs — header {GuideHeader.ActualWidth:0.#} × {GuideHeader.ActualHeight:0.#}; "
            + $"body {GuideBody.ActualWidth:0.#} × {GuideBody.ActualHeight:0.#}; sidebar actual {SidebarPanel.ActualWidth:0.#}, reservation {SidebarColumn.ActualWidth:0.#}; "
            + $"home width {RootGrid.ActualWidth:0.#}, columns {RootGrid.Columns}; Back x={back.X:0.#}, Close x={close.X:0.#}. "
            + "Panel260/Gap16/Pin budgets remain initial acceptance budgets, not a verified Windows fit.";
    }
}
