# Testbewijs US-48

Lokale, ongecommitteerde werkversie op `feature/us-48-audit-tenant-isolation` (basis `b0568a3`), getest op 31 december 2026. Zie de [auditdekkingsmatrix](AUDIT.md#auditdekkingsmatrix) voor de per actie beschikbare routes en vervolgfeatures.

| Test | Doel en verwachte uitkomst | Bestanden en tests |
| --- | --- | --- |
| T01 / AC01 | SQL bevat UTC, actie, resultaat, bron of gebruiker, object en geverifieerde context. Een geweigerde schrijfactie verandert het object niet. Een opslagfout laat geen alert zonder audit achter. Beide upgrades bewaren historische rijen met onbekende metadata. | `OperationalAuditTests.cs`: `IngestStoresVerifiedContextAndRollsBackWhenSuccessAuditFails`, `SharedAuditUpgradeRetainsHistoricalRows`, `UpgradeRetainsHistoricalAuditWithoutInventingMetadata`. `ClassificationServiceTests.cs`: `T01_OnlyTheAssignedAnalystClassifiesAfterIntake`, `T02_T05_ClassificationHistoryAndAuditAreStored` |
| T02 / AC02 | Alleen auditbevoegde gebruikers lezen platformaudit. Mutaties worden geweigerd. Gevoelige ingestdata en de vrije motivatie komen niet in audit. Deactivatie bewaart audit. | `OperationalAuditTests.cs`: ingest- en platformupgradetest hierboven. `TicketAssignmentServiceTests.cs`: `UsesTheExplicitClassifiedAlertAndPreservesAssignmentAuditAndVersion`. `tests/smoke.mjs`, `tests/audit-smoke.mjs` en `tests/audit.sql`: bestaande platformauditcontroles |
| T03 / AC03 | Actualiseer effectieve roltoegang per tenant en scope. Onbekende en onzichtbare objecten geven dezelfde fout binnen dezelfde autorisatiecontext. Een geweigerde mutatie laat het object intact. | `WorkQueueTests.cs`: `RightsMatrix_ListAndDetailMatchDirectQuery_ForEveryRoleOverTwoCustomers`, `SystemOwnerSeesOnlyTheirAssignedTicketsAndNoRawPayload`. `ClassificationServiceTests.cs`: `T01_OnlyTheAssignedAnalystClassifiesAfterIntake`. `RoleAuthorizationIntegrationTests.cs`: `ProfileKeepsExplicitRolesAndBothRoleChangeRoutesRevokeLiveAccess`, `PlatformAccountWithoutTwoFactorCannotAccessProtectedEndpoints`. `SharedTenantWorkflowTests.cs`: `SharedRelationshipsRequireTheSelectedCustomerAndScope` |
| T04 / AC04 | Vergelijk acties, actor, context en bewijs met de bestaande routes. Externe ingest, intake, uitvoering, validatie, afhandeling, vrij zoeken en export hebben vervolgwerk volgens de matrix. | T01–T03 en `ClassificationServiceTests.T03_IncidentGoesToTheCoordinatorAndInvestigationNeedIsKept`. De matrix beschrijft de ontbrekende feature-integraties. |

## Handmatige controles — 31 december 2026

| Test | Resultaat en bewijs |
| --- | --- |
| 1 — Auditregistratie bij raadplegen | Geslaagd. SQL Server toont auditregels met actor, tijdstip, TenantId, ScopeId, actie, resultaat en objectgegevens. |
| 2 — Classificatie opslaan | **Geblokkeerd**: classificatie kon niet handmatig worden aangepast. |
| 3 — Objectautorisatie | Geslaagd. Onbevoegde toegang tot meldingsdetails en classificatie geeft HTTP 404. |
| 4A — Tenantisolatie frontend | Geslaagd. Hamza heeft uitsluitend toegang tot Northstar Finance. |
| 4B — Tenantisolatie API | Geslaagd. Toegang tot een melding van een andere klant geeft HTTP 404. |
| 5 — Overdracht | **Niet handmatig uitgevoerd**. |
| 6 — Tickettoewijzing en audit | Geslaagd. Ticket NOR-T-1 is toegewezen aan procesrol System Owner. SQL Server toont een nieuwe `TicketAssigned`-auditregel met resultaat `Succeeded` en de bijbehorende tenant-, scope- en objectgegevens. |
| 7A — System Owner-werkvoorraad | Geslaagd. Alleen de twee meldingen behorend bij toegewezen ticket NOR-T-1 zijn zichtbaar. |
| 7B — System Owner-detailpagina | Geslaagd op frontendniveau. Ticket- en SLA-gegevens zijn zichtbaar; classificatie en oorspronkelijke brongegevens worden niet getoond. |
| 8A — Audit zonder rechten | Geslaagd. System Owner krijgt HTTP 403 bij `GET /api/v1/audit`. |
| 8B — Audit met rechten | Geslaagd. Beheerder krijgt HTTP 200 bij `GET /api/v1/audit`. |

Totaal: **9 geslaagde handmatige controles, 1 geblokkeerde, 1 niet uitgevoerde en 0 bevestigde mislukte controles**. De geblokkeerde classificatie en niet uitgevoerde overdracht tellen niet als geslaagd.

## Uitgevoerde geautomatiseerde controles

| Controle | Resultaat |
| --- | --- |
| Volledige backendtests, Windows met lokale SQL Express en bestaande testconfiguratie | 321 geslaagd, 9 gefaald, 0 overgeslagen, 330 totaal. De fouten betroffen drie transporttests en zes Identity/autorisatietests. |
| Volledige backendregressie, Ubuntu WSL2 met .NET SDK 10.0.116 en geïsoleerde SQL Server 2022-container op poort 14340 | **330 geslaagd, 0 gefaald, 0 overgeslagen**; testduur 1,2633 minuten. SQL-verbinding met TLS 1.2, `Encrypt=True`, `TrustServerCertificate=False` en vertrouwd lokaal SQL Server-certificaat. |
| Eerdere afzonderlijke TLS-testset onder de vertrouwde certificaatconfiguratie | **15/15 geslaagd**. |
| Gerichte SQL Server-suite na de laatste wijziging van de ingestfixture | **86 geslaagd, 0 gefaald, 0 overgeslagen**. Hierin zitten de drie nieuwe auditproeven, de classificatie-, toewijzings- en werkvoorraadtests, de baseline- en workflowmigraties en de beheerrollbacktests. |
| Gerichte tests na reviewpunt 1 | **2/2 geslaagd**. |
| Gerichte tests na reviewpunten 3 en 4 | **67/67 geslaagd**. |
| Gerichte auditproef met verplichte SQL-versleuteling en certificaatvalidatie | 0 geslaagd, 2 gefaald, 0 overgeslagen in de eerste proef. SQL Client meldde `The instance of SQL Server you attempted to connect to requires encryption but this machine does not support it.` |
| Backendbuild en EF-modelsnapshot | Build geslaagd. `dotnet ef migrations has-pending-model-changes` vond geen verschil. |
| Frontend | 88 geslaagd, 0 gefaald, 0 overgeslagen. TypeScript en productiebuild geslaagd. Prettier in de Windows-kopie meldde 54 bestaande CRLF-afwijkingen. Alle 107 ondersteunde bron- en testbestanden slaagden bij een controle met LF in geheugen. |
| C#-opmaak | Nieuwe C#-bestanden gericht gecontroleerd. De bredere controle op betrokken bestaande bestanden meldde bestaande witruimte- en regeleindeafwijkingen. |
| Compose en scripts | Compose-configuratie, JavaScript-syntax en `git diff --check` geslaagd. |
| Docker-smoke en SQL-audit | **19** smoke-PASS-meldingen en **8** SQL-PASS-meldingen, exitcode 0. De SQL-run controleerde ook gestructureerde tickettoewijzing en SLA-inzage. |

De resultaten van 2/2 na reviewpunt 1, 67/67 na reviewpunten 3 en 4, en 330/330 van de WSL2-backendregressie zijn uitgevoerd vóór de aanvullende testasserties in de latere afrondingswijziging. Die asserties controleren dat `Rejected`/`Denied` platformauditregels zonder bevestigde context geen `ScopeId` krijgen en dat succesvolle classificatieraadpleging de bevestigde scope bevat.

### Aanvullende testasserties na review

Na toevoeging van de aanvullende auditasserties zijn alle 9 tests uit `ClassificationServiceTests` opnieuw uitgevoerd onder Ubuntu WSL2 met SQL Server en een vertrouwde TLS-verbinding.

Resultaat: 9 geslaagd, 0 mislukt en 0 overgeslagen. De build is geslaagd met twee EF1002-waarschuwingen.

Hiermee zijn ook de aanvullende controles op ontbrekende scopegegevens bij afgewezen verzoeken en de juiste scope bij classificatieraadpleging succesvol getest.

De definitieve rooktest en SQL-audit gebruikten run-ID `1798731526371` in het geïsoleerde Compose-project `us48-final-validation`, met SQL Server op poort `14339` en de applicatie op `8086`. De eerste smoke-run op een eerdere build stopte op een regressie waarbij een System Owner zonder toewijzingsbevoegdheid 404 kreeg voor toewijzingsopties. De herhaalde run bevestigde het herstelde 403-contract. De bestaande ontwikkel- en demodatabases bleven buiten beide runs.

Historisch: de rechtstreekse Windows HTTPS-test gaf `Received an unexpected EOF or 0 bytes from the transport stream`; de test voor een verkeerd SQL-certificaat kreeg niet de verwachte `SqlException`; en de lokale productiehost weigerde de testconfiguratie met `Encrypt=Optional` tijdens Identity-tests. Deze negen Windows-fouten traden niet op in de volledige backendregressie onder Ubuntu WSL2 met het vertrouwde SQL-certificaat. De volledige beveiligingsregressie is onder die configuratie geslaagd.

## Geautomatiseerde dekking voor de twee niet bevestigde handmatige scenario's

- **Classificatie opslaan (handmatig geblokkeerd):** `ClassificationServiceTests.T02_T05_ClassificationHistoryAndAuditAreStored` controleert opslag van classificatiegeschiedenis en audit; `ClassificationServiceTests.T01_OnlyTheAssignedAnalystClassifiesAfterIntake` controleert rol-/toewijzingsautorisatie en geweigerde toegang. Beide zijn opgenomen in de gerichte SQL Server-suite van **86 geslaagd, 0 gefaald, 0 overgeslagen**. Dit bewijst deze servicelaagscenario's, maar heft de handmatige blokkade niet op en bewijst geen handmatige UI-opslag.
- **Overdracht (niet handmatig uitgevoerd):** `ClassificationServiceTests.T03_IncidentGoesToTheCoordinatorAndInvestigationNeedIsKept` test overdracht naar de coördinator en bewaart de onderzoeksbehoefte; `ClassificationServiceTests.ClassifiedIncidentCanBeAssignedByTheCoordinator` test de vervolgtoewijzing en audit in de workflow. Beide zijn opgenomen in dezelfde geslaagde gerichte SQL Server-suite. De gedocumenteerde testbewijzen tonen geen aparte HTTP-smoke- of handmatige overdrachtscontrole; die blijven open.

## Acceptatiecriteria en Definition of Done

| Criterium | Status op basis van bestaand bewijs |
| --- | --- |
| AC01 — Auditregistratie | Technisch bewezen voor gestructureerde audit, geverifieerde context, foutrollback en behoud van historische auditrijen via de genoemde tests en handmatige test 1. HTTP-ingest blijft bij US-01. |
| AC02 — Auditautorisatie en integriteit | Technisch bewezen door bestaande platformauditcontroles, audit-smoke/SQL-controle, handmatige tests 8A/8B en de volledige backendregressie van 330/330 onder Ubuntu WSL2 met vertrouwd SQL-testcertificaat. |
| AC03 — Tenant-/scope-objectautorisatie | Technisch bewezen door de volledige backendregressie van 330/330, gerichte suites en smoke, plus handmatige tests 3, 4A, 4B en 7A/7B. De eerdere Windows-fouten zijn historisch en vormen geen open blokkade na de geslaagde Linux-regressie. |
| AC04 — Auditdekking van US-48-routes | Technisch bewezen voor geïmplementeerde acties door tests en SQL-auditcontrole; classificatieopslag heeft geen handmatige bevestiging en overdracht is niet handmatig uitgevoerd. De tests hierboven dekken de servicelaag. |

De technische Definition of Done is aangetoond voor de geïmplementeerde scope door de volledige backendregressie (330/330), gerichte suites, smoke/auditcontrole en beschikbare handmatige controles. De Windows TLS/transport- en Identity/autorisatiefouten zijn historisch; de volledige beveiligingsregressie is inmiddels geslaagd in Ubuntu WSL2 met vertrouwde TLS-configuratie. De twee onvolledige handmatige scenario's blijven expliciet open als handmatige bevestiging: classificatie opslaan was geblokkeerd en overdracht is niet uitgevoerd. Externe ingest-HTTP-route, intake, uitvoering, validatie, afhandeling, vrij zoeken en export zijn toekomstige integraties buiten US-48 volgens de dekkingsmatrix; dit zijn geen geclaimde US-48-resultaten.

## Zelf uitvoeren

1. Gebruik een geïsoleerde SQL Server-instantie die tijdelijke databases mag aanmaken en waarvoor de testclient het servercertificaat vertrouwt. Volg de testconfiguratie in [README](../README.md#71-backendtests) en de Linux-voorziening `tests/configure-sql-tls.sh` zoals aangeroepen door `.github/workflows/docker.yml`. Stel `SOC_SQL_TEST_CONNECTION` in met `Encrypt=True;TrustServerCertificate=False`.
2. Draai `dotnet test backend/Soc.Tests/Soc.Tests.csproj`. Voor een gerichte run geeft het filter `FullyQualifiedName~OperationalAuditTests|FullyQualifiedName~ClassificationServiceTests|FullyQualifiedName~WorkQueueTests|FullyQualifiedName~TicketAssignmentServiceTests` de kernscenario's. De fixtures creëren eigen databases.
3. Draai Compose onder een vrije eigen projectnaam en configureer vrije poorten met `SOC_SQL_PORT` en `SOC_APP_PORT`. Gebruik `docker compose -p us48-validation up -d --build --wait` en daarop `docker compose -p us48-validation --profile test run --rm smoke`. Geef vooraf een numerieke `SOC_AUDIT_RUN_ID` op. Voer `tests/audit.sql` tegen de database van dit project uit met dezelfde run-ID, volgens de [SQL-auditinstructies](../README.md#78-sql-auditcontrole-uitvoeren).

## Handmatige demonstratie

1. Maak in de afzonderlijke testomgeving twee klanten met minimaal twee scopes aan. Gebruik een toegewezen analist, een collega in dezelfde scope, een analist bij de tweede klant, een coördinator, een System Owner en een platformbeheerder met `CanReadAudit`. Gebruik synthetische alerts en tickets die al door intake heen zijn, zoals in de SQL-fixture.
2. Open als toegewezen analist het alertdetail en classificeer het. Leg de succesresponse en de auditrij vast. Controleer afzonderlijk de tickettijdlijn. Draag een bevestigd incident over en wijs het vervolgens als coördinator toe aan de System Owner in dezelfde scope.
3. Herhaal de classificatie als collega zonder de juiste toewijzing of als analist van een andere klant. Vraag als die laatste ook een willekeurig onbekend alert-ID op binnen dezelfde routecontext. Vergelijk status en response. Controleer dat de oorspronkelijke classificatie intact is en dat geweigerde schrijfaanvragen een rij in `platform.Audit` zonder onbevestigde tenant of object-ID hebben.
4. Open het toegewezen ticket als System Owner en vergelijk met de analistweergave. Controleer dat de bronpayload en classificatie niet via het beperkte detail worden getoond. Test dezelfde lijst en detail met een platformbeheerder zonder procesrol.
5. Gebruik `GET /api/v1/audit` als auditbevoegde platformbeheerder en als een beheerder zonder dat recht. Verwacht respectievelijk toegang en weigering. Gebruik de bestaande audit-smoke voor schrijfmethoden en vergelijk de eerdere auditrijen na gebruikers- en klantdeactivering.
6. Demonstreer ingest tot US-01 de HTTP-route levert via de geautomatiseerde servicetest. De geslaagde ingest heeft één alert en één auditrij met bron-ID. De afgewezen onbekende sleutel heeft geen geverifieerde klant of bron. Leg testuitvoer en desgewenst geanonimiseerde SQL-velden vast, zonder payload of sleutelwaarde.

Gebruik de volgende alleen-lezen query in de geïsoleerde demodatabase. Vergelijk `ObjectId` en `Actor` met de IDs uit de handeling en `TenantId` en `ScopeId` met de testklant en scope.

```sql
SELECT TOP (20) ActorType, Actor, CreatedAt, TenantId, ScopeId, Action, Result, ObjectType, ObjectId
FROM workflow.Audit
ORDER BY CreatedAt DESC;

SELECT TOP (20) ActorType, Actor, CreatedAt, TenantId, ScopeId, Action, Result, ObjectType, ObjectId
FROM platform.Audit
WHERE Result IN (N'Denied', N'Failed')
ORDER BY CreatedAt DESC;
```
