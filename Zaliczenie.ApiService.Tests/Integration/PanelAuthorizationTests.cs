using System.Net;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Tests.Integration.Infrastructure;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Integration;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class PanelAuthorizationTests(ApiFactory api)
{
    [Theory]
    [InlineData("/panel/reports", "resident", HttpStatusCode.Forbidden)]
    [InlineData("/panel/reports", "operator", HttpStatusCode.OK)]
    [InlineData("/panel/classifications", "operator", HttpStatusCode.Forbidden)]
    [InlineData("/panel/classifications", "officer", HttpStatusCode.OK)]
    [InlineData("/admin/users", "officer", HttpStatusCode.Forbidden)]
    [InlineData("/panel/dashboard", "operator", HttpStatusCode.OK)]
    [InlineData("/panel/dashboard", "resident", HttpStatusCode.Forbidden)]
    [InlineData("/panel/dashboard/trends?hours=24", "operator", HttpStatusCode.OK)]
    [InlineData("/panel/dashboard/trends?hours=24", "resident", HttpStatusCode.Forbidden)]
    public async Task Endpoint_ByRole_ReturnsExpectedStatus(
        string url,
        string role,
        HttpStatusCode expected
    )
    {
        var response = await api.ClientAs($"{role}-{Guid.NewGuid():N}", role).GetAsync(url);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task StatusChange_WithStaleExpectedStatus_Returns409()
    {
        var resident = api.NewResident();
        var report = await resident.CreateReportAsync();

        var first = await api.NewOperator()
            .PostAsJsonAsync(
                $"/panel/reports/{report.Id}/status",
                new ChangeReportStatusRequest(
                    ExpectedStatus: nameof(ReportStatus.New),
                    NewStatus: nameof(ReportStatus.UnderReview),
                    Comment: null
                )
            );
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var response = await api.NewOperator()
            .PostAsJsonAsync(
                $"/panel/reports/{report.Id}/status",
                new ChangeReportStatusRequest(
                    ExpectedStatus: nameof(ReportStatus.New),
                    NewStatus: nameof(ReportStatus.Rejected),
                    Comment: "Test: nieaktualny status"
                )
            );

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
