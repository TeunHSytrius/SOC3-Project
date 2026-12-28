import assert from 'node:assert/strict';
import { describe, test } from 'node:test';

import {
  organizationFormDefaults,
  organizationFormPayload,
  userFormDefaults,
  userFormPayload,
} from '../src/features/admin/adminDialogModel.ts';
import type { Organization, User } from '../src/types/soc.ts';

const existingOrganization: Organization = {
  id: 'tenant-1',
  name: 'Bestaande organisatie',
  isActive: false,
  createdAt: '2026-04-10T12:00:00Z',
  deactivatedAt: '2026-04-12T12:00:00Z',
};

const existingUser: User = {
  id: 'user-1',
  name: 'Bestaande gebruiker',
  email: 'existing@example.test',
  role: 'Security Coordinator',
  organizationIds: ['tenant-1', 'tenant-2'],
  isActive: false,
  twoFactorEnabled: true,
  requiresTwoFactorSetup: false,
};

describe('admin user form model', () => {
  test('initializes an organization form with existing data or a blank create value', () => {
    assert.deepEqual(organizationFormDefaults(existingOrganization), {
      name: 'Bestaande organisatie',
    });
    assert.deepEqual(organizationFormDefaults(), { name: '' });
  });

  test('submits the organization name through the shared management payload', () => {
    assert.deepEqual(organizationFormPayload({ name: 'Nieuwe organisatie' }), {
      name: 'Nieuwe organisatie',
    });
  });

  test('initializes an edit form from stored user and organization values', () => {
    assert.deepEqual(userFormDefaults(existingUser), {
      name: 'Bestaande gebruiker',
      email: 'existing@example.test',
      role: 'Security Coordinator',
      isActive: false,
      organizationIds: ['tenant-1', 'tenant-2'],
    });
  });

  test('provides safe defaults for a new user without adding platform rights', () => {
    assert.deepEqual(userFormDefaults(), {
      name: '',
      email: '',
      role: 'Analist',
      isActive: true,
      organizationIds: [],
    });
  });

  test('builds an edit payload with all selected existing organizations and explicit status', () => {
    assert.deepEqual(
      userFormPayload(
        {
          name: 'Bijgewerkte gebruiker',
          email: 'existing@example.test',
          password: '',
          role: 'Security Coordinator',
          isActive: 'false',
          org_tenant_1: 'on',
          org_tenant_2: 'on',
        },
        true,
      ),
      {
        name: 'Bijgewerkte gebruiker',
        email: 'existing@example.test',
        password: '',
        role: 'Security Coordinator',
        organizationIds: ['tenant_1', 'tenant_2'],
        isActive: false,
      },
    );
  });

  test('does not send an active-status or an unselected organization on create', () => {
    assert.deepEqual(
      userFormPayload(
        {
          name: 'Nieuwe gebruiker',
          email: 'new@example.test',
          password: 'TestPass2026!',
          role: 'Klant',
          org_tenant_3: 'on',
        },
        false,
      ),
      {
        name: 'Nieuwe gebruiker',
        email: 'new@example.test',
        password: 'TestPass2026!',
        role: 'Klant',
        organizationIds: ['tenant_3'],
      },
    );
  });
});
