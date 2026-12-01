
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Soc.Business.Security;

public static class ApiKeys
{
    private const int RandomByteCount = 32;
    private const int KeyLength = 47;
    private const int VisiblePrefixLength = 12;
    private const string KeyPrefix = "soc_";
    public static string Generate()
    {
        byte[] randomBytes = RandomNumberGenerator.GetBytes(RandomByteCount);
        string encodedKey = Base64Url.EncodeToString(randomBytes);

        return KeyPrefix + encodedKey;
    }

    public static string Hash(string apiKey)
    {
        ArgumentNullException.ThrowIfNull(apiKey);

        byte[] keyBytes = Encoding.UTF8.GetBytes(apiKey);
        byte[] hashBytes = SHA256.HashData(keyBytes);

        return Convert.ToHexString(hashBytes);
    }
    public static string GetPrefix(string apiKey)
    {
        ArgumentNullException.ThrowIfNull(apiKey);

        if (apiKey.Length != KeyLength ||
            !apiKey.StartsWith(KeyPrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Invalid API key format.",
                nameof(apiKey));
        }

        return apiKey[..VisiblePrefixLength];
    }
}
