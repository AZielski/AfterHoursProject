namespace Zaliczenie.Mobile.Services.Interfaces;

public interface IUserSession
{
    ValueTask ApplyAsync(HttpRequestMessage request, CancellationToken cancellationToken);
}
