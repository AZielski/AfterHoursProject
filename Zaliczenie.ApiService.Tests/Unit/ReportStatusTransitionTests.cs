using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Tests.Unit;

public class ReportStatusTransitionsTests
{
    [Theory]
    [InlineData(ReportStatus.New, ReportStatus.UnderReview)]
    [InlineData(ReportStatus.UnderReview, ReportStatus.Confirmed)]
    [InlineData(ReportStatus.UnderReview, ReportStatus.Rejected)]
    [InlineData(ReportStatus.UnderReview, ReportStatus.FieldVerification)]
    [InlineData(ReportStatus.Confirmed, ReportStatus.Closed)]
    public void CanTransition_AllowedPair_ReturnsTrue(ReportStatus from, ReportStatus to)
    {
        Assert.True(ReportStatusTransitions.CanTransition(from, to));
    }

    [Theory]
    [InlineData(ReportStatus.Closed, ReportStatus.New)]
    [InlineData(ReportStatus.Rejected, ReportStatus.Confirmed)]
    [InlineData(ReportStatus.New, ReportStatus.Closed)]
    public void CanTransition_ForbiddenPair_ReturnsFalse(ReportStatus from, ReportStatus to)
    {
        Assert.False(ReportStatusTransitions.CanTransition(from, to));
    }

    [Fact]
    public void EveryStatus_HasDefinedTransitions()
    {
        foreach (var s in Enum.GetValues<ReportStatus>())
        {
            Assert.NotNull(ReportStatusTransitions.AllowedFrom(s));
        }
    }
}
