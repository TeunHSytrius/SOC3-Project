# Alertdetails: van US-05A naar API (US-04) en echte detailpagina (US-05)

Dit document volgt op `DEMO_ALERT_DETAILS.md` uit US-05A. Het beschrijft welke detailvelden nu uit de API komen, welke onderdelen van US-05A zijn hergebruikt, en wat er voor US-05 openstaat. Het is bedoeld voor wie US-05 oppakt.

## 1. Wat er van US-05A is hergebruikt

US-05A bouwde een detailweergave op frontend-fixtures, met de velden al gekoppeld aan het tenantmodel. US-04 vervangt die fixtures door het detailendpoint `GET /api/v1/workqueue/{organizationId}/{alertId}` (zie [WORKQUEUE.md](WORKQUEUE.md) §1.2). De onderdelen zijn gemigreerd en niet opnieuw gebouwd:

| US-05A (demo) | Nu (US-04) | Wijziging |
| --- | --- | --- |
| `DemoAlertDetails.tsx` | `features/workqueue/WorkQueueDetails.tsx` | Zelfde opbouw (badges, omschrijving, velden, "Nog niet beschikbaar"), gevuld uit de API |
| `DemoAlertTimeline.tsx` | `features/workqueue/AlertTimeline.tsx` | Zelfde tijdlijn, nu gevoed door `Alert.History` |
| `sortHistoryOldestFirst()` | `workQueue.ts` | Ongewijzigd |
| `findDemoAlert()` (alleen binnen de klant zoeken) | Backend: dezelfde zichtbaarheid als de lijst, `404` | Isolatie zit nu in de backend in plaats van in de frontend |
| `demoAlertDetails.test.ts` | `tests/alertDetails.test.ts` en `WorkQueueTests` (backend) | Tijdlijntests zijn ongewijzigd overgenomen. De tests voor een onbekend ID, een andere klant en ontbrekende velden zijn naar de backend verhuisd. |
| `DemoAlertHistoryEvent` | `WorkQueueHistoryEvent` / backend `AlertEvent` | Zelfde vorm (`at`, `actor`, `text`) |

## 2. Velden en hun bron

| Getoond als | Bron in de API | Backend (`Entities.Alert`) | TO v1.4 | Status |
| --- | --- | --- | --- | --- |
| Titel, nummer | `item.title`, `item.number` | `Title`, `Number` | `Title` | Gerealiseerd |
| Omschrijving | `description` | `Description` | — | Gerealiseerd |
| Bron | `item.source` | `Source` | `SourceIntegrationId` | Vrije tekst; later de naam van de geregistreerde bron (US-03A/B) |
| Organisatie | `item.organizationName` | — (werkruimte) | — | Gerealiseerd |
| Ontvangen | `item.receivedAt` | `CreatedAt` | `ReceivedAt` | Gerealiseerd |
| Opgetreden bij de bron | `occurredAt` | `OccurredAt` | — | Gerealiseerd, vaak nog leeg |
| Prioriteit, status | `item.priority`, `item.status` | `Priority`, `Status` | `AlertStatus` | Gerealiseerd; zie open punten 1 en 2 |
| Bron-IP | `sourceIp` | `NormalizedPayload` (`src_endpoint.ip`) | — | Gerealiseerd (US-05); leeg zolang er geen normalisatie is (US-02) |
| Originele gegevens | `original`, `originalTruncated` | `RawPayload` | `RawPayload` | Gerealiseerd (US-05); platte tekst, max. 64 KB |
| OCSF-velden | `ocsfFields` | `NormalizedPayload` | `NormalizedPayload` | Gerealiseerd (US-05); vaste lijst, alleen aanwezige velden |
| Ticket | `ticket` | `Case` (eigen waarden) | — | Gerealiseerd (US-05) |
| Classificatie | `classification` | `Triage` (tekst) | `TriageOutcome` (enum) | Gerealiseerd als tekst; zie open punt 3 |
| Verantwoordelijke | `item.ownerName` + `item.responsibleFor` | Leidende eigenaar (alert, ticket of onderzoek) | `OwnerUserId` | Gerealiseerd; naam via de gebruiker |
| Deadline | `item.deadline` | `Deadline` | `ResponseDueAt` | Gerealiseerd; berekening hoort bij US-08 |
| SLA-status | `item.slaStatus` | — | — | Open: US-08 |
| Ticket, onderzoek | `item.ticketNumber`, `item.ticketStatus`, `item.investigationStatus` | `Case`, `Case.Investigation` | — | Gerealiseerd (alleen-lezen) |
| Statusgeschiedenis | `history[]` met `origin` | `History` (`AlertEvent`) en `Case.Entries` (`CaseEvent`) | Tenant-audit / tijdlijn | Gerealiseerd; ticketregels sinds US-05 |

