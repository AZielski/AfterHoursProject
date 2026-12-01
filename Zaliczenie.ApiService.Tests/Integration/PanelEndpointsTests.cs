using System.Net;
using Zaliczenie.ApiService.Tests.Integration.Infrastructure;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Integration;

/// <summary>Panel endpoints end to end: routing, policies and HTTP status mapping.</summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class PanelEndpointsTests(ApiFactory api)
{
    private static ClassifyReportRequest Classify(
        int level,
        string justification = "Dron nad szkołą."
    ) => new(level, "drone", justification, null);

    // ---------- Threats: classifications and alerts ----------

    [Fact]
    public async Task OfficerClassification_ThenAlertLifecycle()
    {
        var report = await api.NewResident().CreateReportAsync();
        var officer = api.NewOfficer();
        var operatorClient = api.NewOperator();

        var classify = await officer.PostAsJsonAsync(
            $"/panel/reports/{report.Id}/classifications",
            Classify(4)
        );
        Assert.Equal(HttpStatusCode.OK, classify.StatusCode);
        var classification = await classify.Content.ReadFromJsonAsync<ClassificationDto>();
        Assert.Equal("Officer", classification!.Source);

        var list = await operatorClient.GetFromJsonAsync<List<ClassificationDto>>(
            $"/panel/reports/{report.Id}/classifications"
        );
        Assert.Contains(list!, c => c.Id == classification.Id);

        var alerts = await operatorClient.GetFromJsonAsync<List<AlertDto>>("/panel/alerts");
        var alert = Assert.Single(alerts!, a => a.ReportId == report.Id);
        Assert.Equal(4, alert.ThreatLevel);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await operatorClient.PostAsync($"/panel/alerts/{alert.Id}/acknowledge", null)
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Conflict,
            (
                await operatorClient.PostAsync($"/panel/alerts/{alert.Id}/acknowledge", null)
            ).StatusCode
        );

        // Resolving needs an officer.
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await operatorClient.PostAsJsonAsync(
                    $"/panel/alerts/{alert.Id}/resolve",
                    new ResolveAlertRequest(false)
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await officer.PostAsJsonAsync(
                    $"/panel/alerts/{alert.Id}/resolve",
                    new ResolveAlertRequest(true)
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Conflict,
            (
                await officer.PostAsJsonAsync(
                    $"/panel/alerts/{alert.Id}/resolve",
                    new ResolveAlertRequest(true)
                )
            ).StatusCode
        );

        var all = await operatorClient.GetFromJsonAsync<List<AlertDto>>(
            "/panel/alerts?openOnly=false"
        );
        Assert.Equal("FalseAlarm", Assert.Single(all!, a => a.Id == alert.Id).Status);
    }

    [Fact]
    public async Task Classification_InvalidOrUnknownReport_ReturnsProblem()
    {
        var report = await api.NewResident().CreateReportAsync();
        var officer = api.NewOfficer();

        var invalid = await officer.PostAsJsonAsync(
            $"/panel/reports/{report.Id}/classifications",
            Classify(9)
        );
        var unknown = await officer.PostAsJsonAsync(
            "/panel/reports/999999999/classifications",
            Classify(2)
        );
        var byOperator = await api.NewOperator()
            .PostAsJsonAsync($"/panel/reports/{report.Id}/classifications", Classify(2));

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byOperator.StatusCode);
    }

    // ---------- Dashboard ----------

    [Fact]
    public async Task Dashboard_LiveIsCurrent_TrendsAreServedFromCache()
    {
        var operatorClient = api.NewOperator();
        var trendsBefore = await operatorClient.GetFromJsonAsync<DashboardTrendsDto>(
            "/panel/dashboard/trends?hours=24"
        );
        var liveBefore = await operatorClient.GetFromJsonAsync<DashboardLiveDto>(
            "/panel/dashboard"
        );

        await api.NewResident().CreateReportAsync();

        var liveAfter = await operatorClient.GetFromJsonAsync<DashboardLiveDto>("/panel/dashboard");
        var trendsAfter = await operatorClient.GetFromJsonAsync<DashboardTrendsDto>(
            "/panel/dashboard/trends?hours=24"
        );

        // The new report is counted at once...
        Assert.Equal(liveBefore!.PendingReports + 1, liveAfter!.PendingReports);
        // ...while trends are the same cached snapshot (they may lag by up to the cache TTL).
        Assert.Equal(trendsBefore!.GeneratedAtUtc, trendsAfter!.GeneratedAtUtc);
        Assert.Equal(
            trendsBefore.ReportsOverTime.Sum(b => b.Count),
            trendsAfter.ReportsOverTime.Sum(b => b.Count)
        );
    }

    [Fact]
    public async Task EmptyLists_Return200NotFound404()
    {
        // The panel treats any non-success status as an error, so "nothing yet" must be 200 + [].
        var operatorClient = api.NewOperator();

        var classifications = await operatorClient.GetAsync(
            "/panel/reports/999999999/classifications"
        );
        var trackClassifications = await operatorClient.GetAsync(
            "/panel/iot/tracks/999999999/classifications"
        );

        Assert.Equal(HttpStatusCode.OK, classifications.StatusCode);
        Assert.Empty((await classifications.Content.ReadFromJsonAsync<List<ClassificationDto>>())!);
        Assert.Equal(HttpStatusCode.OK, trackClassifications.StatusCode);
    }

    [Fact]
    public async Task Alerts_UnknownId_ReturnNotFound()
    {
        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await api.NewOperator().PostAsync("/panel/alerts/999999999/acknowledge", null)
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await api.NewOfficer()
                    .PostAsJsonAsync(
                        "/panel/alerts/999999999/resolve",
                        new ResolveAlertRequest(false)
                    )
            ).StatusCode
        );
    }

    // ---------- Officer review of AI classifications ----------

    [Fact]
    public async Task Review_AiClassificationOfNewReport_ThenSecondReviewConflicts()
    {
        var report = await api.NewResident().CreateReportAsync();
        var officer = api.NewOfficer();

        // The AI classification is made by the background worker; wait for it to appear.
        ClassificationQueueItemDto? item = null;
        for (var i = 0; i < 50 && item is null; i++)
        {
            var queue = await officer.GetFromJsonAsync<List<ClassificationQueueItemDto>>(
                "/panel/classifications?source=report"
            );
            item = queue!.FirstOrDefault(q => q.ReportId == report.Id);
            if (item is null)
            {
                await Task.Delay(200);
            }
        }
        Assert.NotNull(item);

        var invalid = await officer.PostAsJsonAsync(
            $"/panel/classifications/{item.Id}/review",
            new OfficerReviewRequest(9, null)
        );
        var ok = await officer.PostAsJsonAsync(
            $"/panel/classifications/{item.Id}/review",
            new OfficerReviewRequest(item.AiLevel, null)
        );
        var again = await api.NewOfficer()
            .PostAsJsonAsync(
                $"/panel/classifications/{item.Id}/review",
                new OfficerReviewRequest(item.AiLevel, null)
            );

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var reviewed = await officer.GetFromJsonAsync<List<ClassificationQueueItemDto>>(
            "/panel/classifications?state=reviewed"
        );
        Assert.Contains(reviewed!, q => q.Id == item.Id);
    }

    [Fact]
    public async Task Review_UnknownId_ReturnsNotFound()
    {
        var response = await api.NewOfficer()
            .PostAsJsonAsync(
                "/panel/classifications/999999999/review",
                new OfficerReviewRequest(2, null)
            );

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- IoT panel ----------

    [Theory]
    [InlineData("/panel/iot/devices")]
    [InlineData("/panel/iot/stations")]
    [InlineData("/panel/iot/tracks")]
    [InlineData("/panel/iot/tracks?minutes=5")]
    [InlineData("/panel/iot/tracks/999999999/classifications")]
    [InlineData("/panel/iot/devices/999999/health?take=5")]
    public async Task IotPanel_Operator_GetsOk(string url)
    {
        var response = await api.NewOperator().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task IotPanel_Resident_IsForbidden()
    {
        var response = await api.NewResident().GetAsync("/panel/iot/devices");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- Admin ----------

    [Fact]
    public async Task Admin_UnknownUser_ReturnsNotFound_UnknownRole_BadRequest()
    {
        var admin = api.ClientAs($"admin-{Guid.NewGuid():N}", "admin");
        var unknown = Guid.NewGuid();

        var active = await admin.PutAsJsonAsync(
            $"/admin/users/{unknown}/active",
            new SetActiveRequest(false, "test")
        );
        var roles = await admin.PutAsJsonAsync(
            $"/admin/users/{unknown}/roles",
            new SetRolesRequest(["operator"])
        );
        var badRole = await admin.PutAsJsonAsync(
            $"/admin/users/{unknown}/roles",
            new SetRolesRequest(["superuser"])
        );

        Assert.Equal(HttpStatusCode.NotFound, active.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, roles.StatusCode);
        // An unknown role is rejected before the user is looked up.
        Assert.Equal(HttpStatusCode.BadRequest, badRole.StatusCode);
    }

    [Fact]
    public async Task Admin_UsersList_WithKeycloakUnreachable_ReturnsProblem()
    {
        // The test host points Keycloak at http://localhost:1, so the role lookup fails
        // and the controller must turn the exception into a 500 problem response.
        var response = await api.ClientAs($"admin-{Guid.NewGuid():N}", "admin")
            .GetAsync("/admin/users");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }
}
