using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Domain.Rules;
using FluentAssertions;

namespace DocFlowAI.UnitTests;

public class DomainRulesTests
{
    [Theory]
    [InlineData("0101245486", true)]
    [InlineData("0300588569", true)]
    [InlineData("0101245486-001", true)]
    [InlineData("0101245486-000", false)]
    [InlineData("0101245487", false)]
    [InlineData("123", false)]
    [InlineData(null, false)]
    public void VietnameseTaxCodeValidator_ShouldValidateMod11AndFormat(string? mst, bool expected)
    {
        VietnameseTaxCodeValidator.IsValid(mst).Should().Be(expected);
    }

    [Fact]
    public void FinancialCalculator_ShouldUseExactDecimalPrecision()
    {
        var line = FinancialCalculator.CalculateLineSubtotal(3m, 100_000.50m, 500.50m);
        line.Should().Be(299_501.00m);

        var vat = FinancialCalculator.CalculateTaxAmount(line, 10m);
        vat.Should().Be(29_950.10m);

        FinancialCalculator.WithinTolerance(1000m, 1000.5m, 1m).Should().BeTrue();
        FinancialCalculator.WithinTolerance(1000m, 1002m, 1m).Should().BeFalse();
    }

    [Fact]
    public void DocumentStateMachine_ShouldEnforceValidTransitions()
    {
        DocumentStateMachine.CanTransition(DocumentProcessingStatus.Uploaded, DocumentProcessingStatus.Queued).Should().BeTrue();
        DocumentStateMachine.CanTransition(DocumentProcessingStatus.Uploaded, DocumentProcessingStatus.Finalized).Should().BeFalse();

        Action act = () => DocumentStateMachine.EnsureValidTransition(DocumentProcessingStatus.Finalized, DocumentProcessingStatus.Uploaded);
        act.Should().Throw<DomainException>().Where(e => e.Code == "INVALID_DOCUMENT_STATUS_TRANSITION");
    }
}
