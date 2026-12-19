using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's point B (2026-12-03, the last point of his order): the companies tab inside the
/// catalogs window carries its own **reps** section and its own **doctors** section, and the
/// Doctors page itself does not change.
///
/// The promises this file pins down:
///   1. a doctor on a company's sheet is a real customer whose category is Doctor - the sheet adds
///      the company link, never a second kind of doctor;
///   2. a person who is not a doctor cannot be written on a sheet, and the refusal says which page
///      makes him one;
///   3. the same doctor twice on one sheet is ONE line, and a second save updates his day and note;
///   4. two people on the same day are ALLOWED, and the sheet says so by name (never a refusal);
///   5. taking a doctor off a sheet only deactivates the line - his customer row, his phone and his
///      bills stay exactly where they are (the point G promise: nothing old is lost);
///   6. two companies' sheets never leak into each other.
/// </summary>
public sealed class CompanySheetPointBTests
{
    [Fact]
    public void ADoctorGoesOnACompanysSheetWithHisVisitDayAndNote()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var company = AddCompany(test, "GSK");
        var doctor = TestData.AddCustomer(test, name: "Dr Aslam", phone: "0300-7777777", category: "doctor");

        var saved = reps.SaveCompanyDoctor(TestData.Owner, company, doctor, 1, "writes Augmentin");

        Assert.True(saved.Ok, saved.Error);

        var sheet = reps.ListCompanyDoctors(TestData.Owner, company);

        Assert.True(sheet.Ok, sheet.Error);
        var line = Assert.Single(sheet.Value!);

        Assert.Equal(doctor, line.DoctorId);
        Assert.Equal(company, line.CompanyId);
        Assert.Equal("GSK", line.CompanyName);
        Assert.Equal("Dr Aslam", line.Name);
        Assert.Equal("0300-7777777", line.PhoneLabel);
        Assert.Equal("Monday", line.DayLabel);
        Assert.Equal("writes Augmentin", line.NoteLabel);
        Assert.True(line.Id > 0);

        // The line is explainable later: one permanent record of who was put on whose sheet.
        Assert.Equal(1L, Rows(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'company_doctor_update';"));
    }

    /// <summary>
    /// The owner's own worry in point B: a company sends TWO people on the same day. That is legal -
    /// the shop must be able to write it - and the sheet answers with a sentence, not a refusal.
    /// </summary>
    [Fact]
    public void TwoDoctorsOnTheSameDayAreAllowed_AndTheSheetNamesTheOtherOne()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var company = AddCompany(test, "GSK");
        var first = TestData.AddCustomer(test, name: "Dr Aslam", category: "doctor");
        var second = TestData.AddCustomer(test, name: "Dr Baig", category: "doctor");

        Assert.True(reps.SaveCompanyDoctor(TestData.Owner, company, first, 2, null).Ok);
        var clash = reps.SaveCompanyDoctor(TestData.Owner, company, second, 2, null);

        // Never refused: the second line is stored exactly like the first.
        Assert.True(clash.Ok, clash.Error);

        var sheet = reps.ListCompanyDoctors(TestData.Owner, company).Value!;

        Assert.Equal(2, sheet.Count);

        var line = sheet.Single(row => row.Name == "Dr Baig");
        var sentence = RepService.SameDayWarningForDoctor(sheet, line);

        Assert.Contains("Dr Aslam", sentence);
        Assert.Contains("Tuesday", sentence);
        Assert.StartsWith("Same day as another doctor:", sentence);

        // The sentence is true both ways round: the first doctor names the second, because they
        // really do share the day. Neither of them is ever alone-but-warned.
        var aslamSaid = RepService.SameDayWarningForDoctor(sheet, sheet.Single(row => row.Name == "Dr Aslam"));

        Assert.Contains("Dr Baig", aslamSaid);
        Assert.Contains("Tuesday", aslamSaid);
        Assert.DoesNotContain("Dr Aslam", aslamSaid);

        // A doctor who IS alone on his day says nothing - no empty warning, no invented twin.
        var alone = new[] { sheet[0] };
        Assert.Equal(string.Empty, RepService.SameDayWarningForDoctor(alone, alone[0]));
    }

    [Fact]
    public void TheSameDoctorTwiceOnOneSheetIsOneLine_AndTheSecondSaveMovesHisDay()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var company = AddCompany(test, "GSK");
        var doctor = TestData.AddCustomer(test, name: "Dr Aslam", category: "doctor");

        var first = reps.SaveCompanyDoctor(TestData.Owner, company, doctor, 1, "old note");
        var second = reps.SaveCompanyDoctor(TestData.Owner, company, doctor, 4, "new note");

        Assert.True(first.Ok, first.Error);
        Assert.True(second.Ok, second.Error);
        Assert.Equal(first.Value, second.Value);

