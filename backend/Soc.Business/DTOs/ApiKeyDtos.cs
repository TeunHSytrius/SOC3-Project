
namespace Soc.Business.DTOs;

public sealed record CreateApiKeyRequest
{
    public Guid TenantId
    {
        get; init;
    }

    public Guid ScopeId
    {
        get; init;
    }

    public string Name { get; init; } = string.Empty;
}

public sealed record ApiKeyMetadataResponse
{
    public Guid Id
    {
        get; init;
    }

    public Guid TenantId
    {
        get; init;
    }

    public string TenantName { get; init; } = string.Empty;

    public Guid ScopeId
    {
        get; init;
    }

    public string Name { get; init; } = string.Empty;

    public string Prefix { get; init; } = string.Empty;

    public bool IsActive
    {
        get; init;
    }

    public DateTimeOffset CreatedAt
    {
        get; init;
    }
}

public sealed class CreateApiKeyResponse
{
    public Guid Id
    {
        get; init;
    }

    public Guid TenantId
    {
        get; init;
    }

    public string TenantName { get; init; } = string.Empty;

    public Guid ScopeId
    {
        get; init;
    }

    public string Name { get; init; } = string.Empty;

    public string Prefix { get; init; } = string.Empty;

    public bool IsActive
    {
        get; init;
    }

    public DateTimeOffset CreatedAt
    {
        get; init;
    }

    public string ApiKey { get; init; } = string.Empty;
}
