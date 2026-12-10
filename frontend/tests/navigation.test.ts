import assert from 'node:assert/strict';
import { describe, test } from 'node:test';

import { canOpenPage, getNavigation } from '../src/app/navigation.ts';

import { canViewDemoAlerts } from '../src/features/demo/demoAlerts.ts';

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
// zodat een wijziging in het contract zichtbaar blijft.
const expectedLinks: Record<Role, string[]> = {
  Beheerder: ['/', '/alerts', '/customers', '/users', '/keys', '/audit', '/errors', '/account'],
  Analist: ['/', '/alerts', '/account'],
  'Senior analist': ['/', '/alerts', '/account'],
  Klant: ['/', '/account'],
  Accountmanager: ['/', '/account'],
  'Ticket Intake Officer': ['/', '/account'],
  'Security Coordinator': ['/', '/account'],
  'System Owner': ['/', '/account'],
  'SOC-teamleider': ['/', '/account'],
};

const newProcessRoles: Role[] = [
  'Ticket Intake Officer',
  'Security Coordinator',
  'System Owner',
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

      const allPages = Object.values(expectedLinks.Beheerder).map(page);

      for (const candidate of allPages) {
        assert.equal(
          canOpenPage(user, candidate),
          links.map(page).includes(candidate),
          `${role} -> ${candidate}`,
        );
      }
    });

    test(`${role}: alerts-demo volgt de navigatie`, () => {
      assert.equal(canViewDemoAlerts(fixture(role)), links.includes('/alerts'));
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

  test('nieuwe procesrollen krijgen alleen Dashboard en Account', () => {
    for (const role of newProcessRoles) {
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

      assert.equal(canViewDemoAlerts(user), false, role);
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
});
