import assert from "node:assert/strict";
import { createHash, randomUUID } from "node:crypto";

import {
  auditSnapshot,
  assertAuditPreserved,
  verifyAccessChanges,
  verifyOrganizationTransitions,
  verifyTwoFactorAudit,
  verifyAuditAuthorization,
  verifyManagementAudit,
} from "./audit-smoke.mjs";

const base = process.env.SOC_URL || "http://localhost:8081";

class Client {
  cookies = new Map();

  async request(
    path,
    { method = "GET", body, headers = {}, csrf = true } = {},
  ) {
    // Muterende verzoeken vereisen een CSRF-token dat bij de sessie hoort.
    if (csrf && ["POST", "PATCH"].includes(method) && path !== "auth/csrf") {
      const csrfResponse = await this.request("auth/csrf");
      headers = { ...headers, "X-CSRF-TOKEN": csrfResponse.data.token };
    }

    const response = await fetch(`${base}/api/v1/${path}`, {
      method,
      headers: {
        ...headers,
        ...(body === undefined ? {} : { "Content-Type": "application/json" }),
        Cookie: [...this.cookies].map(([k, v]) => `${k}=${v}`).join("; "),
      },
      body: body === undefined ? undefined : JSON.stringify(body),
    });

    for (const cookie of response.headers.getSetCookie()) {
      const [pair] = cookie.split(";");
      const eq = pair.indexOf("=");
      const key = pair.slice(0, eq);

      if (/max-age=0/i.test(cookie) || !pair.slice(eq + 1))
        this.cookies.delete(key);
      else this.cookies.set(key, pair.slice(eq + 1));
    }

    const raw = await response.text();
    let data = null;

    try {
      data = JSON.parse(raw);
    } catch {
      // Een proxy kan een foutmelding teruggeven die geen JSON bevat.
    }

    return {
      status: response.status,
      data,
      cacheControl: response.headers.get("cache-control"),
      location: response.headers.get("location"),
      diagnostic: data === null ? raw.slice(0, 500) : undefined,
    };
  }

  async ok(path, opts = {}) {
    const { status, data, diagnostic } = await this.request(path, opts);

    assert(
      status >= 200 && status < 300,
      `${path}: ${status} ${diagnostic ?? JSON.stringify(data)}`,
    );

    assert(data !== null, `${path}: JSON verwacht`);

    return data;
  }

  post(path, body = {}) {
    return this.ok(path, { method: "POST", body });
  }

  login(role) {
    return this.post("auth/login", {
      username: `${role}@soc.demo`,
      password: "Demo2026!",
    });
  }
}

const guest = new Client();
await guest.ok("health");

const denied = await guest.request("users");
assert.equal(denied.status, 401);

assert(
  denied.data.message && denied.data.traceId,
  "401 must explain failure and include trace ID",
);

const admin = new Client();
await admin.login("beheerder");

const orgs = await admin.ok("organizations");
assert(orgs.length >= 3);

const errors = await admin.ok("errors");

assert(
  errors.some((e) => e.traceId === denied.data.traceId && e.status === 401),
);

assert(errors.every((e) => !("body" in e) && !("headers" in e)));

// De demoaccounts moeten beschikbaar blijven,
// ook wanneer hun profiel is gewijzigd.
const teamUsers = await admin.ok("users");

for (const email of [
  "teun@soc.demo",
  "dominique@soc.demo",
  "sergio@soc.demo",
  "hamza@soc.demo",
  "ruben@soc.demo",
  "thijs@soc.demo",
]) {
  assert(
    teamUsers.some((u) => u.email === email),
    `Demoaccount ontbreekt: ${email}`,
  );
}

assert(
  !teamUsers.some((u) => u.email === "riza@soc.demo" && u.isActive),
  "Voormalig groepsaccount mag niet actief zijn",
);

const north = orgs.find((o) => o.name === "Northstar Finance");
const delta = orgs.find((o) => o.name === "Delta Logistics");

assert(north && delta);

const analyst = new Client();
await analyst.login("analist");

assert.equal((await analyst.request("errors")).status, 403);

