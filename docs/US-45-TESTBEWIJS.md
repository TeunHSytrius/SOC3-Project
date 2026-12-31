# Testbewijs US-45 bij PR #95

## Historische uitgangssituatie — 30 december 2026

Op 30 december 2026 is de lokale werkversie van `feature/us-45-process-roles` getest. De basis is `38bbe49e428bb378b89db425d97b6a76eaa15db5` met ongecommitteerde wijzigingen. Dit historische bewijs geldt voor alle vijf test-ID's. De definitieve lokale Linux-uitvoering en drie geslaagde GitHub CI-checks staan verderop vermeld.

`git merge-base HEAD origin/develop` was `b7c3157225de9dea3aea4c01ad422ee0f04b4a3b`. De eerdere merge `aab4ee1` bevat ook PR #91 (`e1e801e`). Er waren geen onopgeloste Git-paden. De integratiecorrecties betroffen de al samengevoegde code.

## Per test-ID

De backendbestanden staan in [backend/Soc.Tests](../backend/Soc.Tests). De codes B, F en D verwijzen naar de uitvoeringen hieronder. Een test kan meerdere criteria afdekken. De technische resultaten staan los van formele goedkeuring. Thijs Dronkers heeft de rollenmapping en rechtenmatrix afzonderlijk goedgekeurd op 31 december 2026 voor commit `68439b9`. Dit is geen afzonderlijke goedkeuring van PR #95 en er wordt geen afzonderlijk akkoord van de opdrachtgever geclaimd.

| Test-ID | Bestand en testnaam | Verwacht | Waargenomen | Status |
| --- | --- | --- | --- | --- |
| T01 / AC01 (B) | [RoleValidationTests.cs](../backend/Soc.Tests/RoleValidationTests.cs) · `RoleCatalog_ContainsExactlyNineRoles`, `AllValidRoles_AreAcceptedByRoleValidation`, `UnknownRoles_AreRejectedByRoleValidation`, `ProcessPermissions_GrantOnlyDefinedActions` | Negen exacte waarden en alleen vastgelegde handelingen | Catalogus, onbekende namen en rechten per procesrol correct gecontroleerd | Technisch behaald; rolcatalogus en handelingen vallen onder de goedgekeurde mapping en matrix |
| T02 / AC02 (B, F) | [RoleAuthorizationIntegrationTests.cs](../backend/Soc.Tests/RoleAuthorizationIntegrationTests.cs) · `ProfileKeepsExplicitRolesAndBothRoleChangeRoutesRevokeLiveAccess`. [WorkQueueTests.cs](../backend/Soc.Tests/WorkQueueTests.cs) · `AnalystAndOwner_ApplyRestrictionsPerObjectAndScope`, `QueryAndDetail_KeepOwnAndFullVisibilitySeparateByScope`. [scopedRoleSelection.test.ts](../frontend/tests/scopedRoleSelection.test.ts) · `wijzigt rollen per scope en behoudt rollen in andere scopes` | Rollen combineren binnen dezelfde context en bij hoofdrolwijziging intrekken | Profielwijziging behield beide rollen. PATCH en access lieten alleen Klant over. Dezelfde sessie verloor werkvoorraad en beheer. Alleen toegewezen tickets bleven beperkt wanneer een collega het onderzoek leidde | Technisch behaald; rol/scope-mapping en effectieve bevoegdheden vallen onder de goedgekeurde mapping en matrix |
| T03 / AC03 (B, F) | [RoleAuthorizationIntegrationTests.cs](../backend/Soc.Tests/RoleAuthorizationIntegrationTests.cs) · `WorkQueueAccess_FollowsEachRoleAfterIdentityLogin`, `PlatformAccountWithoutTwoFactorCannotAccessProtectedEndpoints`. [navigation.test.ts](../frontend/tests/navigation.test.ts) · `Alle klanten combineert werkvoorraadrechten zonder scopes te verwisselen`, `zonder ingestelde 2FA ziet iedere rol alleen Account`. [WorkQueueTests.cs](../backend/Soc.Tests/WorkQueueTests.cs) · `RightsMatrix_ListAndDetailMatchDirectQuery_ForEveryRoleOverTwoCustomers` | Vijf rollen met werkvoorraadrecht, de overige vier zonder. Verplichte 2FA blokkeert beschermde pagina's | API, lijst, detail en menukeuze klopten voor toegewezen klanten, Alle klanten en afwijkende scopes. Ontbrekende verplichte 2FA liet alleen Account over | Geslaagd |
| T04 / AC04 (B) | [RoleAuthorizationIntegrationTests.cs](../backend/Soc.Tests/RoleAuthorizationIntegrationTests.cs) · `CurrentAssignmentsProtectScopeManagementAndAuditEndpoints`, `ConcurrentRevocationsLeaveOneActiveAdministrator`. [WorkQueueTests.cs](../backend/Soc.Tests/WorkQueueTests.cs) · `SystemOwnerSeesOnlyTheirAssignedTicketsAndNoRawPayload` | Directe aanvragen afdwingen, afgeschermde gegevens verbergen, auditwijzigingen beperken en de laatste beheerder beschermen | Eerste inrichting eenmaal toegestaan. Onbevoegde toekenning, intrekking en omwegen geweigerd. Eén gelijktijdige intrekking slaagde en één werd geweigerd. Eén actieve beheerder bleef over. Geen broninhoud of historie voor beperkte tickets | Geslaagd |
| T05 / AC05 (B) | [ScopedRoleTests.cs](../backend/Soc.Tests/ScopedRoleTests.cs) · `UpgradePreservesIdentityAndAuthorizesRolesOnlyInTheirScope`. [PlatformDomainMigrationTests.cs](../backend/Soc.Tests/PlatformDomainMigrationTests.cs) · `MigrationsCreateCurrentModelInEmptyDatabase` | Lege installatie en upgrade vanaf de develop-baseline met behoud van Identity | Gebruikers-ID, hash, security stamp, 2FA en koppelingen bleven intact. Login met tweede factor slaagde. Na herhaalde migratie waren geen migraties meer in behandeling | Technisch behaald; mapping van gemigreerde roltoewijzingen is goedgekeurd, overige migratiebehoud is technisch aangetoond |

