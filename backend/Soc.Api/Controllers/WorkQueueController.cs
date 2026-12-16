using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/workqueue")]
public sealed class WorkQueueController(SocService service, WorkQueueService workQueue, TicketWorkflow tickets) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<WorkQueuePage>> Get([FromQuery] WorkQueueQuery query)
    {
        var currentUser = await service.UserAsync(User);
        return Ok(await workQueue.Query(currentUser, query));
    }

    [HttpGet("{organizationId:guid}/{alertId:guid}")]
    public async Task<ActionResult<WorkQueueDetail>> GetDetail(Guid organizationId, Guid alertId)
    {
        var currentUser = await service.UserAsync(User);
        var detail = await workQueue.Detail(currentUser, organizationId, alertId);
        return Ok(detail with { Sla = await tickets.IndicatorAsync(currentUser, detail) });
    }

    [HttpGet("{organizationId:guid}/{alertId:guid}/assignment")]
    public async Task<ActionResult<TicketAssignmentOptions>> AssignmentOptions(Guid organizationId, Guid alertId)
    {
        var user = await service.UserAsync(User);
        var options = await tickets.OptionsAsync(user, organizationId, alertId);
        return options is null ? NoContent() : Ok(options);
    }

    [HttpPost("{organizationId:guid}/{alertId:guid}/assignment")]
    public async Task<ActionResult<TicketAssignmentResult>> Assign(Guid organizationId, Guid alertId, TicketAssignmentRequest request)
    {
        var user = await service.UserAsync(User);
        return Ok(await tickets.AssignAsync(user, organizationId, alertId, request));
    }
}
