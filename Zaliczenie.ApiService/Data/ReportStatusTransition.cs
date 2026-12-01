using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data;

public static class ReportStatusTransitions
{
    private static readonly Dictionary<ReportStatus, ReportStatus[]> Allowed = new()
    {
        [ReportStatus.New] = [ReportStatus.UnderReview, ReportStatus.Rejected],
        [ReportStatus.UnderReview] =
        [
            ReportStatus.FieldVerification,
            ReportStatus.Confirmed,
            ReportStatus.Rejected,
        ],
        [ReportStatus.FieldVerification] = [ReportStatus.Confirmed, ReportStatus.Rejected],
        [ReportStatus.Confirmed] = [ReportStatus.Closed],
        [ReportStatus.Rejected] = [ReportStatus.Closed],
        [ReportStatus.Closed] = [],
    };

    public static IReadOnlyList<ReportStatus> AllowedFrom(ReportStatus current)
    {
        return Allowed.TryGetValue(current, out var next) ? next : [];
    }

    public static bool CanTransition(ReportStatus from, ReportStatus to)
    {
        return AllowedFrom(from).Contains(to);
    }

    public static bool RequiresComment(ReportStatus to)
    {
        return to != ReportStatus.UnderReview;
    }
}