## Goedkeuring en acceptatiestatus

Thijs Dronkers heeft de volledige rollenmapping en rechtenmatrix goedgekeurd op 31 december 2026 voor versie commit `68439b9`, zonder inhoudelijke wijzigingen ten opzichte van die commit. De goedkeuring omvat bestaande en nieuwe procesrollen, effectieve bevoegdheden en mapping van gemigreerde roltoewijzingen. Dit staat los van een eventuele onafhankelijke goedkeuring van PR #95; die goedkeuring wordt hier niet geclaimd.

Alle vijf acceptatiecriteria zijn volgens het bestaande testbewijs technisch behaald. De goedkeuring dekt T01 en T02 voor de rolcatalogus, mapping, effectieve bevoegdheden en rol/scope-rechten. Voor T05 dekt zij de mapping van gemigreerde roltoewijzingen; behoud van Identity, wachtwoord, 2FA en geldige koppelingen is technisch getest. De goedkeuring wijzigt geen historische testuitkomst en maakt de gedeeltelijk uitgevoerde handmatige test 5 of de niet uitgevoerde test 6 niet alsnog geslaagd.

De bovenstaande T01–T05 zijn geautomatiseerde acceptatiecriteria. De volgende handmatige browsertests zijn een afzonderlijke reeks; de nummering is niet dezelfde als T01–T05/AC01–AC05.

## Handmatige acceptatietests (browser)

Deze resultaten zijn door de gebruiker aangeleverd. De uitvoeringsdatum is niet vermeld. Een gedeeltelijk geslaagde of niet uitgevoerde test geldt niet als geslaagd.

