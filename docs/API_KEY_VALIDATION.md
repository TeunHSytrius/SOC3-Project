# API-sleutelvalidatie – US-03B

**Project:** SOC3
**User story:** US-03B
**Versie:** 1.0
**Datum:** 7 december 2026

## 1. Doel

De API-sleutelvalidator controleert of een externe securitybron beschikt over een geldige API-sleutel, een actieve klant en een geldige scopekoppeling.

De validator wordt centraal aangeboden vanuit Soc.Business, zodat US-01 en toekomstige ingestfunctionaliteit dezelfde validatielogica kunnen gebruiken.

Het aanmaken en intrekken van API-sleutels valt onder US-03A.

## 2. Architectuur

| Bestand                     | Verantwoordelijkheid                                      |
| --------------------------- | --------------------------------------------------------- |
| `ApiKeyValidationResult.cs` | Resultaatcontract met geverifieerde identificatiegegevens |
| `IApiKeyValidator.cs`       | Herbruikbare interface voor sleutelvalidatie              |
| `ApiKeyValidator.cs`        | Validatie van de sleutel en bijbehorende databasegegevens |
| `ApiKeys.cs`                | Sleutelformaat, generatie en SHA-256-hashing              |
| `SocDbContext.cs`           | Toegang tot de bestaande platformtabellen                 |
| `Program.cs`                | Dependency injection                                      |
| `ApiKeyValidatorTests.cs`   | Unit- en SQL-integratietests                              |

De implementatie hergebruikt de bestaande `ApiSource`, `Tenant` en `Scope`-entiteiten. Er worden geen nieuwe database-entiteiten, tabellen of migraties geïntroduceerd.

## 3. Sleutelcontract

Het sleutelcontract is vastgelegd in [API_KEYS.md](API_KEYS.md).

Een geldige API-sleutel bestaat uit:

- De vaste prefix `soc_`.
- 32 cryptografisch willekeurige bytes.
- Een Base64Url-weergave van 43 tekens zonder padding.
- Een totale sleutellengte van 47 tekens.

Het formaat wordt gecontroleerd voordat de database wordt geraadpleegd.

De sleutel wordt niet getrimd of genormaliseerd. Alleen sleutels die voldoen aan het afgesproken formaat worden gehasht.

De SHA-256-hash wordt berekend met de bestaande `ApiKeys.Hash()`-methode.

## 4. Validatieproces

```mermaid
flowchart TD
    A[API-sleutel ontvangen] --> B{Geldig formaat?}
    B -->|Nee| X[Retourneer null]
    B -->|Ja| C[Bereken SHA-256-hash]
    C --> D[Zoek ApiSource met bijbehorende Tenant en Scope]
    D --> E{Bron en klant actief en scope geldig?}
    E -->|Nee| X
    E -->|Ja| F{Exacte hashvergelijking geslaagd?}
    F -->|Nee| X
    F -->|Ja| G[Retourneer geverifieerde ID's]
```

De validator controleert:

1. Of een sleutel aanwezig is en voldoet aan het sleutelcontract.
2. Of de hash overeenkomt met een geregistreerde securitybron.
3. Of de securitybron actief is.
4. Of de gekoppelde klant bestaat en actief is.
5. Of de gekoppelde scope bestaat.
6. Of de scope bij dezelfde klant hoort als de securitybron.
7. Of de opgeslagen hash exact overeenkomt met de berekende hash.

De databasequery gebruikt de bestaande unieke index op `ApiSource.Hash`.

Na de databasequery wordt de hash aanvullend vergeleken met `CryptographicOperations.FixedTimeEquals`. Hiermee wordt voorkomen dat verschillen in SQL Server-collation leiden tot acceptatie van een afwijkende hash.

De exacte hashvergelijking wordt in constante tijd uitgevoerd voor hashes van gelijke lengte. Dit betekent niet dat de volledige databasequery of validatie een constante uitvoeringstijd heeft.

Er wordt geen caching toegepast. Bij iedere validatie van een sleutel met een geldig formaat worden de actuele databasegegevens geraadpleegd.

## 5. Validatiecontract

De validator is beschikbaar via:

