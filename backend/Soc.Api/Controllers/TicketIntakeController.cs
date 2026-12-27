
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/intake")]
public sealed class TicketIntakeController(
    SocService service,
    TicketIntakeService intake) : ControllerBase
{
    [HttpGet("{organizationId:guid}")]
    public async Task<ActionResult<TicketIntakePage>> List(
        Guid organizationId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1)
    {
        var user = await service.UserAsync(User);

        return Ok(await intake.ListAsync(
            user,
            organizationId,
            page,
            cancellationToken));
    }

    [HttpGet("{organizationId:guid}/{alertId:guid}/analysts")]
    public async Task<ActionResult<IReadOnlyList<IntakeAnalyst>>> GetAnalysts(
        Guid organizationId,
        Guid alertId,
        CancellationToken cancellationToken)
    {
        var user = await service.UserAsync(User);

        return Ok(await intake.GetAnalystsAsync(
            user,
            organizationId,
            alertId,
            cancellationToken));
    }

    [HttpPost("{organizationId:guid}/{alertId:guid}/register")]
    public async Task<ActionResult<TicketIntakeResponse>> Register(
        Guid organizationId,
        Guid alertId,
        RegisterTicketRequest request,
        CancellationToken cancellationToken)
    {
        var user = await service.UserAsync(User);

        var result = await intake.RegisterAsync(
            user,
            organizationId,
            alertId,
            request,
            cancellationToken);

        return StatusCode(201, result);
    }

    [HttpPost("{organizationId:guid}/{alertId:guid}/handover")]
    public async Task<ActionResult<TicketIntakeResponse>> Handover(
        Guid organizationId,
        Guid alertId,
        HandoverTicketRequest request,
        CancellationToken cancellationToken)
    {
        var user = await service.UserAsync(User);

        var result = await intake.HandoverAsync(
            user,
            organizationId,
            alertId,
            request,
            cancellationToken);

        return Ok(result);
    }
}
