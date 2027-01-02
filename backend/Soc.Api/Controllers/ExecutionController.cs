using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/workqueue/{organizationId:guid}/{alertId:guid}/execution")]
public sealed class ExecutionController(SocService service, ExecutionService execution) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TicketExecution>> Get(Guid organizationId, Guid alertId)
    {
        var currentUser = await service.UserAsync(User);
        return Ok(await execution.Get(currentUser, organizationId, alertId));
    }

    [HttpPost]
    public async Task<ActionResult<TicketExecution>> Record(
        Guid organizationId,
        Guid alertId,
        RecordExecutionRequest request)
    {
        var currentUser = await service.UserAsync(User);
        return Ok(await execution.Record(currentUser, organizationId, alertId, request));
    }

    [HttpPost("return")]
    public async Task<IActionResult> Return(
        Guid organizationId,
        Guid alertId,
        ReturnExecutionRequest request)
    {
        var currentUser = await service.UserAsync(User);
        await execution.Return(currentUser, organizationId, alertId, request);
        return NoContent();
    }
}
