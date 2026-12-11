using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.Services;
namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/me")]
public sealed class MeController(SocService service) : ControllerBase
{
    [HttpGet("access")]
    public async Task<IActionResult> Access() => Ok(await service.Access(await service.UserAsync(User)));

    [HttpGet("access/{tenantId:guid}/{scopeId:guid}")]
    public async Task<IActionResult> ScopeAccess(Guid tenantId, Guid scopeId) =>
        Ok(await service.ScopeAccess(await service.UserAsync(User), tenantId, scopeId));

    [HttpGet("access/{tenantId:guid}/{scopeId:guid}/work-queue")]
    public async Task<IActionResult> WorkQueueAccess(Guid tenantId, Guid scopeId)
    {
        await service.RequireWorkQueueAccess(await service.UserAsync(User), tenantId, scopeId);
        return NoContent();
    }
}
