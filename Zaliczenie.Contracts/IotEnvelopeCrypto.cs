using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Zaliczenie.Contracts;

public static class IotEnvelopeCrypto
{
    public const string KeyIdV1 = "hkdf-sha256-v1";
    private const int TagSize = 16;

    public static byte[] MasterKeyFromSecret(string secret)
    {
        return SHA256.HashData(Encoding.UTF8.GetBytes(secret));
    }

    public static byte[] DeriveKey(byte[] masterKey, string senderId) =>
        HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            masterKey,
            outputLength: 32,
            salt: Encoding.UTF8.GetBytes("zaliczenie-iot"),
            info: Encoding.UTF8.GetBytes(senderId)
        );

    public static EncryptedEnvelope Seal<T>(
        T payload,
        string senderId,
        string messageType,
        byte[] masterKey,
        DateTime sentAtUtc
    )
    {
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(DeriveKey(masterKey, senderId), TagSize);

        aes.Encrypt(
            nonce,
            plaintext,
            ciphertext,
            tag,
            AssociatedData(senderId, messageType, sentAtUtc)
        );

        return new EncryptedEnvelope(
            senderId,
            KeyIdV1,
            messageType,
            sentAtUtc,
            Convert.ToBase64String(nonce),
            Convert.ToBase64String(ciphertext),
            Convert.ToBase64String(tag)
        );
    }

    public static T Open<T>(EncryptedEnvelope envelope, byte[] masterKey)
    {
        if (envelope.KeyId != KeyIdV1)
        {
            throw new CryptographicException($"Nieznany identyfikator klucza: {envelope.KeyId}");
        }

        var nonce = Convert.FromBase64String(envelope.Nonce);
        var ciphertext = Convert.FromBase64String(envelope.Ciphertext);
        var tag = Convert.FromBase64String(envelope.Tag);
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(DeriveKey(masterKey, envelope.SenderId), TagSize);

        aes.Decrypt(
            nonce,
            ciphertext,
            tag,
            plaintext,
            AssociatedData(envelope.SenderId, envelope.MessageType, envelope.SentAtUtc)
        );

        return JsonSerializer.Deserialize<T>(plaintext, JsonSerializerOptions.Web)
            ?? throw new CryptographicException("Pusta treść wiadomości.");
    }

    private static byte[] AssociatedData(string senderId, string messageType, DateTime sentAtUtc)
    {
        return Encoding.UTF8.GetBytes($"{senderId}|{messageType}|{sentAtUtc.ToUniversalTime():O}");
    }
}
