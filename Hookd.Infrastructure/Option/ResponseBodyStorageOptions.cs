namespace Hookd.Infrastructure.Option;

public class ResponseBodyStorageOptions
{
    public const string SectionName = "ResponseBodyStorage";
    public required string RootPath { get; set; }
}