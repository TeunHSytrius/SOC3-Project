using Soc.Business.Services;

namespace Soc.Business.DTOs;

public sealed record SlaIndicatorDto(SlaIndicatorMeasurementDto Response, SlaIndicatorMeasurementDto Resolution)
{
    public static SlaIndicatorDto FromAssessment(SlaAssessment assessment) =>
        new(SlaIndicatorMeasurementDto.FromMeasurement(assessment.Response),
            SlaIndicatorMeasurementDto.FromMeasurement(assessment.Resolution));
}

public sealed record SlaIndicatorMeasurementDto(
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? Deadline,
    double? RemainingSeconds,
    SlaMeasurementStatus Status,
    DateTimeOffset? PolicyDeadline = null)
{
    internal static SlaIndicatorMeasurementDto FromMeasurement(SlaMeasurement measurement) =>
        new(measurement.StartedAt, measurement.CompletedAt, measurement.Deadline,
            measurement.Remaining?.TotalSeconds, measurement.Status, measurement.PolicyDeadline);
}
