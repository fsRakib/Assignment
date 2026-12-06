using Ledger.Api.Domain;

namespace Ledger.Tests;

public class FeeCalculatorTests
{
    [Theory]
    [InlineData(1000, "15", 150)]
    [InlineData(1000, "0", 0)]
    [InlineData(1000, "100", 1000)]
    [InlineData(875, "10", 88)]       // 87.5 -> 88 (exact .5 rounds up)
    [InlineData(1001, "10", 100)]     // 100.1 -> 100
    [InlineData(1005, "10", 101)]     // 100.5 -> 101
    [InlineData(10000, "12.34", 1234)]
    [InlineData(1, "50", 1)]          // 0.5 -> 1
    [InlineData(333, "33.33", 111)]   // 110.9889 -> 111
    public void Discount_rounds_to_whole_taka_with_half_up(long fee, string percent, long expected) =>
        Assert.Equal(expected, FeeCalculator.Discount(fee, D(percent)));

    [Theory]
    [InlineData("0", true)]
    [InlineData("100", true)]
    [InlineData("12.5", true)]
    [InlineData("12.34", true)]
    [InlineData("12.345", false)]
    [InlineData("-0.01", false)]
    [InlineData("100.01", false)]
    public void IsValidPercent_enforces_range_and_two_decimals(string percent, bool expected) =>
        Assert.Equal(expected, FeeCalculator.IsValidPercent(D(percent)));

    // InlineData stores fractional literals as double (12.34 -> 12.3399...), so pass strings.
    private static decimal D(string s) => decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("12.5", 22000, 2750)]
    [InlineData("10", 875, 88)]
    [InlineData("33.33", 333, 111)]
    [InlineData("0", 5000, 0)]
    [InlineData("100", 3333, 3333)]
    public void Course_discounts_always_add_up_to_the_total_discount(string percent, long fee1, long ignored)
    {
        var pct = D(percent);
        long[][] feeSets = [[fee1], [fee1, 1, 1], [fee1, 7001, 333], [1, 1, 1, 1, 1], [999, 999, 999]];
        foreach (var fees in feeSets)
        {
            var total = FeeCalculator.Discount(fees.Sum(), pct);
            var parts = FeeCalculator.AllocateDiscount(fees, pct, total);
            Assert.Equal(total, parts.Sum());
            Assert.All(parts.Zip(fees), p => Assert.InRange(p.First, 0, p.Second));
        }
    }
}
