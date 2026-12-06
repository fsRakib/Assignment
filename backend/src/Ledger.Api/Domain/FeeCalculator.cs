namespace Ledger.Api.Domain;

public static class FeeCalculator
{
    /// <summary>total discount = total fee x percent / 100, whole taka, exact .5 rounds up (87.5 -> 88).</summary>
    public static long Discount(long totalFee, decimal discountPercent)
    {
        var raw = totalFee * discountPercent / 100m;
        return (long)Math.Round(raw, 0, MidpointRounding.AwayFromZero);
    }

    /// <summary>True when percent is within 0..100 and has at most two decimal places.</summary>
    public static bool IsValidPercent(decimal percent) =>
        percent is >= 0 and <= 100 && decimal.Round(percent, 2) == percent;
}
