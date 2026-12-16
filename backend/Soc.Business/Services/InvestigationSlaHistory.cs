using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities.Enums;

namespace Soc.Business.Services;

public static class InvestigationSlaHistory
{
    // The caller authorizes the scope and saves the snapshot with the closing changes.
    public static async Task<SlaAssessment> StageAsync(
        TenantDbContext db,
        Guid scopeId,
        Guid investigationId,
        SlaAssessment assessment,
        CancellationToken cancellationToken = default)
    {
        if (db.Schema != $"tenant_{assessment.Policy.TenantId:N}")
        {
            throw new ArgumentException("The SLA policy belongs to a different tenant.", nameof(assessment));
        }

        var investigation = await db.Investigations.SingleOrDefaultAsync(
            item => item.Id == investigationId && item.ScopeId == scopeId, cancellationToken)
            ?? throw new InvalidOperationException("The investigation was not found in the selected scope.");

        if (investigation.HistoricalSlaResultJson is { } saved)
        {
            return Deserialize(saved);
        }

        if (investigation.Status != InvestigationStatus.Completed ||
            investigation.CompletedAt is null ||
            investigation.CompletedAt != assessment.Resolution.CompletedAt)
        {
            throw new InvalidOperationException("The SLA result must use the investigation's closing timestamp.");
        }

        investigation.HistoricalSlaResultJson = JsonSerializer.Serialize(assessment);
        return assessment;
    }

    public static async Task<SlaAssessment?> ReadAsync(
        TenantDbContext db, Guid scopeId, Guid investigationId, CancellationToken cancellationToken = default)
    {
        var json = await db.Investigations
            .Where(item => item.Id == investigationId && item.ScopeId == scopeId)
            .Select(item => item.HistoricalSlaResultJson)
            .SingleOrDefaultAsync(cancellationToken);
        return json is null ? null : Deserialize(json);
    }

    internal static SlaAssessment Deserialize(string json) =>
        JsonSerializer.Deserialize<SlaAssessment>(json)
        ?? throw new InvalidOperationException("The historical SLA result is invalid.");
}
