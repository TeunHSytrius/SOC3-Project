# Alertdetails: van US-05A naar API (US-04, overdracht naar US-05)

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
| Bron-IP | — | — | — | Open: komt uit `NormalizedPayload` (US-02). Getoond als "Nog niet beschikbaar". |
| Classificatie | `classification` | `Triage` (tekst) | `TriageOutcome` (enum) | Gerealiseerd als tekst; zie open punt 3 |
| Verantwoordelijke | `item.ownerName` + `item.responsibleFor` | Leidende eigenaar (alert, ticket of onderzoek) | `OwnerUserId` | Gerealiseerd; naam via de gebruiker |
| Deadline | `item.deadline` | `Deadline` | `ResponseDueAt` | Gerealiseerd; berekening hoort bij US-08 |
| SLA-status | `item.slaStatus` | — | — | Open: US-08 |
| Ticket, onderzoek | `item.ticketNumber`, `item.ticketStatus`, `item.investigationStatus` | `Case`, `Case.Investigation` | — | Gerealiseerd (alleen-lezen) |
| Statusgeschiedenis | `history[]` | `History` (`AlertEvent`) | Tenant-audit / tijdlijn | Gerealiseerd |

Nog niet getoond, maar beschikbaar: `firstHandledAt` (TO §4.2, §9.1). Voor latere wijzigacties is `RowVersion` nodig (TO §6.4).

## 3. Open punten voor US-05

1. **Statussen.** De backend kent `New`, `PendingReview`, `UnderReview`, `Escalated`, `Dismissed` en `Resolved`. Het TO noemt `New`, `InProgress`, `LinkedToCase` en `Closed`. Vóór US-05 moet worden besloten welke lijst leidend is.
2. **Prioriteit.** De backend heeft 5 niveaus. De schermteksten (`Kritiek`, `Urgent`, `Hoog`, `Gemiddeld`, `Laag`) staan in `workQueue.ts` en moeten door het team worden bevestigd.
3. **Classificatie.** De backend slaat `Triage` als vrije tekst op, het TO beschrijft een enum (`FalsePositive`, `ExpectedActivity`, `Investigate`, `ConfirmedIncident`). De demo gebruikt die enumnamen als tekst.
4. **Twee alertmodellen.** Naast `Entities.Alert` (tenantschema) bestaat `Domain.Entities.Alert` (domain-schema). Dit document gaat uit van het tenantmodel; de integratie volgt in US-46 (PR #85).
5. **Eén detailvoorziening.** US-05 kan het detailendpoint uit US-04 uitbreiden in plaats van een tweede te bouwen, bijvoorbeeld met tickets of onderzoeken als eigen detail, observables en wijzigacties. De objectautorisatie (`404` voor onbekend en onbevoegd) blijft dan op één plek.

## 4. Testen

```bash
cd frontend && npm test && npm run build
SOC_SQL_TEST_CONNECTION='…' dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter WorkQueueTests
```

De smoke-test (`tests/smoke.mjs`, sectie "US-04 Werkvoorraad") opent details als Senior analist en Analist en controleert de `404` voor andermans werk en een onbekend ID.
