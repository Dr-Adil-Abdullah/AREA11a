using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// A medicine / item. Stock is NOT stored here — it is the sum of the live batches
/// (Spec 5.1.2), so <see cref="StockBase"/> is filled by the query, never written.
/// </summary>
public sealed class Product
{
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion? EditVersion { get; internal set; }

    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Generic { get; set; }

    public string? Brand { get; set; }

    public string? Barcode { get; set; }

    public int? CategoryId { get; set; }

    public int? CompanyId { get; set; }

    /// <summary>Explicit salt link, or null for legacy typed text. Never guessed from the text.</summary>
    public int? GenericFormulaId { get; set; }

    /// <summary>Explicit brand link, or null for legacy typed text. Never guessed from the text.</summary>
    public int? BrandId { get; set; }

    /// <summary>Explicit preferred supplier, or null. Purchase history never sets this (P9).</summary>
    public int? PreferredSupplierId { get; set; }

    public string? CategoryName { get; set; }

    /// <summary>Additional filter-only tags; never joined into financial category totals.</summary>
    public string? CategoryTags { get; set; }

    /// <summary>Loaded explicitly by ProductService.Get for the edit form.</summary>
    public List<int> CategoryTagIds { get; set; } = new();

    public string? CompanyName { get; set; }

    public string CategoryLabel => CategoryName ?? "Uncategorised";

    public string CompanyLabel => CompanyName ?? "No company";

    public string? RackNo { get; set; }

    public string? Room { get; set; }

