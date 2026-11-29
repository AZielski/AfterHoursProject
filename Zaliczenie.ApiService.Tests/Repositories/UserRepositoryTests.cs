using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class UserRepositoryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task GetById_ReturnsUserOrNull()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var user = await db.UserAsync(displayName: "Anna");
        var repository = new UserRepository(db);

        Assert.Equal("Anna", (await repository.GetById(user.Id, default))?.DisplayName);
        Assert.Null(await repository.GetById(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task GetUsers_WithoutSearch_ReturnsAllUsersSortedByName_IncludingWithoutName()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        await db.UserAsync(displayName: "Zofia");
        await db.UserAsync(displayName: "Adam");
        await db.UserAsync(displayName: null, email: null);

        var users = await new UserRepository(db).GetUsers(search: "  ", default);

        Assert.Equal(3, users.Count);
        Assert.Equal(["Adam", "Zofia"], users.Select(u => u.DisplayName).OfType<string>());
    }

    [Theory]
    [InlineData("kowal")]
    [InlineData("KOWALSKI")]
    [InlineData("jan@example")]
    public async Task GetUsers_SearchMatchesNameOrEmail_CaseInsensitive(string search)
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var jan = await db.UserAsync(displayName: "Jan Kowalski", email: "jan@example.test");
        await db.UserAsync(displayName: "Maria Nowak", email: "maria@example.test");

        var users = await new UserRepository(db).GetUsers(search, default);

        Assert.Equal(jan.Id, Assert.Single(users).Id);
    }
}
