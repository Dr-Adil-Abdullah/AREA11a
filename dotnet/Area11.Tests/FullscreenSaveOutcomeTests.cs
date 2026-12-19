using System;
using System.Collections.Generic;
using System.Linq;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Portion 7 (D-127): the ordinary full screen is a pinned followup intent in the main Settings
/// save - the same concurrent-receipt contract as the screen lock, completely independent of it.
/// Source-level public C# cases only: not the Desktop SaveCore, the WPF windows, the provider,
/// or Windows itself.
/// </summary>
public sealed class FullscreenSaveOutcomeTests
{
    private static Dictionary<string, object?> Values() => new()
    {
        ["store.name"] = "Synthetic reviewed shop",
        ["printer.width"] = 80,
        ["printer.autoPrint"] = false,
    };

    private static SettingsEditForm Form(TestDatabase t, params string[] extra)
    {
        var opened = t.Settings.LoadEditForm(TestData.Owner, Values().Keys.Concat(extra));
        Assert.True(opened.Ok, opened.Error);
        return opened.Value!;
    }

    private static SettingsService Other(TestDatabase t)
    {
        var db = new Database(t.Database.FilePath, pooling: false, durable: false);
        var audit = new AuditService(db, t.Log);
        return new SettingsService(db, audit, t.Log, new PermissionService(db, t.Log, audit));
    }

    private static long Audits(TestDatabase t) => t.Database.Read(c => Convert.ToInt64(t.Database.Scalar(c, "SELECT COUNT(*) FROM audit_logs;")));

    private static void Conflict(ServiceResult result)
    {
        Assert.False(result.Ok);
        Assert.True(result.NoCommitConfirmed);
        Assert.Null(result.SettingsEdit);
        Assert.Contains("changed", result.Error!);
    }

    [Fact]
    public void PrimaryReceiptDoesNotBlessConcurrentUntouchedFullScreenKey()
    {
        using var t = new TestDatabase();
        var form = Form(t, FocusGuardService.FullscreenKey);
        Assert.True(Other(t).Set(FocusGuardService.FullscreenKey, true, TestData.Owner).Ok);

        var primary = t.Settings.SaveEditForm(Values(), TestData.Owner, form);
        Assert.True(primary.Ok, primary.Error);

        // The main save must not silently adopt or overwrite the unrelated concurrent full-screen write.
        Assert.Equal(form.GetRaw(FocusGuardService.FullscreenKey), primary.SettingsEdit!.GetRaw(FocusGuardService.FullscreenKey));

        var audits = Audits(t);

        Conflict(t.Settings.SaveEditForm(
            new Dictionary<string, object?> { [FocusGuardService.FullscreenKey] = true },
            TestData.Owner, primary.SettingsEdit));

        Assert.Equal(audits, Audits(t));
    }
}
