using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Unit;

public class ClassificationRulesTests
{
    [Fact]
    public void Validate_SameLevelAsAi_NoJustificationNeeded()
    {
        Assert.Null(ClassificationRules.Validate(aiLevel: 3, new OfficerReviewRequest(3, null)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   krótko ")]
    public void Validate_DifferentLevelWithoutProperJustification_ReturnsError(
        string? justification
    )
    {
        Assert.NotNull(ClassificationRules.Validate(3, new OfficerReviewRequest(1, justification)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void Validate_LevelOutOfScale_ReturnsError(int level)
    {
        Assert.NotNull(
            ClassificationRules.Validate(2, new OfficerReviewRequest(level, "uzasadnienie testowe"))
        );
    }
}
