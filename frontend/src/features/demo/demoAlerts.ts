import type { Organization, User } from '../../types/soc';

export interface DemoAlert {
  id: string;
  number: string;
  organizationId: string;
  organizationName: string;
  title: string;
  description: string;
  source: string;
  priority: DemoAlertPriority;
  status: DemoAlertStatus;
  receivedAt: string;
  sourceIp: string;
}

// Ordered from highest to lowest; the priority sort relies on this order.
export const demoAlertPriorities = Object.freeze(['Kritiek', 'Hoog', 'Gemiddeld', 'Laag'] as const);
export type DemoAlertPriority = (typeof demoAlertPriorities)[number];

// Subset of the backend AlertStatus enum (Soc.Data): Nieuw = New,
// In beoordeling = UnderReview, Afgehandeld = Resolved.
export const demoAlertStatuses = Object.freeze(['Nieuw', 'In beoordeling', 'Afgehandeld'] as const);
export type DemoAlertStatus = (typeof demoAlertStatuses)[number];

// Fixed reference date keeps the demo reproducible; it is not the current date.
const demoReferenceDate = { year: 2026, monthIndex: 10, day: 25 };

// daysAgo/hour/minute spread the fictitious alerts over several days so the
// date filter and sort order have a visible effect.
const alertExamples = [
  {
    title: 'Verdachte VPN-aanmelding',
    description: 'Een fictieve aanmelding vanaf een onbekende locatie.',
    source: 'Microsoft Sentinel',
    priority: 'Hoog',
    status: 'Nieuw',
    sourceIp: '192.0.2.45',
    daysAgo: 0,
    hour: 9,
    minute: 12,
  },
  {
    title: 'Malware gedetecteerd',
    description: 'Een fictief endpoint heeft een verdacht bestand geblokkeerd.',
    source: 'Microsoft Defender',
    priority: 'Kritiek',
    status: 'Nieuw',
    sourceIp: '198.51.100.22',
    daysAgo: 1,
    hour: 14,
    minute: 3,
  },
  {
    title: 'Ongebruikelijk netwerkverkeer',
    description: 'Een fictieve afwijking in uitgaand netwerkverkeer.',
    source: 'Suricata',
    priority: 'Gemiddeld',
    status: 'In beoordeling',
    sourceIp: '203.0.113.18',
    daysAgo: 2,
    hour: 11,
    minute: 47,
  },
  {
    title: 'Herhaalde mislukte aanmeldingen',
    description: 'Een fictief serviceaccount heeft meerdere mislukte aanmeldingen.',
    source: 'Microsoft Sentinel',
    priority: 'Hoog',
    status: 'Nieuw',
    sourceIp: '192.0.2.10',
    daysAgo: 3,
    hour: 7,
    minute: 30,
  },
  {
    title: 'Geblokkeerde verbinding',
    description: 'Een fictieve firewall heeft een verbinding geweigerd.',
    source: 'Firewall',
    priority: 'Laag',
    status: 'Afgehandeld',
    sourceIp: '198.51.100.40',
    daysAgo: 5,
    hour: 16,
    minute: 20,
  },
  {
    title: 'Verdacht PowerShell-proces',
    description: 'Een fictief endpoint meldt ongebruikelijke scriptuitvoering.',
    source: 'Microsoft Defender',
    priority: 'Hoog',
    status: 'In beoordeling',
    sourceIp: '203.0.113.32',
    daysAgo: 6,
    hour: 10,
    minute: 5,
  },
  {
    title: 'Phishingmail gerapporteerd',
    description: 'Een fictieve medewerker heeft een verdachte e-mail gemeld.',
    source: 'Microsoft Defender',
    priority: 'Gemiddeld',
    status: 'Afgehandeld',
    sourceIp: '192.0.2.77',
    daysAgo: 8,
    hour: 13,
    minute: 41,
  },
  {
    title: 'Poortscan vanaf extern adres',
    description: 'Een fictieve scan op meerdere poorten van een publieke server.',
    source: 'Suricata',
    priority: 'Laag',
    status: 'Nieuw',
    sourceIp: '198.51.100.91',
    daysAgo: 10,
    hour: 22,
    minute: 15,
  },
] as const;

// Presentation fixtures only: no API request, database write or incident detection.
export function canViewDemoAlerts(user: User | null): boolean {
  if (!user || user.requiresTwoFactorSetup) {
    return false;
  }

  return ['Beheerder', 'Analist', 'Senior analist'].includes(user.role);
}

export function getDemoAlerts(
  organizations: Organization[],
  selectedOrganizationId: string,
): DemoAlert[] {
  const activeOrganizations = organizations.filter((organization) => organization.isActive);
  const alerts: DemoAlert[] = activeOrganizations.flatMap((organization, organizationIndex) =>
    alertExamples.map(({ daysAgo, hour, minute, ...example }, exampleIndex) => ({
      ...example,
      id: 'demo-' + organization.id + '-' + exampleIndex,
      number: 'DEMO-' + (1001 + organizationIndex * alertExamples.length + exampleIndex),
      organizationName: organization.name,
      organizationId: organization.id,
      // Shift each organization by a day so organizations do not share identical timestamps.
      receivedAt: new Date(
        Date.UTC(
          demoReferenceDate.year,
          demoReferenceDate.monthIndex,
          demoReferenceDate.day - daysAgo - (organizationIndex % 3),
          hour,
          minute,
        ),
      ).toISOString(),
    })),
  );

  return alerts.filter(
    (alert) => !selectedOrganizationId || alert.organizationId === selectedOrganizationId,
  );
}
