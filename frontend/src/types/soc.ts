export type Role =
  | 'Analist'
  | 'Senior analist'
  | 'Beheerder'
  | 'Klant'
  | 'Accountmanager'
  | 'Ticket Intake Officer'
  | 'Security Coordinator'
  | 'System Owner'
  | 'SOC-teamleider';
export interface User {
  id: string;
  name: string;
  email: string;
  role: Role;
  organizationIds: string[];
  isActive: boolean;
  twoFactorEnabled: boolean;
  requiresTwoFactorSetup: boolean;
}
export interface Organization {
  id: string;
  name: string;
  isActive: boolean;
  createdAt: string;
  deactivatedAt: string | null;
}
export interface AuditRow {
  id: string;
  createdAt: string;
  actor: string;
  actorType?: string | null;
  action: string;
  organizationId: string | null;
  target: string | null;
  scopeId?: string | null;
  result?: string | null;
}
export interface AuditPageResponse {
  items: AuditRow[];
  page: number;
  pageSize: number;
  total: number;
  pageCount: number;
}
export interface ApiErrorEntry {
  at: string;
  status: number;
  method: string;
  route: string;
  reason: string;
  traceId: string;
  exceptionType: string | null;
}
export interface State {
  user: User | null;
  loading: boolean;
  page: string;
  orgs: Organization[];
  users: User[];
  audit: AuditRow[];
  errors: ApiErrorEntry[];
  org: string;
  search: string;
  selected: string | null;
  modal: string | null;
  error: string;
  notice: string;
  busy: boolean;
}
