using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/workqueue/{organizationId:guid}/{alertId:guid}/classification")]
public sealed class ClassificationController(SocService service, ClassificationService classification) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AlertClassification>> Get(Guid organizationId, Guid alertId)
    {
        var currentUser = await service.UserAsync(User);
        return Ok(await classification.Get(currentUser, organizationId, alertId));
    }

    [HttpPost]
    public async Task<ActionResult<AlertClassification>> Classify(
        Guid organizationId,
        Guid alertId,
        ClassifyAlertRequest request)
    {
        var currentUser = await service.UserAsync(User);
        return Ok(await classification.Classify(currentUser, organizationId, alertId, request));
    }

    [HttpPost("handover")]
    public async Task<IActionResult> Handover(
        Guid organizationId,
        Guid alertId,
        HandoverToCoordinatorRequest request)
    {
        var currentUser = await service.UserAsync(User);
        await classification.Handover(currentUser, organizationId, alertId, request);
        return NoContent();
    }
}
