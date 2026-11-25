using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Iot;

public sealed class IotKeyProvider(IConfiguration configuration)
{
    public byte[] MasterKey { get; } =
        IotEnvelopeCrypto.MasterKeyFromSecret(
            configuration["Iot:MasterKey"] is { Length: >= 32 } secret
                ? secret
                : throw new InvalidOperationException(
                    "Brak Iot:MasterKey (min. 32 znaki) — ustaw parametr iot-master-key w AppHost."
                )
        );
}
