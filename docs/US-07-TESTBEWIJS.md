# Testbewijs US-07

Omgeving: lokale Docker-stack (Development, demodata) en SQL Server 2022 voor de integratietests. Branch `feature/US-07-classificatie` met `develop` tot en met US-06/08/09 (#91) en US-41 (#90). Eerste run 28 december 2026, hertest na de review van PR #94 op 30 december 2026.

US-37 (intake) staat nog niet op `develop`. De SQL-tests en de browsercontrole starten daarom vanaf de toestand die de intake achterlaat: een open ticket en een melding in `PendingReview`, met de analist als eigenaar van beide. Zie [CLASSIFICATION.md](CLASSIFICATION.md) §6.

## Per test-ID

| Test-ID    | Test                                                                                                                                                                                                                                                                                                                                                           | Verwacht                                                                                                                                        | Resultaat                                         |
| ---------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------- |
| T01 / AC01 | `ClassificationServiceTests.T01_OnlyTheAssignedAnalystClassifiesAfterIntake`; `ClassificationRulesTests`: `Classification_IsOnlyPossibleDuringReview`, `Classification_RequiresIntakeAndAssignment`, `OtherRoles_CannotClassify_EvenWhenAssigned`; `ClassificationServiceTests.SystemOwnerCannotReadTheClassificationOfAnOwnTicket`; smoke-test US-07 en US-06 | Vóór intake `409`, niet-toegewezen analist en andere klant `404`, andere rol `403`, System Owner ook als ticketeigenaar `403`; niets opgeslagen | Geslaagd                                          |
| T02 / AC02 | `ClassificationServiceTests.T02_T05_ClassificationHistoryAndAuditAreStored`; `ClassificationRulesTests`: `EveryOutcome_IsAcceptedAndTextIsTrimmed`, `MissingOrUnknownInput_IsRejected`; `frontend/tests/classification.test.ts`                                                                                                                                | Elke uitkomst wordt geaccepteerd; ontbrekende of onbekende waarden geven `400`                                                                  | Geslaagd met voorlopige waarden; bevestiging open |
| T03 / AC03 | `ClassificationServiceTests.T03_IncidentGoesToTheCoordinatorAndInvestigationNeedIsKept`; `ClassificationServiceTests.ClassifiedIncidentCanBeAssignedByTheCoordinator`; browsercontrole stap 3–4 en 7–9                                                                                                                                                         | Incident naar `Escalated`, coordinator wordt eigenaar van het ticket en kan het toewijzen (US-06); motivatie bij nader onderzoek bewaard        | Geslaagd                                          |
| T04 / AC04 | `ClassificationServiceTests.T04_NoiseIsKeptAndNotClosed`                                                                                                                                                                                                                                                                                                       | Ruis blijft bewaard en open, ticket niet gesloten, doorzetten geweigerd                                                                         | Geslaagd; afsluiten geblokkeerd                   |
| T05 / AC05 | `ClassificationServiceTests.T02_T05_ClassificationHistoryAndAuditAreStored`; smoke-test US-07 (audit van inzage)                                                                                                                                                                                                                                               | Classificatie, tijdstip, analist, historie en audit met actor, object en actie                                                                  | Geslaagd                                          |

T02: de waarden voor categorie, ernst en impact zijn nog een voorstel (open punt 2 in [CLASSIFICATION.md](CLASSIFICATION.md)). T04: het afsluiten van ruis wacht op bevestiging van de route (open punt 1). Die delen zijn open of geblokkeerd, niet gefaald.

## Reviewpunten PR #94

| Reviewpunt                                 | Test                                                                                                                                                                                    | Resultaat                                                                                                                                                  |
| ------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 1. Migraties combineren met PR #91         | `ClassificationServiceTests`: `NewSharedStorageHasEveryMigration`, `SharedStorageWithSlaHistoryGetsClassification`, `SharedStorageWithoutLaterMigrationsGetsBoth`; `TenantUpgradeTests` | Nieuwe database, database met alleen de SLA-migratie en database zonder beide: telkens alle migraties, herhaalbaar, bestaande meldingen behouden. Geslaagd |
| 2. Geen classificatie voor de System Owner | `ClassificationServiceTests.SystemOwnerCannotReadTheClassificationOfAnOwnTicket`; `frontend/tests/classification.test.ts`; smoke-test US-06; browsercontrole stap 10                    | API geeft `403` en schrijft geen inzage-audit; paneel niet zichtbaar in de beperkte weergave. Geslaagd                                                     |
| 3. Aansluiting op US-06                    | `ClassificationServiceTests.ClassifiedIncidentCanBeAssignedByTheCoordinator`; `TicketAssignmentServiceTests`; browsercontrole stap 7–9                                                  | Classificeren, doorzetten en toewijzen werkt; een uitkomst zonder `ClassifiedAt` of toelichting geeft `409`. Geslaagd                                      |

## Browsercontrole

Ingelogd als analist op een melding na intake, daarna als senior analist en op een smal scherm (420 px). Stap 7–10 zijn na de review van PR #94 uitgevoerd op de samengevoegde branch, als coordinator en System Owner.

| Stap | Controle                                                                         | Resultaat |
| ---- | -------------------------------------------------------------------------------- | --------- |
| 1    | Het classificatieformulier is zichtbaar voor de toegewezen analist               | Geslaagd  |
| 2    | Opslaan zonder invoer geeft foutmeldingen                                        | Geslaagd  |
| 3    | Na opslaan als bevestigd incident verschijnt het doorzetformulier                | Geslaagd  |
| 4    | Doorzetten naar een coordinator uit dezelfde scope; daarna geen doorzetactie     | Geslaagd  |
| 5    | Een senior analist ziet bij andermans melding geen opslaanknop                   | Geslaagd  |
| 6    | Geen horizontale overloop op 420 px                                              | Geslaagd  |
| 7    | Coordinator ziet de classificatie zonder opslaanknop en het toewijsformulier     | Geslaagd  |
| 8    | Coordinator wijst het doorgezette ticket toe aan een System Owner                | Geslaagd  |
| 9    | Ticket `UnderInvestigation`, prioriteit hoog, eigenaar System Owner (SQL)        | Geslaagd  |
| 10   | System Owner ziet het ticket zonder classificatie en zonder classificatieverzoek | Geslaagd  |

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

Hertest op 30 december 2026, na de review van PR #94:

| Onderdeel              | Resultaat                                                  |
| ---------------------- | ---------------------------------------------------------- |
| Volledige backendsuite | 296 van 299 geslaagd (zie noot)                            |
| Frontendtests          | 81 van 81 geslaagd                                         |
| Frontendbuild          | Geslaagd                                                   |
| Smoke-test             | Geslaagd, inclusief US-07 en US-06/08/09                   |
| Browsercontrole        | Stap 1–6 op 28 december, stap 7–10 op 30 december geslaagd |

De SQL-tests van US-07 draaien op de gedeelde workflowtabellen van US-46, net als de API.

Noot: de drie fouten zijn `TransportSecurityTests` (`DirectTls12SetsHeadersAndSecureCookies`, `SqlConnectionRejectsCertificateForAnotherHost` en `ProductionIdentityPersistsAHashAndAProtectedAuthenticatorKey`). Ze falen lokaal ook op een schone `develop`, omdat ze de TLS-opstelling van de CI nodig hebben. Ze hangen niet samen met US-07.
