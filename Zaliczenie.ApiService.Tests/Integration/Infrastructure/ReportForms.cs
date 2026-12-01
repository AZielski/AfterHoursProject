using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Integration.Infrastructure;

/// <summary>
/// Builds the multipart body expected by POST /reports: a "metadata" JSON field
/// (<see cref="CreateReportMetadata"/>) and a "file" with the photo.
/// </summary>
public static class ReportForms
{
    public static readonly byte[] Png1Px = Convert.FromHexString(
        "89504E470D0A1A0A0000000D49484452000000010000000108060000001F15C4890000000D4944415478DA6360000002000154A24F5D0000000049454E44AE426082"
    );

    public static MultipartFormDataContent NewReport(Guid clientReportId)
    {
        var now = DateTime.UtcNow;
        var metadata = new CreateReportMetadata(
            ClientReportId: clientReportId,
            CapturedAtUtc: now,
            Latitude: 52.2297,
            Longitude: 21.0122,
            GpsAccuracyMeters: 5,
            AltitudeMeters: null,
            LocationTimestampUtc: now,
            LocationFromMockProvider: false,
            Description: "Test integracyjny",
            MediaSha256: Convert.ToHexString(SHA256.HashData(Png1Px)),
            MediaDurationSeconds: null,
            DeviceModel: "xunit",
            AppVersion: "tests"
        );

        var png = new ByteArrayContent(Png1Px);
        png.Headers.ContentType = new("image/png");

        return new MultipartFormDataContent
        {
            {
                new StringContent(JsonSerializer.Serialize(metadata, JsonSerializerOptions.Web)),
                "metadata"
            },
            { png, "file", "niebo.png" },
        };
    }

    public static async Task<CreateReportResponse> CreateReportAsync(
        this HttpClient client,
        Guid? clientReportId = null
    )
    {
        var response = await client.PostAsync(
            "/reports",
            NewReport(clientReportId ?? Guid.NewGuid())
        );
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateReportResponse>())!;
    }
}