    /// <summary>Current cabinet/bin summary, loaded in one grouped read for list and POS searches.</summary>
    // These are read projections, not persisted product fields. Keep them out of AuditDiff and
    // product snapshots; the location service writes its own append-only location audit records.
    [System.Text.Json.Serialization.JsonIgnore]
    public string LocationSummary { get; set; } = "Not placed";

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasCurrentLocations { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public string LocationSearchText { get; set; } = string.Empty;

    /// <summary>Current assigned quantity across active batches; never a second stock total.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double AssignedStockBase { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public double UnassignedStockBase => StockBase - AssignedStockBase;

    [System.Text.Json.Serialization.JsonIgnore]
    public string LocationSummaryLabel
    {
        get
        {
            if (HasCurrentLocations && !string.IsNullOrWhiteSpace(LocationSummary)) return LocationSummary;
            // A product saved before cabinet/bin assignments may still have only its legacy text.
            // Keep that compatibility without presenting Rack/Room as a second current location.
            if (!string.IsNullOrWhiteSpace(LocationSummary)
                && !string.Equals(LocationSummary, "Not placed", StringComparison.Ordinal))
                return LocationSummary;
            var rack = string.IsNullOrWhiteSpace(RackNo) ? string.Empty : "Rack " + RackNo.Trim();
            var room = string.IsNullOrWhiteSpace(Room) ? string.Empty : Room.Trim();
            if (rack.Length == 0) return room.Length == 0 ? "Not placed" : room;
            return room.Length == 0 ? rack : rack + " · " + room;
        }
    }

    public string? PackSizeLabel { get; set; }

    public string BaseUnit { get; set; } = "tablet";

    /// <summary>Descriptive strength/volume only; it never converts stock into mL or another unit.</summary>
    public double StrengthValue { get; set; }

    public string StrengthUnit { get; set; } = string.Empty;

    public string StrengthLabel => StrengthValue > 0 && !string.IsNullOrWhiteSpace(StrengthUnit)
        ? Qty.Edit(StrengthValue) + " " + StrengthUnit
        : string.Empty;

    /// <summary>Descriptive variant text only; it is not a relationship or a stock conversion.</summary>
    public string VariantLabel
    {
        get
        {
            var strength = StrengthLabel;
            var pack = (PackSizeLabel ?? string.Empty).Trim();
            if (strength.Length == 0)
            {
                return pack;
            }

            return pack.Length == 0 ? strength : strength + " · " + pack;
        }
    }

    /// <summary>Unambiguous text for product pickers when two variants share a medicine name.</summary>
    public string ProductChoiceLabel => VariantLabel.Length == 0 ? Name : Name + " — " + VariantLabel;

    /// <summary>1 Box = ? strips/inner packs.</summary>
    public int BoxStrips { get; set; }

    /// <summary>1 Strip = ? base units.</summary>
    public int StripTablets { get; set; }

    /// <summary>Masked in denied read projections, not the authoritative purchase/sale cost.</summary>
    public long CostPaisa { get; set; }

    public bool CostKnown { get; set; }

    public bool MarginKnown { get; set; }

    /// <summary>Projected before cost masking; independent Profit permission controls this value.</summary>
    public decimal MarginPercent { get; set; }

    public long RetailPaisa { get; set; }

    public long VipPaisa { get; set; }

    public long DoctorPaisa { get; set; }

    /// <summary>Only marked products qualify for the separate Doctor points ledger.</summary>
    public bool IsPrescription { get; set; }

    public double ReorderLevel { get; set; }

    public bool TrackExpiry { get; set; } = true;

    public bool Active { get; set; } = true;

    // Stock directory projections. These are read-only and deliberately excluded from product
    // snapshots/diffs; the directory service fills them without turning them into product writes.
    [System.Text.Json.Serialization.JsonIgnore]
    public string? CreatedAt { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? NearestExpiryDate { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? LastSoldDate { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? LastPurchaseDate { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasNearExpiry { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasExpired { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasUnassignedLocation { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public double TotalSoldBase { get; internal set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public string ActiveLabel => Active ? "Active" : "Closed";
    [System.Text.Json.Serialization.JsonIgnore]
    public string LastSoldLabel => string.IsNullOrWhiteSpace(LastSoldDate) ? "Never Sold" : LastSoldDate;
    [System.Text.Json.Serialization.JsonIgnore]
    public string LastPurchaseLabel => string.IsNullOrWhiteSpace(LastPurchaseDate) ? "No Purchase" : LastPurchaseDate;
    [System.Text.Json.Serialization.JsonIgnore]
    public string NearestExpiryLabel => string.IsNullOrWhiteSpace(NearestExpiryDate) ? "—" : NearestExpiryDate;
    [System.Text.Json.Serialization.JsonIgnore]
    public string TotalSoldLabel => Qty.Format(TotalSoldBase);
    [System.Text.Json.Serialization.JsonIgnore]
    public string DirectoryDetailsLabel =>
        "Last sold: " + LastSoldLabel + " · Sold: " + TotalSoldLabel + " " + BaseUnit
        + " · Last purchase: " + LastPurchaseLabel + " · Expiry: " + NearestExpiryLabel;

    /// <summary>First active gallery file name; the database never stores a machine-specific path.</summary>
    public string? PhotoFileName { get; set; }

    /// <summary>Resolved by the desktop shell for a thumbnail; not a database column.</summary>
    public string? PhotoPath { get; set; }

    public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoPath);

    public bool HasNoPhoto => !HasPhoto;

    /// <summary>Live shelf stock in base units (sum of batches).</summary>
    public double StockBase { get; set; }

    public double UnitsPerStrip => Math.Max(1, StripTablets);

    public double UnitsPerBox => Math.Max(1, BoxStrips) * Math.Max(1, StripTablets);

    /// <summary>One shared box/strip/unit conversion for screen quotes and the committed sale.</summary>
    public double QuantityPerSelectedUnit(string? unit) =>
        QuantityPerSelectedUnit(unit, BoxStrips, StripTablets);

    public static double QuantityPerSelectedUnit(string? unit, int boxStrips, int stripTablets) =>
        unit?.Trim().ToLowerInvariant() switch
        {
            "box" => boxStrips > 0 ? (double)(Math.Max(1, boxStrips) * Math.Max(1, stripTablets)) : 1d,
            "strip" => (double)Math.Max(1, stripTablets),
            _ => 1d
        };

    public string PackLabel =>
        BoxStrips > 0 && StripTablets > 0
            ? $"1 box = {BoxStrips} strip = {UnitsPerBox:0.###} {BaseUnit}"
            : $"unit: {BaseUnit}";

    public string StockLabel => $"{StockBase:0.###} {BaseUnit}";

    public string CostText => CostKnown ? Money.Format(CostPaisa) : "hidden";

    public string RetailText => Money.Format(RetailPaisa);

    public string VipText => Money.Format(VipPaisa);

    public string DoctorText => Money.Format(DoctorPaisa);

    public string MarginLabel
    {
        get
        {
            if (!MarginKnown || RetailPaisa <= 0)
            {
                return "—";
            }

            return $"{MarginPercent:0.#}%";
        }
    }

    public override string ToString() => Name;
}

/// <summary>
/// Partial update payload (Spec 8.1.4.1): only the fields that are not null are written,
/// so a price change can never zero the pack formula, cost or rack.
/// </summary>
public sealed class ProductPatch
{
    public string? Name { get; set; }

    public string? Generic { get; set; }

    public string? Brand { get; set; }

    public string? Barcode { get; set; }

    public int? CategoryId { get; set; }

    /// <summary>Null = leave tags unchanged; an empty list = remove all additional tags.</summary>
    public List<int>? CategoryTagIds { get; set; }

    public int? CompanyId { get; set; }

    /// <summary>Link this product to a salt, or null to leave the link unchanged.</summary>
    public int? GenericFormulaId { get; set; }

    /// <summary>Link this product to a brand, or null to leave the link unchanged.</summary>
    public int? BrandId { get; set; }

    /// <summary>True drops the salt link and keeps the typed text (re-linking sets the id instead).</summary>
    public bool ClearGenericFormula { get; set; }

    /// <summary>True drops the brand link and keeps the typed text.</summary>
    public bool ClearBrand { get; set; }

    /// <summary>Link this product to a preferred supplier, or null to leave it unchanged.</summary>
    public int? PreferredSupplierId { get; set; }

    /// <summary>True drops the preferred supplier. History rows are never touched.</summary>
    public bool ClearPreferredSupplier { get; set; }

    public string? RackNo { get; set; }

    public string? Room { get; set; }

    /// <summary>Null leaves locations unchanged; an empty list clears all current location lines.</summary>
    public List<ProductLocationLineInput>? Locations { get; set; }

    public string? PackSizeLabel { get; set; }

    public string? BaseUnit { get; set; }

    /// <summary>Zero with an empty StrengthUnit clears the optional descriptive strength.</summary>
    public double? StrengthValue { get; set; }

    public string? StrengthUnit { get; set; }

    public int? BoxStrips { get; set; }

    public int? StripTablets { get; set; }

    public long? CostPaisa { get; set; }

    public long? RetailPaisa { get; set; }

    public long? VipPaisa { get; set; }

    public long? DoctorPaisa { get; set; }

    public bool? IsPrescription { get; set; }

    public double? ReorderLevel { get; set; }

    public bool? TrackExpiry { get; set; }

    /// <summary>Legacy payload field. Lifecycle changes are refused here; use ProductService.SetProductActive.</summary>
    public bool? Active { get; set; }
}
