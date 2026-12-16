using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/sla-report")]
public sealed class SlaReportController(SocService platform, SlaReportingService report) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SlaReportCustomer>>> Get(
        [FromQuery] Guid? organizationId, [FromQuery] DateTimeOffset from, [FromQuery] DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var user = await platform.UserAsync(User);
        return Ok(await report.QueryAsync(user, organizationId, from, to, cancellationToken));
    }
}
