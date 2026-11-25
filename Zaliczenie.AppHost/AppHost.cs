var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres").WithDataVolume().WithPgAdmin();

var db = postgres.AddDatabase("zaliczeniedb");

#pragma warning disable ASPIRECERTIFICATES001
var keycloak = builder
    .AddKeycloak("keycloak", 8080)
    .WithoutHttpsCertificate()
    .WithDataVolume()
    .WithRealmImport("./Realms");
#pragma warning restore ASPIRECERTIFICATES001

var apiService = builder
    .AddDotnetProject("apiservice", "../Zaliczenie.ApiService/Zaliczenie.ApiService.csproj")
    .WithReference(keycloak)
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health");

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

builder.Build().Run();
