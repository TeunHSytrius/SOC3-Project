type SlaStatus = 'NotStarted' | 'OnTrack' | 'Warning' | 'Overdue' | 'Met' | 'Breached';

interface SlaMeasurement {
  startedAt: string | null;
  completedAt: string | null;
  deadline: string | null;
  policyDeadline?: string | null;
  remainingSeconds: number | null;
  status: SlaStatus;
}

export interface SlaIndicatorData {
  response: SlaMeasurement;
  resolution: SlaMeasurement;
}

const statusLabels: Record<SlaStatus, string> = {
  NotStarted: 'Nog niet gestart',
  OnTrack: 'Op schema',
  Warning: 'Deadline nadert',
  Overdue: 'Deadline verstreken',
  Met: 'Op tijd afgerond',
  Breached: 'Te laat afgerond',
};

export function slaStatusLabel(status: string) {
  return Object.hasOwn(statusLabels, status) ? statusLabels[status as SlaStatus] : status;
}

export function remainingTimeLabel(seconds: number | null) {
  if (seconds == null) return '—';
  if (seconds === 0) return '0 min';

  const minutes = Math.ceil(Math.abs(seconds) / 60);
  const hours = Math.floor(minutes / 60);
  const duration = hours === 0 ? `${minutes} min` : `${hours} uur ${minutes % 60} min`;
  return seconds < 0 ? `${duration} overschreden` : duration;
}

export function slaIndicatorSections(data: SlaIndicatorData) {
  return [
    { title: 'Reactie', completionLabel: 'Eerste behandeling', measurement: data.response },
    { title: 'Afhandeling', completionLabel: 'Afgesloten', measurement: data.resolution },
  ].map(({ title, completionLabel, measurement }) => ({
    title,
    completionLabel,
    ...measurement,
    statusLabel: slaStatusLabel(measurement.status),
    remainingLabel: remainingTimeLabel(measurement.remainingSeconds),
  }));
}
