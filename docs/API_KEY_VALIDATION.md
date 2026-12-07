# API-sleutelvalidatie — US-03B

| Onderdeel | Gegevens |
| --- | --- |
| Project | SOC3 |
| User story | [US-03B](https://trello.com/c/55JcXer6) |
| Versie | 1.2 |
| Datum | 7 december 2026 |
| Sprint | Sprint 2 |
| Werkbranch | `feature/us-3b` |
| Pull request | [PR #81](https://github.com/TeunHSytrius/SOC3-Project/pull/81) |
| Status | Geïmplementeerd en getest; definitieve PR-goedkeuring volgt |

## Inhoudsopgave

1. [Doel en afbakening](#1-doel-en-afbakening)
2. [Architectuur](#2-architectuur)
3. [Sleutelcontract](#3-sleutelcontract)
4. [Validatieproces](#4-validatieproces)
5. [Resultaat- en foutcontract](#5-resultaat--en-foutcontract)
6. [Beveiliging](#6-beveiliging)
7. [Datamodel](#7-datamodel)
8. [Integratie met US-01](#8-integratie-met-us-01)
9. [Teststrategie](#9-teststrategie)
10. [Testresultaten](#10-testresultaten)
11. [Code-review](#11-code-review)
12. [Acceptatiecriteria](#12-acceptatiecriteria)
13. [Definition of Done](#13-definition-of-done)

---

## 1. Doel en afbakening

### 1.1 User story

Als SOC-platform wil ik de authenticiteit van een aangeleverde API-sleutel controleren, zodat alleen een actieve securitybron met een geldige klant-/scopekoppeling toegang kan krijgen.

### 1.2 Doel

US-03B realiseert een centrale en herbruikbare API-sleutelvalidator.

De validator bepaalt aan de hand van een aangeleverde API-sleutel of de bijbehorende securitybron, klant en scope geldig zijn.

Bij succesvolle validatie ontvangt de aanroepende applicatielaag uitsluitend de servergeverifieerde identificatiegegevens die nodig zijn voor verdere verwerking.

### 1.3 Afbakening

Binnen US-03B vallen:

- Centrale API-sleutelvalidatie.
- Controle van het afgesproken sleutel- en hashformaat.
- Controle van bronstatus, klantstatus en scopekoppeling.
- Een herbruikbaar resultaat- en foutcontract.
- Unit- en SQL-integratietests.
- Documentatie van het gebruik binnen US-01.

Buiten US-03B vallen:

- API-sleutels aanmaken, beheren en intrekken.
- Nieuwe controllers of API-endpoints.
- Nieuwe database-entiteiten of migraties.
- Een nieuw gebruikersautorisatiesysteem.
- Alert ingest en alertopslag.
- Rate limiting van externe verzoeken.
- De volledige externe authenticatie- en ingestketen.

Het sleutelbeheer behoort tot US-03A. De integratie met alert ingest volgt binnen US-01.

---

## 2. Architectuur

### 2.1 Positionering

De validator bevindt zich in Soc.Business en maakt gebruik van de bestaande SocDbContext.

```mermaid
flowchart TD
    A["Aanroepende applicatielaag - US-01"] --> B[IApiKeyValidator]
    B --> C[ApiKeyValidator]
    C --> D[ApiKeys]
    C --> E[SocDbContext]
    E --> F[(SQL Server)]
    C --> G[ApiKeyValidationResult of null]
```

De bedrijfslogica blijft onafhankelijk van HTTP-verzoeken en controllers.

Hierdoor kan dezelfde validatie later worden hergebruikt door verschillende onderdelen van de applicatie zonder de authenticatielogica te dupliceren.

### 2.2 Bestanden

| Bestand | Verantwoordelijkheid |
| --- | --- |
| `Soc.Business/DTOs/ApiKeyValidationResult.cs` | Resultaatcontract |
| `Soc.Business/Services/IApiKeyValidator.cs` | Herbruikbare validator-interface |
| `Soc.Business/Services/ApiKeyValidator.cs` | Centrale validatielogica |
| `Soc.Business/Security/ApiKeys.cs` | Sleutelformaat, generatie en hashing |
| `Soc.Api/Program.cs` | Dependency injection |
| `Soc.Tests/ApiKeyValidatorTests.cs` | Unit- en SQL-integratietests |
| `.github/workflows/docker.yml` | Geautomatiseerde SQL-testuitvoering |

De bestaande `ApiSource`, `Tenant` en `Scope`-entiteiten worden hergebruikt.

### 2.3 Ontwerpkeuzes

| Keuze | Onderbouwing |
| --- | --- |
| Centrale service met interface | Hergebruik en testbaarheid |
| Bestaande SocDbContext | Aansluiting op de huidige architectuur |
| Geen extra repository | De validatie bestaat uit één afgebakende query |
| Bestaande SHA-256-helper | Voorkomt dubbele hashingimplementaties |
| Beperkt resultaatcontract | Geen onnodige gegevensoverdracht |
| Geen caching | Intrekking en deactivering worden bij volgende validatie verwerkt |
| Eén databasequery | Beperkt databaseverkeer en houdt de controles bij elkaar |
| Scoped dependency injection | Sluit aan op de levensduur van SocDbContext |

Er worden geen aanvullende packages of database-entiteiten geïntroduceerd.

---

## 3. Sleutelcontract

Het oorspronkelijke sleutelcontract is vastgelegd in [API_KEYS.md](API_KEYS.md).

### 3.1 Sleutelformaat

| Eigenschap | Waarde |
| --- | --- |
| Prefix | `soc_` |
| Willekeurige gegevens | 32 cryptografisch willekeurige bytes |
| Codering | Base64Url zonder padding |
| Gecodeerde lengte | 43 tekens |
| Totale sleutellengte | 47 tekens |
| Zichtbare prefix | Eerste 12 tekens |
| Hashalgoritme | SHA-256 |
| Hashrepresentatie | 64 hoofdletterige hexadecimale tekens |

De validator controleert:

- Aanwezigheid van de sleutel.
- De exacte sleutellengte.
- De hoofdlettergevoelige prefix.
- De toegestane Base64Url-tekens.
- De geldigheid van de opvulbits in het laatste teken.

Bij 32 bytes Base64Url-data zijn de laatste twee bits van het laatste gecodeerde teken opvulbits. De controle hierop voorkomt acceptatie van niet-canonieke representaties.

De sleutel wordt niet getrimd of genormaliseerd.

### 3.2 Hashing

De validator hergebruikt de bestaande `ApiKeys.Hash()`-methode.

De volledige API-sleutel wordt gehasht met SHA-256 en omgezet naar de afgesproken hexadecimale representatie.

De zichtbare prefix wordt niet gebruikt voor authenticatie. Deze prefix is uitsluitend bedoeld voor herkenning van een securitybron binnen het sleutelbeheer.

### 3.3 Compatibiliteit met US-03A

De bestaande werking van `Generate()`, `Hash()` en `GetPrefix()` blijft behouden.

De aanvullende methode `IsValidFormat()` controleert het volledige sleutelformaat voordat de validator een databasequery uitvoert.

Een aanvullende SQL-integratietest controleert rechtstreeks of een door `ApiKeys.Generate()` gegenereerde sleutel na registratie kan worden gevalideerd.

---

## 4. Validatieproces

```mermaid
flowchart TD
    A[API-sleutel ontvangen] --> B{Geldig formaat?}
    B -->|Nee| X[Retourneer null]
    B -->|Ja| C[Bereken SHA-256-hash]
    C --> D[Zoek ApiSource met Tenant en Scope]
    D --> E{Bron en klant actief?}
    E -->|Nee| X
    E -->|Ja| F{Scope bestaat en hoort bij klant?}
    F -->|Nee| X
    F -->|Ja| G{Exacte hashvergelijking geslaagd?}
    G -->|Nee| X
    G -->|Ja| H[Retourneer geverifieerde ID's]
```

De validator voert de volgende controles uit:

1. Controleer of het verzoek geannuleerd is.
2. Controleer het volledige sleutelformaat.
3. Bereken de SHA-256-hash.
4. Zoek de bijbehorende securitybron.
5. Controleer of de securitybron actief is.
6. Controleer of de gekoppelde klant bestaat en actief is.
7. Controleer of de gekoppelde scope bestaat.
8. Controleer of de scope bij dezelfde klant hoort als de securitybron.
9. Vergelijk de opgeslagen hash exact met de berekende hash.
10. Retourneer uitsluitend de geverifieerde identificatiegegevens.

De controles op bron, klant en scope worden uitgevoerd binnen één EF Core-query met inner joins.

De database bevat een unieke index op `ApiSource.Hash`. De query zoekt op de volledige hash en niet op de zichtbare sleutelprefix.

Na het ophalen van de databasegegevens wordt de hash aanvullend vergeleken met `CryptographicOperations.FixedTimeEquals`.

Deze vergelijking voorkomt dat bijvoorbeeld hoofdletterongevoelige SQL Server-collation of afwijkende witruimte leidt tot acceptatie van een niet-exact overeenkomende hash.

---

## 5. Resultaat- en foutcontract

### 5.1 Interface

```csharp
public interface IApiKeyValidator
{
    Task<ApiKeyValidationResult?> ValidateAsync(
        string? apiKey,
        CancellationToken cancellationToken = default);
}
```

De validator accepteert uitsluitend de API-sleutel en een optionele CancellationToken.

Klant-, scope- en bron-ID's worden niet als invoer geaccepteerd.

### 5.2 Geldige sleutel

```csharp
public sealed record ApiKeyValidationResult(
    Guid TenantId,
    Guid ScopeId,
    Guid SourceId);
```

| Veld | Betekenis |
| --- | --- |
| TenantId | Geverifieerde klant |
| ScopeId | Geverifieerde scope |
| SourceId | Geverifieerde securitybron |

Het resultaat bevat geen sleutelgeheim, hash, naam, gebruikersrol of overige metadata.

### 5.3 Ongeldige sleutel

| Situatie | Resultaat |
| --- | --- |
| Sleutel ontbreekt | null |
| Ongeldig sleutelformaat | null |
| Sleutel onbekend | null |
| Sleutel ingetrokken | null |
| Klant ontbreekt | null |
| Klant inactief | null |
| Scope ontbreekt | null |
| Scope hoort bij andere klant | null |
| Opgeslagen hash wijkt af | null |

Alle afwijzingen hebben hetzelfde resultaatcontract. Er wordt geen specifieke afwijzingsreden aan de aanroeper teruggegeven.

### 5.4 Technische fouten

Databasefouten worden niet omgezet naar `null`.

Een storing moet onderscheidbaar blijven van een ongeldige sleutel. Technische exceptions worden daarom doorgegeven aan de aanroepende applicatielaag.

Annulering wordt verwerkt via `CancellationToken` en wordt niet behandeld als een authenticatiefout.

De HTTP-afhandeling van deze situaties valt onder US-01.

---

## 6. Beveiliging

### 6.1 Securitymaatregelen

| Onderwerp | Maatregel |
| --- | --- |
| Sleutelgeheim | Wordt niet opgeslagen of teruggegeven door de validator |
| Hashing | Bestaande SHA-256-implementatie |
| Formaatvalidatie | Afwijzing vóór databasequery |
| Hashvergelijking | Volledige hash en aanvullende exacte vergelijking |
| SQL-injectie | Geparameteriseerde EF Core-query |
| Klantisolatie | Expliciete controle van klant- en scopekoppeling |
| Bronstatus | Controle op ApiSource.IsActive |
| Klantstatus | Controle op Tenant.IsActive |
| Intrekking | Geen caching van validatieresultaten |
| Informatievoorziening | Generiek afwijzingsresultaat |
| Logging | Validator logt zelf geen API-sleutels of hashes |
| Datatoegang | AsNoTracking bij de leesoperatie |

### 6.2 Hashvergelijking

`CryptographicOperations.FixedTimeEquals` vergelijkt hashes van gelijke lengte zonder afhankelijkheid van de positie van het eerste afwijkende teken.

Dit betekent niet dat de volledige databasequery of validatie een constante uitvoeringstijd heeft.

De databasequery gebruikt de bestaande hashindex. De aanvullende vergelijking controleert of de geretourneerde hash exact overeenkomt.

### 6.3 Klantisolatie

De aanroeper kan geen eigen tenant-, scope- of bron-ID opgeven aan de validator.

De identificatiegegevens worden uitsluitend afgeleid uit de geregistreerde securitybron en de daarbij behorende databasegegevens.

De validator controleert daarnaast expliciet of de scope bij dezelfde tenant hoort.

### 6.4 Actuele autorisatiegegevens

Bij iedere validatie van een correct geformatteerde sleutel worden de actuele databasegegevens geraadpleegd.

Een ingetrokken sleutel of gedeactiveerde klant wordt bij volgende validatie geweigerd zodra de wijziging in de database is vastgelegd.

Een validatieresultaat vormt geen permanente autorisatie en mag niet zonder nieuwe validatie worden hergebruikt voor toekomstige externe verzoeken.

De validator garandeert niet dat een bron of klant na succesvolle validatie actief blijft gedurende de volledige verdere alertverwerking.

### 6.5 Verantwoordelijkheden van de aanroeper

De validator verleent geen gebruikersrollen of beheerdersrechten.

De aanroeper moet ervoor zorgen dat:

- API-sleutels en hashes niet worden gelogd.
- Gevoelige EF Core-logging niet wordt ingeschakeld.
- Technische exceptions niet rechtstreeks worden teruggegeven aan externe clients.
- Transportbeveiliging en aanvullende ingestbeveiliging worden toegepast.

---

## 7. Datamodel

De validator gebruikt bestaande tabellen binnen het platformschema.

| Tabel | Relevante gegevens |
| --- | --- |
| platform.Sources | Id, TenantId, ScopeId, Hash, IsActive |
| platform.Tenants | Id, IsActive |
| platform.Scopes | Id, TenantId |

```mermaid
erDiagram
    TENANT ||--o{ SCOPE : bevat
    SCOPE ||--o{ APISOURCE : gekoppeld

    TENANT {
        Guid Id PK
        bool IsActive
    }

    SCOPE {
        Guid Id PK
        Guid TenantId FK
    }

    APISOURCE {
        Guid Id PK
        Guid TenantId
        Guid ScopeId FK
        string Hash UK
        bool IsActive
    }
```

Het diagram toont uitsluitend de voor validatie relevante eigenschappen en bestaande databasekoppelingen.

### 7.1 Relationele consistentie

De huidige database bevat een foreign key van `ApiSource.ScopeId` naar `Scope.Id`.

Een scope heeft daarnaast een foreign key naar Tenant.

De consistentie tussen `ApiSource.TenantId` en `Scope.TenantId` wordt niet volledig afgedwongen door de databaseconstraints.

De validator controleert deze koppeling daarom aanvullend.

Een scope heeft momenteel geen afzonderlijke actiefstatus. Validatie controleert het bestaan van de scope en de koppeling met de klant.

### 7.2 Afhankelijkheid van US-46

De implementatie gebruikt de EF Core-baseline uit US-46A.

Er worden binnen US-03B geen nieuwe migraties aangemaakt.

De definitieve keuze voor het leidende klant- en alertmodel binnen US-46 kan gevolgen hebben voor de implementatie van US-03B en US-01.

### 7.3 Openstaande datamodelpunten

Tijdens de onafhankelijke review van PR #81 zijn twee aandachtspunten voor het bestaande datamodel vastgesteld.

| Onderwerp | Actuele situatie | Voorgesteld vervolg |
| --- | --- | --- |
| Foreign key ApiSource naar Tenant | ApiSource.TenantId heeft geen directe foreign key naar Tenant.Id. De validator weigert bronnen zonder bestaande klant via de inner join. | Relationele consistentie verbeteren met een afzonderlijke EF Core-migratie. |
| Scope.IsActive | Volgens de reviewer bevat figuur 8 van het TO een actiefstatus voor Scope, terwijl de huidige entity deze property niet bevat. | Binnen US-46 afstemmen of scope-deactivering vereist is en het TO of de implementatie daarop aanpassen. |

Deze aandachtspunten zijn geen blockers voor US-03B.

De validator voldoet aan de huidige acceptatiecriteria. Eventuele aanpassingen aan het datamodel worden afzonderlijk uitgewerkt en afgestemd met het team.

---

## 8. Integratie met US-01

### 8.1 Dependency injection

De validator is geregistreerd in `Program.cs`:

```csharp
builder.Services.AddScoped<IApiKeyValidator, ApiKeyValidator>();
```

De aanroepende service of controller kan de interface via dependency injection ontvangen.

### 8.2 Gebruik

De externe securitytool levert de API-sleutel aan via de `X-API-Key`-header.

De ingestlaag controleert dat precies één sleutelwaarde is aangeleverd. De waarde wordt zonder normalisatie doorgegeven.

Voorbeeld:

```csharp
ApiKeyValidationResult? identity =
    await validator.ValidateAsync(apiKey, cancellationToken);
```

Bij `null` moet het externe verzoek worden geweigerd met een generieke authenticatiefout.

Bij succesvolle validatie gebruikt de ingestlaag uitsluitend de geverifieerde identificatiegegevens:

```csharp
Guid tenantId = identity.TenantId;
Guid scopeId = identity.ScopeId;
Guid sourceId = identity.SourceId;
```

Dit voorbeeld veronderstelt dat het resultaat vooraf op `null` is gecontroleerd.

### 8.3 Verantwoordelijkheden binnen US-01

US-01 moet aanvullend:

- Onbevestigde klant-, scope-, bron- en schemawaarden weigeren.
- Het klantschema server-side bepalen.
- De geverifieerde identiteit gebruiken bij alertverwerking.
- Technische databasefouten veilig afhandelen.
- Externe authenticatie gescheiden houden van browsersessies en CSRF-bescherming.
- Externe verzoeken beveiligen tegen misbruik.
- Auditlogging uitvoeren vanuit de geverifieerde securitybron.
- API-sleutels en hashes buiten foutmeldingen en logs houden.

US-03B introduceert geen tijdelijk endpoint om de validator via HTTP beschikbaar te stellen.

De volledige ingestketen wordt binnen US-01 geïmplementeerd en getest.

---

## 9. Teststrategie

### 9.1 Uitgangspunten

De tests bevinden zich in:

`backend/Soc.Tests/ApiKeyValidatorTests.cs`

De teststrategie bestaat uit:

- Unit- en contracttests.
- SQL-integratietests.
- Regressietests van bestaande functionaliteit.

De validatietests zijn onafhankelijk van de beheer-API uit US-03A.

### 9.2 Unit- en contracttests

De unit- en contracttests gebruiken een SocDbContext zonder databaseverbinding.

Hierdoor kan worden gecontroleerd dat ongeldige sleutels worden afgewezen voordat een databaseverbinding nodig is.

De tests controleren:

- Ontbrekende sleutels.
- Lege sleutels en witruimte.
- Ongeldige sleutellengtes.
- Ongeldige prefix.
- Ongeldige Base64Url-tekens.
- Niet-canonieke opvulbits.
- Ongeldige tekens midden in de sleutel.
- Annulering.
- Ontbrekende databaseconfiguratie.

De testgevallen met ongeldige tekens midden in de sleutel behouden bewust de geldige prefix, sleutellengte en het laatste teken. Hierdoor wordt de controle op toegestane tekens afzonderlijk getest.

### 9.3 SQL-integratietests

De SQL-integratietests gebruiken echte SQL Server-data.

Per test wordt een afzonderlijke tijdelijke database aangemaakt met de prefix:

`SocApiKeyTest_`

De database wordt opgebouwd met de bestaande EF Core-migraties en na afloop verwijderd.

Fixtures maken rechtstreeks Tenant-, Scope- en ApiSource-records aan via SocDbContext.

De testhashes worden onafhankelijk van de productiehelper berekend. Hiermee wordt voorkomen dat dezelfde hashingfout automatisch in zowel de productiecode als de testfixtures terechtkomt.

De tests roepen geen beheerendpoint of ApiKeyService uit US-03A aan.

### 9.4 Testscenario's

| Scenario | Testsoort | Verwacht resultaat |
| --- | --- | --- |
| Ontbrekende sleutel | Unit | null |
| Lege sleutel of witruimte | Unit | null |
| Ongeldige prefix | Unit | null |
| Ongeldige lengte | Unit | null |
| Ongeldige Base64Url-tekens | Unit | null |
| Ongeldige opvulbits | Unit | null |
| Ongeldige tekens midden in sleutel | Unit | null zonder databasequery |
| Geannuleerd verzoek | Unit | Cancellation exception |
| Ontbrekende databaseconfiguratie | Unit | Exception zonder sleutel of hash |
| Geldige sleutels voor verschillende klanten | SQL | Correcte afzonderlijke identiteit |
| Gegenereerde sleutel | SQL | Correcte geverifieerde identiteit |
| Onbekende sleutel met gelijke prefix | SQL | null |
| Ingetrokken securitybron | SQL | Volgende validatie geweigerd |
| Gedeactiveerde klant | SQL | Volgende validatie geweigerd |
| Scope van andere klant | SQL | null |
| Ontbrekende klant | SQL | null |
| Afwijkende opgeslagen hash | SQL | null |
| Ontbrekende scope | SQL | Databaseconstraint weigert opslag |
| Resultaatcontract | SQL | Uitsluitend geverifieerde ID's |

Meerdere invoervarianten worden uitgevoerd via een xUnit Theory.

Het aantal testgevallen is daardoor groter dan het aantal afzonderlijke scenario's in de tabel.

### 9.5 Ontbrekende scope

Een ontbrekende scope kan bij een intact databaseschema niet worden opgeslagen vanwege de bestaande foreign key.

De SQL-test controleert daarom dat de database een ongeldige scopekoppeling met een niet-bestaande scope weigert.

Daarnaast gebruikt de validator een inner join om het bestaan van de scope te controleren.

Databaseconstraints worden niet uitgeschakeld om kunstmatig ongeldige testgegevens aan te maken.

### 9.6 Tests uitvoeren

Start bijvoorbeeld de lokale SQL Server-container:

```bash
docker compose up -d --wait sqlserver
```

Stel de testverbinding in.

PowerShell:

```powershell
$env:SOC_SQL_TEST_CONNECTION = 'Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True'
```

Bash of macOS:

```bash
export SOC_SQL_TEST_CONNECTION='Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True'
```

De bovenstaande instellingen zijn uitsluitend bedoeld voor de standaard lokale Docker-democonfiguratie.

Gebruik een testaccount dat tijdelijke databases mag aanmaken en verwijderen.

Alleen US-03B:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~ApiKeyValidatorTests"
```

Volledige backendtestsuite:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

Wanneer `SOC_SQL_TEST_CONNECTION` ontbreekt, worden de SQL-integratietests overgeslagen.

Een geslaagde testuitvoering met overgeslagen SQL-tests geldt niet als volledige verificatie van US-03B.

### 9.7 Continuous Integration

De bestaande native GitHub Actions-job is uitgebreid met de API-sleutelvalidatietests.

De SQL-teststap voert zowel de migratietests als de validatietests uit:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --no-build --filter "FullyQualifiedName~PlatformDomainMigrationTests|FullyQualifiedName~ApiKeyValidatorTests"
```

SQL Server is beschikbaar voordat deze stap wordt uitgevoerd.

De bestaande backendtests, Docker-build en API-smoketests blijven behouden.

De workflow staat in:

[.github/workflows/docker.yml](../.github/workflows/docker.yml)

---

## 10. Testresultaten

### 10.1 Testomgeving

| Onderdeel | Omgeving |
| --- | --- |
| Testdatum | 7 december 2026 |
| Besturingssysteem | Windows |
| Backend | .NET 10 |
| Database | SQL Server 2022 via Docker |
| Testframework | xUnit |
| API-smoketest | Node.js |

### 10.2 Oorspronkelijke lokale verificatie

De eerste volledige verificatie is uitgevoerd vóór de aanvullende interne code-review.

| Testsoort | Geslaagd | Mislukt | Overgeslagen |
| --- | --- | --- | --- |
| Unit- en contracttests | 14 | 0 | 0 |
| SQL-integratietests | 8 | 0 | 0 |
| Totaal US-03B | 22 | 0 | 0 |
| Volledige backendtestsuite | 81 | 0 | 0 |

Uitvoer US-03B:

```text
Test summary: total: 22, failed: 0, succeeded: 22,
skipped: 0, duration: 10.2s
```

Uitvoer volledige backendtestsuite:

```text
Test summary: total: 81, failed: 0, succeeded: 81,
skipped: 0, duration: 10.7s
```

De backendbuild is eveneens geslaagd.

De bestaande dependency- en nullabilitywaarschuwingen blijven projectbrede aandachtspunten.

US-03B introduceert geen nieuwe package-referenties.

### 10.3 Definitieve lokale testresultaten na code-review

Na de interne code-review zijn vijf testgevallen toegevoegd.

| Testsoort | Oorspronkelijk | Geslaagd na uitbreiding | Mislukt | Overgeslagen |
| --- | --- | --- | --- | --- |
| Unit- en contracttests | 14 | 18 | 0 | 0 |
| SQL-integratietests | 8 | 9 | 0 | 0 |
| Totaal US-03B | 22 | 27 | 0 | 0 |
| Volledige backendtestsuite | 81 | 86 | 0 | 0 |

De uitbreiding is vastgelegd in commit `b6932be`.

Uitvoer van de volledige lokale backendtestsuite:

```text
Test summary: total: 86, failed: 0, succeeded: 86,
skipped: 0, duration: 11.2s
```

Alle 86 backendtests zijn geslaagd, inclusief alle 27 US-03B-tests.

Alle databaseafhankelijke tests zijn daadwerkelijk uitgevoerd tegen SQL Server in Docker. Er zijn geen tests overgeslagen.

### 10.4 Database-initialisatie

Tijdens de lokale verificatie bleek dat de oorspronkelijke ontwikkel-database nog geen EF Core-baseline bevatte.

De backend weigerde daarom bewust op te starten.

Voor de verificatie is een afzonderlijke ontwikkel-database gebruikt:

`Soc3DevUS03B`

De bestaande database is niet verwijderd of gemigreerd.

De volgende EF Core-migratie is succesvol toegepast:

```text
20261205201845_InitialPlatformAndDomain
```

Vervolgens zijn de demogegevens geïnitialiseerd en is de backend succesvol gestart op http://localhost:8081.

De healthcheck gaf de status `ok` terug.

Voor bestaande databases wordt verwezen naar de [baselineprocedure](INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain).

### 10.5 Regressietests

De bestaande API-smoketest is uitgevoerd tegen de draaiende backend:

```bash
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

Hiermee is vastgesteld dat de geteste bestaande functionaliteit bleef werken na de implementatie van US-03B.

De aanvullende interne code-review heeft uitsluitend geleid tot wijzigingen in testcode. De productiecode is daarbij niet gewijzigd.

### 10.6 Beperkingen van het testbewijs

- De volledige externe ingestketen is nog niet gerealiseerd.
- HTTP-foutresponses voor externe API-sleutelvalidatie worden binnen US-01 getest.
- De databasefouttest controleert ontbrekende databaseconfiguratie en geen daadwerkelijke netwerkstoring.
- De test voor een ontbrekende scope controleert de bestaande databaseconstraint.
- De test met een gegenereerde sleutel controleert een concrete gegenereerde sleutel en bewijst niet afzonderlijk de werking voor iedere mogelijke willekeurige sleutel.
- Het resultaatcontract en de geteste exception bevatten geen sleutelgeheim of hash. Volledige loggingverificatie binnen de ingestketen volgt bij US-01.

De lokale tests, onafhankelijke hertoetsing en CI-controles op commit `a75b86b` zijn geslaagd. De formele PR-goedkeuring en merge staan nog open.

### 10.7 Onafhankelijke verificatie

Tijdens de review van PR #81 heeft Thijs Dronkers de volledige backendtestsuite zelfstandig uitgevoerd tegen SQL Server in Docker.

| Controle | Resultaat |
| --- | --- |
| US-03B-tests | 27/27 geslaagd |
| SQL-integratietests US-03B | 9/9 geslaagd |
| Volledige backendtestsuite | 86/86 geslaagd |
| Mislukte tests | 0 |
| Overgeslagen tests | 0 |

De onafhankelijke verificatie bevestigt de eerder behaalde lokale testresultaten.

Daarnaast heeft de reviewer de implementatie vergeleken met het technisch ontwerp en de beveiligingskeuzes inhoudelijk beoordeeld.

Zie [PR #81](https://github.com/TeunHSytrius/SOC3-Project/pull/81) voor de reviewbevindingen.

### 10.8 GitHub Actions

Beide GitHub Actions-jobs zijn geslaagd op commit `a75b86b`.

| CI-job | Resultaat |
| --- | --- |
| Docker-build en smoketest | Geslaagd |
| Native application startup and smoke test | Geslaagd |

Het CI-testbewijs is beschikbaar via:

- [Volledige CI-run #47830316863](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/47830316863)
- [Native applicatie en SQL-integratietests](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/47830316863/job/146667179582)
- [Docker-build en smoketest](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/47830316863/job/146667179064)

De bovenstaande resultaten hebben betrekking op de gereviewde commit `a75b86b`. De CI-status van daaropvolgende commits wordt afzonderlijk gecontroleerd binnen PR #81.

---

## 11. Code-review

### 11.1 Formaatvalidatie

**Bevinding:** de oorspronkelijke tests met ongeldige Base64Url-tekens plaatsten deze tekens uitsluitend aan het einde van de sleutel.

Daardoor kon de laatste-tekencontrole deze invoer afwijzen zonder dat de controle op toegestane tekens afzonderlijk werd getest.

**Verbetering:** vier aanvullende testgevallen met ongeldige tekens midden in de sleutel.

| Teken | Doel |
| --- | --- |
| + | Reguliere Base64 in plaats van Base64Url |
| / | Reguliere Base64 in plaats van Base64Url |
| é | Niet-ASCII-teken |
| Spatie | Ongeldige interne witruimte |

De prefix, sleutellengte en het laatste teken blijven in deze testgevallen geldig.

**Status:** verwerkt en succesvol getest.

### 11.2 Compatibiliteit tussen generatie en validatie

**Bevinding:** de oorspronkelijke positieve SQL-tests gebruikten uitsluitend vooraf gedefinieerde sleutels.

De compatibiliteit met de productiehelper voor sleutelgeneratie werd niet rechtstreeks getest.

**Verbetering:** toevoeging van `ValidateAsync_GeneratedKey_ReturnsVerifiedIdentity`.

Deze test genereert een sleutel via `ApiKeys.Generate()`, registreert de bijbehorende hash rechtstreeks in SQL Server en controleert de geverifieerde identiteit.

De test blijft onafhankelijk van de beheer-API uit US-03A.

**Status:** verwerkt en succesvol getest.

### 11.3 Naamgeving van de databasefouttest

**Bevinding:** de oorspronkelijke testnaam suggereerde dat een niet-beschikbare database werd getest.

De feitelijke test gebruikte een ontbrekende databaseconfiguratie.

**Verbetering:** hernoemen van:

`ValidateAsync_DatabaseUnavailable_DoesNotHideFailure`

Naar:

`ValidateAsync_MissingDatabaseConfiguration_DoesNotHideFailure`

De nieuwe naam beschrijft de daadwerkelijke testconditie.

**Status:** verwerkt en succesvol getest.

### 11.4 Resultaat van de interne review

De geselecteerde verbeteringen zijn gerealiseerd zonder wijzigingen aan de productiecode.

De testklasse bevat 27 testgevallen, waarvan 9 SQL-integratietests.

De wijzigingen zijn vastgelegd in:

```text
b6932be
test: testdekking API-sleutelvalidatie versterkt (US-03B)
```

Alle 27 US-03B-tests en alle 86 backendtests zijn na deze wijzigingen geslaagd.

### 11.5 Onafhankelijke pull-requestreview

Op 7 december 2026 is PR #81 inhoudelijk beoordeeld door Thijs Dronkers.

De reviewer heeft de implementatie gecontroleerd in samenhang met het technisch ontwerp en de volledige backendtestsuite zelfstandig uitgevoerd.

De volgende onderdelen zijn positief beoordeeld:

- Uitsluitend servergeverifieerde identificatiegegevens teruggeven.
- Generiek afwijzingsresultaat bij ongeldige sleutels.
- Geen caching van validatieresultaten.
- Formaatvalidatie vóór databasegebruik.
- Correcte controle van Base64Url-opvulbits.
- Aanvullende exacte hashvergelijking na de SQL-query.
- Veilig resultaatcontract zonder sleutelgeheimen.
- SQL-integratietests met onafhankelijke testfixtures.

De reviewer heeft geen blokkerende bevindingen in de productiecode vastgesteld.

### 11.6 Verwerking van reviewfeedback

| Bevinding | Afhandeling | Status |
| --- | --- | --- |
| Documentatie bevat verouderde testresultaten | README en validatiedocumentatie bijgewerkt naar 27/27 US-03B-tests en 86/86 backendtests. CI-testbewijs toegevoegd. | Verwerkt in documentatie |
| Ontbrekende foreign key van ApiSource naar Tenant | Vastgelegd als afzonderlijk datamodelpunt in hoofdstuk 7.3. | Vervolgafstemming |
| Scope.IsActive wijkt af van het TO | Vastgelegd als afstemmingspunt tussen het TO en het datamodel. | Vervolgafstemming |
| Omvang van README-herstructurering | Grotere documentatieherstructureringen bij voorkeur in afzonderlijke toekomstige pull requests uitvoeren. | Aandachtspunt voor toekomstige PR's |

Naar aanleiding van de onafhankelijke review zijn geen wijzigingen aan de productiecode noodzakelijk.

De twee datamodelpunten vallen buiten de huidige scope van US-03B. De concrete uitwerking en taakverdeling worden afzonderlijk afgestemd.

Zie [PR #81](https://github.com/TeunHSytrius/SOC3-Project/pull/81) voor de volledige review.

---

## 12. Acceptatiecriteria

| Acceptatiecriterium | Implementatie | Verificatie |
| --- | --- | --- |
| Herbruikbare validator | IApiKeyValidator en ApiKeyValidator | Code en tests gecontroleerd |
| Veilige hashvergelijking | SHA-256 en exacte hashvergelijking | SQL-integratietest geslaagd |
| Ontbrekende en ongeldige sleutels weigeren | Formaat- en hashvalidatie | Unit- en SQL-tests geslaagd |
| Ingetrokken sleutels weigeren | ApiSource.IsActive | SQL-integratietest geslaagd |
| Inactieve klanten weigeren | Tenant.IsActive | SQL-integratietest geslaagd |
| Ongeldige scopekoppeling weigeren | Scopebestaan en klantkoppeling | SQL-integratietest geslaagd |
| Geen onbevestigde tenantId vertrouwen | Identiteit uitsluitend afkomstig uit database | Interface en SQL-tests gecontroleerd |
| Onafhankelijke testfixtures | Directe opslag via SocDbContext | SQL-integratietests geslaagd |
| Geen sleutelgeheimen in resultaat | Beperkt resultaatcontract | Serialisatietest geslaagd |
| Gebruikscontract voor US-01 | Hoofdstuk 8 | Gedocumenteerd |

De implementatie, lokale testresultaten en onafhankelijke verificatie dekken de acceptatiecriteria af.

Alle 27 US-03B-tests en alle 86 backendtests zijn geslaagd. Beide CI-jobs zijn eveneens geslaagd op commit `a75b86b`.

De formele afronding volgt na de controle van de laatste documentatiewijzigingen, definitieve PR-goedkeuring en merge.

---

## 13. Definition of Done

### Implementatie

- [x] Centrale validator-interface gerealiseerd.
- [x] Resultaat- en foutcontract gerealiseerd.
- [x] Bestaande sleutel- en hashfunctionaliteit hergebruikt.
- [x] Bronstatus, klantstatus en scopekoppeling gecontroleerd.
- [x] Uitsluitend servergeverifieerde identificatiegegevens teruggegeven.
- [x] Dependency injection geconfigureerd.
- [x] Bestaande datamodel behouden.

### Testen

- [x] Onafhankelijke SQL-testfixtures gerealiseerd.
- [x] Oorspronkelijke 22 US-03B-tests geslaagd.
- [x] Oorspronkelijke 81 backendtests geslaagd.
- [x] Backendbuild geslaagd.
- [x] Database-initialisatie en healthcheck geslaagd.
- [x] Bestaande API-smoketest geslaagd.
- [x] Aanvullende testdekking na interne review gerealiseerd.
- [x] Uitgebreide 27 US-03B-tests geslaagd.
- [x] Uitgebreide volledige backendtestsuite: 86/86 geslaagd.
- [x] Alle 9 SQL-integratietests van US-03B geslaagd.
- [x] Geen mislukte of overgeslagen tests.
- [x] Onafhankelijke hertoetsing door reviewer geslaagd.
- [x] Beide CI-jobs geslaagd op commit `a75b86b`.
- [ ] CI-controles op de laatste documentatiecommit geslaagd.

### Documentatie en oplevering

- [x] Gebruikscontract voor US-01 gedocumenteerd.
- [x] Technische keuzes vastgelegd.
- [x] Oorspronkelijke testresultaten vastgelegd.
- [x] Interne reviewbevindingen en wijzigingen vastgelegd.
- [x] README bijgewerkt.
- [x] Definitieve lokale testresultaten vastgelegd.
- [x] CI-testbewijs toegevoegd.
- [x] Onafhankelijke review uitgevoerd.
- [x] Documentatiefeedback verwerkt.
- [x] Openstaande datamodelpunten vastgelegd voor vervolgafstemming.
- [ ] Pull request formeel goedgekeurd.
- [ ] Pull request gemerged naar develop.

---

## Referenties

- [US-03B — API-sleutelvalidatie](https://trello.com/c/55JcXer6)
- [US-03A — API-sleutelbeheer](https://trello.com/c/wBumwV9T)
- [US-46 — Datamodel](https://trello.com/c/NrUO2Gjd)
- [PR #81 — US-03B](https://github.com/TeunHSytrius/SOC3-Project/pull/81)
- [GitHub Actions — CI-run #47830316863](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/47830316863)
- [API-sleutelcontract](API_KEYS.md)
- [Installatiehandleiding en EF Core-baseline](INSTALLATIE.md)
- [Project-README](../README.md)
- Technisch ontwerp SOC, versie 1.3.
