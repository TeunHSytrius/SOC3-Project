import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import { canOpenPage, getNavigation } from '../src/app/navigation.ts';
import { roles } from '../src/types/domain.ts';
import type { Role, User } from '../src/types/soc.ts';

function fixture(role: string, requiresTwoFactorSetup = false): User {
  return {
    id: `user-${role}`,
    name: `Test ${role}`,
    email: 'test@soc.demo',
    role: role as Role,
    organizationIds: ['org-1'],
    isActive: true,
    twoFactorEnabled: !requiresTwoFactorSetup,
    requiresTwoFactorSetup,
    scopedRoles: role === 'SOC-teamleider' ? [{ tenantId: 'org-1', scopeId: 'scope-1', role }] : [],
    permissions: {
      managePlatform: role === 'Beheerder',
      canReadAudit: false,
      analyzeAlerts: ['Analist', 'Senior analist'].includes(role),
      workQueueScopes: workQueueRoles.includes(role as Role)
        ? [{ tenantId: 'org-1', scopeId: 'scope-1' }]
        : [],
    },
  };
}

const adminLinks = ['/customers', '/users', '/keys', '/audit', '/errors'];

// Bewust uitgeschreven en niet afgeleid van de navigatiefunctie, zodat een
// wijziging in het contract hier zichtbaar moet worden aangepast.
const expectedLinks: Record<Role, string[]> = {
  Beheerder: ['/', '/customers', '/users', '/keys', '/errors', '/account'],
  Analist: ['/', '/alerts', '/account'],
  'Senior analist': ['/', '/alerts', '/account'],
  Klant: ['/', '/account'],
  Accountmanager: ['/', '/account'],
  'Ticket Intake Officer': ['/', '/account'],
  'Security Coordinator': ['/', '/alerts', '/account'],
  'System Owner': ['/', '/alerts', '/account'],
  'SOC-teamleider': ['/', '/alerts', '/sla', '/account'],
};

const allPages = [
  'dashboard',
  'alerts',
  'sla',
  'customers',
  'users',
  'keys',
  'audit',
  'errors',
  'account',
];

const workQueueRoles: Role[] = [
  'Analist',
  'Senior analist',
  'Security Coordinator',
  'SOC-teamleider',
  'System Owner',
];

function hrefs(user: User): string[] {
  return getNavigation(user, 'org-1').map((item) => item.href);
}

function page(href: string): string {
  return href === '/' ? 'dashboard' : href.slice(1);
}

