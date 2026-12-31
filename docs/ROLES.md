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

Deze mapping en de onderstaande rechtenmatrix beschrijven de technisch geïmplementeerde afspraken voor US-45. Thijs Dronkers heeft de volledige rollenmapping en rechtenmatrix goedgekeurd op 31 december 2026, zoals vastgelegd in commit `68439b9`, zonder inhoudelijke wijzigingen. De goedkeuring omvat bestaande en nieuwe procesrollen, effectieve bevoegdheden en de mapping van gemigreerde roltoewijzingen. Dit is de goedkeuring van de rollenmapping en rechtenmatrix; het is geen afzonderlijke goedkeuring van PR #95 of van de opdrachtgever.

## 3. Wat iedere rol nu mag

De centrale `RolePolicy` kent de volgende handelingen toe binnen een geldige tenant en scope:

| Controle | Rollen | Gebruikt voor |
| --- | --- | --- |
| Intake | `Ticket Intake Officer` | Meldingen registreren en doorzetten naar analyse |
| Analyse | `Analist`, `Senior analist` | Onderzoek lezen, classificeren, bevindingen vastleggen en oplossingen valideren |
| Werkvoorraad openen | `Analist`, `Senior analist`, `Security Coordinator`, `SOC-teamleider`, `System Owner` | [Zichtbaarheid per rol en object](WORKQUEUE.md#3-rol--en-objecttoegang) |
| Coördinatie | `Security Coordinator` | Prioriteren en een System Owner toewijzen |
| Uitvoering | `System Owner` | Toegewezen werk uitvoeren en resultaten vastleggen |
| Vrijgegeven informatie lezen | `Klant`, `Accountmanager`, `Analist`, `Senior analist` | Vrijgegeven informatie binnen expliciet toegewezen scopes |
| Platformbeheer | Expliciete `PlatformRoleAssignment` | Gebruikers, klantorganisaties, toegang, bronnen en API-sleutels beheren |
| Platformaudit lezen | Platformtoewijzing met `CanReadAudit` | Bestaand auditendpoint |

`SOC-teamleider` heeft via `RolePolicy.Allows` werkvoorraadtoegang. De afzonderlijke [SLA-rapportage](SLA-REPORTING.md) gebruikt de teamleiderstoewijzingen per tenant en scope. Geen enkele rol verleent het recht om te heropenen. Voor handelingen buiten de matrix geeft `RolePolicy.Allows` geen toestemming. Operationele endpoints controleren daarnaast de objecttoewijzing en eventuele vrijgave.

De geïmplementeerde werkvoorraadweergave wordt per toegewezen tenant en scope gecombineerd. De uiteindelijke zichtbaarheid van alerts en tickets wordt daarnaast per object gecontroleerd.

| Rol | Werkvoorraadweergave |
| --- | --- |
| `Analist` | Eigen werk |
| `Senior analist` | Toegewezen scope |
| `Security Coordinator` | Toegewezen scope |
| `SOC-teamleider` | Toegewezen scope |
| `System Owner` | Uitsluitend toegewezen tickets, met beperkte detailweergave |
| Overige rollen | Geen werkvoorraad |

De implementatie en goedgekeurde mapping beschrijven de huidige bevoegdheden. Eventuele uitbreiding van de velden voor System Owners en een recht op heropening vragen een afzonderlijk ontwerpbesluit.

De backend leest de toewijzingen bij ieder verzoek opnieuw. Een bestaande sessie verliest ingetrokken rechten direct. De navigatie volgt bij het opnieuw ophalen van `auth/me`.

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

`AddScopedRoles` en `ExplicitRoleAssignments` blijven afzonderlijke migraties, in die volgorde. `AddScopedRoles` introduceert de tijdelijke structuur voor roltoewijzingen; `ExplicitRoleAssignments` zet de bekende oude accountrol en eventuele tussenliggende `ScopedRoles` om naar expliciete `RoleAssignment`-rijen. Beide migraties zijn al gedeeld via de featurebranch. Herschrijven of samenvoegen van de migratiegeschiedenis kan botsen met migratie-ID's die bestaande installaties al hebben toegepast en kan upgrades verstoren. Daarom blijft de gedeelde geschiedenis behouden en wordt de volgende stap als een nieuwe migratie toegevoegd.

De tweede migratie behoudt de oorspronkelijke koppeling in `platform.Assignments`, inclusief ID, tenant en scope. Aanvullende rollen krijgen een eigen rij. Een onbekende oude rol behoudt de oorspronkelijke koppeling zonder rechten. Een samengestelde foreign key controleert dat de scope bij de tenant hoort. Als een oude koppeling daarmee strijdig is, stopt de migratie zodat de eigenaar die koppeling kan corrigeren. De migraties behouden Identity-accounts, hashes en 2FA-gegevens. Gebruik een back-up van vóór de migratie voor terugval.

Bestaande actieve beheerders krijgen een aparte platformtoewijzing zonder auditrecht. Toekenning en intrekking lopen via `POST /api/v1/users/{id}/platform-role` met `{ "managePlatform": true, "canReadAudit": true }`. Beide velden zijn verplicht. Gebruik `true` en `false` voor beheer zonder auditinzage en tweemaal `false` voor intrekking. Auditinzage zonder beheer wordt geweigerd. Alleen een actuele platformbeheerder met `CanReadAudit` mag auditinzage verlenen of intrekken. Een beheerder zonder dat recht kan ook geen auditaccount wijzigen, deactiveren of verwijderen via het gewone gebruikersbeheer. Deze verzoeken geven `403`. Een transactieslot voorkomt dat twee beheerders gelijktijdig elkaars toegang intrekken. De backend controleert de actor opnieuw in de database en bewaart wijziging en auditregistratie samen. Zelfwijziging is uitgesloten. De laatste actieve platformbeheerder moet behouden blijven. Zie [eerste auditaccount](INSTALLATIE.md#eerste-auditaccount-bij-een-bestaande-installatie). Alleen het expliciet geconfigureerde rooktestaccount krijgt auditinzage bij een verse demo-installatie.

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

Bij `PATCH /api/v1/users/{id}` en `POST /api/v1/users/{id}/access` vervangt een gewijzigde hoofdrol de oude rollen voor de behouden klanten. Per klant blijven de primaire scopekoppelingen behouden. Zijn er alleen expliciete toewijzingen, dan blijft één koppeling per bestaande scope over. Een nieuwe klant vereist precies één standaardscope `Algemeen`. Een profielwijziging met dezelfde hoofdrol en klanten laat de expliciete rollen intact. Een weggelaten klant verliest alle koppelingen.

Bij een overstap naar `Beheerder` maakt de backend zo nodig een platformtoewijzing zonder auditrecht aan. Bij een hoofdrolwijziging naar een scoperol vervalt een eventuele platformtoewijzing. Het afzonderlijke scoped-role-endpoint laat platformrechten intact.

US-45 levert `ScopedRolePicker` en het contract in `frontend/src/services/scopedRoleService.ts` als geïmplementeerde bouwstenen. Integratie in het gebruikersbeheerscherm valt onder US-47. Met `loadRoleScopes` haalt een platformbeheerder scopes van actieve tenants op via `GET /api/v1/users/role-scopes`. US-47 kan `ScopedRolePicker` met die opties en de huidige rollen als gecontroleerde waarde gebruiken. De volledige gewenste lijst wordt met `replaceScopedRoles` opgeslagen; `changePlatformRole` beheert platformrechten afzonderlijk. Dit beschrijft het technische contract en bevestigt geen formele acceptatie van US-47.

Voor US-48 biedt `GET /api/v1/me/access/{tenantId}/{scopeId}` de scopegebonden rechten aan clients. De route gebruikt de gecontroleerde gebruiker en dezelfde rolmatrix; operationele endpoints blijven ook object- en toewijzingscontroles toepassen. Een ontbrekende scope of scope zonder toewijzing geeft `404`. Dit beschrijft het geïmplementeerde contract en is geen formele acceptatie van US-48.

Voor US-04 is `ScopePermission.ViewWorkQueue` beschikbaar via dezelfde matrix. `GET /api/v1/me/access/{tenantId}/{scopeId}/work-queue` geeft `204` bij toestemming, `403` bij een toegewezen scope zonder werkvoorraadrecht of bij ontbrekende verplichte 2FA en `404` zonder toegang tot de scope. Een niet-ingelogde gebruiker krijgt `401`. `auth/me` levert `permissions.workQueueScopes` voor de UI. Daarmee zijn de toegangscontrole en navigatie zelfstandig te testen.

De roltoewijzingen staan in het SQL Server-schema `platform`. Zie [Werkvoorraad](WORKQUEUE.md#3-rol--en-objecttoegang) voor de toepassing op de gedeelde workflowtabellen en [Installatie](INSTALLATIE.md#workflowgegevens-overzetten-naar-gedeelde-tabellen) voor het migratiepad.

## 6. Geautomatiseerde acceptatietests

Zie het [testbewijs voor PR #95](US-45-TESTBEWIJS.md) voor de omgeving, opdrachten en resultaten per criterium.

| Test | Bestand en methode | Verwacht |
| --- | --- | --- |
| T01 / AC01 | `RoleValidationTests` · `AllValidRoles_AreAcceptedByRoleValidation`, `UnknownRoles_AreRejectedByRoleValidation`, `ProcessPermissions_GrantOnlyDefinedActions` | Alleen de bestaande rolwaarden en vastgelegde handelingen worden geaccepteerd. |
| T02 / AC02 | `RoleAuthorizationIntegrationTests.ProfileKeepsExplicitRolesAndBothRoleChangeRoutesRevokeLiveAccess`, `ScopedRoleTests.UpgradePreservesIdentityAndAuthorizesRolesOnlyInTheirScope` | Rollen blijven gescheiden per klant en scope. SQL weigert een dubbel, onbekend of niet-passend record. |
| T03 / AC03 | `RoleValidationTests.WorkQueuePermission_FollowsTheRoleMatrix`, `RoleAuthorizationIntegrationTests.WorkQueueAccess_FollowsEachRoleAfterIdentityLogin`, `RoleAuthorizationIntegrationTests.CurrentAssignmentsProtectScopeManagementAndAuditEndpoints`, `frontend/tests/navigation.test.ts` | De vijf toegestane rollen krijgen de juiste weergave binnen de toegewezen tenant en scope, ook bij Alle klanten en met de vereiste 2FA. Navigeer met dezelfde serverrechten en controleer wijzigingen in een bestaande sessie. |
| T04 / AC04 | `RoleAuthorizationIntegrationTests.ConcurrentRevocationsLeaveOneActiveAdministrator`, `RoleAuthorizationIntegrationTests.PlatformAccountWithoutTwoFactorCannotAccessProtectedEndpoints`, `RoleAuthorizationIntegrationTests.CurrentAssignmentsProtectScopeManagementAndAuditEndpoints` | Beschermde HTTP-aanroepen geven de juiste status. Geweigerde wijzigingen laten de databaserijen intact. |
| T05 / AC05 | `ScopedRoleTests.UpgradePreservesIdentityAndAuthorizesRolesOnlyInTheirScope` | De echte migratie behoudt Identity, wachtwoord, 2FA en geldige koppelingen. |

`frontend/tests/scopedRoleSelection.test.ts` controleert de gedeelde rolkeuze op combineren, verwijderen en voorkomen van dubbelen binnen één scope. Rollen in andere scopes blijven behouden.
