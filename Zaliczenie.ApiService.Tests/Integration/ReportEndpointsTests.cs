using System.Net;
using Zaliczenie.ApiService.Tests.Integration.Infrastructure;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Integration;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class ReportEndpointsTests(ApiFactory api)
{
    [Fact]
    public async Task CreateReport_Anonymous_Returns401()
    {
        var resp = await api.CreateClient()
            .PostAsync("/reports", ReportForms.NewReport(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task CreateReport_ThenMine_ContainsIt()
    {
        var client = api.NewResident();

        var created = await client.PostAsync("/reports", ReportForms.NewReport(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await created.Content.ReadFromJsonAsync<CreateReportResponse>();

        var mine = await client.GetFromJsonAsync<List<ReportSummaryDto>>("/reports/mine");
        Assert.Contains(mine!, r => r.Id == dto!.Id);
    }

    [Fact]
    public async Task CreateReport_SameClientReportIdTwice_ReturnsSameReport()
    {
        var client = api.NewResident();
        var clientId = Guid.NewGuid();

        var first = await client.CreateReportAsync(clientId);
        var second = await client.PostAsync("/reports", ReportForms.NewReport(clientId));

        Assert.True(second.IsSuccessStatusCode);
        var dto = await second.Content.ReadFromJsonAsync<CreateReportResponse>();
        Assert.Equal(first.Id, dto!.Id);
        Assert.True(dto.AlreadyExisted);
    }

    [Fact]
    public async Task GetReport_OfAnotherResident_Returns404NotForbidden()
    {
        var owner = api.NewResident();
        var stranger = api.NewResident();
        var dto = await owner.CreateReportAsync();

        var resp = await stranger.GetAsync($"/reports/{dto.Id}");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Mine_ResidentWithoutReports_Returns200WithEmptyList()
    {
        var response = await api.NewResident().GetAsync("/reports/mine");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<List<ReportSummaryDto>>())!);
    }
}