| Test | Scenario | Resultaat en waarneming |
| --- | --- | --- |
| 1 | Beheerder | Geslaagd. |
| 2 | Analist | Geslaagd voor de eigen werkvoorraad. Alex Morgan ziet uitsluitend zijn toegewezen melding ALT-1005; Sergio heeft geen toegewezen meldingen. |
| 3 | Senior analist | Geslaagd. Dominique Roosen ziet alle drie de meldingen binnen Northstar Finance, inclusief de melding van Alex Morgan. |
| 4 | Alle klanten | Geslaagd. |
| 5 | Security Coordinator | Gedeeltelijk geslaagd, daarna handmatig geblokkeerd. De Coordinator ziet alle drie de meldingen binnen Northstar Finance. De assignment-aanvraag voor ALT-1005 retourneert HTTP 204. De daadwerkelijke tickettoewijzing is niet uitgevoerd wegens ongeschikte demogegevens en ontbrekende intakefunctionaliteit van US-37. |
| 6 | System Owner | Niet uitgevoerd vanwege dezelfde blokkade bij test 5. |
| 7 | SOC-teamleider | Geslaagd. Werkvoorraad en SLA-rapportage zijn toegankelijk. Voor Northstar Finance, 01-11-2026 t/m 30-12-2026: 3 reactiemetingen, 33,3% op tijd, gemiddelde reactietijd 30 minuten, 2 overschrijdingen en 1 overschreden afhandeltermijn. Platformbeheerfuncties zijn niet zichtbaar. |
| 8 | Overige rollen | Geslaagd. |
| 9 | Rolwijziging tijdens bestaande sessie | Geslaagd. |
| 10 | Verplichte 2FA | Geslaagd. |
| 11 | Afzonderlijke auditrechten | Geslaagd. |
| 12 | Directe API-aanroepen | Geslaagd. |

**Handmatige totaaltelling:** 10 geslaagd, 1 gedeeltelijk geslaagd maar geblokkeerd, 1 niet uitgevoerd wegens dezelfde blokkade en 0 geconstateerde mislukkingen. Test 5 en test 6 zijn geen volledige acceptatiebewijzen. De HTTP 204 bij test 5 bewijst alleen de waargenomen assignment-aanvraag; de daadwerkelijke tickettoewijzing is geblokkeerd.

## Uitvoering B – backend en SQL Server

Ubuntu 24.04.5 LTS, .NET SDK 10.0.404 en SQL Server 2022 (16.0.4325.4) in geïsoleerde Linux-containers. De testserver gebruikte een tijdelijk certificaat uit [configure-sql-tls.sh](../tests/configure-sql-tls.sh). De runner vertrouwde uitsluitend binnen de container de extra test-CA. `SOC_SQL_TEST_CONNECTION` gebruikte `Encrypt=True;TrustServerCertificate=False`. De projecttests maken hun eigen tijdelijke databases aan. De bestaande ontwikkel- en demodatabases zijn niet als testdoel gebruikt.

```bash
dotnet restore SOC3.slnx --source /packages
dotnet build SOC3.slnx --no-restore --no-incremental
dotnet test backend/Soc.Tests/Soc.Tests.csproj --no-build --logger "trx;LogFileName=pr95.trx"
dotnet format whitespace SOC3.slnx --no-restore --verify-no-changes --include $files
```

`/packages` was de lokaal beschikbare NuGet-cache. `$files` bevatte de gewijzigde en nieuwe C#-bestanden. Build geslaagd met 0 fouten en 32 waarschuwingen in bestaande bestanden (20 CS8618 en 12 EF1002). De formatteringscontrole slaagde voor de 13 betrokken C#-bestanden. Ook `dotnet format SOC3.slnx --no-restore --verify-no-changes --severity error --include $files` slaagde. De volledige suite telde **327 geslaagd, 0 gefaald en 0 overgeslagen**. Daaronder vallen 47 werkvoorraadtests, 71 rolvalidatietests, 5 autorisatie-integratietests en 15 transporttests.

Dezelfde uitvoering dekt ook de volgende regressies.

- US-06 en US-07 · [TicketAssignmentServiceTests.cs](../backend/Soc.Tests/TicketAssignmentServiceTests.cs) `UsesTheExplicitClassifiedAlertAndPreservesAssignmentAuditAndVersion` en [ClassificationServiceTests.cs](../backend/Soc.Tests/ClassificationServiceTests.cs) `ClassifiedIncidentCanBeAssignedByTheCoordinator` en `SystemOwnerCannotReadTheClassificationOfAnOwnTicket`.
- US-08 en US-09 · [WorkQueueTests.cs](../backend/Soc.Tests/WorkQueueTests.cs) `AssignsWithConfiguredDeadlineAndReportsBothMeasurementsWithinTheAuthorizedTenant`, [InvestigationSlaHistoryTests.cs](../backend/Soc.Tests/InvestigationSlaHistoryTests.cs) `UpgradesSharedStorageAndIsolatesHistoryByTenantAndScope` en [SlaReportTests.cs](../backend/Soc.Tests/SlaReportTests.cs) `AggregationExcludesUnpermittedOrganizationsAndScopesAndHandlesEmptyData`.
- US-46 · [SharedTenantWorkflowTests.cs](../backend/Soc.Tests/SharedTenantWorkflowTests.cs) `LegacyCopyPreservesBothCustomersAndCanBeRetried`, `SharedRelationshipsRequireTheSelectedCustomerAndScope` en `InvalidLegacyScopeLeavesSourceIntactAndRollsBackSharedTables`.

