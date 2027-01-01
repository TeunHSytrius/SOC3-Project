using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed record IngestAlert(string Number, string Title, string Description, string RawPayload, string? ExternalEventId);

// US-01 owns the HTTP contract, payload validation and rate limits.
public sealed class AlertIngestAudit(IApiKeyValidator keys, SocService platform, TenantDbFactory factory)
{
    public const string Action = "Melding ontvangen";

    public async Task<Guid?> StoreAsync(string? apiKey, IngestAlert? input, CancellationToken cancellationToken = default)
    {
        var source = await keys.ValidateAsync(apiKey, cancellationToken);
        if (source is null)
        {
            await platform.LogOperationalOutcome(Action, "Denied", "Alert");
            return null;
        }

        var tenant = await platform.Tenant(source.TenantId);
        if (input is null)
        {
            await RecordOutcomeAsync(tenant, source, "Denied", cancellationToken);
            return null;
        }

        var alert = new Alert
        {
            ScopeId = source.ScopeId,
            SourceIntegrationId = source.SourceId,
            Source = source.SourceId.ToString(),
            Number = input.Number,
            Title = input.Title,
            Description = input.Description,
            RawPayload = input.RawPayload,
            ExternalEventId = input.ExternalEventId
        };
        try
        {
            await using var target = factory.Open(tenant);
            target.Alerts.Add(alert);
            LogTenant(target, source.ScopeId, source.SourceId.ToString(), Action, null, "Alert", alert.Id, "Source");
            await target.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await RecordOutcomeAsync(tenant, source, "Failed", cancellationToken);
            throw;
        }
        return alert.Id;
    }

    private async Task RecordOutcomeAsync(Tenant tenant, ApiKeyValidationResult source, string result, CancellationToken cancellationToken)
    {
        await using var target = factory.Open(tenant);
        LogTenant(target, source.ScopeId, source.SourceId.ToString(), Action, null, "Alert", actorType: "Source", result: result);
        await target.SaveChangesAsync(cancellationToken);
    }
}
