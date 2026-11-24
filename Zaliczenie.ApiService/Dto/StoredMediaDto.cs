namespace Zaliczenie.ApiService.Dto;

public sealed record StoredMediaDto(string StorageUri, long SizeBytes, string Sha256);
