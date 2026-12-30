// Contract of api/v1/workqueue/{organizationId}/{alertId}/classification; see docs/CLASSIFICATION.md.

type Option = { id: string; name: string };

// Outcomes follow FO §4.1 and TO §4.2.
export const outcomes: readonly Option[] = Object.freeze([
  { id: 'FalsePositive', name: 'False positive' },
  { id: 'ExpectedActivity', name: 'Verwacht gedrag' },
  { id: 'Investigate', name: 'Nader onderzoek' },
  { id: 'ConfirmedIncident', name: 'Bevestigd incident' },
]);

// Category, severity and impact are a proposal; keep in sync with ClassificationRules.cs.
export const categories: readonly Option[] = Object.freeze([
  { id: 'Malware', name: 'Malware' },
  { id: 'Phishing', name: 'Phishing' },
  { id: 'UnauthorizedAccess', name: 'Ongeautoriseerde toegang' },
  { id: 'DataLeak', name: 'Datalek' },
  { id: 'NetworkAttack', name: 'Netwerkaanval' },
  { id: 'Vulnerability', name: 'Kwetsbaarheid' },
  { id: 'PolicyViolation', name: 'Schending van beleid' },
  { id: 'Other', name: 'Overig' },
]);

export const severities: readonly Option[] = Object.freeze([
  { id: 'Low', name: 'Laag' },
  { id: 'Medium', name: 'Gemiddeld' },
  { id: 'High', name: 'Hoog' },
  { id: 'Critical', name: 'Kritiek' },
]);

export const impacts: readonly Option[] = Object.freeze([
  { id: 'None', name: 'Geen' },
  { id: 'Limited', name: 'Beperkt' },
  { id: 'Significant', name: 'Aanzienlijk' },
  { id: 'Severe', name: 'Ernstig' },
]);

export const MAX_FINDINGS_LENGTH = 4000;
export const MAX_REASON_LENGTH = 2000;

export interface AlertClassification {
  alertId: string;
  ticketId: string | null;
  outcome: string | null;
  category: string | null;
  severity: string | null;
  impact: string | null;
  findings: string | null;
  reason: string | null;
  /** Null until all required fields were stored. */
  classifiedAt: string | null;
  classifiedBy: string | null;
  canClassify: boolean;
  canHandover: boolean;
  coordinators: Option[];
  alertRowVersion: string;
  ticketRowVersion: string | null;
}

export interface ClassificationDraft {
  outcome: string;
  category: string;
  severity: string;
  impact: string;
  findings: string;
  reason: string;
}

export function classificationPath(organizationId: string, alertId: string): string {
  return `workqueue/${encodeURIComponent(organizationId)}/${encodeURIComponent(alertId)}/classification`;
}

// Classification starts after the intake linked a ticket (US-37, US-07-AC01). The restricted detail
// of a System Owner (US-06) never shows the analyst's findings and reasons; the API refuses them too.
export function showsClassification(detail: { restricted?: boolean; ticket: unknown }): boolean {
  return !detail.restricted && detail.ticket != null;
}

// Unknown values are shown as stored rather than hidden.
export function optionLabel(options: readonly Option[], value: string | null): string | null {
  return value ? (options.find((option) => option.id === value)?.name ?? value) : null;
}

export function toDraft(current: AlertClassification): ClassificationDraft {
  const known = (options: readonly Option[], value: string | null) =>
    options.some((option) => option.id === value) ? value! : '';

  return {
    outcome: known(outcomes, current.outcome),
    category: known(categories, current.category),
    severity: known(severities, current.severity),
    impact: known(impacts, current.impact),
    findings: current.findings ?? '',
    reason: current.reason ?? '',
  };
}

// The backend repeats every check; this only gives an earlier message.
export function draftError(draft: ClassificationDraft): string | null {
  if (!draft.outcome) return 'Kies een uitkomst.';
  if (!draft.category) return 'Kies een categorie.';
  if (!draft.severity) return 'Kies een ernst.';
  if (!draft.impact) return 'Kies een impact.';
  if (!draft.findings.trim()) return 'Vul de bevindingen in.';
  if (!draft.reason.trim()) return 'Vul de toelichting in.';
  return null;
}
