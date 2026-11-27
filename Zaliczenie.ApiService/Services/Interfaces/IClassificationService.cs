using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IClassificationService
{
    Task<List<ClassificationQueueItemDto>> GetQueue(
        string state,
        string? source,
        CancellationToken cancellationToken
    );

    Task<(ReviewOutcome outcome, string? error)> Review(
        long id,
        OfficerReviewRequest request,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    );
}