```csharp
Task<ApiKeyValidationResult?> ValidateAsync(
    string? apiKey,
    CancellationToken cancellationToken = default);
```

### Geldige sleutel

Bij succesvolle validatie wordt uitsluitend het volgende resultaat teruggegeven:

| Veld     | Type | Betekenis                   |
| -------- | ---- | --------------------------- |
| TenantId | Guid | Geverifieerde klant         |
| ScopeId  | Guid | Geverifieerde scope         |
| SourceId | Guid | Geregistreerde securitybron |

De identificatiegegevens zijn afkomstig uit de database en niet uit het externe request.

### Ongeldige sleutel

Bij een ontbrekende, ongeldige, onbekende of ingetrokken sleutel wordt `null` teruggegeven.

Hetzelfde resultaat wordt teruggegeven bij een inactieve klant, ontbrekende klant of ongeldige scopekoppeling.

Hierdoor wordt geen informatie teruggegeven over de reden waarom een specifieke sleutel is geweigerd.

### Databasefouten

Een databasefout wordt niet omgezet naar een ongeldige sleutel. De exception wordt doorgegeven aan de aanroepende applicatielaag.

Hierdoor blijft het onderscheid tussen een geweigerde sleutel en een technische storing behouden.

Annulering wordt ondersteund via een `CancellationToken`.

## 6. Security

De validator:

- Accepteert geen klant-, scope- of bron-ID's vanuit het request.
- Gebruikt uitsluitend servergeverifieerde databasegegevens.
- Hergebruikt het bestaande sleutel- en hashcontract.
- Gebruikt de volledige hash en niet alleen de zichtbare sleutelprefix.
- Voert geparameteriseerde EF Core-query's uit.
- Geeft geen sleutelgeheim of hash terug.
- Logt zelf geen API-sleutels of hashes.
- Controleert de actuele status bij iedere validatie van een correct geformatteerde sleutel.
- Gebruikt `AsNoTracking()` omdat validatie geen gegevens wijzigt.

De validator verleent geen gebruikersrollen of beheerdersrechten. Het resultaat is uitsluitend bedoeld voor het authenticeren van een externe securitybron.

Gevoelige EF Core-logging mag niet worden ingeschakeld bij het verwerken van API-sleutels.

## 7. Gebruik binnen US-01

De validator is geregistreerd via dependency injection:

```csharp
builder.Services.AddScoped<IApiKeyValidator, ApiKeyValidator>();
```

US-01 kan de interface injecteren in de service of controller die verantwoordelijk is voor alert ingest.

De externe securitytool levert de API-sleutel aan via de `X-API-Key`-header.

De ingestlaag moet controleren dat precies één sleutelwaarde is aangeleverd. De waarde wordt zonder normalisatie doorgegeven aan de validator.

Voorbeeld van het aanroepen van de validator:

```csharp
ApiKeyValidationResult? identity =
    await validator.ValidateAsync(apiKey, cancellationToken);
```

Bij een resultaat van `null` wordt het externe verzoek geweigerd met een generieke authenticatiefout.

Bij succesvolle validatie gebruikt US-01 uitsluitend de teruggegeven `TenantId`, `ScopeId` en `SourceId` voor verdere verwerking.

US-01 moet daarnaast:

- Klant-, scope- en schemawaarden uit externe requests weigeren.
- Het klantschema server-side bepalen aan de hand van de geverifieerde TenantId.
- Technische databasefouten veilig afhandelen.
- Externe authenticatie gescheiden houden van browsersessies en CSRF-bescherming.
- De geverifieerde securitybron gebruiken voor auditlogging.
- Geen API-sleutels of hashes opnemen in foutmeldingen en logs.

De implementatie van het ingestendpoint, alertopslag, rate limiting voor externe verzoeken en de volledige ingestketen vallen buiten US-03B.

## 8. Datamodel

De validatie gebruikt de volgende bestaande platformtabellen:

| Tabel            | Gebruik                                   |
| ---------------- | ----------------------------------------- |
| platform.Sources | Sleutelhash, bronidentiteit en bronstatus |
| platform.Tenants | Klantidentiteit en klantstatus            |
| platform.Scopes  | Scope-identiteit en bijbehorende klant    |