// Een afwijkende gebruikersidentiteit mag geen toegang krijgen
// via een bestaande sessie.
assert.equal(
  (
    await analyst.request("auth/me", {
      headers: {
        "X-SOC-User": "00000000-0000-0000-0000-000000000000",
      },
    })
  ).status,
  401,
  "Wrong tab identity must not use the shared cookie",
);

const customer = new Client();
await customer.login("klant");

assert.equal((await customer.request("users")).status, 403);

assert.equal((await customer.request("organizations/" + delta.id)).status, 404);

// Gebruik aparte testaccounts om de bestaande demoaccounts
// niet te wijzigen.
//
// Dezelfde run-ID wordt gebruikt door tests/audit.sql.
const unique = process.env.SOC_AUDIT_RUN_ID || String(Date.now());

assert(/^[0-9-]{1,64}$/.test(unique), "Invalid audit test run ID");

console.log(`Audit test run: ${unique}`);

const created = await admin.post("users", {
  name: "Accounttest",
  email: `accounttest-${unique}@soc.demo`,
  password: " TestAccount2026! ",
  role: "Klant",
  organizationIds: [north.id],
});

const createdClient = new Client();

await createdClient.post("auth/login", {
  username: `accounttest-${unique}@soc.demo`,
  password: " TestAccount2026! ",
});

assert.equal((await createdClient.ok("auth/me")).id, created.id);

// US-48A: controleer auditregistratie voor gewijzigde klanttoegang.
await verifyAccessChanges(admin, created, north, delta);

const update = {
  name: "Accounttest gewijzigd",
  email: `accounttest-edit-${unique}@soc.demo`,
  role: "Accountmanager",
  organizationIds: [delta.id],
  isActive: true,
};

assert.equal(
  (
    await customer.request(`users/${created.id}`, {
      method: "PATCH",
      body: update,
    })
  ).status,
  403,
);

const edited = await admin.ok(`users/${created.id}`, {
  method: "PATCH",
  body: {
    ...update,
    password: " NewAccount2026! ",
  },
});

assert.equal(edited.name, update.name);
assert.equal(edited.email, update.email);
assert.equal(edited.role, "Accountmanager");
assert.deepEqual(edited.organizationIds, [delta.id]);
assert.equal(edited.isActive, true);

const editedClient = new Client();

assert.equal(
  (
    await editedClient.request("auth/login", {
      method: "POST",
      body: {
        username: update.email,
        password: "TestAccount2026!",
      },
    })
  ).status,
  401,
);

await editedClient.post("auth/login", {
  username: update.email,
  password: " NewAccount2026! ",
});

assert.equal((await editedClient.ok("organizations"))[0].id, delta.id);

// Gebruik een bestaande scope van een andere klant
// voor de negatieve API-sleuteltest.
const deltaAccess = await editedClient.ok("me/access");

const deltaScope = deltaAccess.workspaces.find(
  (workspace) => workspace.workspaceId === delta.id,
);

assert(deltaScope, "Delta Logistics scope ontbreekt");

// US-48A: bewaar auditrecords voordat de gebruiker wordt gedeactiveerd.
const beforeUserDeactivation = await auditSnapshot(admin, [created.id]);

await admin.ok(`users/${created.id}`, {
  method: "PATCH",
  body: {
    ...update,
    isActive: false,
  },
});

assert.equal((await editedClient.request("auth/me")).status, 401);

const inactiveClient = new Client();

assert.equal(
  (
    await inactiveClient.request("auth/login", {
      method: "POST",
      body: {
        username: update.email,
        password: " NewAccount2026! ",
      },
    })
  ).status,
  401,
);

await admin.ok(`users/${created.id}`, {
  method: "PATCH",
  body: update,
});

await inactiveClient.post("auth/login", {
  username: update.email,
  password: " NewAccount2026! ",
});

await admin.ok(`users/${created.id}`, {
  method: "PATCH",
  body: {
    ...update,
    isActive: false,
  },
});

assert(
  (await admin.ok("audit")).some(
    (entry) =>
      entry.action === "Gebruikersaccount gewijzigd" &&
      entry.target === created.id,
  ),
);