## Uitvoering F – frontend

Node.js 24.24.0 in `node:24-bookworm-slim`. Een eerste Prettier-controle meldde 54 bestanden in de Windows-kopie met CRLF. Alleen in een tijdelijke Linux-kopie zijn de regeleinden naar LF omgezet conform `.gitattributes`. Vanuit de frontendmap zijn de volgende opdrachten uitgevoerd.

```bash
npm ci --no-audit --no-fund
npm test
npm run format:check
npx --no-install tsc --noEmit
npm run build
```

**88 geslaagd, 0 gefaald en 0 overgeslagen**. TypeScript, de volledige Prettier-controle in LF en de productiebuild slaagden.

## Uitvoering D – integratie en SQL-audit

De [Compose-configuratie](../compose.yaml) draaide onder een eigen projectnaam met eigen volumes, loopbackpoorten 15495 en 18095 en een aparte demo per herhaling. De app is met `docker compose up -d --no-deps --build --wait --wait-timeout 360 app` gebouwd. Na aanpassing van alleen het gemounte testscript is hetzelfde app-image gebruikt met `--no-build`. De database werd per run ingesteld met een tijdelijke Compose-override. De bestaande databases en volumes bleven behouden.

De smokecontrole gebruikt [smoke.mjs](../tests/smoke.mjs) en [audit-smoke.mjs](../tests/audit-smoke.mjs). Voor de SQL-controle wordt dezelfde run-ID doorgegeven aan [audit.sql](../tests/audit.sql). De variabele `SQLCMDPASSWORD` wordt uitsluitend binnen de testcontainer gevuld.

```bash
docker compose --profile test run --rm --no-deps -e "SOC_AUDIT_RUN_ID=$SOC_AUDIT_RUN_ID" smoke
docker compose cp tests/audit.sql sqlserver:/tmp/soc-audit.sql
docker compose exec -T sqlserver sh -c 'export SQLCMDPASSWORD=$MSSQL_SA_PASSWORD; exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d Soc3DemoPr95D -v AuditRunId=$1 -i /tmp/soc-audit.sql' sh "$SOC_AUDIT_RUN_ID"
```

**Eindrun 1798661993643 geslaagd.** De Docker-smoketest gaf 19 PASS-meldingen, inclusief US-04, US-05, US-06, US-07, US-08, US-09 en US-45. Het SQL-script gaf 7 PASS-meldingen. Dit zijn controleberichten en geen extra xUnit-tests. De database bevatte de baseline en beide rolmigraties, drie tenants in `workflow.Alerts` en één demo-auditor. De tussentabel `ScopedRoles` was verwijderd en alle scopekoppelingen hoorden bij de juiste tenant.

Drie eerdere smoke-uitvoeringen stopten op een onjuiste testverwachting. De eindcontrole vergelijkt de twee toegestane klanten met de bijbehorende records uit de drie demoklanten, onderscheidt `403` binnen de scope van `404` buiten de scope en vergelijkt alle alerts van het toegewezen ticket. Een directe SQL-controle bevestigde dat twee alert-ID’s dezelfde tenant en hetzelfde ticket hadden.

## Afzonderlijke Windows-controle

```powershell
dotnet test backend/Soc.Tests/Soc.Tests.csproj --no-restore --filter "FullyQualifiedName=Soc.Tests.TransportSecurityTests.DirectTls12SetsHeadersAndSecureCookies"
```

**0 geslaagd, 1 gefaald en 0 overgeslagen**. De handshake eindigde met een onverwachte EOF. Dezelfde test slaagde in uitvoering B. De exacte oorzaak op Windows is onbekend. Er zijn geen TLS-instellingen versoepeld.

## Definitieve lokale controle — 31 december 2026

