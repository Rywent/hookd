using System.Security.Cryptography;

namespace Hookd.API.Authentication;

public class ApiKeyProvider
{
    public string GenerateApiKey()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    }
}
