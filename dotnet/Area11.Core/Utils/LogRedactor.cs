using System.Text.RegularExpressions;

namespace Area11.Core.Utils;

/// <summary>
/// What may travel in a report or a log line - and what must not (portion 2).
///
/// A crash report or a run trail is built to be **sent to support**. Two kinds of line were
/// leaking on the way out:
///
///   1. **The owner's own folder paths** - an exception that names a missing file says
///      `C:\Users\Adil\...`. The support person does not need the account name to fix anything;
///      the shop folder's *shape* is all they need.
///   2. **Secret key=value pairs** - nothing legitimate in this app ever writes `password=` or
///      `pin=` with a value, but an exception message, a stack trace or a note from a library can
///      carry one, and a report cannot be un-sent once it is.
///
/// Both are replaced with `***` - the rest of the text (version, type, offset, the shop's own data
/// paths that do not carry a user name) stays readable. Ordinary prose is never touched: a redaction
/// happens only next to `=` or `:` (or a path separator), so "The password is too short." is left
/// exactly as it is.
/// </summary>
public static class LogRedactor
{
    // C:\Users\<name> and C:\\Users\\<name> (doubled backslashes as seen inside exception text).
    private static readonly Regex ProfilePath =
        new(@"(?i)([a-z]:\\+users\\+)[^\\\r\n""<>]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // /home/<name> and /Users/<name> on the rare Unix-ish tool output.
    private static readonly Regex UnixProfilePath =
        new(@"(?i)(/(?:home|users)/)[^/\r\n""]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // password=..., pin: ..., recovery word = ..., recoveryword: ..., secret/token/credential.
    private static readonly Regex SecretPair =
        new(@"(?i)\b(password|pin|secret|recovery\s*word|recoveryword|token|credential)\b\s*[=:]\s*[^\s,;}\]""']+",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Redact user-profile path segments and secret key=value pairs; everything else is untouched.</summary>
    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        var value = ProfilePath.Replace(text, "$1***");
        value = UnixProfilePath.Replace(value, "$1***");
        value = SecretPair.Replace(value, match => match.Groups[1].Value + "=***");
        return value;
    }
}
