using System.Text.Json;
using Soc.Business.DTOs;

namespace Soc.Tests;

public sealed class ApiKeyDtoTests
{
    private const string TestApiKey = "test-api-key-secret";

    [Fact]
    public void CreateApiKeyResponse_ToString_DoesNotExposeApiKey()
    {
        var response = new CreateApiKeyResponse
        {
            ApiKey = TestApiKey
        };

        string? result = response.ToString();

        Assert.NotNull(result);
        Assert.DoesNotContain(TestApiKey, result);
    }

    [Fact]
    public void ApiKeyMetadataResponse_Serialization_DoesNotContainApiKey()
    {
        var response = new ApiKeyMetadataResponse
        {
            Id = Guid.NewGuid(),
            Name = "Test source",
            IsActive = true
        };

        string json = JsonSerializer.Serialize(
            response,
            JsonSerializerOptions.Web);

        using var document = JsonDocument.Parse(json);

        Assert.False(
            document.RootElement.TryGetProperty("apiKey", out _));

        Assert.False(
            document.RootElement.TryGetProperty("hash", out _));
    }

    [Fact]
    public void CreateApiKeyResponse_Serialization_ContainsApiKeyAndMetadata()
    {
        var response = new CreateApiKeyResponse
        {
            Id = Guid.NewGuid(),
            Name = "Test source",
            ApiKey = TestApiKey,
            IsActive = true
        };

        string json = JsonSerializer.Serialize(
            response,
            JsonSerializerOptions.Web);

        using var document = JsonDocument.Parse(json);

        Assert.Equal(
            TestApiKey,
            document.RootElement.GetProperty("apiKey").GetString());

        Assert.Equal(
            response.Id,
            document.RootElement.GetProperty("id").GetGuid());

        Assert.Equal(
            response.Name,
            document.RootElement.GetProperty("name").GetString());

        Assert.True(
            document.RootElement.GetProperty("isActive").GetBoolean());

        Assert.False(
            document.RootElement.TryGetProperty("hash", out _));
    }
}
