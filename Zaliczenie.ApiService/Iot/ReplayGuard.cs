using Microsoft.Extensions.Caching.Memory;

namespace Zaliczenie.ApiService.Iot;

public sealed class ReplayGuard(IMemoryCache cache)
{
    private static readonly TimeSpan Remember = TimeSpan.FromMinutes(5);

    public bool TryRegister(string senderId, string nonce)
    {
        var key = $"iot-nonce:{senderId}:{nonce}";

        if (cache.TryGetValue(key, out _))
        {
            return false;
        }

        cache.Set(key, true, Remember);
        return true;
    }
}