// Een naamswijziging mag de identiteit van een klant niet veranderen.
const temporaryOrg = await admin.post("organizations", {
  name: "Tijdelijke klant " + unique,
});

const renamed = await admin.ok(`organizations/${temporaryOrg.id}`, {
  method: "PATCH",
  body: {
    name: "Hernoemde klant " + unique,
  },
});

assert.equal(renamed.id, temporaryOrg.id);
assert.equal(renamed.name, "Hernoemde klant " + unique);

const removable = await admin.post("users", {
  name: "Verwijdertest",
  email: "remove-" + unique + "@soc.demo",
  password: "TestAccount2026!",
  role: "Klant",
  organizationIds: [temporaryOrg.id],
});

const removedSession = new Client();

await removedSession.post("auth/login", {
  username: removable.email,
  password: "TestAccount2026!",
});

// Haal de scope op voordat de klant wordt gedeactiveerd.
// Daarna gebruiken we deze koppeling om sleutelregistratie
// voor een inactieve klant te testen.
const temporaryAccess = await removedSession.ok("me/access");

const temporaryScope = temporaryAccess.workspaces.find(
  (workspace) => workspace.workspaceId === temporaryOrg.id,
);

assert(temporaryScope, "Scope van tijdelijke klant ontbreekt");

// US-48A: controleer dat 2FA-geheimen en herstelcodes
// niet in de platformaudit terechtkomen.
await verifyTwoFactorAudit(admin, removedSession, removable);

// Bewaar de historische auditrecords voordat
// de klant wordt gedeactiveerd en de gebruiker verwijderd.
const beforeOrganizationDeactivation = await auditSnapshot(admin, [
  temporaryOrg.id,
  removable.id,
]);

await admin.post(`organizations/${temporaryOrg.id}/deactivate`);

assert.equal(
  (await admin.ok(`organizations/${temporaryOrg.id}`)).isActive,
  false,
);

assert.equal(
  (
    await customer.request(`users/${removable.id}/remove`, {
      method: "POST",
      body: {},
    })
  ).status,
  403,
);

// US-48A: controleer onderscheid tussen activeren en deactiveren.
// De klant blijft na deze test gedeactiveerd.
await verifyOrganizationTransitions(admin, temporaryOrg);

await admin.post(`users/${removable.id}/remove`, {});

assert(!(await admin.ok("users")).some((user) => user.id === removable.id));

assert.equal((await removedSession.request("auth/me")).status, 401);

assert(
  (await admin.ok("audit")).some(
    (entry) =>
      entry.action === "Gebruiker verwijderd" && entry.target === removable.id,
  ),
);

// Klanten mogen uitsluitend hun eigen organisaties
// en werkruimtes zien.
const customerOrganizations = await customer.ok("organizations");

assert.deepEqual(
  customerOrganizations.map((organization) => organization.id),
  [north.id],
);

const access = await customer.ok("me/access");

assert(access.workspaces.length > 0);

assert(
  access.workspaces.every((workspace) => workspace.workspaceId === north.id),
);

assert.equal((await customer.request("audit")).status, 403);

assert.equal(
  (
    await admin.request("organizations", {
      method: "POST",
      csrf: false,
      body: {
        name: "Forbidden without CSRF",
      },
    })
  ).status,
  400,
);

console.log(
  "PASS: authentication, account management, organization management, tenant isolation and CSRF.",
);

// ============================================================
// US-03A: API-sleutelbeheer
// ============================================================

const northScope = access.workspaces.find(
  (workspace) => workspace.workspaceId === north.id,
);

assert(northScope, "Northstar Finance scope ontbreekt");

const keyRequest = {
  tenantId: north.id,
  scopeId: northScope.scopeId,
  name: `Smoke-test Wazuh ${unique}`,
};

const unknownId = randomUUID();
const emptyId = "00000000-0000-0000-0000-000000000000";

// Alleen actieve, ingelogde beheerders mogen API-sleutels beheren.
assert.equal((await guest.request("keys")).status, 401);

assert.equal(
  (
    await guest.request("keys", {
      method: "POST",
      body: keyRequest,
    })
  ).status,
  401,
);

