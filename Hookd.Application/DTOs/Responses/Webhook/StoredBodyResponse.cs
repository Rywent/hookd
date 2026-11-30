namespace Hookd.Application.DTOs.Responses.Webhook;

public class StoredBodyResponse
{
    /// <summary>
    /// A file name relative to the configured storage root, not an absolute path.
    /// </summary>
    public string StorageKey { get; set; } = string.Empty;

    /// <summary>
    /// Actual bytes written, independent of the declared Content-Length.
    /// </summary>
    public long SizeBytes { get; set; }
}
