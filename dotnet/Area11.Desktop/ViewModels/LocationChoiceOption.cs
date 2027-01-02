using System.Collections.ObjectModel;
using Area11.Core.Models;

namespace Area11.Desktop.ViewModels;

/// <summary>A stable location choice for one transaction row. Null means automatic at posting.</summary>
public sealed class LocationChoiceOption
{
    public LocationChoiceOption(int? binId, string label)
    {
        BinId = binId;
        Label = label;
    }

    public int? BinId { get; }

    public string Label { get; }

    public override string ToString() => Label;
}

public static class LocationChoiceOptions
{
    public static ObservableCollection<LocationChoiceOption> Build(ProductLocationEditorData data,
        bool currentLocationsOnly, int? selectedBinId)
    {
        var options = new ObservableCollection<LocationChoiceOption>
        {
            // Null remains the legacy automatic payload for old drafts; new Purchase lines use
            // the explicit zero choice below so a missing location is visible, not inferred.
            new(null, "Automatic at posting"),
            new(0, "Unassigned — no location assigned")
        };
        var currentBinIds = currentLocationsOnly
            ? data.Lines.Select(line => line.BinId).ToHashSet()
            : null;
        foreach (var bin in data.Cabinets.SelectMany(cabinet => cabinet.Bins)
                     .Where(bin => bin.Active && (currentBinIds is null || currentBinIds.Contains(bin.Id)))
                     .OrderBy(bin => bin.CabinetName).ThenBy(bin => bin.Label))
        {
            options.Add(new LocationChoiceOption(bin.Id, bin.FullLabel));
        }

        // A restored draft must not silently turn a saved bin into Automatic. Keep the ID visible;
        // Core will refuse a closed bin if the cashier leaves it selected.
        if (selectedBinId is int saved && options.All(option => option.BinId != saved))
            options.Add(new LocationChoiceOption(saved, $"Saved bin #{saved} (not in current choices)"));
        return options;
    }
}
