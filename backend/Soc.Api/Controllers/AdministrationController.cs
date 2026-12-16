using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1")]
public sealed class AdministrationController(SocService service, AdministrationService administrationService) : ControllerBase
{
    [HttpGet("audit")]
    public async Task<IActionResult> Audit(
        [FromQuery] string? search,
        [FromQuery] string? actor,
        [FromQuery] string? organization,
        [FromQuery] string? action,
        [FromQuery] string? result,
        [FromQuery] string? startDate,
        [FromQuery] string? endDate,
        [FromQuery] string? sort = "newest",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15)
    {
        var user = await service.UserAsync(User);
        var response = await administrationService.Audit(
            user,
            search,
            actor,
            organization,
            action,
            result,
            startDate,
            endDate,
            sort,
            page,
            pageSize);

        await service.Log(user, "Auditlog geraadpleegd");
        return Ok(response);
    }
}
