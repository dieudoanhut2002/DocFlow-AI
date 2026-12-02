namespace DocFlowAI.Domain.Rules;

public static class FinancialCalculator
{
    public static decimal CalculateLineSubtotal(decimal quantity, decimal unitPrice, decimal discountAmount = 0m)
    {
        var gross = decimal.Round(quantity * unitPrice, 4, MidpointRounding.AwayFromZero);
        return decimal.Round(gross - discountAmount, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateTaxAmount(decimal taxableAmount, decimal taxRatePercent)
    {
        return decimal.Round(taxableAmount * taxRatePercent / 100m, 2, MidpointRounding.AwayFromZero);
    }

    public static bool WithinTolerance(decimal expected, decimal actual, decimal tolerance)
    {
        return Math.Abs(expected - actual) <= Math.Abs(tolerance);
    }
}
