import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  availableScopedRoles,
  selectedScopeRoles,
  setScopeRole,
} from '../src/features/shared/scopedRoleSelection.ts';

const first = { tenantId: 'a', tenantName: 'Klant A', scopeId: 'a1', scopeName: 'Scope A1' };
const second = { tenantId: 'b', tenantName: 'Klant B', scopeId: 'b1', scopeName: 'Scope B1' };

test('wijzigt rollen per scope en behoudt rollen in andere scopes', () => {
  const firstGrant = setScopeRole([], first, 'Analist', true);
  const secondGrant = setScopeRole(firstGrant, second, 'Analist', true);
  const combined = setScopeRole(secondGrant, first, 'System Owner', true);

  assert.deepEqual(selectedScopeRoles(combined, first), ['Analist', 'System Owner']);
  assert.deepEqual(selectedScopeRoles(combined, second), ['Analist']);
  assert.equal(setScopeRole(combined, first, 'System Owner', true).length, 3);
  assert.equal(setScopeRole(combined, first, 'Beheerder', true), combined);
  assert.ok(!availableScopedRoles().includes('Beheerder'));
  const removed = setScopeRole(combined, first, 'Analist', false);
  assert.deepEqual(selectedScopeRoles(removed, first), ['System Owner']);
  assert.deepEqual(selectedScopeRoles(removed, second), ['Analist']);
});
