using System.Text.RegularExpressions;

namespace Ledger.Api.Common;

/// <summary>
/// Bangladesh time (Asia/Dhaka, UTC+6, no daylight saving). A fixed offset is used instead of a
/// TimeZoneInfo id because Windows and Linux name the zone differently, and "day" must mean the
/// same thing whatever timezone the server runs in.
/// </summary>
public static partial class DhakaTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    /// <summary>[start, end) of a Dhaka calendar day, as UTC instants.</summary>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) DayRange(DateOnly date)
    {
        var start = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Offset);
        return (start.ToUniversalTime(), start.AddDays(1).ToUniversalTime());
    }

    [GeneratedRegex(@"(Z|[+-]\d{2}(:?\d{2})?)$", RegexOptions.IgnoreCase)]
    private static partial Regex HasOffset();

    /// <summary>
    /// Parses an ISO-8601 timestamp. A value with an explicit offset/Z is honoured; a value
    /// without one is read as Bangladesh time (never as the server's local time).
    /// </summary>
    public static bool TryParseTimestamp(string? text, out DateTimeOffset value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        var provider = System.Globalization.CultureInfo.InvariantCulture;

        if (HasOffset().IsMatch(text))
            return DateTimeOffset.TryParse(text, provider, System.Globalization.DateTimeStyles.None, out value);

        if (!DateTime.TryParse(text, provider, System.Globalization.DateTimeStyles.None, out var local)) return false;
        value = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Offset);
        return true;
    }
}