Nog niet getoond, maar beschikbaar: `firstHandledAt` (TO §4.2, §9.1). Voor latere wijzigacties is `RowVersion` nodig (TO §6.4).

## 3. Open punten voor US-05

1. **Statussen.** De backend kent `New`, `PendingReview`, `UnderReview`, `Escalated`, `Dismissed` en `Resolved`. Het TO noemt `New`, `InProgress`, `LinkedToCase` en `Closed`. Vóór US-05 moet worden besloten welke lijst leidend is.
2. **Prioriteit.** De backend heeft 5 niveaus. De schermteksten (`Kritiek`, `Urgent`, `Hoog`, `Gemiddeld`, `Laag`) staan in `workQueue.ts` en moeten door het team worden bevestigd.
3. **Classificatie.** De backend slaat `Triage` als vrije tekst op, het TO beschrijft een enum (`FalsePositive`, `ExpectedActivity`, `Investigate`, `ConfirmedIncident`). De demo gebruikt die enumnamen als tekst.
4. **Twee alertmodellen.** Naast `Entities.Alert` (tenantschema) bestaat `Domain.Entities.Alert` (domain-schema). Dit document gaat uit van het tenantmodel; de integratie volgt in US-46 (PR #85).
5. **Eén detailvoorziening.** Opgelost in US-05: het detailendpoint uit US-04 is uitgebreid, er is geen tweede gebouwd. Observables (US-13) en wijzigacties (US-06/07/15/38) kunnen hier later op aansluiten.

## 5. Aanpak US-05

US-04 leverde het detailendpoint, de objectautorisatie (`404` voor onbekend en onbevoegd), de leesaudit en de tijdlijn. US-05 bouwt daarop voort en maakt geen tweede detailvoorziening of eigen autorisatie (afbakening op de kaart).

### 5.1 Wat er nog ontbreekt per acceptatiecriterium

| AC | Al aanwezig (US-04) | Nog te doen in US-05 |
| --- | --- | --- |
| AC01 | Bron, ontvangsttijd, klant, omschrijving; ontbrekend = "Nog niet beschikbaar" | Originele alertgegevens (`RawPayload`) en aanwezige OCSF-velden uit `NormalizedPayload`; Bron-IP uit `src_endpoint.ip` |
| AC02 | Classificatie, prioriteit, eigenaar, deadline, status, alerthistorie | Ticketgegevens (titel, status, prioriteit, eigenaar, deadline) en tickethistorie (`CaseEvent`) in dezelfde tijdlijn |
| AC03 | Zelfde zichtbaarheid als de lijst: klant, scope en leidende verantwoordelijke | Negatieve tests per variant uit T03; aansluiten op de centrale rechten van US-45 zodra die op develop staan |
| AC04 | Leesaudit (platform en tenant), `404` voor onbekend ID | Geen audit bij geweigerde of onbekende verzoeken aantonen; laad-, fout- en traag-toestanden in de frontend testen |

### 5.2 Ontwerpkeuzes

1. **Eén endpoint.** `GET /api/v1/workqueue/{organizationId}/{alertId}` wordt uitgebreid (open punt 5). De toegangsregel blijft op één plek (`WorkQueueService.Visible`).
2. **Originele gegevens.** De API geeft `RawPayload` als tekst terug, met een maximum van 64 KB en een vlag `originalTruncated`. De frontend toont het als platte tekst in een inklapbaar blok. React escapet de inhoud, dus er wordt geen HTML uit de payload uitgevoerd (OWASP A03).
3. **OCSF-velden.** De backend leest `NormalizedPayload` en geeft alleen een vaste lijst velden terug die echt aanwezig zijn (bijvoorbeeld `class_name`, `severity`, `time`, `src_endpoint.ip`, `dst_endpoint.ip`, `device.hostname`, `metadata.product.name`). Geen genormaliseerde payload of ongeldige JSON betekent: "Nog niet genormaliseerd" en geen fout. De normalisatie zelf valt onder US-02.
4. **Ticket.** Als de melding aan een ticket gekoppeld is, komt er een ticketblok bij. De tickethistorie wordt met de alerthistorie samengevoegd tot één tijdlijn (oudste eerst), met per regel de herkomst (melding of ticket).
5. **Niets verzinnen.** Lege velden blijven leeg en worden getoond als "Nog niet beschikbaar". SLA-status blijft leeg tot US-08.

### 5.3 Stappen

1. Backend: DTO uitbreiden (originele gegevens, OCSF-velden, ticket, tickethistorie) met SQL-integratietests voor T01, T02 en T03.
2. Backend: tests dat onbekende en onbevoegde verzoeken geen gegevens en geen leesaudit opleveren (T03, T04).
3. Frontend: detailpagina uitbreiden met de bestaande componenten (`Panel`, `Badge`, `AlertTimeline`); laad-, fout-, `404`- en traag-toestanden met unit-tests.
4. Smoke-test en Playwright-screenshots als testbewijs; dit document, `WORKQUEUE.md` en de README bijwerken.

### 5.4 Open punten

De open punten 1 tot en met 3 hierboven (statussen, prioriteitsteksten, classificatie) blijven staan. US-05 toont de opgeslagen waarden en neemt geen besluit over de lijsten.

## 4. Testen

```bash
cd frontend && npm test && npm run build
SOC_SQL_TEST_CONNECTION='…' dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter WorkQueueTests
```

De smoke-test (`tests/smoke.mjs`, secties "US-04 Werkvoorraad" en "US-05 Alert- en ticketdetails") opent details als Senior analist en Analist en controleert de `404` voor andermans werk en een onbekend ID, de originele gegevens en OCSF-velden, het ticket met samengevoegde historie en de leesaudit.

| Test | Bewijs |
| --- | --- |
| US-05-T01 | `WorkQueueTests.Detail_ShowsOriginalPayloadAndOcsfFields_OrMarksThemMissing`, `OcsfFields_*`; smoke US-05 (T01) |
| US-05-T02 | `WorkQueueTests.Detail_ShowsLinkedTicketAndMergedHistoryOldestFirst`; smoke US-05 (T02); `tests/alertDetails.test.ts` |
| US-05-T03 | `WorkQueueTests.Detail_UnauthorizedOrUnknown_RevealsNothingAndIsNotAudited`, `Transfer_FormerResponsiblesLoseAccess…`, `ScopesWithinOneCustomer_AreIsolatedInListAndDetail`; smoke US-05 (T03) |
| US-05-T04 | `Detail_UnauthorizedOrUnknown_RevealsNothingAndIsNotAudited`, `Detail_ReturnsDescriptionClassificationAndHistoryOldestFirst_AndIsAudited`; smoke US-05 (T04); laad-, traag-, fout- en 404-toestanden handmatig met Playwright (screenshots in de PR) |

De demodata (`SocService.Demo.cs`, `InitializeAlertDetailDemoAsync`) vult een deel van de meldingen met fictieve originele gegevens, OCSF-velden en tickethistorie. Andere meldingen blijven zonder, zodat de lege toestanden zichtbaar blijven.