describe('rolgebonden navigatie', () => {
  test('aanvullende analistrechten gelden alleen binnen de gekozen klant', () => {
    const user = fixture('Accountmanager');
    user.permissions!.workQueueScopes = [{ tenantId: 'org-1', scopeId: 'scope-1' }];

    assert.deepEqual(
      getNavigation(user, 'org-1').map((item) => item.href),
      ['/', '/alerts', '/account'],
    );
    assert.equal(canOpenPage(user, 'alerts', 'org-2'), false);
    assert.equal(canOpenPage(user, 'alerts'), true);
    assert.equal(canOpenPage(user, 'users', 'org-1'), false);
    assert.equal(canOpenPage(user, 'alerts', 'org-1', 'scope-1'), true);

    user.requiresTwoFactorSetup = true;
    assert.deepEqual(
      getNavigation(user, 'org-1').map((item) => item.href),
      ['/account'],
    );
  });

  test('Alle klanten combineert werkvoorraadrechten zonder scopes te verwisselen', () => {
    const user = fixture('Klant');
    assert.equal(canOpenPage(user, 'alerts'), false);
    user.permissions!.workQueueScopes = [
      { tenantId: 'org-1', scopeId: 'scope-1' },
      { tenantId: 'org-2', scopeId: 'scope-2' },
    ];
    assert.deepEqual(
      getNavigation(user).map((item) => item.href),
      ['/', '/alerts', '/account'],
    );
    assert.equal(canOpenPage(user, 'alerts', 'org-2', 'scope-2'), true);
    assert.equal(canOpenPage(user, 'alerts', 'org-2', 'scope-1'), false);
    assert.equal(canOpenPage(user, 'alerts', 'org-3'), false);
    user.requiresTwoFactorSetup = true;
    assert.equal(canOpenPage(user, 'alerts'), false);
  });

  test('SLA-rapportage volgt de teamleiderstoewijzing per scope', () => {
    const user = fixture('Analist');
    user.scopedRoles = [{ tenantId: 'org-2', scopeId: 'scope-2', role: 'SOC-teamleider' }];
    assert.equal(canOpenPage(user, 'sla', 'org-2', 'scope-2'), true);
    assert.equal(canOpenPage(user, 'sla', 'org-1'), false);
    assert.equal(canOpenPage(user, 'sla', 'org-2', 'scope-1'), false);
    assert.equal(canOpenPage(user, 'alerts', 'org-2'), false);
  });

  test('ontbrekende rechten verlenen geen beheerrechten', () => {
    const user = fixture('Beheerder');
    delete user.permissions;
    assert.deepEqual(hrefs(user), ['/', '/account']);
  });

  test('audit en onderzoek vereisen aparte bevoegdheden en ingetrokken rechten verdwijnen', () => {
    const user = fixture('Beheerder');
    user.permissions!.canReadAudit = true;
    user.permissions!.workQueueScopes = [{ tenantId: 'org-1', scopeId: 'scope-1' }];
    assert.equal(canOpenPage(user, 'alerts', 'org-1', 'scope-1'), true);
    assert.equal(canOpenPage(user, 'alerts', 'org-1', 'scope-2'), false);
    const links = hrefs(user);
    assert.equal(new Set(links).size, links.length);
    assert.ok(links.includes('/audit') && links.includes('/alerts'));
    user.permissions!.canReadAudit = false;
    user.permissions!.workQueueScopes = [];
    assert.equal(canOpenPage(user, 'alerts', 'org-1', 'scope-1'), false);
    assert.equal(canOpenPage(user, 'audit'), false);
  });
  test('iedere rol uit de rollenlijst heeft een fixture', () => {
    assert.deepEqual([...roles].sort(), Object.keys(expectedLinks).sort());
  });

  for (const [role, links] of Object.entries(expectedLinks)) {
    test(`${role} ziet precies de verwachte links`, () => {
      assert.deepEqual(hrefs(fixture(role)), links);
    });

    test(`${role} kan alleen de pagina's uit het menu openen`, () => {
      const user = fixture(role);

      for (const candidate of allPages) {
        assert.equal(
          canOpenPage(user, candidate, 'org-1'),
          links.map(page).includes(candidate),
          `${role} -> ${candidate}`,
        );
      }
    });
  }

  test('beheerlinks ontbreken voor alle niet-beheerders', () => {
    for (const role of roles.filter((role) => role !== 'Beheerder')) {
      const visible = hrefs(fixture(role));

      for (const link of adminLinks) {
        assert.ok(!visible.includes(link), `${role} ziet ${link}`);
      }
    }
  });

  test('werkvoorraad alleen voor rollen die de werkvoorraad-API toelaat', () => {
    for (const role of roles) {
      assert.equal(
        canOpenPage(fixture(role), 'alerts', 'org-1'),
        workQueueRoles.includes(role as Role),
        role,
      );
    }
  });

  test('procesrollen zonder werkvoorraad krijgen alleen Dashboard en Account', () => {
    for (const role of ['Ticket Intake Officer']) {
      assert.deepEqual(
        getNavigation(fixture(role)).map((item) => item.label),
        ['Dashboard', 'Account'],
      );
    }
  });

  test('zonder ingestelde 2FA ziet iedere rol alleen Account', () => {
    for (const role of roles) {
      const user = fixture(role, true);

      assert.deepEqual(hrefs(user), ['/account'], role);
      assert.equal(canOpenPage(user, 'dashboard'), false, role);
      assert.equal(canOpenPage(user, 'alerts', 'org-1'), false, role);
      assert.equal(canOpenPage(user, 'keys'), false, role);
    }
  });

  test('een onbekende rol krijgt alleen Dashboard en Account', () => {
    const user = fixture('Systeembeheerder');

    assert.deepEqual(hrefs(user), ['/', '/account']);
    assert.equal(canOpenPage(user, 'users'), false);
  });

  test('onbekende pagina of geen gebruiker geeft geen toegang', () => {
    assert.equal(canOpenPage(fixture('Beheerder'), 'werkvoorraad'), false);
    assert.equal(canOpenPage(fixture('Beheerder'), 'toString'), false);
    assert.equal(canOpenPage(null, 'dashboard'), false);
  });

  test('alleen een beheerder kan API-sleutelbeheer openen', () => {
    for (const role of roles) {
      const user = fixture(role);

      assert.equal(canOpenPage(user, 'keys'), role === 'Beheerder', role);
      assert.equal(hrefs(user).includes('/keys'), role === 'Beheerder', role);
    }
  });

  test('API-sleutelbeheer vereist de bestaande 2FA-afscherming', () => {
    const user = fixture('Beheerder', true);

    assert.equal(canOpenPage(user, 'keys'), false);
    assert.ok(!hrefs(user).includes('/keys'));
  });

  test('API-sleutelbeheer volgt de platformtoewijzing bij een afwijkend rollabel', () => {
    const user = fixture('Accountmanager');
    user.permissions!.managePlatform = true;
    assert.equal(canOpenPage(user, 'keys'), true);

    user.role = 'Beheerder';
    user.permissions!.managePlatform = false;
    assert.equal(canOpenPage(user, 'keys'), false);
    assert.equal(hrefs(user).includes('/keys'), false);
  });

  test('een onbekende rol of ontbrekende gebruiker kan geen sleutels beheren', () => {
    assert.equal(canOpenPage(fixture('Onbekend'), 'keys'), false);
    assert.equal(canOpenPage(null, 'keys'), false);
  });
});
