using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Business.Services;

public sealed class AlertIngestService(
    SocDbContext db,
    TenantDbFactory factory,
    TimeProvider timeProvider
    )
{
    public const int MaxPayloadSize = 256 * 1024;

    public async Task<AlertIngestResponse> ReceiveAsync(
        ApiKeyValidationResult context,
        string rawPayload,
        CancellationToken cancellationToken = default
        )
    {
        var receivedAt = timeProvider.GetUtcNow();

        using var document = ParsePayload(rawPayload);

        var payload = document.RootElement;

        ValidateContext(payload, context);

        var tenant = await db.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(
                tenant => tenant.Id == context.TenantId
                    && tenant.IsActive,
                cancellationToken)
            ?? throw new SocException(
                401, "Ongeldige API-sleutel.");

        var source = await db.Sources
            .AsNoTracking()
            .Where(source =>
                source.Id == context.SourceId
                && source.TenantId == context.TenantId
                && source.ScopeId == context.ScopeId
                && source.IsActive
                && db.Scopes.Any(scope =>
                    scope.Id == source.ScopeId
                    && scope.TenantId == source.TenantId))
            .Select(source => new
            {
                source.Id,
                source.Name
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new SocException(
                401, "Ongeldige API-sleutel.");

        await using var tenantDb = factory.Open(tenant);

        var alertId = Guid.NewGuid();

        var alert = new Alert
        {
            Id = alertId,
            Number = $"ALT-{alertId:N}",
            SourceIntegrationId = source.Id,
            ScopeId = context.ScopeId,
            Source = source.Name,
            Title = ReadString(payload, "title"),
            Description = ReadString(payload, "description"),
            RawPayload = rawPayload,
            Status = AlertStatus.New,
            CreatedAt = receivedAt
        };

        tenantDb.Alerts.Add(alert);

        // Voorlopig bestaande tenantaudit hergebruiken.
        // Definitieve auditintegratie volgt via US-48.
        SocService.LogTenant(
            tenantDb,
            context.ScopeId,
            $"api-source:{source.Id:D}",
            "Alert ontvangen",
            alert.Id.ToString());

        await tenantDb.SaveChangesAsync(cancellationToken);

        return new AlertIngestResponse(
            alert.Id,
            alert.CreatedAt);
    }

    private static JsonDocument ParsePayload(string rawPayload)
    {
        if (string.IsNullOrWhiteSpace(rawPayload))
        {
            throw new SocException(
                400, "De payload ontbreekt.");
        }

        if (Encoding.UTF8.GetByteCount(rawPayload) > MaxPayloadSize)
        {
            throw new SocException(
                413, "De payload is te groot.");
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(rawPayload);
        }
        catch (JsonException)
        {
            throw new SocException(
                400, "Ongeldige JSON-payload.");
        }

        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.EnumerateObject().Any())
        {
            document.Dispose();

            throw new SocException(
                400,
                "De payload moet een niet-leeg JSON-object zijn.");
        }

        return document;
    }

    private static void ValidateContext(
        JsonElement payload,
        ApiKeyValidationResult context)
    {
        foreach (var property in payload.EnumerateObject())
        {
            Guid? expectedId = property.Name.ToLowerInvariant() switch
            {
                "tenantid" => context.TenantId,
                "organizationid" => context.TenantId,
                "scopeid" => context.ScopeId,
                "sourceid" => context.SourceId,
                "sourceintegrationid" => context.SourceId,
                _ => null
            };

            if (expectedId is null)
            {
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.String
                || !Guid.TryParse(property.Value.GetString(), out var id)
                || id != expectedId.Value)
            {
                throw new SocException(
                    403,
                    "De aangeleverde context is niet toegestaan.");
            }
        }
    }

    private static string ReadString(
        JsonElement payload,
        string propertyName)
    {
        return payload.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
    }
}
