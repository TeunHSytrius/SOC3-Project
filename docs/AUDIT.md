# Operationele audit (US-48)

De bestaande tabellen `platform.Audit` en `workflow.Audit` registreren raadplegingen, mutaties en relevante weigeringen. `CaseEvent` en `AlertEvent` blijven de operationele tijdlijn. `SocService.Log` registreert platformacties, waaronder authenticatie en rechtenbeheer. `LogTenant` voegt operationele audit toe aan de tenantcontext.

## Contract en opslag

- Een auditrecord krijgt een unieke ID en een UTC-tijdstip van de server. `Action` beschrijft de handeling. `Result` is `Succeeded` voor een geslaagde handeling, `Rejected` voor een inhoudelijk/validatieverzoek met HTTP 400 of 409, `Denied` voor een autorisatie-/zichtbaarheidsweigering met HTTP 403 of 404, en `Failed` voor een technische databasefout. `ObjectType` en `ObjectId` identificeren het doel voor zover bekend. `Target` blijft beschikbaar voor bestaande samenvattingen met vooraf gekozen velden.
- `ScopeId` bevat uitsluitend een scope die de server via een geautoriseerd object of andere betrouwbare context heeft vastgesteld. Het veld blijft leeg bij platformbrede handelingen, verzoeken zonder bevestigde scope, geweigerde verzoeken waarvan het object niet betrouwbaar is vastgesteld, en samenvattingen over meerdere scopes.
- `ActorType` geeft aan of `Actor` een gebruiker (`User`) of bron (`Source`) identificeert. Een onbekende bron krijgt geen ingevuld actortype en een lege bestaande `Actor`-waarde. Aanvullende context is alleen afkomstig van geverifieerde brongegevens of een onder autorisatie opgehaald object.
- `workflow.Audit` gebruikt een samengestelde tenant- en scopesleutel. Een onbekende ingestbron wordt uitsluitend in platformaudit geregistreerd zonder tenant, scope, actor-ID of object-ID. Een geverifieerde bron met een afgewezen payload krijgt een auditrecord in de geverifieerde scope. US-01 gebruikt `AlertIngestAudit.StoreAsync` met de oorspronkelijke API-sleutel en het gevalideerde invoermodel, of met `null` na afkeuring van de payload. De service accepteert geen klant- of scope-ID uit het verzoek.
- De alert en succesregistratie worden samen opgeslagen. Classificatie, overdracht en tickettoewijzing slaan hun auditrecord op in dezelfde EF Core-opslagbewerking als de workflowmutatie. De schrijfroutes voor deze acties registreren weigeringen apart, zonder ongeverifieerde context. Een fout tijdens de opslag wordt na de mislukte transactie geregistreerd als de database daarvoor bereikbaar is.
- Werkvoorraad en classificatie-inzage behouden de platformvermeldingen voor bestaande auditconsumenten. De volledige operationele context staat in de tenantaudit. US-27 beheert het auditoverzicht en eventuele nieuwe zoek- en filtermogelijkheden.

## Integriteit en bewaring

De applicatie biedt alleen het bestaande leesendpoint voor platformaudit. Het vereist een actieve platformtoewijzing met `CanReadAudit` en de geldende 2FA-controle. Beide EF-contexten weigeren wijzigingen en verwijderingen van getrackte auditrecords. De garanties gelden voor de applicatie en haar routes. Directe SQL-bevoegdheden vallen onder databasebeheer.

Nieuwe operationele audit gebruikt vaste acties, resultaten en objecttypen, servergeverifieerde ID's en expliciet gekozen velden. Headers, cookies, tokens, wachtwoorden, sleutels, recoverycodes, connection strings, complete payloads en uitzonderingsdetails horen niet in de audit. De toewijzingsaudit bevat een vlag voor een afwijkingsmotivatie. De toelichting zelf staat in de interne tickettijdlijn. Historische auditwaarden worden tijdens de upgrade bewaard.

Afsluiting en deactivering verwijderen geen auditrecords. US-48 introduceert geen verwijdertaak of bewaartermijn. US-40 behandelt de nog te bevestigen bewaartermijnen, archivering en herstel.

## Auditdekkingsmatrix

Bij bestaande acties hieronder wordt het testbewijs bijgehouden in [US-48-TESTBEWIJS.md](US-48-TESTBEWIJS.md). Elke volgende feature moet bij de concrete handeling zowel succesvolle als geweigerde toegang testen met de geverifieerde objectcontext. US-44 controleert de totale dekking bij eindintegratie.

