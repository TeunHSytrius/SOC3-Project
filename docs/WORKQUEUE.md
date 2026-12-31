# Werkvoorraad-API (US-04)

Dit document beschrijft de werkvoorraad: de endpoints, hoe alerts, tickets en onderzoeken worden weergegeven, de rol- en objecttoegang, de audit en de paginering. Het is bedoeld voor de frontend, voor US-05 (details) en voor vervolgstories die records aan de werkvoorraad toevoegen.

## 1. Endpoints

Beide endpoints vereisen een ingelogde sessie en naleving van het [2FA-beleid](ROLES.md#1-rolwaarden).

### 1.1 Lijst: `GET /api/v1/workqueue`

| Parameter | Type | Standaard | Betekenis |
| --- | --- | --- | --- |
| `organizationId` | GUID | alle klanten met werkvoorraadtoegang | Beperkt tot één klant. Een klant waar je geen toegang toe hebt geeft `403`. |
| `status` | `New`, `PendingReview`, `UnderReview`, `Escalated`, `Dismissed`, `Resolved` | open werk | Filtert op de alertstatus. Zonder status alleen open werk, zie §2. |
| `priority` | `Low`, `Moderate`, `High`, `Urgent`, `Immediate` | alle | Filtert op de leidende prioriteit (§2). Records zonder prioriteit vallen buiten een prioriteitsfilter. |
| `from`, `to` | ISO 8601-tijdstip met tijdzone | geen | Inclusieve grenzen op de ontvangsttijd. De frontend zet een gekozen dag om naar begin en einde van die dag in lokale tijd. |
| `sort` | `oldest`, `newest`, `priority` | `oldest` (FIFO, TO §4.2 en §9.1) | Op ontvangsttijd, of op leidende prioriteit (hoog naar laag, daarbinnen FIFO). |
| `page`, `pageSize` | `pageSize` 1–100, `page × pageSize` ≤ 10.000 | 1, 50 (TO §7.3) | Zie §4. |

Alle filters zijn te combineren. Een onbekende waarde, `from` na `to` of een pagina buiten het venster geeft `400`. Waarden zijn hoofdlettergevoelig; getallen worden niet als status of prioriteit geaccepteerd.

```json
{
  "items": [
    {
      "id": "…",
      "number": "NOR-1005",
      "organizationId": "…",
      "organizationName": "Northstar Finance",
      "scopeId": "…",
      "title": "Verdachte PowerShell-uitvoering",
      "source": "Microsoft Defender",
      "status": "Escalated",
      "priority": "Urgent",
      "ownerId": "…",
      "ownerName": "Alex Morgan",
      "responsibleFor": "Investigation",
      "receivedAt": "2026-11-24T13:00:00+00:00",
      "deadline": "2026-11-24T14:00:00+00:00",
      "slaStatus": null,
      "ticketId": "…",
      "ticketNumber": "NOR-T-1",
      "ticketStatus": "UnderInvestigation",
      "ticketOwnerId": "…",
      "investigationStatus": "InProgress"
    }
  ],
  "page": 1,
  "pageSize": 25,
  "totalCount": 24
}
```

Ontbrekende waarden blijven `null` en worden nooit ingevuld; een lege titel of bron wordt ook `null`. `slaStatus` toont de status van de reactietijd voor een losse alert en van de afhandeltijd voor een ticket. Zonder berekende SLA-deadline blijft het veld `null`.

### 1.2 Detail: `GET /api/v1/workqueue/{organizationId}/{alertId}`

Voor een volledig detail geeft de API één record met dezelfde velden als de lijst (`item`), plus `description`, `classification` (`Alert.Triage`), `occurredAt`, `firstHandledAt` en `history` (oud naar nieuw: `at`, `actor`, `text`, `origin`).

Bij `restricted: true` gelden de beperkingen voor `AssignedTickets` in paragraaf 3. US-05 voegt aan het volledige detail de volgende velden toe.

- `original` en `originalTruncated`: de payload zoals ontvangen (`Alert.RawPayload`), als tekst en maximaal 64 KB.
- `ocsfFields` (`path`, `value`): de aanwezige velden uit een vaste lijst in `NormalizedPayload`. `null` betekent: nog niet genormaliseerd of geen geldige JSON.
- `sourceIp`: OCSF `src_endpoint.ip`, als die aanwezig is.
- `ticket`: het gekoppelde ticket met zijn eigen nummer, titel, status, prioriteit, eigenaar, deadline en onderzoeksstatus; anders `null`.
- `history` bevat ook de tickethistorie (`CaseEvent`); `origin` is `Alert` of `Ticket`.

- Werkt onafhankelijk van filters en paginering, en ook voor afgehandelde alerts die niet in de standaardlijst staan.
- De backend past dezelfde zichtbaarheid toe als de lijst (§3). Een onbekend ID, een andere klant, een andere scope of andermans werk geven allemaal dezelfde `404` (TO §8.1).
- Dit is de enige detailvoorziening; US-05 breidt hem uit en voegt geen tweede toe. Zie [ALERT_DETAILS.md](ALERT_DETAILS.md) voor de veldkoppeling en de open punten.

## 2. Alerts, tickets en onderzoeken in één werkvoorraad

De werkvoorraad heeft **één rij per alert**. Een alert is de ingang van het werk: zo komt een melding binnen en daarop wordt gefilterd. Een gekoppeld ticket en onderzoek geven context en bepalen wie verantwoordelijk is, volgens het datacontract van US-46B.

| Situatie | Leidende entiteit (`responsibleFor`) | Verantwoordelijke (`ownerId`) |
| --- | --- | --- |
| Alert zonder ticket | `Alert` | `Alert.OwnerId` (behandelaar van de melding) |
| Alert gekoppeld aan ticket, geen onderzoek of onderzoek zonder eigenaar | `Ticket` | `ResearchCase.OwnerId` (ticketverantwoordelijke) |
| Alert gekoppeld aan ticket met onderzoek met eigenaar | `Investigation` | `Investigation.OwnerId` (onderzoeksverantwoordelijke) |

Dezelfde regel bepaalt de rest van de inhoud zodra een ticket gekoppeld is (datacontract US-46B: het ticket is leidend voor de processtatus, de ticketprioriteit en de ticketdeadline):

| Veld of regel | Zonder ticket | Met gekoppeld ticket |
| --- | --- | --- |
| Open werk (standaardlijst) | Alertstatus niet `Dismissed` of `Resolved` | Ticketstatus niet `Resolved` of `Closed`, ongeacht de alertstatus |
| `priority`, prioriteitsfilter, sorteren op prioriteit | `Alert.Priority` | `ResearchCase.Priority`, of `Alert.Priority` als het ticket nog geen prioriteit heeft |
| `deadline` | `Alert.Deadline` | `ResearchCase.Deadline`, of `Alert.Deadline` als het ticket nog geen deadline heeft |
| `status` en statusfilter | Alertstatus | Alertstatus; de processtatus staat in `ticketStatus` en `investigationStatus` |

- Zo blijft een onderzoek zichtbaar zolang het ticket loopt, ook als de alert zelf al is afgehandeld. Een gesloten ticket verdwijnt uit de standaardlijst, ook als de alert nog in beoordeling staat.
- Het statusfilter blijft op de alertstatus, omdat de ticketstatus een andere waardenlijst heeft. Een apart filter op ticketstatus kan volgen met US-10.
- Na het koppelen telt de oorspronkelijke alert-eigenaar niet meer als verantwoordelijke.
- **Tickets zonder alert staan niet in de werkvoorraad.** Volgens US-46B mag een ticket tijdelijk zonder alert bestaan, zodat intake het kan opslaan vóór de koppeling. Zulke tickets horen bij de intake (Ticket Intake Officer), niet bij de werkvoorraad. Dit is vastgelegd in de test `TicketsWithoutAlert_StayInIntakeAndAreNotListed`.

De verdeling volgt het datacontract van US-46B en TO §5.4 (Werkvoorraad).

## 3. Rol- en objecttoegang

`RolePolicy.ScopedRolesAsync` levert de actuele toewijzingen voor actieve accounts en tenants. `RolePolicy.WorkQueueViewFor` bepaalt per rol de zichtbaarheid voor lijst en detail. Dezelfde regel bepaalt `ScopePermission.ViewWorkQueue` en de scopes in `auth/me`.

| Rol | Werkvoorraad |
| --- | --- |
| `Analist` (Security Analyst) | `Own` voor werk waarvoor je **nu** de leidende verantwoordelijke bent (§2): dezelfde persoon die als `ownerName` wordt getoond. Toegang en weergave volgen één regel (`Responsible()`). |
| `Senior analist`, `Security Coordinator`, `SOC-teamleider` | `Scope` voor alle alerts in de toegewezen tenants en scopes. |
| `System Owner` | `AssignedTickets` voor eigen toegewezen tickets. Lijst en detail verbergen titel, bron en onderzoeksstatus. Het beperkte detail bevat ticket- en SLA-gegevens zonder vrije tekst, classificatie, originele melding of historie. |
| `Beheerder`, `Klant`, `Accountmanager`, `Ticket Intake Officer` | `None`. Geen toegang (`403`). |

`WorkQueueService` combineert per `TenantId` en `ScopeId` de geldige rechten. `WorkQueueService.ViewFor` verwijst naar de centrale matrix. Bij `Own` plus `AssignedTickets` beslist de backend per object. Als een collega het onderzoek leidt, ziet de ticketeigenaar alleen het beperkte ticket. Leidt de analist het werk zelf, dan is het volledige detail beschikbaar. Bij beide analistrollen in dezelfde scope geldt de seniorweergave. In een andere scope met alleen `Analist` blijft de toegang beperkt tot eigen werk. Platformbeheer en auditinzage voegen geen werkvoorraadrechten toe.

Zonder enige werkvoorraadtoewijzing geven lijst en detail `403`. Met toegang elders geeft een niet-toegestane klant als lijstfilter `403` en een niet-zichtbaar detail `404`.

- **Overdracht:** voor een gebruiker met alleen `Own` in die scope volgt de toegang alleen de huidige leidende toewijzing. Bij overdracht aan een andere verantwoordelijke verliest de vorige verantwoordelijke de toegang, ook tot het detail. Een ticketeigenaar ziet het werk dus niet meer zolang een onderzoek een eigenaar heeft. Zie TO §5.4 en §8.2.
- **Klant en scope:** `TenantDbContext` filtert `workflow.Alerts`, `workflow.Cases` en `workflow.Investigations` op `TenantId`. `WorkQueueService.Visible` beperkt de alerts verder tot toegestane `ScopeId`-waarden en past daar de eigenaarscontrole toe.
- **Toewijzing:** de lijst en het detail zijn leesacties. De [tickettoewijzing](TICKET-ASSIGNMENT.md) gebruikt een afzonderlijke controle voor de Security Coordinator. Er is geen vrije zelftoewijzing of automatische FIFO-toewijzing.

## 4. Paginering

De workflowgegevens staan in gedeelde tabellen, maar de service vraagt iedere toegestane tenant afzonderlijk op met een context die op `TenantId` filtert. Iedere tenant levert de eerste `page × pageSize` records in de gekozen volgorde. De service voegt die samen in dezelfde volgorde als SQL Server (inclusief de GUID-volgorde bij gelijke tijden) en neemt daaruit de gevraagde pagina. `totalCount` is de som van de tellingen per tenant.

**Begrenzing:** `page × pageSize` mag maximaal 10.000 zijn (`WorkQueueLimits.MaxResultWindow`, hetzelfde idee als `max_result_window` in Elasticsearch).

- Per tenant worden dus nooit meer dan 10.000 rijen opgehaald, en alleen voor diepe pagina's.
- Bij de standaardpaginagrootte haalt de eerste pagina per tenant maximaal 50 rijen op.
- Wie voorbij 10.000 resultaten wil bladeren, verfijnt de filters.
- De frontend biedt geen pagina's aan buiten dit venster (`pageCount()`) en toont dan een melding.

Groeit de data, dan kan dit worden vervangen door keyset-paginering (`receivedAt` en `id` als cursor) of een gezamenlijke query over de toegestane tenants.

## 5. Audit

Geen titels, namen of andere klantinhoud; alleen filters, aantallen en ID's.

| Raadpleging | Platformaudit (`platform.Audit`) | Tenantaudit (`workflow.Audit`, gefilterd op `TenantId`) |
| --- | --- | --- |
| Lijst | `Werkvoorraad geraadpleegd`, één regel per geraadpleegde klant met `TenantId` en het aantal resultaten **van die klant**. Zonder werkvoorraadrecht wordt het verzoek vooraf geweigerd. | Eén regel per geraadpleegde scope met `ScopeId` en het aantal resultaten uit die scope |
| Detail | `Werkvoorraaditem geraadpleegd` met `TenantId`, target = alert-ID | Dezelfde actie met `ScopeId` van de alert |

Voorbeeld van een target: `status=open;priority=*;sort=oldest;page=1;results=8`.

## 6. Frontend

| Bestand | Rol |
| --- | --- |
| `features/workqueue/workQueue.ts` | Types, labels, `workQueuePath()`, `pageCount()`, selectiesleutel en `sortHistoryOldestFirst()` (uit US-05A) |
| `services/workQueueService.ts` | `loadWorkQueue()` en `loadWorkQueueDetail()` |
| `features/workqueue/useWorkQueue.ts` | Laden met de toestanden laden, fout (met opnieuw proberen) en klaar; verouderde antwoorden worden genegeerd |
| `features/workqueue/WorkQueuePage.tsx` | Pagina `/alerts` met filters, tabel, paginering, en lege, fout- en laadtoestand |
| `features/workqueue/WorkQueueDetailView.tsx` | Laadt het detail via de API; `404` wordt "Melding niet gevonden" |
| `features/workqueue/WorkQueueDetails.tsx`, `AlertTimeline.tsx` | Detailweergave en statusgeschiedenis (US-05A); ticket, originele gegevens en OCSF-velden (US-05) |
| `features/workqueue/WorkQueueDashboard.tsx` | De 5 eerstvolgende openstaande records (FIFO) op het dashboard |

Bij Alle klanten vervalt het klantfilter. De API combineert alleen toegestane scopes. Het klantfilter is de klantkeuze in de kop van de app (`state.org`). De selectie in de app bevat klant én alert-ID, zodat een detail ook na vernieuwen of buiten de huidige pagina opent.

## 7. Bewuste keuzes in de filters

- **Vrij zoeken** zit niet in de werkvoorraad. Volgens de kaart en TO bijlage A levert US-18 de zoekfunctie binnen de geautoriseerde tenant en scope.
- **Sorteren op prioriteit** is terug (`sort=priority`), nu op de leidende prioriteit. FIFO blijft de standaard.

## 8. Compatibiliteit met bestaande databases

De migratie van bestaande klantschema's staat in de [installatiehandleiding](INSTALLATIE.md#workflowgegevens-overzetten-naar-gedeelde-tabellen).

Historische verificatie van het eerdere migratiepad op 15 december 2026, op `develop` met #85 en #88:

- **Verse database:** CI en lokaal.
- **Bestaande, gevulde database:** een kopie van een lokale demodatabase van vóór #85 (drie klanten met werkvoorraad-, ticket- en auditgegevens). De app werkte de database bij het opstarten bij. Daarna slaagden de smoke-test (US-04 en US-05), `tests/audit.sql` en de Playwright-controle van de laad-, lege en fouttoestanden.

## 9. Tests

`backend/Soc.Tests/WorkQueueTests.cs`:

- **Unittests:** rolverdeling, leidende entiteit, `403` voor rollen zonder werkvoorraad, `400` voor ongeldige invoer, en het resultaatvenster.
- **SQL Server-integratietests** (met `SOC_SQL_TEST_CONNECTION`):
  - eigen toewijzing;
  - overdracht van alert naar ticket naar onderzoek, waarbij de vorige verantwoordelijke (ook de ticketeigenaar zodra het onderzoek een eigenaar heeft) de toegang tot lijst en detail verliest;
  - het gekoppelde ticket bepaalt open werk, prioriteit, deadline en sortering op prioriteit;
  - isolatie tussen klanten en tussen scopes binnen één klant;
  - tickets zonder alert staan niet in de lijst;
  - gecombineerde en lege filters;
  - paginering over twee klanten;
  - ontbrekende waarden;
  - detail met geschiedenis;
  - audit per klant en scope, met het aantal resultaten per klant;
  - de geïmplementeerde rolmatrix: lijst en detail voor alle negen rollen worden over twee tenants vergeleken met een directe query op de opslag (`RightsMatrix_ListAndDetailMatchDirectQuery_ForEveryRoleOverTwoCustomers`).

`tests/smoke.mjs`, secties "US-04 Werkvoorraad" en "US-05 Alert- en ticketdetails", controleert hetzelfde tegen de echte API, inclusief het detailendpoint en de procesrollen (Security Coordinator, Ticket Intake Officer, System Owner).

Frontend: `tests/workQueue.test.ts`, `tests/alertDetails.test.ts` (gemigreerd uit US-05A) en `tests/navigation.test.ts`.

### 9.1 Testbewijs per test-ID

| Test | Bewijs | Resultaat |
| --- | --- | --- |
| US-04-T01 | `MissingValues_AreNotInvented_AndOwnerNameIsResolved` en de overige lijsttests; smoke "US-04 Werkvoorraad" | Geslaagd voor klant, titel, bron, status, prioriteit en verantwoordelijke. De [SLA-berekening](SLA-CALCULATION.md) volgt US-08. |
| US-04-T02 | Filtertests in `WorkQueueTests`; smoke | Geslaagd |
| US-04-T03 | `RightsMatrix_ListAndDetailMatchDirectQuery_ForEveryRoleOverTwoCustomers`, `Transfer_FormerResponsiblesLoseAccess…`, `ScopesWithinOneCustomer…`; smoke (procesrollen) | Zichtbaarheid volgt de negen rollen in de matrix van paragraaf 3. |
| US-04-T04 | Sorteer- en pagineringstests; smoke | Geslaagd |
| US-04-T05 | Playwright: trage, lege en falende response, detailroute en terug, ongeldige periode | Geslaagd (verse en bestaande database) |
