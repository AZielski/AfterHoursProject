var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume()
    .WithPgAdmin();

var db = postgres.AddDatabase("zaliczeniedb");

var apiService = builder
    .AddDotnetProject("apiservice", "../Zaliczenie.ApiService/Zaliczenie.ApiService.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health");

builder.AddDotnetProject("webfrontend", "../Zaliczenie.Web/Zaliczenie.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(apiService)
    .WaitFor(apiService);

builder.Build().Run();