assert.equal((await removedSession.request("keys")).status, 401);

for (const unauthorizedClient of [analyst, customer]) {
  assert.equal((await unauthorizedClient.request("keys")).status, 403);

  assert.equal(
    (
      await unauthorizedClient.request("keys", {
        method: "POST",
        body: keyRequest,
      })
    ).status,
    403,
  );
}

// Ook een bevoegde beheerder heeft een geldig
// CSRF-token nodig bij sleutelregistratie.
assert.equal(
  (
    await admin.request("keys", {
      method: "POST",
      body: keyRequest,
      csrf: false,
    })
  ).status,
  400,
);

// Controleer zowel ongeldige invoer als ongeldige
// klant- en scopekoppelingen.
const invalidRequests = [
  {
    body: {
      ...keyRequest,
      tenantId: emptyId,
    },
    expectedStatus: 400,
    description: "Empty tenant ID",
  },
  {
    body: {
      ...keyRequest,
      scopeId: emptyId,
    },
    expectedStatus: 400,
    description: "Empty scope ID",
  },
  {
    body: {
      ...keyRequest,
      name: "",
    },
    expectedStatus: 400,
    description: "Empty source name",
  },
  {
    body: {
      ...keyRequest,
      name: "   ",
    },
    expectedStatus: 400,
    description: "Whitespace source name",
  },
  {
    body: {
      ...keyRequest,
      name: "A".repeat(121),
    },
    expectedStatus: 400,
    description: "Source name too long",
  },
  {
    body: {
      ...keyRequest,
      tenantId: unknownId,
    },
    expectedStatus: 404,
    description: "Unknown tenant",
  },
  {
    body: {
      ...keyRequest,
      scopeId: unknownId,
    },
    expectedStatus: 404,
    description: "Unknown scope",
  },
  {
    body: {
      ...keyRequest,
      scopeId: deltaScope.scopeId,
    },
    expectedStatus: 400,
    description: "Scope belongs to another tenant",
  },
  {
    body: {
      ...keyRequest,
      tenantId: temporaryOrg.id,
      scopeId: temporaryScope.scopeId,
    },
    expectedStatus: 409,
    description: "Inactive tenant",
  },
];

for (const testCase of invalidRequests) {
  const response = await admin.request("keys", {
    method: "POST",
    body: testCase.body,
  });

  assert.equal(response.status, testCase.expectedStatus, testCase.description);
}

assert.equal((await admin.request(`keys/${unknownId}`)).status, 404);

assert.equal(
  (
    await admin.request(`keys/${unknownId}/revoke`, {
      method: "POST",
    })
  ).status,
  404,
);

const creationResponse = await admin.request("keys", {
  method: "POST",
  body: keyRequest,
});

assert.equal(creationResponse.status, 201, "API key creation must return 201");

const createdKey = creationResponse.data;

assert(createdKey && createdKey.id);

const keyPath = `keys/${createdKey.id}`;
const revokePath = `${keyPath}/revoke`;

