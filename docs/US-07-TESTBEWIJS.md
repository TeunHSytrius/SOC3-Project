# Testbewijs US-07

Omgeving: lokale Docker-stack (Development, demodata) en SQL Server 2022 voor de integratietests. Branch `feature/US-07-classificatie` op basis van `develop`. Datum: 28 december 2026.

US-37 (intake) staat nog niet op `develop`. De SQL-tests en de browsercontrole starten daarom vanaf de toestand die de intake achterlaat: een open ticket en een melding in `PendingReview`, met de analist als eigenaar van beide. Zie [CLASSIFICATION.md](CLASSIFICATION.md) §6.

## Per test-ID

| Test-ID    | Test                                                                                                                                                                                                                                                                | Verwacht                                                                                                    | Resultaat                       |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------- | ------------------------------- |
| T01 / AC01 | `ClassificationServiceTests.T01_OnlyTheAssignedAnalystClassifiesAfterIntake`; `ClassificationRulesTests`: `Classification_IsOnlyPossibleDuringReview`, `Classification_RequiresIntakeAndAssignment`, `OtherRoles_CannotClassify_EvenWhenAssigned`; smoke-test US-07 | Vóór intake `409`, niet-toegewezen analist en andere klant `404`, andere rol `403`; niets opgeslagen        | Geslaagd                        |
| T02 / AC02 | `ClassificationServiceTests.T02_T05_ClassificationHistoryAndAuditAreStored`; `ClassificationRulesTests`: `EveryOutcome_IsAcceptedAndTextIsTrimmed`, `MissingOrUnknownInput_IsRejected`; `frontend/tests/classification.test.ts`                                     | Elke uitkomst wordt geaccepteerd; ontbrekende of onbekende waarden geven `400`                              | Geslaagd                        |
| T03 / AC03 | `ClassificationServiceTests.T03_IncidentGoesToTheCoordinatorAndInvestigationNeedIsKept`; browsercontrole stap 3–4                                                                                                                                                   | Incident naar `Escalated`, coordinator wordt eigenaar van het ticket; motivatie bij nader onderzoek bewaard | Geslaagd                        |
| T04 / AC04 | `ClassificationServiceTests.T04_NoiseIsKeptAndNotClosed`                                                                                                                                                                                                            | Ruis blijft bewaard en open, ticket niet gesloten, doorzetten geweigerd                                     | Geslaagd; afsluiten geblokkeerd |
| T05 / AC05 | `ClassificationServiceTests.T02_T05_ClassificationHistoryAndAuditAreStored`; smoke-test US-07 (audit van inzage)                                                                                                                                                    | Classificatie, tijdstip, analist, historie en audit met actor, object en actie                              | Geslaagd                        |

T04: het afsluiten van ruis wacht op bevestiging van de route (open punt 1 in [CLASSIFICATION.md](CLASSIFICATION.md)). Dat deel is geblokkeerd, niet gefaald.

## Browsercontrole

Ingelogd als analist op een melding na intake, daarna als senior analist en op een smal scherm (420 px).

| Stap | Controle                                                                     | Resultaat |
| ---- | ---------------------------------------------------------------------------- | --------- |
| 1    | Het classificatieformulier is zichtbaar voor de toegewezen analist           | Geslaagd  |
| 2    | Opslaan zonder invoer geeft foutmeldingen                                    | Geslaagd  |
| 3    | Na opslaan als bevestigd incident verschijnt het doorzetformulier            | Geslaagd  |
| 4    | Doorzetten naar een coordinator uit dezelfde scope; daarna geen doorzetactie | Geslaagd  |
| 5    | Een senior analist ziet bij andermans melding geen opslaanknop               | Geslaagd  |
| 6    | Geen horizontale overloop op 420 px                                          | Geslaagd  |

In SQL gecontroleerd na stap 4: melding `Escalated`, classificatie en `ClassifiedAt` opgeslagen, ticket open met de coordinator als eigenaar, historie `Classification` en `Handover`, en de auditregels `Melding geclassificeerd` en `Ticket overgedragen naar coordinator`.

## Uitvoeren

De SQL-tests worden overgeslagen zonder testdatabase. Start SQL Server en zet de verbinding:

```powershell
docker compose up -d --wait sqlserver
$env:SOC_SQL_TEST_CONNECTION = "Server=127.0.0.1,14333;User Id=sa;Password=<wachtwoord uit compose>;Encrypt=True;TrustServerCertificate=True"
dotnet test backend/Soc.Tests/Soc.Tests.csproj
npm --prefix frontend test
docker compose --profile test run --rm smoke
```

## Resultaten

| Onderdeel                 | Resultaat                       |
| ------------------------- | ------------------------------- |
| Volledige backendsuite    | 254 van 255 geslaagd (zie noot) |
| Frontendtests             | 78 van 78 geslaagd              |
| Frontendbuild en Prettier | Geslaagd                        |
| Smoke-test                | Geslaagd, inclusief US-07       |
| Browsercontrole           | 6 van 6 stappen geslaagd        |

De SQL-tests van US-07 draaien op de gedeelde workflowtabellen van US-46, net als de API. `ClassificationServiceTests.SharedStorageFromBeforeClassificationIsUpgraded` controleert dat gedeelde opslag van vóór US-07 de classificatiekolommen krijgt en dat een herhaling niets wijzigt.

Noot: de enige fout is `TransportSecurityTests.DirectTls12SetsHeadersAndSecureCookies`. Die test faalt lokaal ook zonder deze wijzigingen en hangt niet samen met US-07.
