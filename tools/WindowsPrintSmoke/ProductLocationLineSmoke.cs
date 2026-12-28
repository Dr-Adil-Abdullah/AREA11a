using System.Windows.Controls;
using Area11.Core.Models;
using Area11.Desktop.ViewModels;

/// <summary>
/// Synthetic Product Edit → Locations selection checks. This runs the real Desktop view model on
/// Windows; it does not open a shop database, a dialog or a real user session.
/// </summary>
internal static class ProductLocationLineSmoke
{
    private static int _checks;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Product location smoke: " + name);
        _checks++;
        Console.WriteLine("PASS product location: " + name);
    }

    public static int Run()
    {
        var activeBin = new ProductLocationBinOption
        {
            Id = 11, CabinetId = 1, CabinetName = "New cabinet", Label = "A1", Active = true
        };
        var oldBin = new ProductLocationBinOption
        {
            Id = 22, CabinetId = 2, CabinetName = "Old cabinet", Label = "Old 1", Active = false
        };
        var cabinets = new[]
        {
            new ProductLocationCabinetOption
            {
                Id = 1, Name = "New cabinet", Active = true,
                Bins = new List<ProductLocationBinOption> { activeBin }
            },
            new ProductLocationCabinetOption
            {
                Id = 2, Name = "Old cabinet", Active = false,
                Bins = new List<ProductLocationBinOption> { oldBin }
            }
        };
        var batches = new[]
        {
            new ProductLocationBatchOption { Id = 31, BatchNo = "B-1", Active = true }
        };

        // An existing row is restored by IDs, not by matching display text. The old cabinet/bin is
        // still present and marked inactive so the owner can see the saved assignment explicitly.
        var existing = new ProductLocationLineViewModel(() => { });
        existing.Load(new ProductLocationLine
        {
            LocationId = 41, CabinetId = 2, BinId = 22, BatchId = 31, QuantityBase = 2
        }, cabinets, batches);
        Check(existing.SelectedCabinet?.Id == 2 && existing.SelectedBin?.Id == 22
            && existing.SelectedBatch?.Id == 31, "existing Cabinet/Bin/Batch IDs are restored");
        Check(existing.BinOptions.Count == 1 && existing.BinOptions[0].Id == 22
            && existing.SelectedBin!.DisplayName.Contains("(inactive)", StringComparison.Ordinal),
            "old Bin remains visible and marked inactive");
        Check(existing.TryBuildInput(out var existingInput, out var existingError)
            && existingInput?.CabinetId == 2 && existingInput!.BinId == 22,
            "existing row retains its database IDs: " + existingError);

        // A new draft starts empty. Choosing a Cabinet fills only that Cabinet's Bin choices and
        // choosing a different Cabinet clears the previous Bin instead of carrying it across.
        var draft = new ProductLocationLineViewModel(() => { });
        draft.Load(null, cabinets, batches);
        Check(draft.CabinetOptions.Count == 2 && draft.SelectedCabinet is null
            && draft.BinOptions.Count == 0, "new draft has both Cabinet choices and no Bin yet");
        draft.SelectedCabinet = draft.CabinetOptions.Single(cabinet => cabinet.Id == 1);
        Check(draft.SelectedBin is null && draft.BinOptions.Count == 1
            && draft.BinOptions[0].Id == 11, "new Cabinet fills only its own active Bin");
        draft.SelectedBin = draft.BinOptions[0];
        draft.SelectedBatch = draft.BatchOptions.Single();
        draft.QuantityText = "2";
        Check(draft.TryBuildInput(out var draftInput, out var draftError)
            && draftInput?.CabinetId == 1 && draftInput!.BinId == 11 && draftInput.BatchId == 31,
            "new draft submits existing Cabinet/Bin/Batch IDs: " + draftError);

        draft.SelectedCabinet = draft.CabinetOptions.Single(cabinet => cabinet.Id == 2);
        Check(draft.SelectedBin is null && draft.BinOptions.Count == 1
            && draft.BinOptions[0].Id == 22, "changing Cabinet clears the old Bin");
        draft.SelectedBin = draft.BinOptions[0];
        Check(draft.SelectedBin!.Id == 22 && !draft.SelectedBin.Active,
            "old inactive Cabinet/Bin can be inspected in the dropdown choices");

        // Exercise real WPF ComboBox option containers as well as the view model. The Product
        // Editor XAML uses the same ItemsSource/DisplayMemberPath/SelectedItem pattern.
        var cabinetDropdown = new ComboBox
        {
            ItemsSource = draft.CabinetOptions,
            DisplayMemberPath = nameof(ProductLocationCabinetOption.DisplayName),
            IsEditable = false
        };
        Check(cabinetDropdown.Items.Count == 2 && !cabinetDropdown.IsEditable,
            "real WPF Cabinet dropdown contains new and old choices");
        var binDropdown = new ComboBox
        {
            ItemsSource = draft.BinOptions,
            DisplayMemberPath = nameof(ProductLocationBinOption.DisplayName),
            IsEditable = false
        };
        Check(binDropdown.Items.Count == 1 && binDropdown.Items[0] is ProductLocationBinOption choice
            && choice.Id == 22 && choice.DisplayName.Contains("(inactive)", StringComparison.Ordinal),
            "real WPF Bin dropdown contains the old inactive choice");

        Console.WriteLine($"PRODUCT LOCATION LINE SMOKE: {_checks} PASS, 0 FAIL; synthetic view-model/WPF data only");
        return _checks;
    }
}