Dit is de definitieve lokale Linux-uitvoering voor de featurebranch. Zij behoudt de resultaten hierboven als historische uitvoeringen; de Windows-uitkomst blijft afzonderlijk vermeld. De Linux-uitvoering gebruikte Ubuntu met .NET SDK 10.0.116 en een afzonderlijke SQL Server-container met een vertrouwd TLS-certificaat. De verbinding gebruikte `Encrypt=True` en `TrustServerCertificate=False`. De beveiligingsinstellingen en testvoorwaarden zijn niet versoepeld.

| Controle | Definitief resultaat | Uitvoering |
| --- | --- | --- |
| Backendtests | **327 geslaagd, 0 gefaald, 0 overgeslagen**; duur 72,3 seconden | Volledige Linux-suite op 31-12-2026 |
| Totale build | Duur **77,9 seconden** | Linux, .NET SDK 10.0.116 |
| Frontendtests | **88 geslaagd, 0 gefaald** | Eerdere frontendcontrole; niet opnieuw uitgevoerd in deze eindcontrole |
| TypeScript en productiebuild | Geslaagd | Eerdere frontendcontrole; niet opnieuw uitgevoerd in deze eindcontrole |
| Volledige Prettier-controle | Geslaagd | Tijdelijke Linux-kopie met LF-regeleinden |
| Gerichte C#-formatteringscontrole | Geslaagd | Eerdere controle van gewijzigde C#-bestanden |
| API-smoketests | **19 PASS-meldingen**, exitcode 0 | Run-ID `1798717254173` |
| SQL-auditcontrole | **7 PASS-meldingen** | Dezelfde run-ID `1798717254173` |
| GitHub CI | **3 checks geslaagd** | Historisch resultaat; onafhankelijke PR #95-goedkeuring wordt hiermee niet bedoeld |

De smoke- en audituitvoering draaiden in het geïsoleerde Compose-project `us45-final-validation`, met SQL Server op poort `14336` en de applicatie op poort `8082`. De afzonderlijke Windows-test `DirectTls12SetsHeadersAndSecureCookies` die eerder met een TLS-EOF eindigde, faalde niet in de volledige Linux-testuitvoering. De eerdere Windows-fout blijft een historische, platformspecifieke waarneming; de oorzaak is niet vastgesteld.

De handmatige acceptatietests blijven een afzonderlijk bewijssoort: **10 geslaagd, 1 gedeeltelijk geslaagd maar geblokkeerd, 1 niet uitgevoerd wegens dezelfde blokkade en 0 geconstateerde mislukkingen**. De definitieve geautomatiseerde resultaten maken test 5 of test 6 niet alsnog geslaagd.

## Broncontrole en open punten

`git diff --check` en de syntaxcontroles van beide smoke-scripts slaagden. Geen conflictmarkeringen of onopgeloste Git-paden. De 23 gewijzigde en 3 nieuwe bestanden zijn niet gestaged. De 124 lokale links en 55 tabellen in de betrokken documentatie zijn gecontroleerd.

Het eerdere resultaat van 247 backendtests en 77 frontendtests hoort bij een andere werkversie. De migraties zijn al gedeeld via de featurebranch. Toepassing op andere installaties is niet uitgesloten. Daarom blijven beide migraties, de designers en de snapshot behouden. De handmatige browserresultaten hierboven zijn door de gebruiker gerapporteerd en zijn niet door deze geautomatiseerde uitvoering herhaald. De goedkeuring van Thijs Dronkers betreft de volledige rollenmapping en rechtenmatrix, niet een afzonderlijke goedkeuring van PR #95 of van de opdrachtgever.

## Wijzigingen in deze werkversie

