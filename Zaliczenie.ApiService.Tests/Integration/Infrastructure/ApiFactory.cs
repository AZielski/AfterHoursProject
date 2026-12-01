using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Integration.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer db = new PostgreSqlBuilder("postgres:17-alpine").Build();

    private readonly string mediaRoot = Path.Combine(
        Path.GetTempPath(),
        "zaliczenie-tests",
        Guid.NewGuid().ToString()
    );

    // The API derives the key from the Iot:MasterKey secret (min. 32 chars), see IotKeyProvider.
    public const string IotMasterSecret = "integration-tests-iot-master-secret-0123456789";

    public static readonly byte[] IotMasterKey = IotEnvelopeCrypto.MasterKeyFromSecret(
        IotMasterSecret
    );

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.UseSetting("ConnectionStrings:zaliczeniedb", db.GetConnectionString());
        builder.UseSetting("services:keycloak:http:0", "http://localhost:1");
        builder.UseSetting("Iot:MasterKey", IotMasterSecret);
        builder.UseSetting("MediaStorage:RootPath", mediaRoot);
        // The Aspire Redis client requires a connection string at startup; it is never used,
        // because IDistributedCache is replaced with an in-memory cache below.
        builder.UseSetting("ConnectionStrings:cache", "localhost:1,abortConnect=false");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDistributedCache>();
            services.AddDistributedMemoryCache();

            services
                .AddAuthentication(o =>
                {
                    o.DefaultScheme = TestAuthHandler.Scheme;
                    o.DefaultAuthenticateScheme = TestAuthHandler.Scheme;
                    o.DefaultChallengeScheme = TestAuthHandler.Scheme;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.Scheme,
                    _ => { }
                );

            var watchdog = services.SingleOrDefault(d =>
                d.ImplementationType == typeof(DeviceWatchdog)
            );

            if (watchdog is not null)
            {
                services.Remove(watchdog);
            }
        });
    }

    public async Task InitializeAsync()
    {
        await db.StartAsync();
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await db.DisposeAsync();

        if (Directory.Exists(mediaRoot))
        {
            Directory.Delete(mediaRoot, recursive: true);
        }

        await base.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
