namespace Hookd.Application.DTOs.Responses.Webhook;

public class StoredBodyResponse
{
    public string StorageKey { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
}