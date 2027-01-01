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

## 5. Open punten

1. **Type actie.** De lijst is een voorstel. Het team of de opdrachtgever bevestigt de waarden.
2. **Bewijssoorten.** US-15 legt een tekstuele referentie vast. Zodra US-17 bestanden ondersteunt, kan de referentie naar een bestand verwijzen.
3. **Terugstuurroute.** FO en TO beschrijven de route terug naar de coordinator niet. US-15 volgt het patroon van US-07: de System Owner kiest een actieve coordinator binnen dezelfde klant en scope.
4. **Technisch ontwerp.** TO 1.5 noemt US-15 alleen in bijlage A. De routes, het opslagformaat en de auditacties uit dit document zijn de input voor een TO-update.
