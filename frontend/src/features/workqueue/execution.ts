// Contract of api/v1/workqueue/{organizationId}/{alertId}/execution; see docs/EXECUTION.md.

type Option = { id: string; name: string };

// Keep in sync with ExecutionRules.ActionTypes in the backend.
export const actionTypes: readonly Option[] = Object.freeze([
  { id: 'AccountBlocked', name: 'Account geblokkeerd' },
  { id: 'CredentialsReset', name: 'Inloggegevens gereset' },
  { id: 'PatchApplied', name: 'Patch geïnstalleerd' },
  { id: 'ConfigurationChanged', name: 'Configuratie aangepast' },
  { id: 'SystemIsolated', name: 'Systeem geïsoleerd' },
  { id: 'MalwareRemoved', name: 'Malware verwijderd' },
  { id: 'Other', name: 'Overige actie' },
]);

// US-15-AC04: a solution goes back when it is blocked or rejected.
export const returnReasons: readonly Option[] = Object.freeze([
  { id: 'Blocked', name: 'Blokkade' },
  { id: 'Rejected', name: 'Afwijzing' },
]);

export const MAX_ASSESSMENT_LENGTH = 2000;
export const MAX_ACTIONS_LENGTH = 4000;
export const MAX_TARGET_LENGTH = 500;
export const MAX_RESULT_LENGTH = 2000;
export const MAX_EVIDENCE_LENGTH = 1000;
export const MAX_EXPLANATION_LENGTH = 2000;

export interface ExecutionRecord {
  assessment: string;
  actionType: string;
  actions: string;
  target: string;
  performedAt: string;
  result: string;
  evidenceReference: string;
  performedById: string;
  performedBy: string;
  recordedAt: string;
}

export interface TicketExecution {
  alertId: string;
  ticketId: string;
  ticketStatus: string;
  records: ExecutionRecord[];
  /** True for the assigned System Owner while the ticket is under investigation. */
  canRecord: boolean;
  /** Analyst who validates the solution; only filled when canRecord is true. */
  analyst: string | null;
  coordinators: Option[];
  ticketRowVersion: string;
}

export interface ExecutionDraft {
  assessment: string;
  actionType: string;
  actions: string;
  target: string;
  /** Value of a datetime-local input, in the browser's local time. */
  performedAt: string;
  result: string;
  evidenceReference: string;
}

export interface ReturnDraft {
  reason: string;
  explanation: string;
  coordinatorId: string;
}

export const emptyExecution: ExecutionDraft = Object.freeze({
  assessment: '',
  actionType: '',
  actions: '',
  target: '',
  performedAt: '',
  result: '',
  evidenceReference: '',
});

export const emptyReturn: ReturnDraft = Object.freeze({
  reason: '',
  explanation: '',
  coordinatorId: '',
});

export function executionPath(organizationId: string, alertId: string): string {
  return `workqueue/${encodeURIComponent(organizationId)}/${encodeURIComponent(alertId)}/execution`;
}

// Execution starts once a System Owner was assigned (US-06); an open ticket has nothing to show yet.
export function showsExecution(detail: { ticket: { status: string } | null }): boolean {
  return detail.ticket != null && detail.ticket.status !== 'Open';
}

// Unknown values are shown as stored rather than hidden.
export function optionLabel(options: readonly Option[], value: string | null): string | null {
  return value ? (options.find((option) => option.id === value)?.name ?? value) : null;
}

// datetime-local has no zone; the browser reads it as local time and the API stores UTC.
export function toIsoTime(local: string): string | null {
  if (!local) return null;
  const time = new Date(local);
  return Number.isNaN(time.getTime()) ? null : time.toISOString();
}

// The backend repeats every check, including the time against the ticket; this only gives an earlier message.
export function executionError(draft: ExecutionDraft, now: Date = new Date()): string | null {
  if (!draft.assessment.trim()) return 'Vul de beoordeling in.';
  if (!actionTypes.some((option) => option.id === draft.actionType)) return 'Kies een type actie.';
  if (!draft.actions.trim()) return 'Vul de uitgevoerde acties in.';
  if (!draft.target.trim()) return 'Vul het doel van de actie in.';
  const performedAt = toIsoTime(draft.performedAt);
  if (!performedAt) return 'Vul het tijdstip van uitvoering in.';
  if (new Date(performedAt).getTime() > now.getTime())
    return 'Het tijdstip van uitvoering ligt in de toekomst.';
  if (!draft.result.trim()) return 'Vul het resultaat in.';
  if (!draft.evidenceReference.trim()) return 'Vul de bewijsreferentie in.';
  return null;
}

export function returnError(draft: ReturnDraft): string | null {
  if (!returnReasons.some((option) => option.id === draft.reason))
    return 'Kies blokkade of afwijzing.';
  if (!draft.coordinatorId) return 'Kies een coordinator.';
  if (!draft.explanation.trim()) return 'Vul de reden voor het terugsturen in.';
  return null;
}

// A changed ticket gives 409; the user must reload before trying again.
export function conflictMessage(status: number, message: string): string {
  return status === 409 ? `${message} Vernieuw de pagina om de actuele gegevens te zien.` : message;
}