        var line = Assert.Single(reps.ListCompanyDoctors(TestData.Owner, company).Value!);

        Assert.Equal("Thursday", line.DayLabel);
        Assert.Equal("new note", line.NoteLabel);
        Assert.Equal(1L, Rows(test, "SELECT COUNT(1) FROM company_doctors WHERE active = 1;"));
    }

    [Fact]
    public void SomeoneWhoIsNotADoctorIsRefused_AndTheSentenceNamesTheCustomersPage()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var company = AddCompany(test, "GSK");
        var patient = TestData.AddCustomer(test, name: "Ali Raza", category: "normal");

        var refused = reps.SaveCompanyDoctor(TestData.Owner, company, patient, 1, null);

        Assert.False(refused.Ok);
        Assert.Contains("Make him a Doctor on the Customers page first", refused.Error);
        Assert.Empty(reps.ListCompanyDoctors(TestData.Owner, company).Value!);

        // The doctor himself is not half-created by the refusal.
        Assert.Equal(1L, Rows(test, "SELECT COUNT(1) FROM customers WHERE name = 'Ali Raza';"));
        Assert.Equal(0L, Rows(test, "SELECT COUNT(1) FROM company_doctors;"));
    }

    [Fact]
    public void TakingADoctorOffTheSheetKeepsHisCustomerRowHisPhoneAndHisBills()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var sales = TestData.Sales(test);
        var product = TestData.AddProduct(test);
        var company = AddCompany(test, "GSK");
        var doctor = TestData.AddCustomer(test, name: "Dr Aslam", phone: "0300-7777777", category: "doctor");

        // He prescribes once - a real bill names him, so the removal has something to leave alone.
        Assert.True(sales.Create(TestData.Cart(product, qty: 1, doctorId: doctor), TestData.Owner).Ok);
        var line = reps.SaveCompanyDoctor(TestData.Owner, company, doctor, 1, null);
        Assert.True(line.Ok, line.Error);

        var removed = reps.RemoveCompanyDoctor(TestData.Owner, line.Value);

        Assert.True(removed.Ok, removed.Error);
        Assert.Empty(reps.ListCompanyDoctors(TestData.Owner, company).Value!);

        // The line is still in the table (deactivated), and the black box says the doctor is untouched.
        Assert.Equal(1L, Rows(test, "SELECT COUNT(1) FROM company_doctors WHERE id = " + line.Value + " AND active = 0;"));
        Assert.Equal(1L, Rows(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'company_doctor_remove';"));

        using var connection = test.Database.Open();
        var details = test.Database.Scalar(connection,
            "SELECT details FROM audit_logs WHERE action = 'company_doctor_remove' ORDER BY id DESC LIMIT 1;");
        Assert.Contains("the doctor himself is untouched", details?.ToString());

        // The customer row did not change: same phone, same category, still active, bill still his.
        Assert.Equal(1L, Rows(test,
            "SELECT COUNT(1) FROM customers WHERE id = " + doctor +
            " AND phone = '0300-7777777' AND category = 'doctor' AND active = 1;"));
        Assert.Equal(1L, Rows(test, "SELECT COUNT(1) FROM sales WHERE doctor_id = " + doctor + ";"));
    }

    [Fact]
    public void TwoCompaniesKeepTwoSheets_TheSameDoctorMayWriteBoth()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var gsk = AddCompany(test, "GSK");
        var getz = AddCompany(test, "Getz");
        var doctor = TestData.AddCustomer(test, name: "Dr Aslam", category: "doctor");

        Assert.True(reps.SaveCompanyDoctor(TestData.Owner, gsk, doctor, 1, null).Ok);
        Assert.True(reps.SaveCompanyDoctor(TestData.Owner, getz, doctor, 5, null).Ok);

        var onGsk = Assert.Single(reps.ListCompanyDoctors(TestData.Owner, gsk).Value!);
        var onGetz = Assert.Single(reps.ListCompanyDoctors(TestData.Owner, getz).Value!);

        Assert.Equal("Monday", onGsk.DayLabel);
        Assert.Equal("Friday", onGetz.DayLabel);

        // One customer, two sheets: the id is still the one customer id, not a copy of him.
        Assert.Equal(doctor, onGsk.DoctorId);
        Assert.Equal(doctor, onGetz.DoctorId);
        Assert.Equal(1L, Rows(test, "SELECT COUNT(1) FROM customers WHERE name = 'Dr Aslam';"));
    }

    [Fact]
    public void AnEmptyDayIsAllowed_AndTheLineSaysNoFixedDayInsteadOfGuessing()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var company = AddCompany(test, "GSK");
        var doctor = TestData.AddCustomer(test, name: "Dr Aslam", category: "doctor");

        var saved = reps.SaveCompanyDoctor(TestData.Owner, company, doctor, null, null);

        Assert.True(saved.Ok, saved.Error);

        var line = Assert.Single(reps.ListCompanyDoctors(TestData.Owner, company).Value!);

        Assert.Null(line.VisitDay);
        Assert.Equal("no fixed day", line.DayLabel);
        Assert.Equal("-", line.NoteLabel);
        Assert.Equal(string.Empty, RepService.SameDayWarningForDoctor(new[] { line }, line));
    }

    /// <summary>
    /// The same rule for the reps' half of the same tab: two reps of one company on one day are
    /// allowed, the sentence names the other one, and a rep's own line never counts as a clash.
    /// </summary>
    [Fact]
    public void TwoRepsOnTheSameDayAreAllowed_AndARepNeverWarnsAboutHimself()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var company = AddCompany(test, "GSK");

        Assert.True(reps.SaveCompanyRep(TestData.Owner, company, "Imran", null, 1, RepWeeks.EveryWeek, null).Ok);
        Assert.True(reps.SaveCompanyRep(TestData.Owner, company, "Zubair", null, 1, RepWeeks.EverySecondWeek, null).Ok);

        var sheet = reps.ListCompanyReps(TestData.Owner).Value!
            .Where(row => row.CompanyId == company).ToList();

        Assert.Equal(2, sheet.Count);

        var zubair = sheet.Single(row => row.Name == "Zubair");
        var imran = sheet.Single(row => row.Name == "Imran");

        var sentence = RepService.SameDayWarningForRep(sheet, zubair);

        Assert.Contains("Imran", sentence);
        Assert.Contains("Monday", sentence);
        Assert.StartsWith("Same day as another rep:", sentence);

        // A rep never warns about himself: his own row alone on his day is not a clash.
        Assert.Equal(string.Empty, RepService.SameDayWarningForRep(new[] { imran }, imran));
        Assert.Equal(string.Empty, RepService.SameDayWarningForRep(new[] { zubair }, zubair));
    }

    [Fact]
    public void AForeignDoctorsDayDoesNotWarnOnThisCompanysSheet()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var gsk = AddCompany(test, "GSK");
        var getz = AddCompany(test, "Getz");
        var mine = TestData.AddCustomer(test, name: "Dr Aslam", category: "doctor");
        var theirs = TestData.AddCustomer(test, name: "Dr Baig", category: "doctor");

        Assert.True(reps.SaveCompanyDoctor(TestData.Owner, gsk, mine, 3, null).Ok);
        Assert.True(reps.SaveCompanyDoctor(TestData.Owner, getz, theirs, 3, null).Ok);

        var sheets = new List<CompanyDoctorRow>();
        sheets.AddRange(reps.ListCompanyDoctors(TestData.Owner, gsk).Value!);
        sheets.AddRange(reps.ListCompanyDoctors(TestData.Owner, getz).Value!);

        // Both lists together, same day, different companies: nobody is warned about a stranger.
        Assert.Equal(string.Empty, RepService.SameDayWarningForDoctor(sheets, sheets.Single(row => row.CompanyId == gsk)));
        Assert.Equal(string.Empty, RepService.SameDayWarningForDoctor(sheets, sheets.Single(row => row.CompanyId == getz)));
    }

    [Fact]
    public void ADoctorOnAPutAwayCompanyKeepsHisLine_ButTheSheetStopsOfferingTheCompany()
    {
        using var test = new TestDatabase();
        var reps = Reps(test);
        var products = new ProductService(test.Database, test.Audit, test.Log);
        var company = AddCompany(test, "GSK");
        var doctor = TestData.AddCustomer(test, name: "Dr Aslam", category: "doctor");

        Assert.True(reps.SaveCompanyDoctor(TestData.Owner, company, doctor, 1, null).Ok);
        Assert.True(products.SetCompanyActive(TestData.Owner, company, false).Ok);

        var refused = reps.ListCompanyDoctors(TestData.Owner, company);

        Assert.False(refused.Ok);
        Assert.Contains("not on the list any more", refused.Error);

        // Nothing was deleted while the company was away: bringing it back shows the same line.
        Assert.True(products.SetCompanyActive(TestData.Owner, company, true).Ok);
        Assert.Single(reps.ListCompanyDoctors(TestData.Owner, company).Value!);
    }

    // ============================== helpers ==============================

    private static RepService Reps(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings, TestData.Permissions(test), test.Log);

    private static int AddCompany(TestDatabase test, string name)
    {
        var products = new ProductService(test.Database, test.Audit, test.Log);
        var created = products.AddCompany(TestData.Owner, name);

        Assert.True(created.Ok, created.Error);
        return created.Value;
    }

    private static long Rows(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();

        return Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0);
    }
}
