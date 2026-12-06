namespace Ledger.Api.Domain;

public static class FeeCalculator
{
    /// <summary>total discount = total fee x percent / 100, whole taka, exact .5 rounds up (87.5 -> 88).</summary>
    public static long Discount(long totalFee, decimal discountPercent)
    {
        var raw = totalFee * discountPercent / 100m;
        return (long)Math.Round(raw, 0, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Splits <paramref name="totalDiscount"/> across courses so the parts always add up to it.
    /// Each course gets the whole-taka part of its exact share; leftover taka go to the courses with the
    /// largest fractional remainders (ties: earlier course first). Purely a display breakdown - the
    /// student's total discount is still computed once, on the total fee.
    /// </summary>
    public static long[] AllocateDiscount(IReadOnlyList<long> fees, decimal discountPercent, long totalDiscount)
    {
        var hundredths = (long)(discountPercent * 100m);          // percent has at most 2 decimals
        var shares = fees.Select(f => f * hundredths).ToArray();    // exact, in 1/10000 taka
        var result = shares.Select(x => x / 10_000).ToArray();
        var leftover = totalDiscount - result.Sum();

        foreach (var i in Enumerable.Range(0, fees.Count)
                     .OrderByDescending(i => shares[i] % 10_000).ThenBy(i => i).Take((int)Math.Max(0, leftover)))
            result[i]++;
        return result;
    }

    /// <summary>True when percent is within 0..100 and has at most two decimal places.</summary>
    public static bool IsValidPercent(decimal percent) =>
        percent is >= 0 and <= 100 && decimal.Round(percent, 2) == percent;
}
