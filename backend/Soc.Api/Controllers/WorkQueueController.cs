using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/workqueue")]
public sealed class WorkQueueController(SocService service, WorkQueueService workQueue) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<WorkQueuePage>> Get([FromQuery] WorkQueueQuery query)
    {
        var currentUser = await service.UserAsync(User);
        return Ok(await workQueue.Query(currentUser, query));
    }
}
