using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[Authorize, ApiController, Route("api/v1/keys")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class KeysController(
    SocService platform,
    ApiKeyService apiKeys) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var currentUser = await platform.UserAsync(User);
        var keys = await apiKeys.GetApiKeysAsync(currentUser);

        return Ok(keys);
    }

    [HttpGet("scopes")]
    public async Task<IActionResult> GetScopes()
    {
        var currentUser = await platform.UserAsync(User);
        var scopes = await apiKeys.GetApiKeyScopesAsync(currentUser);

        return Ok(scopes);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var currentUser = await platform.UserAsync(User);
        var key = await apiKeys.GetApiKeyAsync(currentUser, id);

        return Ok(key);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateApiKeyRequest input)
    {
        var currentUser = await platform.UserAsync(User);
        var key = await apiKeys.CreateApiKeyAsync(currentUser, input);

        return CreatedAtAction(nameof(GetById), new
        {
            id = key.Id
        }, key);
    }

    [HttpPost("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id)
    {
        var currentUser = await platform.UserAsync(User);

        await apiKeys.RevokeApiKeyAsync(currentUser, id);

        return NoContent();
    }
}
