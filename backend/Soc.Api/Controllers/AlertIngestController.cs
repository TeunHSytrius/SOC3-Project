using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/alerts/ingest")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class AlertIngestController(
    IApiKeyValidator apiKeyValidator,
    AlertIngestService ingestService,
    IWebHostEnvironment environment) : ControllerBase
{
    private const string ApiKeyHeader = "X-API-Key";

    [HttpPost]
    [ProducesResponseType(
        typeof(AlertIngestResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<IActionResult> Receive(
        CancellationToken cancellationToken)
    {
        // Temporary restriction until US-48 audit integration
        // has been completed and verified.
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        if (!Request.Headers.TryGetValue(
                ApiKeyHeader, out var headerValues)
            || headerValues.Count != 1
            || string.IsNullOrWhiteSpace(headerValues[0]))
        {
            throw new SocException(
                401, "Ongeldige API-sleutel.");
        }

        var context = await apiKeyValidator.ValidateAsync(
            headerValues[0],
            cancellationToken);

        if (context is null)
        {
            throw new SocException(
                401, "Ongeldige API-sleutel.");
        }

        if (Request.QueryString.HasValue)
        {
            throw new SocException(
                400, "Queryparameters zijn niet toegestaan.");
        }

        ValidateContentType();

        var rawPayload = await ReadPayloadAsync(
            cancellationToken);

        var response = await ingestService.ReceiveAsync(
            context,
            rawPayload,
            cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            response);
    }

    private void ValidateContentType()
    {
        if (!MediaTypeHeaderValue.TryParse(
                Request.ContentType, out var mediaType)
            || mediaType is null
            || !string.Equals(
                mediaType.MediaType.Value,
                "application/json",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new SocException(
                415,
                "Content-Type moet application/json zijn.");
        }

        if (!string.IsNullOrEmpty(mediaType.Charset.Value)
            && !string.Equals(
                mediaType.Charset.Value,
                "utf-8",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new SocException(
                415,
                "Alleen UTF-8 wordt ondersteund.");
        }
    }

    private async Task<string> ReadPayloadAsync(
        CancellationToken cancellationToken)
    {
        if (Request.ContentLength > AlertIngestService.MaxPayloadSize)
        {
            throw new SocException(
                413, "De payload is te groot.");
        }

        using var payload = new MemoryStream();

        var buffer = new byte[8192];

        while (true)
        {
            int remaining =
                AlertIngestService.MaxPayloadSize
                - (int)payload.Length;

            int bytesRead = await Request.Body.ReadAsync(
                buffer.AsMemory(
                    0,
                    Math.Min(buffer.Length, remaining + 1)),
                cancellationToken);

            if (bytesRead == 0)
            {
                break;
            }

            if (bytesRead > remaining)
            {
                throw new SocException(
                    413, "De payload is te groot.");
            }

            payload.Write(buffer, 0, bytesRead);
        }

        try
        {
            return new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true)
                .GetString(payload.ToArray());
        }
        catch (DecoderFallbackException)
        {
            throw new SocException(
                400, "Ongeldige UTF-8-payload.");
        }
    }
}
