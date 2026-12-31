namespace Soc.Business.DTOs;

public sealed record ScopedRoleGrant(Guid TenantId, Guid ScopeId, string Role);
public sealed record RoleScopeOption(Guid TenantId, string TenantName, Guid ScopeId, string ScopeName);

public sealed class ChangeScopedRolesRequest
{
    public ScopedRoleGrant[]? Grants
    {
        get; init;
    }
}

public sealed class ChangePlatformRoleRequest
{
    public bool? ManagePlatform
    {
        get; init;
    }
    public bool? CanReadAudit
    {
        get; init;
    }
}
