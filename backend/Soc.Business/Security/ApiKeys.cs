using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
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

        if (!HasExpectedPrefixAndLength(apiKey))
        {
            throw new ArgumentException(
                "Invalid API key format.",
                nameof(apiKey));
        }

        return apiKey[..VisiblePrefixLength];
    }

    public static bool IsValidFormat(
        [NotNullWhen(true)] string? apiKey)
    {
        if (apiKey is null || !HasExpectedPrefixAndLength(apiKey))
        {
            return false;
        }

        foreach (char character in apiKey.AsSpan(KeyPrefix.Length))
        {
            if (!char.IsAsciiLetterOrDigit(character) &&
                character != '-' &&
                character != '_')
            {
                return false;
            }
        }

        // Bij 32 bytes Base64Url-data zijn de laatste twee bits opvulbits.
        return "AEIMQUYcgkosw048".Contains(apiKey[^1]);
    }

    private static bool HasExpectedPrefixAndLength(string apiKey)
    {
        return apiKey.Length == KeyLength &&
            apiKey.StartsWith(KeyPrefix, StringComparison.Ordinal);
    }
}
