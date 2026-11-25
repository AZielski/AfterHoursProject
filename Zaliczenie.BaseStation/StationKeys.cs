using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation;

public sealed class StationKeys(string secret)
{
    public byte[] MasterKey { get; } = IotEnvelopeCrypto.MasterKeyFromSecret(secret);
}
