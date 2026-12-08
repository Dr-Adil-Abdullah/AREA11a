using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>Edits a proposal only; the caller quotes the whole cart through Core before acceptance.</summary>
// empty-page: none - this owned item-edit form always shows a proposal or a validation message.
public sealed class LinePricingViewModel : ObservableObject
{
    private readonly Func<string, long, decimal, string, ServiceResult<SaleLinePricing>> _quote;
    private string _mode, _basis, _rate, _percent, _preview = string.Empty;
    private bool _savePermanently;

    public LinePricingViewModel(string appName, string title, string reference, string mode, string basis, string rate,
        decimal percent, Func<string, long, decimal, string, ServiceResult<SaleLinePricing>> quote,
        long savedRatePaisa = 0, double quantity = 1, long masterRetailPaisa = 0,
        bool canSavePermanently = false, string? saveBlockedReason = null)
    {
        MasterRetailPaisa = masterRetailPaisa;
        CanSavePermanently = canSavePermanently;
        SaveBlockedReason = saveBlockedReason;
        WindowTitle = (string.IsNullOrWhiteSpace(appName) ? BuildInfo.WindowTitle : appName) + " — Item price / discount";
        Title = title;
        SavedRatePaisa = savedRatePaisa;
        Quantity = quantity;
        Reference = reference;
        _mode = mode;
        _basis = basis;
        _rate = rate;
        _percent = percent.ToString("0.##", CultureInfo.InvariantCulture);
        _quote = quote;
        ApplyCommand = new RelayCommand(Apply);
        ResetCommand = new RelayCommand(() => { Mode = "normal"; Apply(); });
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(false));
        RefreshPreview();
    }

    public string WindowTitle { get; }
    public string Title { get; }
    public string Reference { get; }

    /// <summary>The line's shelf rate and quantity, so the dialog can state Original and the discount live.</summary>
    public long SavedRatePaisa { get; }

    public double Quantity { get; }
    public IReadOnlyList<string> Modes { get; } = new[] { "normal", "manual", "discount" };
    public IReadOnlyList<string> Bases { get; } = new[] { "profit", "retail" };
    public string Mode { get => _mode; set { if (SetProperty(ref _mode, value)) RefreshPreview(); } }
    public string Basis { get => _basis; set { if (SetProperty(ref _basis, value)) RefreshPreview(); } }

    // A typed rate/percentage IS the cashier's intent: no silent discard while the ComboBox is still
    // on "normal". Typing a number into either field now switches the mode it belongs to, and the
    // Preview states exactly what Apply will do.
    public string Rate
    {
        get => _rate;
        set
        {
            if (!SetProperty(ref _rate, value)) return;
            if (Mode != "manual" && Money.TryParse(value ?? string.Empty, out var rate) && rate > 0)
            {
                _mode = "manual";
                OnPropertyChanged(nameof(Mode));
            }
            RefreshPreview();
        }
    }

    public string Percent
    {
        get => _percent;
        set
        {
            if (!SetProperty(ref _percent, value)) return;
            if (Mode != "discount" && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var percent) && percent > 0m)
            {
                _mode = "discount";
                OnPropertyChanged(nameof(Mode));
            }
            RefreshPreview();
        }
    }
    /// <summary>The medicine's own stored retail rate (one base unit), as the Products page holds it.</summary>
    public long MasterRetailPaisa { get; }

    /// <summary>
    /// "Save this price permanently?" - OFF every time the dialog opens (the owner's words), so a
    /// counter edit changes THIS bill only unless the cashier deliberately ticks it.
    /// </summary>
    public bool SavePermanently
    {
        get => _savePermanently;
        set
        {
            if (_savePermanently == value) return;
            _savePermanently = value;
            OnPropertyChanged(nameof(SavePermanently));
            OnPropertyChanged(nameof(SavePermanentlyText));
            RefreshPreview();
        }
    }

    /// <summary>
    /// True only when the owner/manager may write the master price and a valid per-unit rate exists.
    /// A cashier with rate-edit rights still bills at the new rate; the shelf itself is the owner's.
    /// </summary>
    public bool CanSavePermanently { get; }

    /// <summary>Why the box is unavailable (permission), or null - shown under the box, never guessed.</summary>
    public string? SaveBlockedReason { get; }

    /// <summary>The sentence the cashier reads next to the tick.</summary>
    public string SavePermanentlyText => SavePermanently
        ? "Permanent: the medicine's saved price will become " + Money.Format(MasterPriceAfterPaisa)
          + " (today " + Money.Format(MasterRetailPaisa) + ")."
        : "This bill only: the medicine's saved price stays " + Money.Format(MasterRetailPaisa) + ".";

    /// <summary>
    /// The master price this tick would write: the typed final rate converted back from the line's
    /// unit to one base unit. 0 when the dialog cannot compute it - a permanent save is then refused
    /// rather than writing a guessed number.
    /// </summary>
    public long MasterPriceAfterPaisa { get; private set; }

    public bool SavePermanentlyAccepted => SavePermanently && CanSavePermanently && MasterPriceAfterPaisa > 0;

    /// <summary>Base units inside the line's selected unit (box / strip / unit) - 1 if unknown.</summary>
    public double PerUnit { get; init; } = 1;

    /// <summary>
    /// Converts one selected-unit rate back to one base-unit rate - the SAME helper the tests hold,
    /// so the dialog and the saved shelf price can never disagree about rounding.
    /// </summary>
    public static long MasterFromUnitPrice(long unitRatePaisa, double perUnit) =>
        LineMoneyDisplay.ShelfPriceFromUnitRate(unitRatePaisa, perUnit);

    public string Preview { get => _preview; private set => SetProperty(ref _preview, value); }
    public RelayCommand ApplyCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand CancelCommand { get; }
    public Action<bool>? CloseRequested { get; set; }
    public bool Accepted { get; private set; }
    public long RatePaisa { get; private set; }
    public decimal DiscountPercent { get; private set; }

    private bool RefreshPreview()
    {
        var rate = 0m;
        var percent = 0m;
        if ((Mode == "manual" && (!Money.TryParse(Rate, out rate) || rate <= 0 || rate > long.MaxValue / 100m))
            || (Mode == "discount" && !decimal.TryParse(Percent, NumberStyles.Number, CultureInfo.InvariantCulture, out percent)))
        { Preview = "Enter a valid positive rate and a numeric discount percentage."; return false; }
        RatePaisa = Mode == "manual" ? Money.ToPaisa(rate) : 0;
        DiscountPercent = Mode == "discount" ? percent : 0;

        // The permanent price is one number per medicine (one base unit). The typed rate is per the
        // line's selected unit, so it is converted back; an unknown pack means we do NOT guess and
        // the permanent tick is refused instead of writing a wrong shelf price.
        MasterPriceAfterPaisa = MasterRetailPaisa > 0 && PerUnit > 0
            ? MasterFromUnitPrice(RatePaisa, PerUnit)
            : 0;
        OnPropertyChanged(nameof(MasterPriceAfterPaisa));
        OnPropertyChanged(nameof(SavePermanentlyText));
        OnPropertyChanged(nameof(SavePermanentlyAccepted));
        var quote = _quote(Mode, RatePaisa, DiscountPercent, Basis);
        if (!quote.Ok || quote.Value is null) { Preview = quote.Error ?? "This change is not allowed."; return false; }

        // Always state explicitly what Apply will do to the item - the counter must never guess.
        var savedAs = Mode switch
        {
            "manual" => "Saved as: final rate " + Money.Format(RatePaisa) + " per unit (no bill discount on this item).",
            "discount" => "Saved as: this item's " + DiscountPercent.ToString("0.##", CultureInfo.InvariantCulture)
                + "% " + (Basis == "profit" ? "profit" : "selling total (retail)") + " discount (no bill discount on this item).",
            _ => "Saved as: normal price (bill discount applies, if any)."
        };
        var line = quote.Value;

        // The same four numbers the cart grid will show, so the cashier sees the give-away BEFORE
        // pressing Apply: Original is always the shelf rate, never what is being typed here.
        if (SavedRatePaisa > 0)
        {
            var original = LineMoneyDisplay.OriginalPaisa(Quantity, SavedRatePaisa);
            var (originalText, discountText, percentText) = LineMoneyDisplay.Texts(original, line.NetPaisa);
            // The owner's four cells, each named on its own line so none of them can be missed:
            // Original (saved), Discount (Rs), Discount % and Final. Original never follows the edit.
            Preview = savedAs
                + "\nOriginal price: " + originalText
                + "\nDiscount: " + discountText
                + "\nDiscount %: " + percentText
                + "\nFinal price: " + Money.Format(line.NetPaisa);
        }
        else
        {
            Preview = savedAs;
        }

        Preview += "\nThis line before bill rounding/points: " + Money.Format(line.NetPaisa);
        if (line.CostKnown)
            Preview += "\nActual allocated batch cost: " + Money.Format(line.CostPaisa);
        if (line.ProfitKnown)
        {
            var margin = line.NetPaisa > 0 ? line.ProfitPaisa * 100m / line.NetPaisa : 0;
            Preview += "\nGross profit: " + Money.Format(line.ProfitPaisa)
                + " · margin on selling amount: " + margin.ToString("0.##", CultureInfo.InvariantCulture) + "%";
        }
        return true;
    }

    private void Apply()
    {
        if (!RefreshPreview()) return;
        Accepted = true;
        CloseRequested?.Invoke(true);
    }
}
