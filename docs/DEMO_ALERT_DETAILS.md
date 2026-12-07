# Demo-alertdetails en latere API-velden (US-05A)

Dit document beschrijft welke velden de demo-detailweergave van een alert toont, waar die nu vandaan komen en welk veld ze later uit de API moeten krijgen. Het is bedoeld voor wie US-05 (de echte detailweergave met API-koppeling) oppakt.

## 1. Afbakening

US-05A breidt alleen de bestaande demo-detailweergave uit. Alle gegevens komen uit vaste, als voorbeeld gemarkeerde fixtures in de frontend. Er is geen detailendpoint, geen echte historie en geen autorisatie op alertniveau. Die onderdelen blijven in US-05.

| Bestand | Rol |
| --- | --- |
| `frontend/src/features/demo/demoAlerts.ts` | Types (`DemoAlert`, `DemoAlertHistoryEvent`) en fixtures |
| `frontend/src/features/demo/DemoAlertDetails.tsx` | Detailweergave, toont ontbrekende velden als "Nog niet beschikbaar" |
| `frontend/src/features/demo/DemoAlertTimeline.tsx` | Statusgeschiedenis, oud naar nieuw |
| `frontend/src/features/demo/demoAlertDetailUtils.ts` | Opzoeken van een alert en sorteren van de historie |
| `frontend/tests/demoAlertDetails.test.ts` | Unit-tests voor ontbrekende gegevens, onbekend ID en tijdlijn |

## 2. Velden en hun latere bron

De backendkolom verwijst naar `Soc.Data.Entities.Alert` in het klantschema (tenant). Het TO verwijst naar Technisch ontwerp v1.4.

| Demoveld | Getoond als | Nu | Backend (`Entities.Alert`) | TO v1.4 | Opmerking |
| --- | --- | --- | --- | --- | --- |
| `id` | (in de URL) | `demo-<klant>-<n>` | `Id` (Guid) | `Id` | Wordt een GUID. |
| `number` | Kop | `DEMO-1001` e.v. | `Number` | — | |
| `title` | Titel | Fixture | `Title` | `Title` | |
| `description` | Omschrijving | Fixture | `Description` | — | |
| `source` | Bron | Vrije tekst | `Source` | `SourceIntegrationId` | Later naam van de geregistreerde bron (US-03A/B). |
| `organizationName` | Organisatie | Gekozen klant | — | — | Komt uit de werkruimtecontext, niet uit de alert. Tenanttabellen hebben geen `TenantId` (TO §6.3). |
| `receivedAt` | Ontvangen | Vaste referentiedatum | `CreatedAt` | `ReceivedAt` | Door de server ingevuld. `OccurredAt` (tijd bij de bron) is een apart veld. |
| `priority` | Badge | 4 niveaus | `Priority` (`PriorityLevel`, 5 niveaus) | — | Zie open punt 2. |
| `status` | Badge | 3 statussen | `Status` (`AlertStatus`) | `AlertStatus` | Zie open punt 1. |
| `sourceIp` | Voorbeeld-IP | Fixture | — | — | Geen eigen kolom. Komt later uit `RawPayload` of `NormalizedPayload` (OCSF, US-02). |
| `classification` | Classificatie | Optioneel | `Triage` (tekst) | `TriageOutcome` (enum) | Zie open punt 3. |
| `owner` | Eigenaar | Optioneel, voorbeeldnaam | `OwnerId` + `Owner` | `OwnerUserId` | Naam ophalen via de gebruiker, niet als losse tekst opslaan. |
| `deadline` | Deadline | Optioneel | `Deadline` (verplicht) | `ResponseDueAt` | In de echte API altijd gevuld (SLA, TO §9.1). "Nog niet beschikbaar" geldt dan alleen voor de demo. |
| `history[]` | Statusgeschiedenis | Optioneel | `History` (`AlertEvent`: `At`, `Actor`, `Text`) | Tenant-audit / tijdlijn | Zelfde vorm als `DemoAlertHistoryEvent`. |

Nog niet getoond, maar wel relevant voor US-05: `FirstHandledAt` (eerste keer oppakken, TO §4.2 en §9.1), `CaseId` (gekoppelde case) en `RowVersion` (nodig voor latere wijzigacties, TO §6.4).

## 3. Open punten voor US-05

1. **Statussen.** De demo gebruikt `Nieuw`, `In beoordeling` en `Afgehandeld` (= `New`, `UnderReview`, `Resolved` in de huidige backend-enum). De backend kent ook `PendingReview`, `Escalated` en `Dismissed`. Het TO noemt daarentegen `New`, `InProgress`, `LinkedToCase` en `Closed`. Vóór US-05 moet worden besloten welke lijst leidend is.
2. **Prioriteit.** De demo heeft 4 niveaus (Kritiek, Hoog, Gemiddeld, Laag), de backend 5 (`Low`, `Moderate`, `High`, `Urgent`, `Immediate`). De vertaling naar schermteksten moet worden vastgelegd.
3. **Classificatie.** Het is nog niet bepaald of de demo-classificatie overeenkomt met de triage-uitkomst. De backend slaat `Triage` als vrije tekst op, het TO beschrijft een enum (`FalsePositive`, `ExpectedActivity`, `Investigate`, `ConfirmedIncident`).
4. **Twee alertmodellen.** Naast `Entities.Alert` (tenantschema) bestaat `Domain.Entities.Alert` (domain-schema). Welk model leidend is, wordt in US-46 bepaald. Deze tabel gaat uit van het tenantmodel, omdat de ingestketen (US-01, US-03B) daarop aansluit.
5. **Autorisatie.** De demo zoekt alleen binnen de gekozen klant, dus een ID van een andere klant geeft "Melding niet gevonden". De echte API moet dit in de backend afdwingen en dezelfde 404 geven als bij een onbekend ID (TO §8.1).

## 4. Testen

```bash
cd frontend
npm test
npm run build
```

De tests staan in `frontend/tests/demoAlertDetails.test.ts` en gebruiken de vaste fixtures. Terugnavigatie, toetsenbordbediening en de weergave op desktop en tablet zijn handmatig gecontroleerd.