De bestaande database heeft een foreign key van `ApiSource` naar `Scope`.

De koppeling tussen `ApiSource.TenantId` en `Scope.TenantId` wordt aanvullend gecontroleerd in de validator. Deze consistentie wordt niet volledig afgedwongen door de huidige databaseconstraints.

Een scope heeft momenteel geen afzonderlijke actiefstatus. Validatie controleert daarom het bestaan van de scope en de klantkoppeling.

De implementatie gebruikt de EF Core-baseline uit US-46A. De definitieve keuze voor het leidende klant- en alertmodel binnen US-46 kan gevolgen hebben voor US-03B en US-01.

## 9. Teststrategie

### 9.1 Unit tests

De unit tests controleren ongeldige sleutelformaten, ontbrekende sleutels, annulering en het afhandelen van een ontbrekende databaseconfiguratie.

Ongeldige sleutelformaten moeten worden geweigerd voordat een databaseverbinding nodig is.

### 9.2 SQL-integratietests

De integratietests gebruiken echte SQL Server-data.

Voor iedere SQL-test wordt een afzonderlijke database met de prefix `SocApiKeyTest_` aangemaakt. Het schema wordt opgebouwd met de bestaande EF Core-migraties.

De testgegevens worden rechtstreeks opgeslagen via `SocDbContext`. De tests gebruiken geen beheerendpoint of `ApiKeyService` uit US-03A.

De testhashes worden onafhankelijk berekend, zodat dezelfde implementatiefout niet automatisch in productiecode en fixtures terechtkomt.

De testdatabase wordt na afloop verwijderd.

### 9.3 Testscenario's

| Scenario                                    | Verwacht resultaat                |
| ------------------------------------------- | --------------------------------- |
| Geldige sleutels voor verschillende klanten | Correcte geverifieerde identiteit |
| Onbekende sleutel met gelijke prefix        | Geweigerd                         |
| Ongeldig sleutelformaat                     | Geweigerd zonder databasequery    |
| Ontbrekende sleutel                         | Geweigerd zonder databasequery    |
| Ingetrokken securitybron                    | Volgende validatie geweigerd      |
| Gedeactiveerde klant                        | Volgende validatie geweigerd      |
| Scope van andere klant                      | Geweigerd                         |
| Ontbrekende klant                           | Geweigerd                         |
| Ontbrekende scope                           | Databaseconstraint weigert opslag |
| Afwijkende opgeslagen hash                  | Geweigerd                         |
| Databaseconfiguratiefout                    | Exception wordt doorgegeven       |
| Geannuleerd verzoek                         | Cancellation exception            |
| Geldig resultaatcontract                    | Uitsluitend geverifieerde ID's    |

Een ontbrekende scope kan bij een intact databaseschema niet worden opgeslagen. De validator controleert het bestaan van de scope daarnaast via de databasequery.

### 9.4 Tests uitvoeren

De tests gebruiken de omgevingsvariabele:

`SOC_SQL_TEST_CONNECTION`

Deze variabele bevat de verbinding naar een SQL Server-testinstantie waarop tijdelijke databases mogen worden aangemaakt en verwijderd.

Gebruik uitsluitend een lokale of daarvoor bestemde SQL Server-testinstantie.

Start bijvoorbeeld de lokale SQL Server-container:

```powershell
docker compose up -d --wait sqlserver
```

Stel bij gebruik van de standaard lokale Docker-configuratie de volgende omgevingsvariabele in:

```powershell
$env:SOC_SQL_TEST_CONNECTION = "Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True"
```

Gebruik bij een afwijkende SQL Server-configuratie de eigen verbindingsgegevens.

Voer vanuit de hoofdmap uit:

```powershell
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~ApiKeyValidatorTests"
```

De volledige backendtestsuite kan worden uitgevoerd met:

