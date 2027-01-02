using System.IO;
using System.Windows;
using Area11.Core.Utils;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop;

/// <summary>Captures existing identity/path only, on intentional guide load. No DB queries/writes.</summary>
internal sealed record GuidePreferenceContext(GuidePreferenceStore Store, Func<bool> CanWrite, bool PcFallback)
{
    internal static GuidePreferenceContext Capture(FrameworkElement view)
    {
        for (var window = Window.GetWindow(view); window is not null; window = window.Owner)
        {
            if (window.DataContext is not ShellViewModel shell) continue;
            var services = shell.Services;
            var origin = services.CurrentUser;
            if (origin is not { Id: > 0 }) break;
            var scope = GuidePreferenceStore.ScopeKey(services.Database.FilePath, origin.Id);
            return new(CreateStore(scope), () => ReferenceEquals(services.CurrentUser, origin), false);
        }
        return new(CreateStore(GuidePreferenceStore.ScopeKey(null, null)), () => true, true);
    }

    private static GuidePreferenceStore CreateStore(string scope)
    {
        if (TestDataRuntime.IsActive)
            return new GuidePreferenceStore(Path.Combine(TestDataRuntime.Root!, "GuidePreferences"), scope);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local) || !Path.IsPathFullyQualified(local))
            throw new IOException("A local guide preference folder is unavailable.");
        return new(Path.Combine(local, "Area11", "GuidePreferences"), scope);
    }
}
