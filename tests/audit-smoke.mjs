import assert from "node:assert/strict";
import { createHmac } from "node:crypto";

async function auditItems(admin) {
  const first = await admin.ok("audit?page=1&pageSize=100&sort=oldest");
  const items = [...first.items];
  for (let page = 2; page <= first.pageCount; page += 1) {
    const response = await admin.ok(
      `audit?page=${page}&pageSize=100&sort=oldest`,
    );
    items.push(...response.items);
  }
  return items;
}

async function assertAuditAction(
  admin,
  actorId,
  action,
  target,
  expectedTenantIds,
) {
  const audit = await auditItems(admin);

  const records = audit.filter(
    (entry) => entry.action === action && entry.target === target,
  );

  assert.equal(
    records.length,
    expectedTenantIds.length,
    `Incorrect audit count: ${action}`,
  );

  const actualTenantIds = records.map((entry) => entry.organizationId).sort();

  assert.deepEqual(
    actualTenantIds,
    [...expectedTenantIds].sort(),
    `Incorrect tenant context: ${action}`,
  );

  for (const entry of records) {
    assert.equal(entry.actor, actorId);
    assert(entry.id);
    assert(Number.isFinite(Date.parse(entry.createdAt)));
  }
}

export async function auditSnapshot(admin, targetIds) {
  const audit = await auditItems(admin);

  const records = audit.filter((entry) => targetIds.includes(entry.target));

  assert(records.length > 0, "Audit snapshot must not be empty");

  return records;
}

export async function assertAuditPreserved(admin, previousRecords) {
  const currentRecords = await auditItems(admin);

  const recordsById = new Map(
    currentRecords.map((record) => [record.id, record]),
  );

  for (const previousRecord of previousRecords) {
    assert.deepEqual(
      recordsById.get(previousRecord.id),
      previousRecord,
      `Historical audit changed: ${previousRecord.id}`,
    );
  }
}

export async function verifyAccessChanges(admin, user, north, delta) {
  const changed = await admin.post(`users/${user.id}/access`, {
    role: "Klant",
    organizationIds: [delta.id],
  });

  assert.deepEqual(changed.organizationIds, [delta.id]);

  const restored = await admin.post(`users/${user.id}/access`, {
    role: "Klant",
    organizationIds: [north.id],
  });

  assert.deepEqual(restored.organizationIds, [north.id]);

  const actor = await admin.ok("auth/me");

  await assertAuditAction(
    admin,
    actor.id,
    "Gebruikersrechten gewijzigd",
    user.id,
    [north.id, delta.id, north.id, delta.id],
  );
}

export async function verifyOrganizationTransitions(admin, organization) {
  await admin.post(`organizations/${organization.id}/activate`);

  assert.equal(
    (await admin.ok(`organizations/${organization.id}`)).isActive,
    true,
  );

  await admin.post(`organizations/${organization.id}/deactivate`);

  assert.equal(
    (await admin.ok(`organizations/${organization.id}`)).isActive,
    false,
  );
}

function decodeBase32(secret) {
  const alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
  const bytes = [];

  let value = 0;
  let bits = 0;

  const normalized = secret.replace(/\s|=/g, "").toUpperCase();

  for (const character of normalized) {
    const index = alphabet.indexOf(character);

    assert(index >= 0, "Invalid Base32 character");

    value = (value << 5) | index;
    bits += 5;

    if (bits >= 8) {
      bytes.push((value >>> (bits - 8)) & 255);
      bits -= 8;
    }
  }

  return Buffer.from(bytes);
}

function generateTotp(secret) {
  const counter = Buffer.alloc(8);

  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30000)));

  const hash = createHmac("sha1", decodeBase32(secret))
    .update(counter)
    .digest();

  const offset = hash[hash.length - 1] & 15;

  const code = (hash.readUInt32BE(offset) & 0x7fffffff) % 1000000;

  return String(code).padStart(6, "0");
}

function assertNoSecrets(audit, secrets) {
  const serialized = JSON.stringify(audit);

  for (const secret of secrets) {
    assert(
      typeof secret === "string" && secret.length > 0,
      "Test secret must not be empty",
    );

    assert(
      !serialized.includes(secret),
      "Sensitive information found in platform audit",
    );
  }
}