```powershell
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

Wanneer de omgevingsvariabele ontbreekt, worden de SQL-integratietests overgeslagen. Dit telt niet als succesvolle volledige verificatie van US-03B.

### 9.5 CI

De bestaande native GitHub Actions-job is uitgebreid zodat zowel de migratietests van US-46A als de validatietests van US-03B worden uitgevoerd nadat SQL Server beschikbaar is.

Hiervoor is de bestaande testfilter uitgebreid met `ApiKeyValidatorTests`.

De bestaande backendtests en API-smoketests blijven onderdeel van de CI-workflow.

De workflow is vastgelegd in `.github/workflows/docker.yml`.

De definitieve CI-verificatie volgt bij de pull request naar develop.

### 9.6 Testresultaten

**Testdatum:** 7 december 2026
**Testomgeving:** Lokale ontwikkelomgeving, Windows
**Backend:** .NET 10
**Database:** SQL Server 2022 via Docker
**Testframework:** xUnit
**API-smoketests:** Node.js

#### US-03B-tests

| Testsoort              | Aantal | Geslaagd | Mislukt | Overgeslagen |
| ---------------------- | ------ | -------- | ------- | ------------ |
| Unit- en contracttests | 14     | 14       | 0       | 0            |
| SQL-integratietests    | 8      | 8        | 0       | 0            |
| Totaal                 | 22     | 22       | 0       | 0            |

Resultaat:

```text
Test summary: total: 22, failed: 0, succeeded: 22,
skipped: 0, duration: 10.2s
```

Alle SQL-integratietests zijn daadwerkelijk uitgevoerd tegen SQL Server.

#### Volledige backendtestsuite

```text
Test summary: total: 81, failed: 0, succeeded: 81,
skipped: 0, duration: 10.7s
```

Alle 81 backendtests zijn geslaagd, inclusief de bestaande tests van US-03A, de migratietests van US-46A en de nieuwe tests van US-03B.

De backendbuild is eveneens geslaagd.

De bestaande dependency- en nullabilitywaarschuwingen blijven projectbrede aandachtspunten. Er zijn voor US-03B geen nieuwe dependencies toegevoegd.

### 9.7 Database-initialisatie

Tijdens de lokale verificatie bleek dat de bestaande ontwikkel-database nog geen EF Core-baseline bevatte.

Sinds US-46A weigert de backend in deze situatie bewust op te starten. Hiermee wordt voorkomen dat de initiële migratie ongecontroleerd op bestaande tabellen wordt toegepast.

Voor de verificatie van US-03B is daarom een afzonderlijke ontwikkel-database gebruikt:

`Soc3DevUS03B`

De bestaande database is niet verwijderd of aangepast.

Bij het opstarten van de backend is de volgende migratie succesvol toegepast:

```text
20261205201845_InitialPlatformAndDomain
```

De demogegevens zijn vervolgens geïnitialiseerd en de backend is gestart op:

```text
http://localhost:8081
```

De healthcheck gaf de status `ok` terug.

Voor het behouden en upgraden van bestaande databases wordt verwezen naar de [baselineprocedure](INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain).

De migratie van de oorspronkelijke lokale ontwikkel-database is binnen US-03B niet uitgevoerd. De bestaande migratie- en upgradetests van US-46A zijn wel onderdeel van de geslaagde backendtestsuite.

### 9.8 API-smoketest en regressiecontrole

Na het opstarten van de backend is de bestaande API-smoketest uitgevoerd:

```powershell
node tests/smoke.mjs
```

Resultaat:

```text
PASS: authentication, account management, organization management, tenant isolation and CSRF.
PASS: US-03A API key creation.
PASS: US-03A metadata retrieval and authorization.
PASS: US-03A concurrent and repeated revocation.
PASS: US-03A audit logging without API key secrets.
PASS: US-03A API key management.
PASS: Sprint 1 regression tests and US-03A API key management.
```

Hiermee is gecontroleerd dat de aanpassingen aan de gedeelde securityhelper en applicatieconfiguratie geen regressies veroorzaken binnen de geteste bestaande functionaliteit.

De centrale validator wordt rechtstreeks getest via de unit- en SQL-integratietests. De smoketest bevat nog geen externe API-sleutelvalidatie via een ingestendpoint, omdat dit endpoint onderdeel is van US-01.

Ook de Git-diffcontrole is zonder meldingen uitgevoerd:

```powershell
git diff --check
```

### 9.9 Beperkingen van de verificatie

- De volledige externe ingestketen is nog niet gerealiseerd.
- HTTP-foutresponses voor externe API-sleutelvalidatie worden binnen US-01 geïmplementeerd en getest.
- De test voor databasefouten controleert een ontbrekende databaseconfiguratie, niet een daadwerkelijke netwerkstoring tijdens een SQL-query.
- De test voor een ontbrekende scope controleert de bestaande foreign key. Databaseconstraints worden niet uitgeschakeld om inconsistente testgegevens te creëren.
- Het resultaatcontract en de geteste exception bevatten geen sleutelgeheim of hash. Volledige verificatie van logging binnen de externe ingestketen volgt bij US-01.
- De lokale tests zijn geslaagd. CI en de onafhankelijke PR-review moeten nog worden afgerond.

## 10. Acceptatiecriteria

| Acceptatiecriterium                        | Implementatie                                 | Verificatie       |
| ------------------------------------------ | --------------------------------------------- | ----------------- |
| Herbruikbare validator                     | IApiKeyValidator en ApiKeyValidator           | Lokaal geslaagd   |
| Veilige hashvergelijking                   | SHA-256, hashindex en exacte vergelijking     | Lokaal geslaagd   |
| Ongeldige en ontbrekende sleutels weigeren | Formaat- en hashvalidatie                     | Lokaal geslaagd   |
| Ingetrokken sleutels weigeren              | Controle op ApiSource.IsActive                | SQL-test geslaagd |
| Inactieve klanten weigeren                 | Controle op Tenant.IsActive                   | SQL-test geslaagd |
| Ongeldige scopekoppeling weigeren          | Controle op scopebestaan en TenantId          | SQL-test geslaagd |
| Geen onbevestigde tenantId vertrouwen      | Identiteit uitsluitend afkomstig uit database | SQL-test geslaagd |
| Tests onafhankelijk van US-03A             | Directe SQL-fixtures                          | SQL-test geslaagd |
| Geen sleutelgeheimen in het resultaat      | Beperkt resultaatcontract                     | Test geslaagd     |
| Gebruikscontract voor US-01                | Vastgelegd in hoofdstuk 7                     | Gedocumenteerd    |

De acceptatiecriteria zijn afgedekt door de implementatie, lokale tests en documentatie. De formele afronding volgt na CI, review en merge.

## 11. Afbakening

US-03B introduceert geen:

- Nieuwe controllers of API-endpoints.
- Nieuwe database-entiteiten of migraties.
- Nieuw gebruikersautorisatiesysteem.
- Functionaliteit voor sleutelbeheer.
- Alertopslag of ticketafhandeling.

De volledige ingestketen wordt gerealiseerd en getest binnen US-01.

## 12. Definition of Done

- [x] Centrale validator-interface gerealiseerd.
- [x] Resultaat- en foutcontract vastgelegd.
- [x] Bestaande sleutel- en hashfunctionaliteit hergebruikt.
- [x] Bronstatus, klantstatus en scopekoppeling gecontroleerd.
- [x] Uitsluitend servergeverifieerde identificatiegegevens teruggegeven.
- [x] Onafhankelijke SQL-testfixtures gerealiseerd.
- [x] Positieve en negatieve validatietests geslaagd.
- [x] Alle 22 US-03B-tests geslaagd.
- [x] Alle 81 backendtests geslaagd.
- [x] Backendbuild geslaagd.
- [x] Bestaande API-smoketest geslaagd.
- [x] Gebruikscontract voor US-01 gedocumenteerd.
- [x] Lokale testresultaten vastgelegd.
- [x] CI-configuratie uitgebreid.
- [ ] CI-controles geslaagd op de definitieve PR.
- [ ] Pull request gereviewd en goedgekeurd.
- [ ] Pull request gemerged naar develop.

## Referenties

- [US-03B – API-sleutelvalidatie](https://trello.com/c/55JcXer6)
- [US-03A – API-sleutelbeheer](https://trello.com/c/wBumwV9T)
- [API-sleutelcontract](API_KEYS.md)
- [Installatiehandleiding en EF Core-baseline](INSTALLATIE.md)
- Technisch ontwerp SOC, versie 1.3.
