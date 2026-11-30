namespace Hookd.Infrastructure.Option;

public class ResponseBodyStorageOptions
{
    public const string SectionName = "ResponseBodyStorage";

    /// <summary>
    /// Relative paths are resolved against the process working directory.
    /// </summary>
    public required string RootPath { get; set; }
}
