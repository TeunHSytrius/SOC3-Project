# Oplossing beoordelen en uitvoeren (US-15)

Dit document beschrijft hoe een toegewezen System Owner de uitvoering van een oplossing registreert en het ticket daarna doorzet naar de analist voor validatie, of met een reden terugstuurt naar een Security Coordinator. Het is bedoeld voor de frontend en voor US-38, die de uitvoering valideert.

## 1. Uitgangspunten

| Bron                | Regel                                                                                                                 |
| ------------------- | --------------------------------------------------------------------------------------------------------------------- |
| TO 1.5 bijlage A    | US-15 legt acties vast met type, doel, uitvoerder, tijd en resultaat (§5.2).                                          |
| TO 1.5 §5.2 en §7.1 | Acties staan op dezelfde tijdlijn als de tickethistorie: een `CaseEvent` bij het ticket.                              |
| TO 1.5 §1.3         | Het platform voert geen containment uit in systemen van klanten. Een gebruiker legt alleen vast wat er is gedaan.     |
| FO 1.2 §4.2         | Na uitvoering wacht het ticket op controle: `UnderReview` ("In beoordeling").                                         |
| US-06               | Na toewijzing staat het ticket op `UnderInvestigation`, met de System Owner als eigenaar.                             |
| US-07               | `Alert.OwnerId` blijft de analist die de melding heeft behandeld. Die analist krijgt het ticket terug voor validatie. |
| US-45               | `ScopePermission.RecordExecution` is alleen toegestaan voor de rol System Owner binnen de eigen klant en scope.       |

Niet in scope: bestanden uploaden (US-17), valideren en afsluiten (US-38) en automatische containment.

## 2. Velden

Alle velden zijn verplicht. De lijsten staan in `ExecutionRules.cs`.

| Veld             | Waarden                                                                                                                   | Status                      |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------- | --------------------------- |
| Beoordeling      | Tekst, maximaal 2000 tekens: de beoordeling van de voorgestelde oplossing                                                 | —                           |
| Type actie       | `AccountBlocked`, `CredentialsReset`, `PatchApplied`, `ConfigurationChanged`, `SystemIsolated`, `MalwareRemoved`, `Other` | **Voorstel, te bevestigen** |
| Acties           | Tekst, maximaal 4000 tekens                                                                                               | —                           |
| Doel             | Tekst, maximaal 500 tekens: het systeem, account of onderdeel                                                             | —                           |
| Tijdstip         | Niet voor het ontstaan van het ticket en niet in de toekomst; opgeslagen in UTC                                           | —                           |
| Resultaat        | Tekst, maximaal 2000 tekens                                                                                               | —                           |
| Bewijsreferentie | Tekst, maximaal 1000 tekens: een kenmerk, link of beschrijving waarmee het bewijs terug te vinden is                      | Verplicht volgens AC02      |

De uitvoerder is altijd de ingelogde System Owner en wordt niet meegestuurd. De server legt daarnaast het registratietijdstip vast.

## 3. Opslag

Er komt geen nieuwe tabel of migratie. De uitvoering is een `CaseEvent` bij het ticket:

| Kolom     | Waarde                                                                                                                               |
| --------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| `Kind`    | `Execution`                                                                                                                          |
| `Text`    | JSON met `version`, `assessment`, `actionType`, `actions`, `target`, `performedAt`, `result`, `evidenceReference` en `performedById` |
| `Actor`   | Naam van de System Owner                                                                                                             |
| `At`      | Registratietijdstip van de server                                                                                                    |
| `Visible` | `false`: interne tickethistorie                                                                                                      |

Terugsturen is een `CaseEvent` met `Kind` `ExecutionReturned` en JSON met `version`, `reason`, `explanation` en `coordinatorId`. `ExecutionRules.ReadExecution` leest een uitvoering terug voor US-38. De werkvoorraad toont een leesbare regel via `ExecutionRules.HistoryText`.

## 4. Overgangen

| Actie                 | Voorwaarde                                                         | Resultaat                                                                 |
| --------------------- | ------------------------------------------------------------------ | ------------------------------------------------------------------------- |
| Uitvoering vastleggen | Ticket `UnderInvestigation`, eigenaar is de ingelogde System Owner | Ticket `UnderReview`, eigenaar wordt de analist van de melding            |
| Terugsturen           | Zelfde voorwaarde; reden `Blocked` of `Rejected` met toelichting   | Ticket blijft `UnderInvestigation`, eigenaar wordt de gekozen coordinator |

De System Owner kan het ticket niet afsluiten. Afsluiten hoort bij US-38.

De analist moet nog actief zijn en de rol Analist of Senior analist hebben in dezelfde klant en scope. Is dat niet zo, dan weigert de server het vastleggen met 409 en stuurt de System Owner het ticket terug naar de coordinator.

## 5. Routes

Alle routes vereisen een sessie en, bij wijzigingen, het CSRF-token. `ExecutionService` controleert rechten en versies onafhankelijk van de frontend.