export async function verifyTwoFactorAudit(admin, client, user) {
  const setup = await client.post("auth/2fa/setup");

  assert(setup.secret);
  assert(setup.manualEntryKey);
  assert(setup.otpAuthUri);

  const enabled = await client.post("auth/2fa/enable", {
    code: generateTotp(setup.secret),
  });

  assert(Array.isArray(enabled.recoveryCodes));
  assert(enabled.recoveryCodes.length > 0);

  const currentUser = await client.ok("auth/me");

  assert.equal(currentUser.id, user.id);
  assert.equal(currentUser.twoFactorEnabled, true);

  const audit = await auditItems(admin);

  const entries = audit.filter(
    (entry) => entry.actor === user.id && entry.action === "2FA geactiveerd",
  );

  assert.equal(entries.length, 1);
  assert.equal(entries[0].organizationId, null);
  assert.equal(entries[0].target, null);

  assertNoSecrets(audit, [
    setup.secret,
    setup.manualEntryKey,
    setup.otpAuthUri,
    ...enabled.recoveryCodes,
  ]);

  console.log("PASS: 2FA audit without sensitive information.");
}

export async function verifyAuditAuthorization(
  admin,
  analyst,
  customer,
  guest,
) {
  assert.equal((await admin.request("audit")).status, 200);
  assert.equal((await analyst.request("audit")).status, 403);
  assert.equal((await customer.request("audit")).status, 403);
  assert.equal((await guest.request("audit")).status, 401);

  const before = await auditItems(admin);

  assert(before.length > 0);

  const auditId = before[0].id;

  for (const client of [admin, analyst, customer]) {
    const csrf = await client.ok("auth/csrf");

    for (const path of ["audit", `audit/${auditId}`]) {
      for (const method of ["POST", "PUT", "PATCH", "DELETE"]) {
        const response = await client.request(path, {
          method,
          headers: {
            "X-CSRF-TOKEN": csrf.token,
          },
          body: {
            actor: "spoofed",
            action: "fake",
            target: "fake",
          },
        });

        assert(
          [404, 405].includes(response.status),
          `Unexpected audit mutation route: ${method} ${path}, status ${response.status}`,
        );
      }
    }
  }

  const after = await auditItems(admin);

  const sortById = (left, right) => left.id.localeCompare(right.id);
  const mutationRecords = (records) =>
    records.filter((record) => record.action !== "Auditlog geraadpleegd");

  assert.deepEqual(
    [...mutationRecords(after)].sort(sortById),
    [...mutationRecords(before)].sort(sortById),
    "Forbidden API requests modified platform audit",
  );

  console.log("PASS: audit authorization and append-only API.");
}

export async function verifyManagementAudit({
  admin,
  created,
  removable,
  temporaryOrg,
  north,
  delta,
  unique,
}) {
  const actor = await admin.ok("auth/me");

  const expectations = [
    ["Gebruiker aangemaakt", created.id, [north.id]],
    [
      "Gebruikersrechten gewijzigd",
      created.id,
      [north.id, delta.id, north.id, delta.id],
    ],
    [
      "Gebruikersaccount gewijzigd",
      created.id,
      [north.id, delta.id, delta.id, delta.id, delta.id],
    ],
    ["Gebruikerswachtwoord gereset", created.id, [north.id, delta.id]],
    ["Gebruiker geactiveerd", created.id, [delta.id]],
    ["Gebruiker gedeactiveerd", created.id, [delta.id, delta.id]],
    ["Gebruiker aangemaakt", removable.id, [temporaryOrg.id]],
    ["Gebruiker verwijderd", removable.id, [temporaryOrg.id]],
    ["Klant aangemaakt", temporaryOrg.id, [temporaryOrg.id]],
    ["Klantinstellingen gewijzigd", temporaryOrg.id, [temporaryOrg.id]],
    ["Klant geactiveerd", temporaryOrg.id, [temporaryOrg.id]],
    [
      "Klant gedeactiveerd",
      temporaryOrg.id,
      [temporaryOrg.id, temporaryOrg.id],
    ],
  ];

  for (const [action, target, tenants] of expectations) {
    await assertAuditAction(admin, actor.id, action, target, tenants);
  }

  const unassigned = await admin.post("users", {
    name: "Audit account without tenant",
    email: `audit-unassigned-${unique}@soc.demo`,
    password: "AuditUnassigned2026!",
    role: "Accountmanager",
    organizationIds: [],
  });

  await assertAuditAction(
    admin,
    actor.id,
    "Gebruiker aangemaakt",
    unassigned.id,
    [null],
  );

  await admin.post(`users/${unassigned.id}/remove`);

  await assertAuditAction(
    admin,
    actor.id,
    "Gebruiker verwijderd",
    unassigned.id,
    [null],
  );

  assertNoSecrets(await auditItems(admin), [
    "TestAccount2026!",
    "NewAccount2026!",
    "AuditUnassigned2026!",
    "otpauth://",
  ]);

  console.log("PASS: exact management audit coverage and tenant isolation.");
}
