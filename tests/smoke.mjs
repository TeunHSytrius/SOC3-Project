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
    loginRetried = false,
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

    // De loginlimiet is 12 per minuut per IP; de smoke-test logt vaker in.
    if (response.status === 429 && path === "auth/login" && !loginRetried) {
      await new Promise((resolve) => setTimeout(resolve, 61_000));
      return this.request(path, { method, body, headers, csrf }, true);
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

// US-45A: SOC-procesrollen.

const processRoles = [
  "Ticket Intake Officer",
  "Security Coordinator",
  "System Owner",
  "SOC-teamleider",
];

const processRoleAccounts = [];

// Iedere procesrol kan worden toegekend en kan inloggen, maar krijgt
// geen toegang tot de bestaande beheer-API's.
for (const [index, role] of processRoles.entries()) {
  const email = `procesrol-${index}-${unique}@soc.demo`;

  const account = await admin.post("users", {
    name: `Procesrol ${role}`,
    email,
    password: "TestAccount2026!",
    role,
    organizationIds: [north.id],
  });

  assert.equal(account.role, role, `${role}: rol niet opgeslagen`);

  const session = new Client();

  await session.post("auth/login", {
    username: email,
    password: "TestAccount2026!",
  });

  const me = await session.ok("auth/me");

  assert.equal(me.id, account.id, `${role}: verkeerde gebruiker`);
  assert.equal(me.role, role, `${role}: verkeerde rol na login`);

  for (const path of ["users", "audit", "errors", "keys", "keys/scopes"]) {
    assert.equal(
      (await session.request(path)).status,
      403,
      `${role}: GET ${path} moet 403 geven`,
    );
  }

  assert.equal(
    (
      await session.request("users", {
        method: "POST",
        body: {
          name: "Verboden account",
          email: `verboden-${index}-${unique}@soc.demo`,
          password: "TestAccount2026!",
          role: "Beheerder",
          organizationIds: [],
        },
      })
    ).status,
    403,
    `${role}: gebruiker aanmaken moet 403 geven`,
  );

  assert.equal(
    (
      await session.request("organizations", {
        method: "POST",
        body: {
          name: `Verboden klant ${index} ${unique}`,
        },
      })
    ).status,
    403,
    `${role}: klant aanmaken moet 403 geven`,
  );

  // Een procesrol mag zichzelf niet tot beheerder maken.
  assert.equal(
    (
      await session.request(`users/${account.id}`, {
        method: "PATCH",
        body: {
          name: account.name,
          email,
          role: "Beheerder",
          organizationIds: [north.id],
          isActive: true,
        },
      })
    ).status,
    403,
    `${role}: eigen rol wijzigen moet 403 geven`,
  );

  assert.equal(
    (await session.ok("auth/me")).role,
    role,
    `${role}: rol mag niet zijn gewijzigd`,
  );

  processRoleAccounts.push({ account, email, session });
}

// Een beheerder kan de rol via PATCH wijzigen. De bestaande sessie
// krijgt de nieuwe rol direct, omdat de rol per verzoek uit de database komt.
const [intake, , , teamLeader] = processRoleAccounts;

const patchedRole = await admin.ok(`users/${intake.account.id}`, {
  method: "PATCH",
  body: {
    name: intake.account.name,
    email: intake.email,
    role: "System Owner",
    organizationIds: [delta.id],
    isActive: true,
  },
});

assert.equal(patchedRole.role, "System Owner");
assert.equal((await intake.session.ok("auth/me")).role, "System Owner");
assert.equal((await intake.session.request("users")).status, 403);

// Ook via de toegangsroute kan een procesrol worden toegekend.
const accessChanged = await admin.ok(`users/${intake.account.id}/access`, {
  method: "POST",
  body: {
    role: "SOC-teamleider",
    organizationIds: [north.id],
  },
});

assert.equal(accessChanged.role, "SOC-teamleider");

// Onbekende rolwaarden worden geweigerd, ook bij een verschil in hoofdletters.
for (const invalidRole of [
  "SecurityAnalyst",
  "Security Analyst",
  "Systeembeheerder",
  "ticket intake officer",
  "admin",
]) {
  assert.equal(
    (
      await admin.request("users", {
        method: "POST",
        body: {
          name: "Ongeldige rol",
          email: `ongeldige-rol-${unique}@soc.demo`,
          password: "TestAccount2026!",
          role: invalidRole,
          organizationIds: [north.id],
        },
      })
    ).status,
    400,
    `POST users met rol "${invalidRole}" moet 400 geven`,
  );

  assert.equal(
    (
      await admin.request(`users/${teamLeader.account.id}`, {
        method: "PATCH",
        body: {
          name: teamLeader.account.name,
          email: teamLeader.email,
          role: invalidRole,
          organizationIds: [north.id],
          isActive: true,
        },
      })
    ).status,
    400,
    `PATCH users met rol "${invalidRole}" moet 400 geven`,
  );

  assert.equal(
    (
      await admin.request(`users/${teamLeader.account.id}/access`, {
        method: "POST",
        body: {
          role: invalidRole,
          organizationIds: [north.id],
        },
      })
    ).status,
    400,
    `POST users/access met rol "${invalidRole}" moet 400 geven`,
  );
}

assert.equal((await teamLeader.session.ok("auth/me")).role, "SOC-teamleider");

// @soc.demo-accounts zijn in demo-modus vrijgesteld van de 2FA-plicht.
// Daarom testen deze accounts met een ander domein de echte verplichting.
for (const [index, role] of processRoles.entries()) {
  const email = `procesrol-2fa-${index}-${unique}@test.nl`;

  await admin.post("users", {
    name: `Procesrol 2FA ${role}`,
    email,
    password: "TestAccount2026!",
    role,
    organizationIds: [north.id],
  });

  const session = new Client();

  await session.post("auth/login", {
    username: email,
    password: "TestAccount2026!",
  });

  assert.equal(
    (await session.ok("auth/me")).requiresTwoFactorSetup,
    true,
    `${role}: 2FA moet verplicht zijn`,
  );

  assert.equal(
    (await session.request("me/access")).status,
    403,
    `${role}: zonder 2FA geen toegang tot werkruimtes`,
  );
}

console.log("PASS: US-45A SOC-procesrollen.");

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

// ============================================================
// US-03: Scope selection for API key management
// ============================================================

function hasNoStore(response) {
  return (response.cacheControl ?? "")
    .split(",")
    .some((directive) => directive.trim().toLowerCase() === "no-store");
}

// Only authenticated administrators may retrieve scope metadata.
assert.equal(
  (await guest.request("keys/scopes")).status,
  401,
  "Unauthenticated scope request must return 401",
);

assert.equal(
  (await removedSession.request("keys/scopes")).status,
  401,
  "Inactive user must not retrieve scopes",
);

for (const unauthorizedClient of [analyst, customer]) {
  assert.equal(
    (await unauthorizedClient.request("keys/scopes")).status,
    403,
    "Non-administrator must not retrieve scopes",
  );
}

// An administrator can retrieve available scopes.
const scopeResponse = await admin.request("keys/scopes");

assert.equal(scopeResponse.status, 200);
assert(hasNoStore(scopeResponse), "Scope metadata must not be cached");

const availableKeyScopes = scopeResponse.data;

assert(
  Array.isArray(availableKeyScopes),
  "Scope endpoint must return an array",
);

// Scopes must belong to the correct customer.
assert(
  availableKeyScopes.some(
    (scope) => scope.id === northScope.scopeId && scope.tenantId === north.id,
  ),
  "Northstar Finance scope must be available",
);

assert(
  availableKeyScopes.some(
    (scope) => scope.id === deltaScope.scopeId && scope.tenantId === delta.id,
  ),
  "Delta Logistics scope must be available",
);

// Historical scope metadata remains available for administrators.
assert(
  availableKeyScopes.some(
    (scope) =>
      scope.id === temporaryScope.scopeId && scope.tenantId === temporaryOrg.id,
  ),
  "Inactive customer scope metadata must remain available",
);

// Only the expected metadata fields may be returned.
for (const scope of availableKeyScopes) {
  assert.deepEqual(
    Object.keys(scope).sort(),
    ["id", "name", "tenantId"],
    "Scope response must contain only expected metadata",
  );

  assert(typeof scope.id === "string" && scope.id.length > 0);
  assert(typeof scope.tenantId === "string" && scope.tenantId.length > 0);
  assert(typeof scope.name === "string" && scope.name.trim().length > 0);
}

// No duplicate scope identifiers.
assert.equal(
  new Set(availableKeyScopes.map((scope) => scope.id)).size,
  availableKeyScopes.length,
  "Scope identifiers must be unique",
);

console.log("PASS: US-03 API key scope selection.");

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
  assert(
    hasNoStore(creationResponse),
    "API key creation response must not be cached",
  );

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
  assert(
    hasNoStore(metadataResponse),
    "API key metadata response must not be cached",
  );

  assert(
    metadataResponse.data &&
      !("apiKey" in metadataResponse.data) &&
      !("hash" in metadataResponse.data),
    "Metadata must not expose API key secrets",
  );

  assert.deepEqual(metadataResponse.data, expectedMetadata);

  const listResponse = await admin.request("keys");

  assert.equal(listResponse.status, 200);
  assert(hasNoStore(listResponse), "API key list response must not be cached");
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

// US-45: aanvullende rollen gebruiken bestaande klant- en scopekoppelingen.
const scopedPassword = "ScopedRoleSmoke2026!";
const scopedEmail = `scoped-role-${unique}@example.test`;
const scopedAccount = await admin.post("users", {
  name: "Meervoudige rollen test",
  email: scopedEmail,
  password: scopedPassword,
  role: "Accountmanager",
  organizationIds: [north.id, delta.id],
});
const scopedClient = new Client();
await scopedClient.post("auth/login", {
  username: scopedEmail,
  password: scopedPassword,
});
const initialScopedRoles = (await scopedClient.ok("auth/me")).scopedRoles;
const scopedPath = `users/${scopedAccount.id}/scoped-roles`;
const scopedGrant = {
  tenantId: north.id,
  scopeId: northScope.scopeId,
  role: "Analist",
};

assert.equal(
  (
    await guest.request(scopedPath, {
      method: "POST",
      body: { grants: [scopedGrant] },
    })
  ).status,
  401,
);
assert.equal(
  (
    await scopedClient.request(scopedPath, {
      method: "POST",
      body: { grants: [scopedGrant] },
    })
  ).status,
  403,
);
assert.equal(
  (
    await admin.request(scopedPath, {
      method: "POST",
      body: { grants: [scopedGrant] },
      csrf: false,
    })
  ).status,
  400,
);
const scopedAdministrator = await admin.ok("auth/me");
assert.equal(
  (
    await admin.request(`users/${scopedAdministrator.id}/scoped-roles`, {
      method: "POST",
      body: { grants: [] },
    })
  ).status,
  400,
);
for (const grants of [
  [scopedGrant, scopedGrant],
  [{ ...scopedGrant, role: "analist" }],
  [{ ...scopedGrant, role: "Beheerder" }],
  [{ ...scopedGrant, tenantId: delta.id }],
  [{ ...scopedGrant, scopeId: unknownId }],
]) {
  assert.equal(
    (await admin.request(scopedPath, { method: "POST", body: { grants } }))
      .status,
    400,
  );
}
assert.equal((await scopedClient.ok("auth/me")).requiresTwoFactorSetup, false);
assert.equal(
  (await scopedClient.ok("auth/me")).permissions.managePlatform,
  false,
);
assert.equal((await scopedClient.request("users")).status, 403);

const scopedResult = await admin.post(scopedPath, {
  grants: [...initialScopedRoles, scopedGrant],
});
assert(
  scopedResult.scopedRoles.some(
    (grant) =>
      grant.tenantId === scopedGrant.tenantId &&
      grant.scopeId === scopedGrant.scopeId &&
      grant.role === scopedGrant.role,
  ),
);
assert.equal((await scopedClient.ok("auth/me")).requiresTwoFactorSetup, true);
assert.equal((await scopedClient.request("organizations")).status, 403);
await admin.post(scopedPath, { grants: initialScopedRoles });
assert.equal((await scopedClient.ok("auth/me")).requiresTwoFactorSetup, false);
assert.equal((await scopedClient.ok("organizations")).length, 2);
console.log(
  "PASS: US-45 scoped roles, CSRF, authorization and mandatory 2FA in an existing session.",
);

// ============================================================
// US-04 Werkvoorraad
// ============================================================

{
  const queue = (client, query = "") => client.request(`workqueue${query}`);
  const ok = async (client, query = "") => {
    const { status, data } = await queue(client, query);
    assert.equal(status, 200, `workqueue${query}: ${JSON.stringify(data)}`);
    return data;
  };
  const closed = ["Dismissed", "Resolved"];

  // Rollen zonder werkvoorraad krijgen geen toegang.
  assert.equal((await queue(admin)).status, 403, "Beheerder");
  assert.equal((await queue(customer)).status, 403, "Klant");

  // Een analist ziet alleen eigen toegewezen werk.
  const analystMe = await analyst.ok("auth/me");
  const own = await ok(analyst, "?pageSize=100");
  assert(own.totalCount > 0, "Analist heeft geen eigen werk in de demo");
  for (const item of own.items) {
    assert(
      item.ownerId === analystMe.id || item.ticketId !== null,
      `Analist ziet werk van een ander: ${item.number}`,
    );
  }

  const senior = new Client();
  await senior.login("senior");
  const all = await ok(senior, "?pageSize=100");
  assert(
    all.totalCount > own.totalCount,
    "Senior analist ziet niet meer dan de analist",
  );
  assert(
    all.items.every((item) => !closed.includes(item.status)),
    "Standaard alleen open alerts",
  );
  assert(
    all.items.some((item) => item.priority === null),
    "Ontbrekende prioriteit moet null blijven",
  );
  assert(
    all.items.every((item) => item.slaStatus && item.deadline),
    "De werkvoorraad toont de SLA-status en deadline voor demobeleid",
  );

  // Sortering en paginering op ontvangsttijd.
  const received = all.items.map((item) => Date.parse(item.receivedAt));
  assert.deepEqual(
    received,
    [...received].sort((a, b) => a - b),
    "Standaard niet FIFO (oudste eerst)",
  );
  const page1 = await ok(senior, "?pageSize=5&page=1");
  const page2 = await ok(senior, "?pageSize=5&page=2");
  assert.equal(page1.items.length, 5);
  assert.equal(page1.totalCount, all.totalCount);
  assert.deepEqual(
    [...page1.items, ...page2.items].map((item) => item.id),
    all.items.slice(0, 10).map((item) => item.id),
    "Pagina's sluiten niet op elkaar aan",
  );
  const newest = await ok(senior, "?sort=newest&pageSize=100");
  assert.deepEqual(
    newest.items.map((item) => item.id),
    [...all.items].reverse().map((item) => item.id),
  );
  const rank = { Immediate: 5, Urgent: 4, High: 3, Moderate: 2, Low: 1 };
  const byPriority = (
    await ok(senior, "?sort=priority&pageSize=100")
  ).items.map((item) => rank[item.priority] ?? 0);
  assert.deepEqual(
    byPriority,
    [...byPriority].sort((a, b) => b - a),
    "Niet op prioriteit",
  );

  // Filters, ook gecombineerd en met lege uitkomst.
  const resolved = await ok(senior, "?status=Resolved&pageSize=100");
  assert(
    resolved.totalCount > 0 &&
      resolved.items.every((item) => item.status === "Resolved"),
  );
  const high = await ok(senior, `?priority=High&organizationId=${north.id}`);
  assert(high.totalCount > 0);
  assert(
    high.items.every(
      (item) => item.priority === "High" && item.organizationId === north.id,
    ),
  );
  const combined = await ok(senior, "?status=New&priority=High");
  assert(
    combined.items.every(
      (item) => item.status === "New" && item.priority === "High",
    ),
  );
  const empty = await ok(senior, "?status=Escalated&priority=Low");
  assert.deepEqual([empty.items.length, empty.totalCount], [0, 0]);
  const future = await ok(senior, "?from=2099-01-01T00:00:00Z");
  assert.equal(future.totalCount, 0);

  // Ongeldige invoer.
  for (const query of [
    "?status=Open",
    "?priority=3",
    "?sort=severity",
    "?pageSize=101",
    "?page=0",
    "?page=401&pageSize=25",
    "?from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z",
  ]) {
    assert.equal((await queue(senior, query)).status, 400, query);
  }

  // Detail per melding, onafhankelijk van filters en paginering, met objectautorisatie.
  const detailPath = (item) => `workqueue/${item.organizationId}/${item.id}`;
  const notOwn = all.items.find(
    (item) => !own.items.some((candidate) => candidate.id === item.id),
  );
  assert(notOwn, "Geen melding buiten het eigen werk van de analist");
  const detail = await senior.ok(detailPath(notOwn));
  assert.equal(detail.item.id, notOwn.id);
  assert(
    Array.isArray(detail.history) && detail.history.length > 0,
    "Geschiedenis ontbreekt",
  );
  const times = detail.history.map((entry) => Date.parse(entry.at));
  assert.deepEqual(
    times,
    [...times].sort((a, b) => a - b),
    "Geschiedenis niet oud naar nieuw",
  );
  assert.equal(
    (await analyst.request(detailPath(notOwn))).status,
    404,
    "Analist ziet andermans melding",
  );
  assert.equal(
    (await analyst.ok(detailPath(own.items[0]))).item.id,
    own.items[0].id,
  );
  assert.equal(
    (
      await senior.request(
        `workqueue/${north.id}/00000000-0000-0000-0000-000000000000`,
      )
    ).status,
    404,
  );
  assert.equal((await admin.request(detailPath(notOwn))).status, 403);
  const resolvedDetail = await senior.ok(detailPath(resolved.items[0]));
  assert.equal(
    resolvedDetail.item.status,
    "Resolved",
    "Detail buiten de standaardlijst",
  );

  // Gekoppeld werk toont de leidende verantwoordelijke.
  const linked = all.items.filter((item) => item.ticketId !== null);
  assert(
    linked.length > 0 &&
      linked.every((item) => item.responsibleFor !== "Alert"),
  );

  // Klantisolatie: een senior analist met alleen Northstar ziet geen andere klant.
  const leadEmail = `werkvoorraad-${unique}@soc.demo`;
  await admin.post("users", {
    name: "Werkvoorraad senior analist",
    email: leadEmail,
    password: "TestAccount2026!",
    role: "Senior analist",
    organizationIds: [north.id],
  });
  const lead = new Client();
  await lead.post("auth/login", {
    username: leadEmail,
    password: "TestAccount2026!",
  });
  const leadQueue = await ok(lead, "?pageSize=100");
  assert(leadQueue.totalCount > 0);
  assert(
    leadQueue.items.every((item) => item.organizationId === north.id),
    "Andere klant zichtbaar",
  );
  assert.equal((await queue(lead, `?organizationId=${delta.id}`)).status, 403);

  // US-04-T03: current safe work queue role matrix against the real API.
  const processUser = async (role, organizationIds) => {
    const email = `werkvoorraad-${role.replace(/\W+/g, "-").toLowerCase()}-${unique}@soc.demo`;
    await admin.post("users", {
      name: `Werkvoorraad ${role}`,
      email,
      password: "TestAccount2026!",
      role,
      organizationIds,
    });
    const client = new Client();
    await client.post("auth/login", {
      username: email,
      password: "TestAccount2026!",
    });
    return client;
  };

  for (const role of ["Security Coordinator", "SOC-teamleider"]) {
    const client = await processUser(role, [north.id, delta.id]);
    const expected = all.items.filter((item) => [north.id, delta.id].includes(item.organizationId));
    const actual = await ok(client, "?pageSize=100");
    assert.equal(actual.totalCount, expected.length);
    assert.deepEqual(actual.items.map((item) => item.id), expected.map((item) => item.id));
    assert.equal((await client.request(detailPath(expected[0]))).status, 200);
    const foreign = all.items.find((item) => ![north.id, delta.id].includes(item.organizationId));
    assert(foreign);
    assert.equal((await client.request(detailPath(foreign))).status, 404);
  }

  for (const role of ["Ticket Intake Officer"]) {
    const client = await processUser(role, [north.id]);
    assert.equal((await queue(client)).status, 403, `${role}: lijst`);
    assert.equal(
      (await client.request(detailPath(all.items[0]))).status,
      403,
      `${role}: detail`,
    );
  }

  // Raadplegen wordt geaudit zonder klantinhoud.
  const leadMe = await lead.ok("auth/me");
  const queueAudit = (await admin.ok("audit")).filter(
    (row) =>
      row.action === "Werkvoorraad geraadpleegd" && row.actor === leadMe.id,
  );
  assert(queueAudit.length > 0, "Werkvoorraad-audit ontbreekt");
  assert(queueAudit.every((row) => row.target.startsWith("status=")));
  assert(
    queueAudit.every((row) => row.organizationId === north.id),
    "Werkvoorraad-audit niet herleidbaar naar de klant",
  );

  console.log("PASS: US-04 werkvoorraad.");

  // ============================================================
  // US-05 Alert- en ticketdetails
  // ============================================================

  // T01: originele gegevens en OCSF-velden komen uit de opslag; ontbrekend blijft leeg.
  const details = await Promise.all(
    all.items.map((item) => senior.ok(detailPath(item))),
  );
  const normalized = details.find((entry) => entry.ocsfFields?.length > 0);
  assert(normalized, "Geen melding met OCSF-velden in de demo");
  assert(normalized.original, "Originele gegevens ontbreken");
  assert.equal(normalized.originalTruncated, false);
  assert.equal(
    normalized.sourceIp,
    normalized.ocsfFields.find((field) => field.path === "src_endpoint.ip")
      ?.value,
    "Bron-IP komt niet uit src_endpoint.ip",
  );
  assert(
    JSON.parse(normalized.original).sourceAddress === normalized.sourceIp,
    "OCSF-velden passen niet bij de originele melding",
  );
  assert(
    details.some((entry) => entry.original && entry.ocsfFields === null),
    "Geen niet-genormaliseerde melding in de demo",
  );
  const bare = details.find((entry) => entry.original === null);
  assert(bare, "Geen melding zonder originele gegevens in de demo");
  assert.equal(bare.ocsfFields, null);
  assert.equal(bare.sourceIp, null);

  // T02: ticketgegevens en samengevoegde historie, oud naar nieuw, met herkomst.
  const withTicket = details.find((entry) => entry.ticket !== null);
  assert(withTicket, "Geen melding met ticket in de demo");
  assert.equal(withTicket.ticket.number, withTicket.item.ticketNumber);
  assert.equal(withTicket.ticket.status, withTicket.item.ticketStatus);
  assert(
    withTicket.history.some((entry) => entry.origin === "Ticket") &&
      withTicket.history.some((entry) => entry.origin === "Alert"),
    "Historie van melding en ticket niet samengevoegd",
  );
  const merged = withTicket.history.map((entry) => Date.parse(entry.at));
  assert.deepEqual(
    merged,
    [...merged].sort((a, b) => a - b),
  );
  assert(
    details
      .filter((entry) => entry.ticket === null)
      .every((entry) => entry.history.every((row) => row.origin === "Alert")),
    "Tickethistorie bij melding zonder ticket",
  );

  // T03: verkeerde rol en niet-toegewezen analist krijgen geen gegevens.
  const foreign = await analyst.request(detailPath(withTicket.item));
  if (withTicket.item.ownerId !== analystMe.id) {
    assert.equal(foreign.status, 404, "Analist ziet andermans ticketmelding");
    assert(!JSON.stringify(foreign.data ?? "").includes("sourceAddress"));
  }
  const customerDetail = await customer.request(detailPath(withTicket.item));
  assert.equal(customerDetail.status, 403, "Klant opent interne details");
  assert(!JSON.stringify(customerDetail.data ?? "").includes("sourceAddress"));

  // T04: bevoegde inzage wordt geaudit, zonder klantinhoud in de audit.
  const seniorMe = await senior.ok("auth/me");
  const detailAudit = (await admin.ok("audit")).filter(
    (row) =>
      row.action === "Werkvoorraaditem geraadpleegd" &&
      row.actor === seniorMe.id &&
      row.target === withTicket.item.id,
  );
  assert(detailAudit.length > 0, "Detailinzage niet geaudit");
  assert(
    detailAudit.every(
      (row) => row.organizationId === withTicket.item.organizationId,
    ),
  );

  console.log("PASS: US-05 alert- en ticketdetails.");

  // ============================================================
  // US-07 Classificatie
  // ============================================================

  // De demo heeft geen meldingen die door de intake (US-37) zijn doorgezet.
  // De API moet classificatie dan weigeren, ook voor de eigenaar.
  const classificationPath = (item) => `${detailPath(item)}/classification`;
  const ownAlert = own.items.find(
    (item) => item.ownerId === analystMe.id && item.ticketId === null,
  );
  assert(ownAlert, "Analist heeft geen eigen melding zonder ticket in de demo");
  const classification = await analyst.ok(classificationPath(ownAlert));
  assert.equal(classification.alertId, ownAlert.id);
  assert.equal(classification.canClassify, false);
  assert.equal(classification.canHandover, false);
  assert.deepEqual(classification.coordinators, []);

  const classifyBody = {
    outcome: "ConfirmedIncident",
    category: "Malware",
    severity: "High",
    impact: "Significant",
    findings: "Smoke-test",
    reason: "Smoke-test",
    alertRowVersion: classification.alertRowVersion,
  };
  const classify = (client, item) =>
    client.request(classificationPath(item), {
      method: "POST",
      body: classifyBody,
    });

  // T01: vóór intake, verkeerde rol, andermans melding en klant worden geweigerd.
  assert.equal((await classify(analyst, ownAlert)).status, 409, "Vóór intake");
  const coordinator = processRoleAccounts[1].session;
  const localAlert = leadQueue.items[0];
  const outside = all.items.find((item) => item.organizationId !== north.id);
  assert(outside);
  assert.equal((await coordinator.ok(classificationPath(localAlert))).canClassify, false);
  assert.equal((await classify(coordinator, localAlert)).status, 403);
  assert.equal((await classify(coordinator, outside)).status, 404);
  assert.equal((await classify(customer, ownAlert)).status, 403);
  const otherAlert = all.items.find(
    (item) => item.ownerId !== analystMe.id && item.ticketId === null,
  );
  assert(otherAlert, "Geen melding van een andere analist in de demo");
  assert.equal((await classify(analyst, otherAlert)).status, 404);
  assert.equal(
    (await analyst.request(classificationPath(otherAlert))).status,
    404,
  );

  // Geen enkele weigering heeft iets opgeslagen.
  const unchanged = await analyst.ok(classificationPath(ownAlert));
  assert.equal(unchanged.classifiedAt, null);
  assert.equal(unchanged.alertRowVersion, classification.alertRowVersion);

  // T05: inzage wordt geaudit.
  const classificationAudit = (await admin.ok("audit")).filter(
    (row) =>
      row.action === "Classificatie geraadpleegd" &&
      row.actor === analystMe.id &&
      row.target === ownAlert.id,
  );
  assert(classificationAudit.length > 0, "Classificatie-inzage niet geaudit");

  console.log("PASS: US-07 classificatie.");

  const assignmentCoordinator = processRoleAccounts[1].session;
  const systemOwner = processRoleAccounts[2];
  const candidate = leadQueue.items.find(
    (item) => item.ticketId !== null && item.status === "Escalated",
  );
  assert(candidate, "Geen geclassificeerd demoticket");
  const assignmentPath = `${detailPath(candidate)}/assignment`;
  assert.equal((await systemOwner.session.request(assignmentPath)).status, 403);
  const options = await assignmentCoordinator.ok(assignmentPath);
  assert(options.owners.some((owner) => owner.id === systemOwner.account.id));
  const overrideDeadline = new Date(Date.parse(options.deadline) + 30 * 60 * 1000).toISOString();
  const result = await assignmentCoordinator.post(assignmentPath, {
    ownerId: systemOwner.account.id,
    priority: "High",
    rowVersion: options.rowVersion,
    overrideDeadline,
    overrideReason: "Extra tijd voor het onderzoek",
  });
  assert.equal(result.status, "UnderInvestigation");
  assert.equal(Date.parse(result.deadline), Date.parse(overrideDeadline));
  const assignedRow = (await ok(lead)).items.find((item) => item.id === candidate.id);
  assert(assignedRow, "Toegewezen ticket ontbreekt in de werkvoorraad");
  assert.equal(assignedRow.deadline, result.deadline);
  assert(assignedRow.slaStatus);
  const ownerQueue = await ok(systemOwner.session);
  // A ticket can group multiple alerts. Compare every visible row with that ticket.
  const assignedAlerts = leadQueue.items.filter((item) => item.ticketId === candidate.ticketId);
  assert.equal(ownerQueue.totalCount, assignedAlerts.length);
  assert.deepEqual(ownerQueue.items.map((item) => item.id), assignedAlerts.map((item) => item.id));
  for (const item of ownerQueue.items) {
    assert.equal(item.ticketOwnerId, systemOwner.account.id);
    assert.equal(item.source, null);
    assert.equal(item.title, null);
  }
  const assignedDetail = await systemOwner.session.ok(detailPath(candidate));
  assert.equal(assignedDetail.original, null);
  assert.equal(assignedDetail.description, null);
  assert.equal(assignedDetail.classification, null);
  assert.equal(assignedDetail.restricted, true);
  assert.deepEqual(assignedDetail.history, []);
  // US-07: de beperkte weergave geeft geen toegang tot bevindingen en toelichting van de analist.
  assert.equal(
    (await systemOwner.session.request(`${detailPath(candidate)}/classification`)).status,
    403,
  );
  assert.equal(assignedDetail.sla.resolution.deadline, result.deadline);
  assert.equal(assignedDetail.sla.resolution.policyDeadline, options.deadline);
  assert.equal(assignedDetail.sla.response.status, "Met");

  const reportQuery = "sla-report?from=2026-11-01T00:00:00Z&to=2026-12-01T00:00:00Z";
  assert.equal((await assignmentCoordinator.request(reportQuery)).status, 403);
  const report = await teamLeader.session.ok(reportQuery);
  assert.equal(report.length, 1);
  assert.equal(report[0].totals.organizationId, north.id);
  assert.equal(report[0].currentPolicy.version, "demo-v1");
  assert(report[0].totals.response.started > 0);
  assert(report[0].totals.resolution.started > 0);
  assert.equal((await teamLeader.session.request(`${reportQuery}&organizationId=${delta.id}`)).status, 403);
  console.log("PASS: US-06 toewijzing, US-08 SLA en US-09 klantgebonden rapportage.");

}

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
  "PASS: Sprint 1 regression tests, US-03A API key management, US-45A SOC process roles, US-48A platform audit integrity, US-04 work queue, US-05 alert and ticket details and US-07 classification.",
);
