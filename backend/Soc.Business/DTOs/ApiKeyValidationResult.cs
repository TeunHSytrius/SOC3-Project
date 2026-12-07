namespace Soc.Business.DTOs;

public sealed record ApiKeyValidationResult(
    Guid TenantId,
    Guid ScopeId,
    Guid SourceId);
