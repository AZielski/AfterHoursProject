using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Services;
using Zaliczenie.ApiService.Tests.TestInfrastructure;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Services;

/// <summary>
/// Real user/audit repositories on a test database, Keycloak replaced by <see cref="FakeKeycloak"/>.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class AdminServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly FakeKeycloak keycloak = new();
    private TestDatabase database = null!;
    private AppDbContext db = null!;
    private CurrentUserService admin = null!;

    public async Task InitializeAsync()
    {
        database = await postgres.CreateDatabaseAsync();
        db = database.NewContext();
        admin = TestCurrentUser.Create(
            db,
            subject: "kc-admin",
            name: "Adam Admin",
            roles: AppRoles.Admin
        );
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
    }

    private AdminService Service()
    {
        return new(
            new UserRepository(db),
            keycloak.CreateClient(),
            admin,
            new AuditLogRepository(db),
            NullLogger<AdminService>.Instance
        );
    }

    private async Task<User> UserInDbAsync(string subject, string? name, string? email = null)
    {
        var user = new User
        {
            IdentityProvider = "mobywatel",
            ExternalSubject = subject,
            DisplayName = name,
            Email = email,
            CreatedAt = DateTime.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task GetUsersList_TakesRolesFromKeycloak_InManageableOrder()
    {
        await UserInDbAsync("kc-anna", "Anna");
        await UserInDbAsync("kc-piotr", "Piotr");
        keycloak.RoleMembers["admin"] = ["kc-anna"];
        keycloak.RoleMembers["operator"] = ["kc-anna", "kc-piotr"];

        var users = await Service().GetUsersList(null, null, default);

        Assert.Equal(["operator", "admin"], users.Single(u => u.DisplayName == "Anna").Roles);
        Assert.Equal(["operator"], users.Single(u => u.DisplayName == "Piotr").Roles);
        Assert.All(users, u => Assert.Equal("—", u.PeselMasked)); // PESEL is never stored
    }

    [Fact]
    public async Task GetUsersList_RoleFilter_ReturnsOnlyUsersWithThatRole()
    {
        await UserInDbAsync("kc-anna", "Anna");
        await UserInDbAsync("kc-piotr", "Piotr");
        keycloak.RoleMembers["officer"] = ["kc-piotr"];

        var users = await Service().GetUsersList(null, "officer", default);

        Assert.Equal("Piotr", Assert.Single(users).DisplayName);
    }

    [Fact]
    public async Task GetUsersList_SearchIsPassedToDatabase_AndNameFallsBackToEmail()
    {
        await UserInDbAsync("kc-1", null, "bez.nazwy@example.test");
        await UserInDbAsync("kc-2", "Ktoś Inny");

        var users = await Service().GetUsersList("BEZ.NAZWY", null, default);

        Assert.Equal("bez.nazwy@example.test", Assert.Single(users).DisplayName);
    }

    [Fact]
    public async Task TrySetUserActive_UnknownUser_FailsWithoutCallingKeycloak()
    {
        var status = await Service()
            .TrySetUserActive(Guid.NewGuid(), new SetActiveRequest(false, null), default);

        Assert.Equal(AdminServiceResultStatus.NotFound, status);
        Assert.Empty(keycloak.AdminCalls);
    }

    [Fact]
    public async Task TrySetUserActive_BlockingYourself_IsRefused()
    {
        var me = await admin.GetOrCreateAsync();

        var status = await Service()
            .TrySetUserActive(me.Id, new SetActiveRequest(false, "test"), default);

        Assert.Equal(AdminServiceResultStatus.Conflict, status);
        Assert.Empty(keycloak.AdminCalls);
    }

    [Fact]
    public async Task TrySetUserActive_BlockingOther_DisablesInKeycloak_LogsOut_SavesAndAudits()
    {
        var target = await UserInDbAsync("kc-target", "Jan");

        var status = await Service()
            .TrySetUserActive(target.Id, new SetActiveRequest(false, "Spam"), default);

        Assert.Equal(AdminServiceResultStatus.Ok, status);
        var put = Assert.Single(keycloak.AdminCalls, r => r.Method == HttpMethod.Put);
        Assert.EndsWith("/users/kc-target", put.Path);
        Assert.False(JsonDocument.Parse(put.Body).RootElement.GetProperty("enabled").GetBoolean());
        Assert.Contains(
            keycloak.AdminCalls,
            r => r.Method == HttpMethod.Post && r.Path.EndsWith("/users/kc-target/logout")
        );

        await using var check = database.NewContext();
        Assert.False((await check.Users.SingleAsync(u => u.Id == target.Id)).IsActive);
        var audit = await check.AuditLog.SingleAsync();
        Assert.Equal("block_user", audit.Action);
        Assert.Equal(target.Id.ToString(), audit.EntityId);
        Assert.Contains("Spam", audit.Details);
    }

    [Fact]
    public async Task TrySetUserActive_Unblocking_EnablesWithoutLogout()
    {
        var target = await UserInDbAsync("kc-target", "Jan");

        var status = await Service()
            .TrySetUserActive(target.Id, new SetActiveRequest(true, null), default);

        Assert.Equal(AdminServiceResultStatus.Ok, status);
        Assert.DoesNotContain(keycloak.AdminCalls, r => r.Path.EndsWith("/logout"));
        await using var check = database.NewContext();
        Assert.Equal("unblock_user", (await check.AuditLog.SingleAsync()).Action);
    }

    [Theory]
    [InlineData("resident")]
    [InlineData("superuser")]
    public async Task TrySetUserRole_UnmanageableRole_IsRefused(string role)
    {
        var target = await UserInDbAsync("kc-target", "Jan");

        var status = await Service()
            .TrySetUserRole(target.Id, new SetRolesRequest([role]), default);

        Assert.Equal(AdminServiceResultStatus.BadRequest, status);
        Assert.Empty(keycloak.AdminCalls);
    }

    [Fact]
    public async Task TrySetUserRole_RemovingOwnAdminRole_IsRefused()
    {
        var me = await admin.GetOrCreateAsync();

        var status = await Service()
            .TrySetUserRole(me.Id, new SetRolesRequest(["operator"]), default);

        Assert.Equal(AdminServiceResultStatus.Conflict, status);
        Assert.Empty(keycloak.AdminCalls);
    }

    [Fact]
    public async Task TrySetUserRole_AddsMissing_RemovesExtra_LeavesUnmanagedRolesAlone()
    {
        var target = await UserInDbAsync("kc-target", "Jan");
        keycloak.UserRoles["kc-target"] = ["operator", "offline_access"];

        var status = await Service()
            .TrySetUserRole(target.Id, new SetRolesRequest(["officer", "officer"]), default);

        Assert.Equal(AdminServiceResultStatus.Ok, status);
        var added = Assert.Single(
            keycloak.AdminCalls,
            r => r.Method == HttpMethod.Post && r.Path.EndsWith("/role-mappings/realm")
        );
        var removed = Assert.Single(keycloak.AdminCalls, r => r.Method == HttpMethod.Delete);
        Assert.Contains("\"officer\"", added.Body);
        Assert.Contains("\"operator\"", removed.Body);
        Assert.DoesNotContain("offline_access", removed.Body);

        await using var check = database.NewContext();
        var audit = await check.AuditLog.SingleAsync();
        Assert.Equal("set_user_roles", audit.Action);
    }

    [Fact]
    public async Task TrySetUserRole_NothingChanges_MakesNoRoleMappingCalls()
    {
        var target = await UserInDbAsync("kc-target", "Jan");
        keycloak.UserRoles["kc-target"] = ["operator"];

        var status = await Service()
            .TrySetUserRole(target.Id, new SetRolesRequest(["operator"]), default);

        Assert.Equal(AdminServiceResultStatus.Ok, status);
        Assert.DoesNotContain(
            keycloak.AdminCalls,
            r => r.Method == HttpMethod.Post || r.Method == HttpMethod.Delete
        );
    }
}
