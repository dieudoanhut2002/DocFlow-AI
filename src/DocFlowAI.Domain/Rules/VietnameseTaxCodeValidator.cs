namespace DocFlowAI.Domain.Rules;

public static class VietnameseTaxCodeValidator
{
    private static readonly int[] Weights = [31, 29, 23, 19, 17, 13, 7, 5, 3];

    /// <summary>
    /// Validates a Vietnam Tax Identification Number (MST: 10 digits or 10-3 branch format).
    /// </summary>
    public static bool IsValid(string? taxCode)
    {
        if (string.IsNullOrWhiteSpace(taxCode))
        {
            return false;
        }

        var normalized = taxCode.Trim();
        string baseDigits;

        if (normalized.Length == 10)
        {
            baseDigits = normalized;
        }
        else if (normalized.Length == 14 && normalized[10] == '-')
        {
            var branch = normalized[11..];
            if (!branch.All(char.IsDigit) || branch == "000")
            {
                return false;
            }
            baseDigits = normalized[..10];
        }
        else if (normalized.Length == 13 && normalized.All(char.IsDigit))
        {
            var branch = normalized[10..];
            if (branch == "000")
            {
                return false;
            }
            baseDigits = normalized[..10];
        }
        else
        {
            return false;
        }

        if (!baseDigits.All(char.IsDigit))
        {
            return false;
        }

        // Standard Vietnam MST Mod-11 check digit on 10th digit
        var sum = 0;
        for (var i = 0; i < 9; i++)
        {
            sum += (baseDigits[i] - '0') * Weights[i];
        }

        var expectedCheckDigit = 10 - (sum % 11);
        var actualCheckDigit = baseDigits[9] - '0';
        return expectedCheckDigit == actualCheckDigit;
    }
}