try {
  // De aanmaakresponse bevat het volledige sleutelgeheim
  // en mag niet worden gecachet.
  assert.equal(creationResponse.cacheControl, "no-store");

  assert(
    creationResponse.location?.endsWith(`/api/v1/${keyPath}`),
    "Location header must reference the created API key",
  );

  assert.equal(createdKey.tenantId, keyRequest.tenantId);
  assert.equal(createdKey.tenantName, north.name);
  assert.equal(createdKey.scopeId, keyRequest.scopeId);
  assert.equal(createdKey.name, keyRequest.name);
  assert.equal(createdKey.isActive, true);

  assert(
    typeof createdKey.apiKey === "string" &&
      /^soc_[A-Za-z0-9_-]{43}$/.test(createdKey.apiKey),
    "Generated API key has an invalid format",
  );

  assert.equal(createdKey.prefix.length, 12);

  assert(
    createdKey.prefix === createdKey.apiKey.slice(0, 12),
    "Visible prefix must match the generated API key",
  );

  assert(
    !Number.isNaN(Date.parse(createdKey.createdAt)),
    "Creation date must be valid",
  );

  assert(!("hash" in createdKey), "Creation response must not expose the hash");

  // Bereken de hash onafhankelijk van de backend
  // voor de controle op gegevenslekken.
  const expectedHash = createHash("sha256")
    .update(createdKey.apiKey, "utf8")
    .digest("hex")
    .toUpperCase();

  console.log("PASS: US-03A API key creation.");

  // Na aanmaak mag uitsluitend metadata worden teruggegeven.
  const expectedMetadata = {
    id: createdKey.id,
    tenantId: createdKey.tenantId,
    tenantName: createdKey.tenantName,
    scopeId: createdKey.scopeId,
    name: createdKey.name,
    prefix: createdKey.prefix,
    isActive: true,
    createdAt: createdKey.createdAt,
  };

  const metadataResponse = await admin.request(keyPath);

  assert.equal(metadataResponse.status, 200);
  assert.equal(metadataResponse.cacheControl, "no-store");

  assert(
    metadataResponse.data &&
      !("apiKey" in metadataResponse.data) &&
      !("hash" in metadataResponse.data),
    "Metadata must not expose API key secrets",
  );

  assert.deepEqual(metadataResponse.data, expectedMetadata);

  const listResponse = await admin.request("keys");

  assert.equal(listResponse.status, 200);
  assert.equal(listResponse.cacheControl, "no-store");
  assert(Array.isArray(listResponse.data));

  assert(
    listResponse.data.every((key) => !("apiKey" in key) && !("hash" in key)),
    "Key list must not expose API key secrets",
  );

  const listedKey = listResponse.data.find((key) => key.id === createdKey.id);

  assert.deepEqual(listedKey, expectedMetadata);

  // Het kennen van een sleutel-ID mag geen extra
  // toegangsrechten opleveren.
  for (const unauthorizedClient of [analyst, customer]) {
    assert.equal((await unauthorizedClient.request(keyPath)).status, 403);

    assert.equal(
      (
        await unauthorizedClient.request(revokePath, {
          method: "POST",
        })
      ).status,
      403,
    );
  }

  assert.equal((await guest.request(keyPath)).status, 401);

  assert.equal(
    (
      await guest.request(revokePath, {
        method: "POST",
      })
    ).status,
    401,
  );

  assert.equal(
    (
      await admin.request(revokePath, {
        method: "POST",
        csrf: false,
      })
    ).status,
    400,
  );

  const activeKey = await admin.ok(keyPath);

  assert.equal(
    activeKey.isActive,
    true,
    "Unauthorized requests must not revoke the key",
  );

  console.log("PASS: US-03A metadata retrieval and authorization.");

  // Gebruik hetzelfde CSRF-token zodat beide
  // intrekkingsverzoeken gelijktijdig worden uitgevoerd
  // zonder extra tokenverzoeken.
  const csrfResponse = await admin.ok("auth/csrf");

  const revokeResponses = await Promise.all([
    admin.request(revokePath, {
      method: "POST",
      csrf: false,
      headers: {
        "X-CSRF-TOKEN": csrfResponse.token,
      },
    }),
    admin.request(revokePath, {
      method: "POST",
      csrf: false,
      headers: {
        "X-CSRF-TOKEN": csrfResponse.token,
      },
    }),
  ]);

  for (const response of revokeResponses) {
    assert.equal(response.status, 204);
    assert.equal(response.data, null);
  }

  const revokedKey = await admin.ok(keyPath);

  assert(
    !("apiKey" in revokedKey) && !("hash" in revokedKey),
    "Revoked metadata must not expose secrets",
  );

  assert.deepEqual(revokedKey, {
    ...expectedMetadata,
    isActive: false,
  });

  // Intrekking is idempotent: een herhaald verzoek
  // mag geen extra wijziging veroorzaken.
  const repeatedRevoke = await admin.request(revokePath, {
    method: "POST",
  });

  assert.equal(repeatedRevoke.status, 204);

  const keysAfterRevocation = await admin.ok("keys");

  const listedRevokedKey = keysAfterRevocation.find(
    (key) => key.id === createdKey.id,
  );

  assert(listedRevokedKey);
  assert.equal(listedRevokedKey.isActive, false);

  console.log("PASS: US-03A concurrent and repeated revocation.");

  // Ondanks meerdere intrekkingsverzoeken mag slechts
  // één intrekkingsaudit ontstaan.
  const audit = await admin.ok("audit");

  const creationEntries = audit.filter(
    (entry) =>
      entry.action === "API-sleutel aangemaakt" &&
      entry.target === createdKey.id,
  );

  const revocationEntries = audit.filter(
    (entry) =>
      entry.action === "API-sleutel ingetrokken" &&
      entry.target === createdKey.id,
  );

  assert.equal(
    creationEntries.length,
    1,
    "Creation must produce exactly one audit entry",
  );

  assert.equal(
    revocationEntries.length,
    1,
    "Revocation must produce exactly one audit entry",
  );

  const currentAdmin = await admin.ok("auth/me");

  for (const entry of [...creationEntries, ...revocationEntries]) {
    assert.equal(entry.organizationId, north.id);

    // US-48A: de actor is een stabiele gebruikers-ID,
    // niet langer de wijzigbare gebruikersnaam.
    assert.equal(entry.actor, currentAdmin.id);

    assert(
      !Number.isNaN(Date.parse(entry.createdAt)),
      "Audit timestamp must be valid",
    );
  }

  // Zowel het sleutelgeheim als de hash mogen niet
  // in audit- of foutregistraties voorkomen.
  const serializedAudit = JSON.stringify(audit);

  assert(
    !serializedAudit.includes(createdKey.apiKey),
    "Audit must not contain the raw API key",
  );

  assert(
    !serializedAudit.toUpperCase().includes(expectedHash),
    "Audit must not contain the API key hash",
  );

  const errorLog = await admin.ok("errors");
  const serializedErrors = JSON.stringify(errorLog);

  assert(
    !serializedErrors.includes(createdKey.apiKey),
    "Error log must not contain the raw API key",
  );

  assert(
    !serializedErrors.toUpperCase().includes(expectedHash),
    "Error log must not contain the API key hash",
  );

  console.log("PASS: US-03A audit logging without API key secrets.");
} finally {
  // Trek de testsleutel ook in wanneer een test faalt,
  // zodat deze niet actief achterblijft.
  const cleanupResponse = await admin.request(revokePath, {
    method: "POST",
  });

  if (cleanupResponse.status !== 204) {
    console.error(`API key cleanup failed: ${cleanupResponse.status}`);
  }
}

