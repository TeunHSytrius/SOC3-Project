# Rolcatalogus en SOC-procesrollen (US-45)

Dit document beschrijft de bestaande rolwaarden, de functionele mapping en het rechtencontract voor US-45, US-47 en US-48.

## 1. Rolwaarden

De rolwaarden blijven hoofdlettergevoelig. De backend weigert onbekende waarden met `400`. `AppUser.Role` blijft als label voor het bestaande gebruikersbeheer. Bij autorisatie leest de backend uitsluitend de roltoewijzingen.

| Rolwaarde | Soort | 2FA verplicht | Herkomst |
| --- | --- | --- | --- |
| `Analist` | Intern | Ja | Sprint 1 |
| `Senior analist` | Intern | Ja | Sprint 1 |
| `Beheerder` | Intern | Ja | Sprint 1 |
| `Klant` | Extern | Nee | Sprint 1 |
| `Accountmanager` | Extern | Nee | Sprint 1 |
| `Ticket Intake Officer` | Intern | Ja | US-45A |
| `Security Coordinator` | Intern | Ja | US-45A |
| `System Owner` | Intern | Ja | US-45A |
| `SOC-teamleider` | Intern | Ja | US-45A |

De waarden staan centraal in `backend/Soc.Business/Models/SocRoles.cs` (`SocRoles.All` en `SocRoles.InternalRoles`). In de frontend staan ze in `frontend/src/types/soc.ts` (type `Role`) en `frontend/src/types/domain.ts` (keuzelijst in gebruikersbeheer). Wijzig deze drie plekken altijd samen.

`@soc.demo`-accounts zijn in demo-modus vrijgesteld van de 2FA-plicht. Buiten die uitzondering verplicht iedere effectieve interne rol of platformtoewijzing het account tot 2FA, ook in combinatie met een externe rol. Zolang de instelling ontbreekt, geeft `auth/me` de vlag `requiresTwoFactorSetup` terug en weigert `SocService.UserAsync` beschermde verzoeken met `403`.

## 2. Mapping van de procesrollen

US-45A noemt zes procesrollen. Vier daarvan zijn nieuwe rolwaarden. Twee vallen samen met een bestaande rol, zodat er geen dubbele rollen met dezelfde rechten ontstaan.

| Procesrol uit US-45A | Rolwaarde | Toelichting |
| --- | --- | --- |
| Ticket Intake Officer | `Ticket Intake Officer` | Nieuwe rolwaarde |
| Security Analyst | `Analist` (en `Senior analist`) | Bestaande analistrol. Er is geen aparte waarde `Security Analyst`; die wordt geweigerd. |
| Security Coordinator | `Security Coordinator` | Nieuwe rolwaarde |
| System Owner | `System Owner` | Nieuwe rolwaarde |
| SOC-teamleider | `SOC-teamleider` | Nieuwe rolwaarde |
| Systeembeheerder | `Beheerder` | Bestaande beheerrol. Er is geen aparte waarde `Systeembeheerder`; die wordt geweigerd. |

Deze mapping en de onderstaande rechtenmatrix beschrijven de geldende implementatie van US-45.

## 3. Wat iedere rol nu mag

De centrale `RolePolicy` kent de volgende handelingen toe binnen een geldige tenant en scope:

| Controle | Rollen | Gebruikt voor |
| --- | --- | --- |
| Intake | `Ticket Intake Officer` | Meldingen registreren en doorzetten naar analyse |
| Analyse | `Analist`, `Senior analist` | Onderzoek lezen, classificeren, bevindingen vastleggen en oplossingen valideren |
| Werkvoorraad openen | `Analist`, `Senior analist` | Eigen werk voor `Analist`, al het werk in de toegewezen scope voor `Senior analist` |
| Coördinatie | `Security Coordinator` | Prioriteren en een System Owner toewijzen |
| Uitvoering | `System Owner` | Toegewezen werk uitvoeren en resultaten vastleggen |
| Vrijgegeven informatie lezen | `Klant`, `Accountmanager`, `Analist`, `Senior analist` | Vrijgegeven informatie binnen expliciet toegewezen scopes |
| Platformbeheer | Expliciete `PlatformRoleAssignment` | Gebruikers, klantorganisaties, toegang, bronnen en API-sleutels beheren |
| Platformaudit lezen | Platformtoewijzing met `CanReadAudit` | Bestaand auditendpoint |

