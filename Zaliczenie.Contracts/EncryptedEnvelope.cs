namespace Zaliczenie.Contracts;

public sealed record EncryptedEnvelope(
    string SenderId,
    string KeyId,
    string MessageType,
    DateTime SentAtUtc,
    string Nonce,
    string Ciphertext,
    string Tag
);
