using Soc.Business.DTOs;

namespace Soc.Business.Services;

public interface IApiKeyValidator
{
    Task<ApiKeyValidationResult?> ValidateAsync(
        string? apiKey,
        CancellationToken cancellationToken = default);
}
