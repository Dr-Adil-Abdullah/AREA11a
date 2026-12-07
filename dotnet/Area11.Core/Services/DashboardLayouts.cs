namespace Area11.Core.Services;

public static class DashboardLayouts
{
    public const string Key = "dashboard.layout";
    public const string Default = "01";
    public static bool IsValid(string? value) => value is Default or "03" or "09";
    public static string Normalize(string value) => IsValid(value) ? value : Default;
}
