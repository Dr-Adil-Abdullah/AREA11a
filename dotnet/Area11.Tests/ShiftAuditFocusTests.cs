using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class ShiftAuditFocusTests
{
    [Theory]
    [InlineData("shift_opening_difference", "shifts", "shift_open")]
    [InlineData("shift_open", "shifts", "shift_open")]
    [InlineData("shift_closing_difference", "shifts", "shift_close")]
    [InlineData("shift_closing_difference", "shifts", "shift_handover")]
    [InlineData("shift_left_open", "shift_leave_records", "shift_leave")]
    [InlineData("shift_left_open", "shift_leave_records", "shift_leave_crash")]
    public void ExactEventBeatsNewerLookalikesBeforeThePageLimit(string type, string entity, string action)
    {
        using var t = new TestDatabase();
        t.Database.Tx(c =>
        {
            t.Database.Execute(c, @"INSERT INTO audit_logs(at,module,action,entity,entity_id,details)
VALUES('2001-01-01 09:30:00','Cash',@action,@entity,'12','count checked twice');", new { action, entity });
            t.Audit.Record(c, TestData.Owner, "Cash", action, entity, "112");
            t.Audit.Record(c, TestData.Owner, "Cash", action, "payments", "12");
            t.Audit.Record(c, TestData.Owner, "Alerts", action, entity, "12");
            t.Audit.Record(c, TestData.Owner, "Cash", action == "shift_open" ? "shift_close" : "shift_open", entity, "12");
        });
        var target = ShiftAuditTarget.FromAlert(type, 12);
        Assert.NotNull(target);
        var filter = new AuditFilter { ShiftTarget = target, Limit = 1 };
        var service = TestData.AuditHistory(t);
        var result = service.Read(filter, TestData.Owner);
        Assert.True(result.Ok, result.Error);
        var page = result.Value!;
        Assert.Equal(1, page.Total);
        var match = Assert.Single(page.Rows);
        Assert.Equal("12", match.EntityId);
        Assert.Equal(action, match.Action);
        var detail = service.ReadSnapshot(match.Id, TestData.Owner).Value!;
        Assert.Contains("2001-01-01 09:30", detail.ContextText);
        Assert.Equal("count checked twice", detail.DetailsText);
        Assert.Same(target, page.Filter.ShiftTarget); // export re-reads this scope, not every shift
    }

    [Fact]
    public void MissingOriginalDoesNotFallBackToAnotherDrawerOrAnUnrelatedAction()
    {
        using var t = new TestDatabase();
        t.Database.Tx(c => t.Audit.Record(c, TestData.Owner, "Cash", "shift_open", "shifts", "12"));
        var result = TestData.AuditHistory(t).Read(new AuditFilter
        {
            ShiftTarget = ShiftAuditTarget.FromAlert("shift_closing_difference", 12)
        }, TestData.Owner);
        Assert.True(result.Ok, result.Error);
        Assert.Empty(result.Value!.Rows);
        Assert.Equal(0, result.Value.Total);
        Assert.Null(ShiftAuditTarget.FromAlert("lowstock", 12));
        Assert.Null(ShiftAuditTarget.FromAlert("shift_open", 0));
    }

    [Fact]
    public void MetadataOnlyReaderCannotProbeWhetherAnExactDrawerEventExists()
    {
        using var t = new TestDatabase();
        var staff = TestData.Cashier(t);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.Audit, true).Ok);
        var service = TestData.AuditHistory(t);
        Assert.True(service.Read(new AuditFilter(), staff).Ok);
        var filter = new AuditFilter { ShiftTarget = ShiftAuditTarget.FromAlert("shift_open", 12) };
        Assert.False(service.Read(filter, staff).Ok);
        Assert.False(service.Read(filter, null).Ok);
    }
}
