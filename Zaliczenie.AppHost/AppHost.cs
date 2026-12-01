using Azure.Provisioning.PostgreSql;

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder
    .AddAzurePostgresFlexibleServer("postgres")
    .RunAsContainer(c => c.WithDataVolume().WithPgAdmin())
    // only for Azure: a tier that supports HA + a standby in another zone
    .ConfigureInfrastructure(infra =>
    {
        var server = infra.GetProvisionableResources().OfType<PostgreSqlFlexibleServer>().Single();
        server.Sku = new PostgreSqlFlexibleServerSku
        {
            Name = "Standard_D2ds_v5",
            Tier = PostgreSqlFlexibleServerSkuTier.GeneralPurpose,
        };
        server.HighAvailability = new PostgreSqlFlexibleServerHighAvailability
        {
            Mode = PostgreSqlFlexibleServerHighAvailabilityMode.ZoneRedundant,
        };
    });
var db = postgres.AddDatabase("zaliczeniedb");
var kcAdminSecret = builder.AddParameter("keycloak-admin-secret", secret: true);

#pragma warning disable ASPIRECERTIFICATES001
var keycloak = builder
    .AddKeycloak("keycloak", 8080)
    .WithoutHttpsCertificate()
    .WithDataVolume()
    .WithRealmImport("./Realms");
#pragma warning restore ASPIRECERTIFICATES001

var iotMasterKey = builder.AddParameter("iot-master-key", secret: true);

var apiService = builder
    .AddDotnetProject("apiservice", "../Zaliczenie.ApiService/Zaliczenie.ApiService.csproj")
    .WithReference(keycloak)
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health")
    .WithUrlForEndpoint(
        "https",
        url =>
        {
            url.Url = "/swagger";
            url.DisplayText = "Swagger UI";
        }
    )
    .WithEnvironment("Iot__MasterKey", iotMasterKey)
    .WithEnvironment("KeycloakAdmin__ClientSecret", kcAdminSecret);

builder
    .AddDotnetProject(
        "station-srodmiescie",
        "../Zaliczenie.BaseStation/Zaliczenie.BaseStation.csproj"
    )
    .WithReference(apiService)
    .WaitFor(apiService)
    .WithEnvironment("Iot__MasterKey", iotMasterKey)
    .WithEnvironment("Station__Code", "WAW-SRO")
    .WithEnvironment("Station__Name", "Warszawa Śródmieście")
    .WithEnvironment("Station__Latitude", "52.2297")
    .WithEnvironment("Station__Longitude", "21.0122")
    .WithEnvironment("Station__FlightIntervalSeconds", "90");

builder
    .AddDotnetProject("station-mokotow", "../Zaliczenie.BaseStation/Zaliczenie.BaseStation.csproj")
    .WithReference(apiService)
    .WaitFor(apiService)
    .WithEnvironment("Iot__MasterKey", iotMasterKey)
    .WithEnvironment("Station__Code", "WAW-MOK")
    .WithEnvironment("Station__Name", "Warszawa Mokotów")
    .WithEnvironment("Station__Latitude", "52.1935")
    .WithEnvironment("Station__Longitude", "21.0347")
    .WithEnvironment("Station__FaultProbability", "0.15");

var apiTunnel = builder
    .AddDevTunnel("api-tunnel")
    .WithAnonymousAccess()
    .WithReference(apiService.GetEndpoint("https"));

var mobile = builder.AddMauiProject("mobile", "../Zaliczenie.Mobile/Zaliczenie.Mobile.csproj");

mobile.AddAndroidEmulator().WithOtlpDevTunnel().WithReference(apiService, apiTunnel);

builder
    .AddDotnetProject("webfrontend", "../Zaliczenie.Web/Zaliczenie.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(keycloak)
    .WithReference(apiService)
    .WaitFor(apiService);

await builder.Build().RunAsync();
