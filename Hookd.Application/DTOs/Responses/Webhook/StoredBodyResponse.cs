namespace Hookd.Application.DTOs.Responses.Webhook;

public class StoredBodyResponse
{
    /// <summary>
    /// File name relative to the storage root.
    /// </summary>
    public string StorageKey { get; set; } = string.Empty;

    /// <summary>
    /// Actual bytes written, independent of the declared Content-Length.
    /// </summary>
    public long SizeBytes { get; set; }
}