`SOC-teamleider` heeft geen eigen handelingen in `RolePolicy.Allows`. De afzonderlijke [SLA-rapportage](SLA-REPORTING.md) gebruikt de teamleiderstoewijzingen per tenant en scope. Geen enkele rol verleent het recht om te heropenen. Voor handelingen buiten de matrix geeft `RolePolicy.Allows` geen toestemming. Operationele endpoints controleren daarnaast de objecttoewijzing en eventuele vrijgave.

Een rolwijziging door een beheerder werkt direct, ook in een bestaande sessie, omdat de backend de rol bij ieder verzoek uit de database leest.

## 4. Testdekking

`tests/smoke.mjs` (sectie US-45A) controleert voor iedere nieuwe rol:

- dat een beheerder de rol kan toekennen en de gebruiker kan inloggen met die rol;
- `403` op `users`, `audit`, `errors` en `keys`, en bij het aanmaken van gebruikers en klanten;
- `403` wanneer de gebruiker zichzelf via `PATCH users/{id}` tot `Beheerder` probeert te maken;
- dat 2FA verplicht is voor accounts buiten `@soc.demo`;
- dat een rolwijziging via `PATCH users/{id}` en `POST users/{id}/access` direct zichtbaar is in een bestaande sessie;
- `400` voor onbekende waarden (`SecurityAnalyst`, `Security Analyst`, `Systeembeheerder`, `ticket intake officer`, `admin`) via `POST users`, `PATCH users/{id}` en `POST users/{id}/access`.

De sectie US-45 van `tests/smoke.mjs` controleert ook CSRF, ongeldige toewijzingen en de 2FA-plicht bij het toevoegen en intrekken van een interne rol in een bestaande sessie.

`backend/Soc.Tests/RoleValidationTests.cs` controleert de catalogus, zorgvuldig gescheiden procesrechten en de expliciete platformtoewijzing.

## 5. Meerdere rollen (US-45)

Een gebruiker kan meerdere rollen hebben, ook binnen dezelfde scope. `RolePolicy.AllowsAsync` geeft toestemming zodra één effectieve rol de handeling toestaat voor precies die combinatie van `TenantId` en `ScopeId`. Een analistrol in scope A geeft dus geen analyserechten in scope B. `Beheerder` is uitsluitend een platformrol.

De vervolgmigratie `ExplicitRoleAssignments` zet de bekende oude accountrol en eventuele tussenliggende `ScopedRoles` om naar expliciete `RoleAssignment`-rijen. De oorspronkelijke koppeling in `platform.Assignments` behoudt haar ID, tenant en scope. Aanvullende rollen krijgen een eigen rij. Een onbekende oude rol behoudt de oorspronkelijke koppeling zonder rechten. Een samengestelde foreign key controleert dat de scope bij de tenant hoort. Als een oude koppeling daarmee strijdig is, stopt de migratie zodat de eigenaar die koppeling kan corrigeren. De migratie behoudt Identity-accounts, hashes en 2FA-gegevens. Gebruik een back-up van vóór de migratie voor terugval.

Bestaande actieve beheerders krijgen een aparte platformtoewijzing zonder auditrecht. Toekenning en intrekking lopen via `POST /api/v1/users/{id}/platform-role` met `{ "managePlatform": true, "canReadAudit": true }`. Beide velden zijn verplicht. Gebruik `true` en `false` voor beheer zonder auditinzage en tweemaal `false` voor intrekking. Auditinzage zonder beheer wordt geweigerd. De backend registreert wijzigingen in de platformaudit. Alleen het expliciet geconfigureerde rooktestaccount krijgt auditinzage bij een verse demo-installatie.

`RolePolicy.EffectiveRolesAsync` leest de rollen voor de opgegeven tenant en scope. Bij een inactief account, een inactieve tenant of ontbrekende/onjuiste scopekoppeling is die verzameling leeg.

Een beheerder vervangt alle scopegebonden rollen van een ander actief account via `POST /api/v1/users/{id}/scoped-roles`:

```json
{
  "grants": [
    { "tenantId": "11111111-1111-1111-1111-111111111111", "scopeId": "22222222-2222-2222-2222-222222222222", "role": "Analist" }
  ]
}
```

Stuur de volledige gewenste lijst voor alle tenants en scopes, of `{ "grants": [] }` om alle scopegebonden rollen in te trekken. Een toewijzing moet een geldige scoperol en een bij de actieve tenant horende scope bevatten. Identieke toewijzingen zijn ongeldig. De rol `Klant` mag in meerdere scopes van maximaal één tenant voorkomen.

Beide POST-endpoints vereisen platformbeheer, de sessiecookie en `X-CSRF-TOKEN` van `GET /api/v1/auth/csrf`. Eigen rechten wijzigen en ongeldige invoer geven `400`. Een ontbrekend, verwijderd of inactief doelaccount geeft `404`. Bij succes ontvangt de client de bijgewerkte gebruiker met `scopedRoles`.