console.log("PASS: US-03A API key management.");

// ============================================================
// US-48A: Platformaudit
// ============================================================

// Historische auditrecords mogen niet veranderen
// wanneer een gebruiker wordt gedeactiveerd.
await assertAuditPreserved(admin, beforeUserDeactivation);

// Historische auditrecords mogen niet verdwijnen
// na klantdeactivatie of gebruikersverwijdering.
await assertAuditPreserved(admin, beforeOrganizationDeactivation);

console.log("PASS: US-48A historical audit preservation.");

// Controleer exacte auditacties, actoren,
// klantkoppelingen en aantallen.
await verifyManagementAudit({
  admin,
  created,
  removable,
  temporaryOrg,
  north,
  delta,
  unique,
});

// Controleer leesautorisatie en het ontbreken
// van publieke mutatiemogelijkheden.
await verifyAuditAuthorization(admin, analyst, customer, guest);

console.log("PASS: US-48A platform audit integrity.");

// ============================================================
// Regressietests
// ============================================================

// Nog niet gerealiseerde functionaliteit mag ook
// buiten de frontend niet bereikbaar zijn.
for (const path of ["alerts", "cases", "portal/cases", "ticket-register"]) {
  assert.equal((await admin.request(path)).status, 404, path);
}

assert.equal(
  (
    await guest.request("ingest/alerts", {
      method: "POST",
      body: {},
    })
  ).status,
  404,
);

await customer.post("auth/logout");

assert.equal((await customer.request("auth/me")).status, 401);

console.log(
  "PASS: Sprint 1 regression tests, US-03A API key management and US-48A platform audit integrity.",
);
