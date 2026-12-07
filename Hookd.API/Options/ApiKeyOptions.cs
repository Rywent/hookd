namespace Hookd.API.Options;

public class ApiKeyOptions
{
    public const string SectionName = "ApiKey";

    public string Key { get; set; } = string.Empty;
}
