using Zaliczenie.Contracts;
using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile.Services;

public class DevUserSession : IUserSession
{
    private const string PreferenceKey = "dev_user_id";

    private readonly Lazy<string> deviceUserId = new(() =>
    {
        var id = Preferences.Default.Get(PreferenceKey, string.Empty);
        if (string.IsNullOrEmpty(id))
        {
            id = Guid.NewGuid().ToString();
            Preferences.Default.Set(PreferenceKey, id);
        }
        return id;
    });

    public ValueTask ApplyAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(DevAuth.HeaderName);
        request.Headers.Add(DevAuth.HeaderName, deviceUserId.Value);
        return ValueTask.CompletedTask;
    }
}
