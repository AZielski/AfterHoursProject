using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zaliczenie.ApiService.Controllers;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Unit;

/// <summary>
/// "Nothing yet" must be 200 with an empty list, never 404: the Web panel and the mobile
/// app treat any non-success status as an error.
/// </summary>
public class EmptyListResponsesTests
{
    private static ThreatsController Threats(IThreatService service) =>
        new(service, NullLogger<ThreatsController>.Instance);

    [Fact]
    public async Task Alerts_NoneOpen_Returns200WithEmptyList()
    {
        var service = Substitute.For<IThreatService>();
        service.GetAlerts(default, default).ReturnsForAnyArgs([]);

        var result = await Threats(service).GetAlerts(true, default);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Empty(Assert.IsType<IEnumerable<AlertDto>>(ok.Value, exactMatch: false));
    }

    [Fact]
    public async Task ReportClassifications_None_Returns200WithEmptyList()
    {
        var service = Substitute.For<IThreatService>();
        service.GetClassifications(default, default).ReturnsForAnyArgs([]);

        var result = await Threats(service).GetClassifications(1, default);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Empty(Assert.IsType<IEnumerable<ClassificationDto>>(ok.Value, exactMatch: false));
    }
}