| Methode en route                                        | Verwerking                                                                 |
| ------------------------------------------------------- | -------------------------------------------------------------------------- |
| `GET /api/v1/workqueue/{org}/{alert}/execution`         | Uitvoeringen van het ticket, `canRecord`, analist, coordinators en versie  |
| `POST /api/v1/workqueue/{org}/{alert}/execution`        | `RecordExecutionRequest`: uitvoering vastleggen en doorzetten naar analist |
| `POST /api/v1/workqueue/{org}/{alert}/execution/return` | `ReturnExecutionRequest`: terugsturen naar coordinator (204)               |

| Status | Betekenis                                                                                    |
| ------ | -------------------------------------------------------------------------------------------- |
| 400    | Verplicht veld ontbreekt, ongeldige waarde of tijdstip buiten het ticket                     |
| 403    | Geen System Owner in deze scope, niet de toegewezen System Owner of geen geldige coordinator |
| 404    | Melding onbekend, van een andere klant of buiten de eigen werkvoorraad                       |
| 409    | Verkeerde ticketstatus, verouderde versie of analist niet meer beschikbaar                   |

Lezen volgt de werkvoorraad van US-04 en US-45: de toegewezen System Owner, de analist van de melding en rollen met scope-inzicht zien de uitvoeringen.

## 6. Audit

| Handeling             | Auditactie                              | Object |
| --------------------- | --------------------------------------- | ------ |
| Uitvoering raadplegen | `Uitvoering geraadpleegd`               | Ticket |
| Uitvoering vastleggen | `Uitvoering geregistreerd`              | Ticket |
| Terugsturen           | `Ticket teruggestuurd naar coordinator` | Ticket |

Elke actie komt in de klantaudit, samen met de `CaseEvent` en de ticketwijziging in één `SaveChanges`, en daarna in `platform.Audit`. Geweigerde en mislukte pogingen legt `SocService.AuditOperation` vast als `Rejected`, `Denied` of `Failed` (US-48).

## 7. Frontend

Het paneel **Uitvoering** staat in de detailpagina van de werkvoorraad, onder de classificatie. Het volgt het patroon van US-07.

- **Wanneer zichtbaar.** Zodra het ticket een System Owner heeft, dus de status niet meer `Open` is (`showsExecution`). Het paneel verschijnt ook in de beperkte weergave van de System Owner, want daar hoort de uitvoering.
- **Vastgelegde uitvoeringen.** Iedereen die het ticket ziet, ziet de records: beoordeling, type actie, acties, doel, tijdstip, resultaat, bewijs, uitvoerder en registratietijd.
- **Formulier.** Alleen als `canRecord` waar is, dus voor de toegewezen System Owner terwijl het ticket `UnderInvestigation` is. De velden volgen §2. Het tijdstip komt uit een `datetime-local`-veld, geldt als lokale tijd en gaat als ISO-tijd in UTC naar de API. De knop _Uitvoering vastleggen en doorzetten naar {analist}_ noemt de analist die valideert.
- **Terugsturen.** Kies blokkade of afwijzing en een coordinator uit `coordinators`, en vul een verplichte toelichting in. Zonder beschikbare coordinator toont het paneel een melding in plaats van het formulier.
- **Knoppen.** Ze blijven uitgeschakeld tot alle verplichte velden gevuld zijn (`executionError`, `returnError`). De backend herhaalt iedere controle, ook het tijdstip ten opzichte van het ticket.
- **Conflict.** Bij 409 krijgt de melding van de API de toevoeging _Vernieuw de pagina om de actuele gegevens te zien._
- **Na succes.** Na vastleggen of terugsturen is de System Owner geen eigenaar meer en valt het ticket uit diens werkvoorraad (`AssignedTickets`). Daarom gaat het scherm terug naar de werkvoorraad, net als na de overdracht in US-07. Wie het ticket daarna opent, ziet de vernieuwde detailgegevens en historie.
- **Bestanden.**
  - `frontend/src/features/workqueue/execution.ts`: typen, labels en validatie.
  - `ExecutionPanel.tsx`: het paneel.
  - `frontend/src/services/executionService.ts`: de API-aanroepen met sessie en CSRF via de bestaande `api`-client.
  - `useExecution` in `useWorkQueue.ts`: laden van de gegevens.
  - `frontend/tests/execution.test.ts`: unit-tests.

## 8. Open punten

1. **Type actie.** De lijst is een voorstel. Het team of de opdrachtgever bevestigt de waarden.
2. **Bewijssoorten.** US-15 legt een tekstuele referentie vast. Zodra US-17 bestanden ondersteunt, kan de referentie naar een bestand verwijzen.
3. **Terugstuurroute.** FO en TO beschrijven de route terug naar de coordinator niet. US-15 volgt het patroon van US-07: de System Owner kiest een actieve coordinator binnen dezelfde klant en scope.
4. **Technisch ontwerp.** TO 1.5 noemt US-15 alleen in bijlage A. De routes, het opslagformaat en de auditacties uit dit document zijn de input voor een TO-update.
