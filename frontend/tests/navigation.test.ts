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
  };
}

const adminLinks = ['/customers', '/users', '/keys', '/audit', '/errors'];

// Bewust uitgeschreven en niet afgeleid van roleNavigation,
// zodat wijzigingen in het contract zichtbaar blijven.
const expectedLinks: Record<Role, string[]> = {
  Beheerder: ['/', '/customers', '/users', '/keys', '/audit', '/errors', '/account'],
  Analist: ['/', '/alerts', '/account'],
  'Senior analist': ['/', '/alerts', '/account'],
  Klant: ['/', '/account'],
  Accountmanager: ['/', '/account'],
  'Ticket Intake Officer': ['/', '/intake', '/account'],
  'Security Coordinator': ['/', '/alerts', '/account'],
  'System Owner': ['/', '/account'],
  'SOC-teamleider': ['/', '/alerts', '/account'],
};

const allPages = [
  'dashboard',
  'alerts',
  'intake',
  'customers',
  'users',
  'keys',
  'audit',
  'errors',
  'account',
];

// Moet gelijk blijven aan WorkQueueService.ViewFor in de backend.
const workQueueRoles: Role[] = [
  'Analist',
  'Senior analist',
  'Security Coordinator',
  'SOC-teamleider',
];

function hrefs(user: User): string[] {
  return getNavigation(user).map((item) => item.href);
}

function page(href: string): string {
  return href === '/' ? 'dashboard' : href.slice(1);
}

describe('rolgebonden navigatie', () => {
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
          canOpenPage(user, candidate),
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
        canOpenPage(fixture(role), 'alerts'),
        workQueueRoles.includes(role as Role),
        role,
      );
    }
  });

  test('procesrollen krijgen uitsluitend hun beschikbare procespagina', () => {
    assert.deepEqual(
      getNavigation(fixture('System Owner')).map((item) => item.label),
      ['Dashboard', 'Account'],
    );

    assert.deepEqual(
      getNavigation(fixture('Ticket Intake Officer')).map((item) => item.label),
      ['Dashboard', 'Ticketintake', 'Account'],
    );

    for (const role of ['Security Coordinator', 'SOC-teamleider']) {
      assert.deepEqual(
        getNavigation(fixture(role)).map((item) => item.label),
        ['Dashboard', 'Werkvoorraad', 'Account'],
      );
    }
  });

  test('zonder ingestelde 2FA ziet iedere rol alleen Account', () => {
    for (const role of roles) {
      const user = fixture(role, true);

      assert.deepEqual(hrefs(user), ['/account'], role);
      assert.equal(canOpenPage(user, 'dashboard'), false, role);
      assert.equal(canOpenPage(user, 'alerts'), false, role);
      assert.equal(canOpenPage(user, 'intake'), false, role);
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

  test('een onbekende rol of ontbrekende gebruiker kan geen sleutels beheren', () => {
    assert.equal(canOpenPage(fixture('Onbekend'), 'keys'), false);
    assert.equal(canOpenPage(null, 'keys'), false);
  });

  test('US-37: alleen de Ticket Intake Officer kan intake openen', () => {
    for (const role of roles) {
      const user = fixture(role);
      const allowed = role === 'Ticket Intake Officer';

      assert.equal(canOpenPage(user, 'intake'), allowed, role);
      assert.equal(hrefs(user).includes('/intake'), allowed, role);
    }
  });

  test('US-37: intake vereist de bestaande 2FA-afscherming', () => {
    const user = fixture('Ticket Intake Officer', true);

    assert.equal(canOpenPage(user, 'intake'), false);
    assert.ok(!hrefs(user).includes('/intake'));
  });

  test('US-37: onbekende rollen en anonieme gebruikers hebben geen intake', () => {
    assert.equal(canOpenPage(fixture('Onbekend'), 'intake'), false);
    assert.equal(canOpenPage(null, 'intake'), false);
  });
});