Het bestaande gebruikersbeheer behoudt scopes van behouden klanten en gebruikt voor een nieuwe klant de eenduidige standaardscope `Algemeen`. Bij een nieuw beheerdersaccount of een rolwijziging naar `Beheerder` maakt de backend zo nodig een platformtoewijzing zonder auditrecht aan. Bij een overstap van `Beheerder` naar een andere rol verwijdert het die toewijzing.

US-47 gebruikt het contract in `frontend/src/services/scopedRoleService.ts`. Met `loadRoleScopes` kan een platformbeheerder de scopes van actieve tenants ophalen via `GET /api/v1/users/role-scopes`. Gebruik `ScopedRolePicker` met die opties en de huidige rollen als gecontroleerde waarde. Geef de bijgewerkte lijst aan `replaceScopedRoles` om hem op te slaan. Gebruik `changePlatformRole` afzonderlijk voor platformrechten.

US-48 kan een via `SocService.UserAsync` gecontroleerde gebruiker combineren met `RolePolicy.AllowsAsync` en daarna de object- en toewijzingscontrole toepassen. `GET /api/v1/me/access/{tenantId}/{scopeId}` levert dezelfde scopegebonden rechten aan clients. Een ontbrekende scope of scope zonder toewijzing geeft `404`.

Voor US-04 is `ScopePermission.ViewWorkQueue` beschikbaar via dezelfde matrix. `GET /api/v1/me/access/{tenantId}/{scopeId}/work-queue` geeft `204` bij toestemming, `403` bij een toegewezen scope zonder werkvoorraadrecht of bij ontbrekende verplichte 2FA en `404` zonder toegang tot de scope. Een niet-ingelogde gebruiker krijgt `401`. `auth/me` levert `permissions.workQueueScopes` voor de UI. Daarmee zijn de toegangscontrole en navigatie zelfstandig te testen.

De roltoewijzingen staan in het SQL Server-schema `platform`. Zie [Werkvoorraad](WORKQUEUE.md#3-rol--en-objecttoegang) voor de toepassing op de gedeelde workflowtabellen en [Installatie](INSTALLATIE.md#workflowgegevens-overzetten-naar-gedeelde-tabellen) voor het migratiepad.

## 6. Geautomatiseerde acceptatietests

| Test | Bestand en methode | Verwacht |
| --- | --- | --- |
| T01 / AC01 | `RoleValidationTests` · `AllValidRoles_AreAcceptedByRoleValidation`, `UnknownRoles_AreRejectedByRoleValidation`, `ProcessPermissions_GrantOnlyDefinedActions` | Alleen de bestaande rolwaarden en vastgelegde handelingen worden geaccepteerd. |
| T02 / AC02 | `ScopedRoleTests.UpgradePreservesIdentityAndAuthorizesRolesOnlyInTheirScope` | Rollen blijven gescheiden per klant en scope. SQL weigert een dubbel, onbekend of niet-passend record. |
| T03 / AC03 | `RoleValidationTests.WorkQueuePermission_FollowsTheRoleMatrix`, `RoleAuthorizationIntegrationTests.WorkQueueAccess_FollowsEachRoleAfterIdentityLogin`, `RoleAuthorizationIntegrationTests.CurrentAssignmentsProtectScopeManagementAndAuditEndpoints`, `frontend/tests/navigation.test.ts` | De werkvoorraad is uitsluitend bereikbaar voor Analist en Senior analist binnen de toegewezen tenant/scope en met de vereiste 2FA. Navigeer met dezelfde serverrechten en controleer wijzigingen in een bestaande sessie. |
| T04 / AC04 | `RoleAuthorizationIntegrationTests.PlatformAccountWithoutTwoFactorCannotAccessProtectedEndpoints`, `RoleAuthorizationIntegrationTests.CurrentAssignmentsProtectScopeManagementAndAuditEndpoints` | Beschermde HTTP-aanroepen geven de juiste status. Geweigerde wijzigingen laten de databaserijen intact. |
| T05 / AC05 | `ScopedRoleTests.UpgradePreservesIdentityAndAuthorizesRolesOnlyInTheirScope` | De echte migratie behoudt Identity, wachtwoord, 2FA en geldige koppelingen. |

`frontend/tests/scopedRoleSelection.test.ts` controleert de gedeelde rolkeuze op combineren, verwijderen en voorkomen van dubbelen binnen één scope. Rollen in andere scopes blijven behouden.
