namespace Zaliczenie.Contracts;

public static class ClassificationRules
{
    public const int MinJustificationLength = 10;

    public static string? Validate(int aiLevel, OfficerReviewRequest r)
    {
        if (r.Level is < ThreatScale.Min or > ThreatScale.Max)
        {
            return "Poziom musi być w zakresie 0-4.";
        }

        if (r.Level != aiLevel && (r.Justification?.Trim().Length ?? 0) < MinJustificationLength)
        {
            return $"Zmiana oceny AI wymaga uzasadnienia (min. {MinJustificationLength} znaków).";
        }

        return null;
    }
}
