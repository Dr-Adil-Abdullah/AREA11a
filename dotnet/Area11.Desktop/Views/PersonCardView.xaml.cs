using System.Windows;
using System.Windows.Controls;

namespace Area11.Desktop.Views;

/// <summary>
/// One person header for the three people cards (portion 7, D-127): name, up to three muted
/// lines, one metric and an actions slot. The photo slot falls back to initials, so every
/// customer / supplier / doctor reads the same. All colours come from the shared theme brushes.
/// </summary>
public sealed partial class PersonCardView : UserControl
{
    public PersonCardView()
    {
        InitializeComponent();
        HasPhoto = false;
    }

    public string DisplayName
    {
        get => (string)GetValue(DisplayNameProperty);
        set => SetValue(DisplayNameProperty, value);
    }

    public static readonly DependencyProperty DisplayNameProperty =
        DependencyProperty.Register(nameof(DisplayName), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty, OnDisplayNameChanged));

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public static readonly DependencyProperty CaptionProperty =
        DependencyProperty.Register(nameof(Caption), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    public string DetailLine
    {
        get => (string)GetValue(DetailLineProperty);
        set => SetValue(DetailLineProperty, value);
    }

    public static readonly DependencyProperty DetailLineProperty =
        DependencyProperty.Register(nameof(DetailLine), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    public string DetailLine2
    {
        get => (string)GetValue(DetailLine2Property);
        set => SetValue(DetailLine2Property, value);
    }

    public static readonly DependencyProperty DetailLine2Property =
        DependencyProperty.Register(nameof(DetailLine2), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    public string DetailLine3
    {
        get => (string)GetValue(DetailLine3Property);
        set => SetValue(DetailLine3Property, value);
    }

    public static readonly DependencyProperty DetailLine3Property =
        DependencyProperty.Register(nameof(DetailLine3), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    public string Metric
    {
        get => (string)GetValue(MetricProperty);
        set => SetValue(MetricProperty, value);
    }

    public static readonly DependencyProperty MetricProperty =
        DependencyProperty.Register(nameof(Metric), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    public string MetricLabel
    {
        get => (string)GetValue(MetricLabelProperty);
        set => SetValue(MetricLabelProperty, value);
    }

    public static readonly DependencyProperty MetricLabelProperty =
        DependencyProperty.Register(nameof(MetricLabel), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    public string MetricHint
    {
        get => (string)GetValue(MetricHintProperty);
        set => SetValue(MetricHintProperty, value);
    }

    public static readonly DependencyProperty MetricHintProperty =
        DependencyProperty.Register(nameof(MetricHint), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    /// <summary>The cover file path; an empty value shows the initials.</summary>
    public string? PhotoSource
    {
        get => (string?)GetValue(PhotoSourceProperty);
        set => SetValue(PhotoSourceProperty, value);
    }

    public static readonly DependencyProperty PhotoSourceProperty =
        DependencyProperty.Register(nameof(PhotoSource), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(null, OnPhotoChanged));

    public string Initials
    {
        get => (string)GetValue(InitialsProperty);
        set => SetValue(InitialsProperty, value);
    }

    public static readonly DependencyProperty InitialsProperty =
        DependencyProperty.Register(nameof(Initials), typeof(string), typeof(PersonCardView),
            new PropertyMetadata(string.Empty));

    public bool HasPhoto
    {
        get => (bool)GetValue(HasPhotoProperty);
        private set => SetValue(HasPhotoPropertyKey, value);
    }

    private static readonly DependencyPropertyKey HasPhotoPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(HasPhoto), typeof(bool), typeof(PersonCardView),
            new PropertyMetadata(false));

    public static readonly DependencyProperty HasPhotoProperty = HasPhotoPropertyKey.DependencyProperty;

    private static void OnDisplayNameChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((PersonCardView)d).Initials = ComputeInitials(e.NewValue as string);
    }

    private static void OnPhotoChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((PersonCardView)d).HasPhoto = !string.IsNullOrWhiteSpace(e.NewValue as string);
    }

    /// <summary>One or two letters built from the name; the pages rarely set Initials by hand.</summary>
    public static string ComputeInitials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length >= 2)
        {
            return string.Concat(words[0][..1].ToUpperInvariant(), words[1][..1].ToUpperInvariant());
        }

        var single = words[0];
        return single.Length >= 2 ? single[..2].ToUpperInvariant() : single.ToUpperInvariant();
    }
}