| Actie | Feature en ingang | Controle en audit | Actor en context | Test of status |
| --- | --- | --- | --- | --- |
| Ingest | US-01, `AlertIngestAudit.StoreAsync` | Sleutelvalidatie, `Melding ontvangen/Succeeded` samen met alert | Bron, tenant, scope en alert | `IngestStoresVerifiedContextAndRollsBackWhenSuccessAuditFails`. Service beschikbaar, externe route volgt in US-01 |
| Geweigerde ingest | US-01, dezelfde service | `Melding ontvangen/Denied`, bij opslagfout `Failed` | Gevalideerde bron in scope of onbekend op platform | Dezelfde test. HTTP-integratie volgt in US-01 |
| Intake | [US-37](https://trello.com/c/V0GZGbDe) | Intakepermissie, actie en resultaat bij aanmaken of koppelen | Gebruiker, tenant, scope en object | Workflowintegratie en test volgen in US-37 |
| Doorzetten naar analyse | US-37 | Intakepermissie, processtap en geldige analisttoewijzing | Gebruiker, tenant, scope en ticket | Workflowintegratie en test volgen in US-37 |
| Analyse en classificatie | US-07, `ClassificationService.Classify` | Effectieve analistbevoegdheid, toewijzing en status. `Melding geclassificeerd/Succeeded`, `Rejected` (400/409) of `Denied` (403/404) | Gebruiker en alert in tenant/scope bij succes; scope leeg bij geweigerde aanvraag zonder bevestigd object | `T02_T05_ClassificationHistoryAndAuditAreStored` |
| Tickettoewijzing | US-06, `TicketWorkflow.AssignAsync` | Coördinator, geldige classificatie en System Owner binnen scope. `TicketAssigned/Succeeded`, `Rejected` (HTTP 400/409) of `Denied` | Gebruiker en ticket in tenant/scope bij succes | `UsesTheExplicitClassifiedAlertAndPreservesAssignmentAuditAndVersion` |
| Overdracht | US-07, `ClassificationService.Handover`. Onderzoeksoverdracht volgt in [US-16](https://trello.com/c/gTCSktBm) | Toegewezen analist, bevestigd incident en coördinator in scope. `Ticket overgedragen naar coordinator/Succeeded`, `Rejected` (400/409) of `Denied` (403/404) | Gebruiker en ticket in tenant/scope bij succes; scope leeg bij geweigerde aanvraag zonder bevestigd object | `T03_IncidentGoesToTheCoordinatorAndInvestigationNeedIsKept`. US-16 levert eigen integratietests |
| Uitvoering | [US-15](https://trello.com/c/xYZVvVje) | Controle op toegewezen object, processtap en toegestane uitvoeringsactie | Gebruiker, tenant, scope en onderzoek | Uitvoeringsactie en integratietest volgen in US-15 |
| Validatie | [US-38](https://trello.com/c/B29pooiC) | Toegewezen analist en geldige processtap | Gebruiker, tenant, scope en onderzoek | Route en integratietest volgen in US-38 |
| Afhandeling | [US-38](https://trello.com/c/B29pooiC) | Rechten en statusovergang controleren, audit bewaren | Gebruiker, tenant, scope en object | Afsluitroute en integratietest volgen in US-38 |
| Zoeken | US-18 | Tenant- en scopefilter toepassen voor de zoekopdracht. Bewaar geen vrije zoektekst in audit | Gebruiker en geautoriseerde scopes | Nog geen vrije zoekroute |
| Lezen | US-04/05, US-06, US-07 en US-09 | Werkvoorraad, detail, toewijzingsopties, classificatie en SLA-rapportage. Filter op tenant, scope en waar relevant eigenaarschap | Gebruiker, geautoriseerde scope en eventueel alert-ID | `RightsMatrix_ListAndDetailMatchDirectQuery_ForEveryRoleOverTwoCustomers` en `SystemOwnerCannotReadTheClassificationOfAnOwnTicket` bewijzen zichtbaarheid. Aanvullend auditbewijs staat in het testbewijs |
| Exporteren | [US-43](https://trello.com/c/DI5xqic4) | Pas dezelfde selectie en objectrechten toe op de export, audit de export zonder inhoud te kopiëren | Gebruiker en geautoriseerde context | Route en integratietest volgen in US-43 |