| Bestanden | Reden |
| --- | --- |
| `backend/Soc.Business/Services/RolePolicy.cs` en `WorkQueueService.cs` | Eén rollenmatrix, compatibel `ViewFor`-contract en zichtbaarheid per object in lijst en detail |
| `backend/Soc.Business/Services/ClassificationService.cs` | Leesrechten onderscheiden van classificeren en beperkte tickettoegang uitsluiten |
| `backend/Soc.Business/Services/SocService.Users.cs` | Aanvullende rollen bij een andere hoofdrol intrekken en expliciete rollen bij profielonderhoud bewaren |
| `backend/Soc.Business/Services/PlatformAccessGuard.cs` (nieuw), `ScopedRoleService.cs` en `UserManagementService.cs` | Actuele beheerrechten, transactieslot, auditbescherming en behoud van een actieve beheerder |
| `backend/Soc.Data/Scripts/BootstrapAudit.sql` (nieuw) en `backend/Soc.Tests/Soc.Tests.csproj` | Eerste auditor gecontroleerd inrichten en hetzelfde script in de SQL-integratietest uitvoeren |
| `backend/Soc.Tests/RoleValidationTests.cs` en `WorkQueueTests.cs` | Rechten van alle negen rollen, afscherming, overdracht en gecombineerde weergaven |
| `backend/Soc.Tests/ClassificationRulesTests.cs` en `ClassificationServiceTests.cs` | Bevoegdheid tot classificeren onafhankelijk toetsen van zichtbaarheid |
| `backend/Soc.Tests/RoleAuthorizationIntegrationTests.cs` en `ScopedRoleTests.cs` | Directe HTTP-controles, bestaande sessies, gelijktijdige intrekking, auditinrichting en upgrade vanaf de develop-baseline |
| `frontend/src/app/navigation.ts` en `frontend/tests/navigation.test.ts` | Alle klanten, scopecontrole, 2FA en de vijf bevoegde rollen |
| `tests/smoke.mjs` | Positieve en negatieve API-controles op echte demo-objecten en toewijzing met meerdere alerts |
| `README.md` en `docs/US-45-TESTBEWIJS.md` (nieuw) | Lokale resultaten en herleidbaar bewijs voor PR #95 |
| `docs/ROLES.md` en `docs/NAVIGATION.md` | Rechten, 2FA, gecombineerde rollen, Alle klanten en contracten voor US-47 en US-48 |
| `docs/WORKQUEUE.md`, `docs/CLASSIFICATION.md` en `docs/TICKET-ASSIGNMENT.md` | Objecttoegang, beperkingen van de ticketweergave en samenhang met PR #91 |
| `docs/INSTALLATIE.md` | Compatibel migratiepad en eerste auditbeheerder |

## Aanvullende controle op Windows (31-12-2026)

Deze controle is uitgevoerd op de huidige lokale werkboom. Zij vervangt de afzonderlijk beschreven Linux-uitvoering hierboven niet.

- Backend: **259 geslaagd, 1 gefaald en 67 overgeslagen** (327 totaal). De enige fout is `TransportSecurityTests.DirectTls12SetsHeadersAndSecureCookies`: de TLS-handshake eindigde met een onverwachte EOF. SQL Server-afhankelijke tests zijn overgeslagen omdat deze uitvoering geen `SOC_SQL_TEST_CONNECTION` had. De eerdere Linux-uitvoering van de backendtests staat apart hierboven.
- Frontendtests: **88 geslaagd, 0 gefaald en 0 overgeslagen**. TypeScript-controle geslaagd. De productiebuild slaagde na uitvoering buiten de sandbox.
- `node --check tests/smoke.mjs` geslaagd. De volledige Prettier-controle over `src` en `tests` faalde op 54 bestanden met CRLF-regeleinden in de Windows-kopie; er is geen formattering toegepast. De Prettier-controle van de twee gewijzigde navigatiebestanden en de gerichte C#-formatteringscontrole slaagden.
- De Compose-smoketest is niet uitgevoerd: de bestaande Compose-app is gekoppeld aan `Soc3Demo`, terwijl de smoke-test records aanmaakt. De test is daarom niet tegen die bestaande database gestart.
- `git diff --check` slaagde. De werkbranch bleef `feature/us-45-process-roles`; niets is gestaged, gecommit, gepusht of gemerged.
- Qodo local review is niet uitgevoerd: de CLI was beschikbaar, maar de identiteitscontrole meldde dat de sessie niet is ingelogd. Er was geen organisatie-loginopdracht beschikbaar. De Qodo-reviewpunten zijn hierdoor niet opnieuw onafhankelijk gevalideerd.

De backendtests bevatten rol- en scopecontroles voor Coordinator en System Owner, beperkte ticketweergave en een service-integratietest voor toewijzing. De smoke-test bevat eveneens een tickettoewijzingsscenario. Die tests dekken de functionaliteit op testdata, maar bewijzen niet dat de handmatige ALT-1005-demogegevens bruikbaar zijn of dat US-37-intake daar aanwezig is. De SQL Server-afhankelijke tests en de smoke-test zijn in deze Windows-controle niet opnieuw uitgevoerd.
