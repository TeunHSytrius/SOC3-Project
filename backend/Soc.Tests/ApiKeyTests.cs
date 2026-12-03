
using System.Buffers.Text;
using Soc.Business.Security;

namespace Soc.Tests;

public sealed class ApiKeysTests
{
    private const string EncodedKey =
        "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";

    private const string ValidApiKey = "soc_" + EncodedKey;

    [Fact]
    public void Generate_ReturnsValidApiKey()
    {
        // Arrange
        const int expectedLength = 47;

        // Act
        string apiKey = ApiKeys.Generate();

        // Assert
        Assert.Equal(expectedLength, apiKey.Length);
        Assert.StartsWith("soc_", apiKey);
        Assert.Matches(@"\Asoc_[A-Za-z0-9_-]{43}\z", apiKey);
    }

    [Fact]
    public void Generate_Contains32RandomBytes()
    {
        // Arrange
        const int expectedByteCount = 32;

        // Act
        string apiKey = ApiKeys.Generate();
        byte[] decodedBytes = Base64Url.DecodeFromChars(
            apiKey.AsSpan(4));

        // Assert
        Assert.Equal(expectedByteCount, decodedBytes.Length);
    }

    [Fact]
    public void Generate_CalledMultipleTimes_ReturnsDifferentKeys()
    {
        // Arrange
        const int keyCount = 100;

        // Act
        string[] apiKeys = Enumerable.Range(0, keyCount)
            .Select(_ => ApiKeys.Generate())
            .ToArray();

        // Assert
        Assert.Equal(keyCount, apiKeys.Distinct().Count());
    }

    [Fact]
    public void Hash_WithValidApiKey_ReturnsExpectedSha256Hash()
    {
        // Arrange
        const string expectedHash =
            "99C3F705E7B6D036A4FC8463115B11E5F26858601C4DE2328B3AE83A2CE8ACA9";

        // Act
        string hash = ApiKeys.Hash(ValidApiKey);

        // Assert
        Assert.Equal(expectedHash, hash);
    }

    [Fact]
    public void Hash_WithValidApiKey_ReturnsUppercaseHexadecimalHash()
    {
        // Arrange
        const int expectedLength = 64;

        // Act
        string hash = ApiKeys.Hash(ValidApiKey);

        // Assert
        Assert.Equal(expectedLength, hash.Length);
        Assert.Matches(@"\A[0-9A-F]{64}\z", hash);
    }

    [Fact]
    public void Hash_WithSameApiKey_ReturnsSameHash()
    {
        // Arrange
        string apiKey = ValidApiKey;

        // Act
        string firstHash = ApiKeys.Hash(apiKey);
        string secondHash = ApiKeys.Hash(apiKey);

        // Assert
        Assert.Equal(firstHash, secondHash);
    }

    [Fact]
    public void Hash_WithDifferentApiKeys_ReturnsDifferentHashes()
    {
        // Arrange
        string firstApiKey = ValidApiKey;
        string secondApiKey = "soc_B" + EncodedKey[1..];

        // Act
        string firstHash = ApiKeys.Hash(firstApiKey);
        string secondHash = ApiKeys.Hash(secondApiKey);

        // Assert
        Assert.NotEqual(firstHash, secondHash);
    }

    [Fact]
    public void Hash_WithDifferentCasing_ReturnsDifferentHash()
    {
        // Arrange
        string originalApiKey = ValidApiKey;
        string modifiedApiKey = ValidApiKey.ToLowerInvariant();

        // Act
        string originalHash = ApiKeys.Hash(originalApiKey);
        string modifiedHash = ApiKeys.Hash(modifiedApiKey);

        // Assert
        Assert.NotEqual(originalHash, modifiedHash);
    }

    [Fact]
    public void Hash_WithWhitespace_DoesNotNormalizeInput()
    {
        // Arrange
        string originalApiKey = ValidApiKey;
        string modifiedApiKey = $" {ValidApiKey} ";

        // Act
        string originalHash = ApiKeys.Hash(originalApiKey);
        string modifiedHash = ApiKeys.Hash(modifiedApiKey);

        // Assert
        Assert.NotEqual(originalHash, modifiedHash);
    }

    [Fact]
    public void Hash_WithNull_ThrowsArgumentNullException()
    {
        // Arrange
        string? apiKey = null;

        // Act
        Action act = () => ApiKeys.Hash(apiKey!);

        // Assert
        Assert.Throws<ArgumentNullException>("apiKey", act);
    }

    [Fact]
    public void GetPrefix_WithValidApiKey_ReturnsFirst12Characters()
    {
        // Arrange
        const string expectedPrefix = "soc_AAECAwQF";

        // Act
        string prefix = ApiKeys.GetPrefix(ValidApiKey);

        // Assert
        Assert.Equal(expectedPrefix, prefix);
        Assert.Equal(12, prefix.Length);
    }

    [Fact]
    public void GetPrefix_WithGeneratedApiKey_ReturnsVisiblePrefix()
    {
        // Arrange
        string apiKey = ApiKeys.Generate();
        string expectedPrefix = apiKey[..12];

        // Act
        string prefix = ApiKeys.GetPrefix(apiKey);

        // Assert
        Assert.Equal(expectedPrefix, prefix);
        Assert.StartsWith("soc_", prefix);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("soc_")]
    [InlineData(ValidApiKey + "A")]
    [InlineData("key_" + EncodedKey)]
    [InlineData("SOC_" + EncodedKey)]
    public void GetPrefix_WithInvalidApiKey_ThrowsArgumentException(
        string apiKey)
    {
        // Arrange
        const string expectedParameterName = "apiKey";

        // Act
        Action act = () => ApiKeys.GetPrefix(apiKey);

        // Assert
        Assert.Throws<ArgumentException>(
            expectedParameterName,
            act);
    }

    [Fact]
    public void GetPrefix_WithNull_ThrowsArgumentNullException()
    {
        // Arrange
        string? apiKey = null;

        // Act
        Action act = () => ApiKeys.GetPrefix(apiKey!);

        // Assert
        Assert.Throws<ArgumentNullException>("apiKey", act);
    }
}
