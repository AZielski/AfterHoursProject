namespace Zaliczenie.ApiService.Enums;

public enum AdminServiceResultStatus
{
    Conflict,
    NotFound,
    Ok,
    BadRequest,

    /// <summary>A downstream dependency (Keycloak) could not be reached or rejected the request.</summary>
    UpstreamError,
}
