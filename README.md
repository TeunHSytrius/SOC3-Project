# SOC3 — SOC-casemanagementplatform

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![React 19](https://img.shields.io/badge/Frontend-React%2019%20%2B%20TypeScript-149ECA?logo=react&logoColor=white)
![SQL Server 2022](https://img.shields.io/badge/Database-SQL%20Server%202022-CC2927)
![GitHub Actions](https://img.shields.io/github/actions/workflow/status/TeunHSytrius/SOC3-Project/docker.yml?branch=develop&label=Develop%20CI)

**De Haagse Hogeschool · HBO-ICT Software Engineering · Semester 3 · Projectgroep 3**

SOC3 is een casemanagementplatform voor een Security Operations Centre (SOC). Het platform is bedoeld voor het ontvangen, beoordelen en afhandelen van beveiligingsmeldingen en het vastleggen van onderzoeken, met strikte scheiding van klantgegevens.

Het project wordt iteratief ontwikkeld. Sprint 1 richtte zich op het technische fundament. Sprint 2 richt zich op uitbreiding van het datamodel, beveiliging, auditintegriteit en het operationele SOC-proces.

[Trello](https://trello.com/b/wobeDwUi/soc3) · [Pull requests](https://github.com/TeunHSytrius/SOC3-Project/pulls) · [GitHub Actions](https://github.com/TeunHSytrius/SOC3-Project/actions) · [Installatiehandleiding](docs/INSTALLATIE.md)

## Inhoudsopgave

1. [Projectstatus](#1-projectstatus)
2. [Snelstart](#2-snelstart)
3. [Lokaal ontwikkelen](#3-lokaal-ontwikkelen)
4. [Demoaccounts en database](#4-demoaccounts-en-database)
5. [Architectuur](#5-architectuur)
6. [Beveiliging en audit](#6-beveiliging-en-audit)
7. [Testen en codekwaliteit](#7-testen-en-codekwaliteit)
8. [Samenwerken](#8-samenwerken)
9. [Problemen oplossen](#9-problemen-oplossen)
10. [Documentatie](#10-documentatie)

---

## 1. Projectstatus

De huidige applicatie is een sprintincrement en geen productieklare SOC-oplossing.

### 1.1 Sprint 1 — Technisch fundament

| Story                                  | Gerealiseerde basisscope                            |
| -------------------------------------- | --------------------------------------------------- |
| [US-20](https://trello.com/c/BSQtfu7Y) | Klantorganisaties aanmaken, wijzigen en deactiveren |
| [US-21](https://trello.com/c/zhT2kzLv) | Klantgebonden toegang                               |
| [US-22](https://trello.com/c/2vh9l00Z) | Rollen en backendautorisatie                        |
| [US-23](https://trello.com/c/dZ1i7Ude) | Gebruikersbeheer en rol-/organisatiekoppelingen     |
| [US-24](https://trello.com/c/rnFczJd8) | Login, logout en sessiebeheer                       |
| [US-25](https://trello.com/c/DjqXj2BE) | TOTP-tweestapsverificatie en herstelcodes           |
| [US-26](https://trello.com/c/hr4kbJRQ) | Platformaudit en auditoverzicht                     |
| [US-31](https://trello.com/c/xTqfEn7L) | Applicatiestructuur, navigatie en klantcontext      |
| [US-36](https://trello.com/c/bdHC7c1e) | Geïntegreerde SQL Server-databasebasis              |

Het dashboard en de pagina Werkvoorraad tonen echte alerts uit `GET /api/v1/workqueue`, met filters, paginering en detailweergave (US-04). De detailpagina toont ook het gekoppelde ticket, de originele melding en de OCSF-velden (US-05). Zie [WORKQUEUE.md](docs/WORKQUEUE.md) en [ALERT_DETAILS.md](docs/ALERT_DETAILS.md).

De tabel beschrijft de opgeleverde basisscope. Raadpleeg Trello voor de volledige acceptatiecriteria en vervolgwerkzaamheden.

### 1.2 Sprint 2 — Actuele stand

Momentopname: **14 december 2026**.

| Story                                   | Functionaliteit                                 | Status                                                                        |
| --------------------------------------- | ----------------------------------------------- | ----------------------------------------------------------------------------- |
| [US-27A](https://trello.com/c/ADGt1JGc) | Auditfilters en sortering                       | [Gemerged #14](https://github.com/TeunHSytrius/SOC3-Project/pull/14)          |
| US-04A                                  | Alertfilters en sortering                       | [Gemerged #17](https://github.com/TeunHSytrius/SOC3-Project/pull/17)          |
| [US-03A](https://trello.com/c/wBumwV9T) | API-sleutelbeheer                               | [Gemerged #19](https://github.com/TeunHSytrius/SOC3-Project/pull/19)          |
| [US-03B](https://trello.com/c/55JcXer6) | Centrale API-sleutelvalidatie                   | [Gemerged #81](https://github.com/TeunHSytrius/SOC3-Project/pull/81)          |
| US-46A                                  | EF Core-baseline en upgradeprocedure            | [Gemerged #78](https://github.com/TeunHSytrius/SOC3-Project/pull/78)          |
| US-46B                                  | Datamodel voor alerts, tickets en onderzoeken   | [PR #79](https://github.com/TeunHSytrius/SOC3-Project/pull/79)                |
| US-41A                                  | HTTPS en beveiligingsheaders                    | [PR #80](https://github.com/TeunHSytrius/SOC3-Project/pull/80)                |
| US-45A                                  | SOC-procesrollen en basisrechten                | [PR #16](https://github.com/TeunHSytrius/SOC3-Project/pull/16)                |
| [US-48A](https://trello.com/c/kFbf0NQr) | Auditintegriteit van bestaande beheeracties     | Lokaal getest; [PR #18](https://github.com/TeunHSytrius/SOC3-Project/pull/18) |
| US-44A                                  | Uitbreiding CI met formatteringscontroles       | [Gemerged #82](https://github.com/TeunHSytrius/SOC3-Project/pull/82)          |
| US-05A                                  | Uitbreiding alertdetails met optionele historie | [PR #83](https://github.com/TeunHSytrius/SOC3-Project/pull/83)                |
| US-04                                   | Werkvoorraad met filters, rollen en paginering  | [Gemerged #86](https://github.com/TeunHSytrius/SOC3-Project/pull/86)          |
| US-05                                   | Alert- en ticketdetails                         | Pull request volgt                                                            |

`develop` bevat de geïntegreerde ontwikkelversie. `main` bevat de stabiele sprintversie.

Functionaliteit op een werkbranch is pas definitief opgeleverd nadat de bijbehorende pull request is goedgekeurd en gemerged.

Raadpleeg Trello en GitHub voor de actuele voortgang.

### 1.3 Vervolgwerk

| Onderwerp               | Vervolg                                                |
| ----------------------- | ------------------------------------------------------ |
| Operationeel SOC-proces | Alert ingest, triage, ticketafhandeling en onderzoeken |
| Rollen en autorisatie   | [US-45](https://trello.com/c/4bK0Jydi)                 |
| Datamodel               | [US-46](https://trello.com/c/NrUO2Gjd)                 |
| Gebruikersbeheer        | [US-47](https://trello.com/c/Z3aV3yEd)                 |
| Audit en tenantisolatie | [US-48](https://trello.com/c/oDklQQlg)                 |

Het huidige platform- en domeinmodel bestaan naast elkaar. De verdere integratie van de operationele domeinentiteiten wordt uitgewerkt binnen US-46.

De werkvoorraad leest echte alerts uit de klantschema's; in de demo komen die uit de demo-initialisatie. Alert ingest, SLA-bewaking (US-08) en de actieformulieren van het SOC-proces zijn vervolgwerk.

---

## 2. Snelstart

### 2.1 Benodigdheden

| Onderdeel  | Versie of toepassing                       |
| ---------- | ------------------------------------------ |
| Git        | Versiebeheer                               |
| .NET SDK   | 10                                         |
| Node.js    | 24 LTS                                     |
| SQL Server | 2022                                       |
| Docker     | Desktop of Engine met Compose v2           |
| IDE        | Rider, Visual Studio of VS Code            |
| sqlcmd     | Optioneel voor rechtstreekse SQL-controles |

Installeer voor lokale ontwikkeling altijd de .NET SDK en Node.js, ook wanneer je Docker gebruikt. Docker installeert dependencies in containers, niet in je lokale ontwikkelomgeving.

Gebruik een recente IDE met ondersteuning voor .NET 10 en `.slnx`.

### 2.2 Repository ophalen

Nieuwe installatie:

```bash
git clone https://github.com/TeunHSytrius/SOC3-Project.git
cd SOC3-Project
git switch develop
```

Bestaande installatie bijwerken:

```bash
git status
git switch develop
git pull --ff-only origin develop
```

Bewaar lokale wijzigingen voordat je van branch wisselt. Clone de repository niet opnieuw wanneer je al een actuele clone hebt.

Gebruik voor de stabiele sprintversie `main` in plaats van `develop`.

### 2.3 Applicatie starten met Docker

Start Docker en voer vanuit de hoofdmap uit:

```bash
docker compose up --build --wait --wait-timeout 360
docker compose ps
```

Open na een succesvolle start:

- Applicatie: http://localhost:8081
- API-healthcheck: http://localhost:8081/api/v1/health
- OpenAPI-document: http://localhost:8081/openapi/v1.json

Stoppen:

```bash
docker compose down
```

De database en Data Protection-sleutels blijven bewaard in Docker-volumes.

Gebruik `docker compose down -v` niet om een foutmelding op te lossen. Hiermee worden opgeslagen gegevens en sleutels verwijderd.

De SQL Server-container gebruikt een x86-64-image. Op Apple Silicon en andere ARM-systemen is emulatie mogelijk, maar niet officieel ondersteund door Microsoft.

Zie de [installatiehandleiding](docs/INSTALLATIE.md) voor alternatieven.

### 2.4 Bestaande database na US-46A

Sinds US-46A gebruikt SOC3 EF Core-migraties voor het platform- en domeinschema.

Bij een bestaande database zonder migratiegeschiedenis kan de applicatie de volgende melding geven:

```text
De bestaande SOC-database heeft geen baseline.
```

De applicatie stopt in deze situatie bewust om te voorkomen dat bestaande tabellen ongecontroleerd worden gemigreerd.

Er zijn twee ondersteunde oplossingen:

1. Gebruik een nieuwe, lege ontwikkel-database. De applicatie past de migraties automatisch toe.
2. Behoud de bestaande database en registreer na een herstelbare back-up de baseline volgens de gedocumenteerde upgradeprocedure.

Zie [EF Core-baseline voor platform en domain](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain).

Verwijder geen bestaande databases of volumes om deze melding te omzeilen.

---

## 3. Lokaal ontwikkelen

Voor dagelijks programmeren wordt aanbevolen de backend en frontend rechtstreeks te starten. SQL Server kan daarbij afzonderlijk in Docker draaien.

| Onderdeel             | Adres                               |
| --------------------- | ----------------------------------- |
| React-frontend        | http://localhost:5173               |
| ASP.NET Core API      | http://localhost:8081               |
| SQL Server via Docker | 127.0.0.1:14333                     |
| SQL Server native     | Afhankelijk van lokale configuratie |

Gebruik niet tegelijkertijd de volledige Docker-applicatie en een native backend op poort 8081.

### 3.1 Dependencies installeren

Open `SOC3.slnx` in Rider of Visual Studio, of open de hoofdmap in VS Code.

Voer vanuit de hoofdmap uit:

```bash
dotnet restore SOC3.slnx
dotnet build SOC3.slnx --no-restore
npm --prefix frontend ci
npm --prefix frontend run build
```

Gebruik `npm ci` om de versies uit `package-lock.json` te installeren.

Gebruik `npm install` alleen wanneer je bewust dependencies toevoegt of wijzigt. Commit in dat geval zowel `package.json` als `package-lock.json`.

### 3.2 Database instellen

Start alleen SQL Server:

```bash
docker compose up -d --wait sqlserver
```

Stel vervolgens de databaseverbinding in:

```powershell
dotnet user-secrets set "ConnectionStrings:Soc" 'Server=127.0.0.1,14333;Database=Soc3Dev;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True' --project backend/Soc.Api/Soc.Api.csproj
```

Dit voorbeeld gebruikt uitsluitend de standaard lokale Docker-democonfiguratie.

Iedere ontwikkelaar gebruikt een eigen ontwikkel-database. Pas de databasenaam, poort en inloggegevens aan wanneer nodig.

Voor een eigen SQL Server-installatie of externe testserver, zie [Database instellen](docs/INSTALLATIE.md#22-database-instellen).

Gebruik bij externe verbindingen een vertrouwd certificaat. `TrustServerCertificate=True` is alleen bedoeld voor lokale ontwikkeling.

User Secrets worden buiten Git opgeslagen, maar zijn niet versleuteld. Deel geen echte wachtwoorden of volledige uitvoer van `dotnet user-secrets list`.

### 3.3 Backend starten

Terminal 1, vanuit de hoofdmap:

```bash
dotnet run --project backend/Soc.Api/Soc.Api.csproj --launch-profile "Local Development"
```

Voor automatische herstart bij codewijzigingen:

```bash
dotnet watch --project backend/Soc.Api/Soc.Api.csproj run --launch-profile "Local Development"
```

Het ontwikkelprofiel activeert de demo-initialisatie. De backend past de EF Core-migraties toe en initialiseert daarna de klantschema's en demoaccounts.

Controleer:

```text
http://localhost:8081/api/v1/health
```

Verwacht antwoord:

```json
{
  "status": "ok"
}
```

### 3.4 Frontend starten

Terminal 2, vanuit de hoofdmap:

```bash
npm --prefix frontend run dev
```

Open http://localhost:5173.

Vite stuurt verzoeken naar `/api` door naar de backend op http://127.0.0.1:8081.

Houd beide terminals actief. Stop de processen met Ctrl+C.

### 3.5 Databasewijzigingen

Wijzig entiteiten en EF Core-mappings gezamenlijk. Leg schemawijzigingen aan `SocDbContext` vast in een EF Core-migratie.

Controleer bij databasewijzigingen:

- Reproduceerbare installatie op een lege database.
- Upgrade van een bestaande database.
- Behoud van bestaande gegevens.
- Foreign keys en unieke constraints.
- Klantisolatie.
- Gevolgen voor bestaande services en tests.

Introduceer geen tweede datamodel, database of context voor dezelfde verantwoordelijkheid zonder teamafspraak.

Zie de [migratie- en upgradeprocedure](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain).

---

## 4. Demoaccounts en database

### 4.1 Demoaccounts

De demo-initialisatie maakt de volgende accounts aan.

Het initiële wachtwoord is `Demo2026!`.

| Demoaccount | E-mailadres        | Demorol        |
| ----------- | ------------------ | -------------- |
| Teun        | teun@soc.demo      | Beheerder      |
| Dominique   | dominique@soc.demo | Senior analist |
| Sergio      | sergio@soc.demo    | Analist        |
| Hamza       | hamza@soc.demo     | Analist        |
| Ruben       | ruben@soc.demo     | Accountmanager |
| Thijs       | thijs@soc.demo     | Klant          |

Deze accounts zijn uitsluitend bedoeld voor lokale demonstratie. De namen en rollen geven niet de actuele groepssamenstelling of taakverdeling weer.

Gewijzigde wachtwoorden blijven in de eigen database behouden.

Interne demoaccounts met een `@soc.demo`-adres hoeven binnen de demo-modus 2FA niet verplicht in te stellen.

Gebruik voor handmatige 2FA-tests een afzonderlijk testaccount, zodat de generieke smoke-testaccounts beschikbaar blijven.

### 4.2 Database bekijken

Gebruik DataGrip of SQL Server Management Studio (SSMS).

| Instelling               | Standaard Docker-demo |
| ------------------------ | --------------------- |
| Host                     | 127.0.0.1             |
| Poort                    | 14333                 |
| Database                 | Soc3Demo              |
| Gebruiker                | sa                    |
| Wachtwoord               | SocDemo!2026Local     |
| Encrypt                  | true                  |
| Trust server certificate | true                  |

Deze inloggegevens zijn uitsluitend bedoeld voor de lokale Docker-democonfiguratie.

Gebruik voor native ontwikkeling de database die je bij `ConnectionStrings:Soc` hebt ingesteld.

De applicatie gebruikt één SQL Server-database met meerdere schema's:

| Schema                      | Verantwoordelijkheid                                                                    |
| --------------------------- | --------------------------------------------------------------------------------------- |
| `platform`                  | Identity, gebruikers, tenants, scopes, rolkoppelingen, securitybronnen en platformaudit |
| `domain`                    | Geïntegreerde domeinentiteiten voor het operationele SOC-proces                         |
| `tenant_...`                | Klantgebonden schema's uit de bestaande implementatie                                   |
| `dbo.__EFMigrationsHistory` | EF Core-migratiegeschiedenis                                                            |

De platformtabellen worden gebruikt door de huidige beheerfunctionaliteit. De verdere integratie van de domeinentiteiten volgt binnen US-46.

### 4.3 Handige SQL-controles

Huidige database:

```sql
SELECT DB_NAME() AS CurrentDatabase;
```

Beschikbare tabellen:

```sql
SELECT TABLE_SCHEMA, TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_SCHEMA, TABLE_NAME;
```

Klantorganisaties:

```sql
SELECT Id, Name, SchemaName, IsActive
FROM platform.Tenants;
```

Klantkoppelingen:

```sql
SELECT UserId, TenantId, ScopeId
FROM platform.Assignments;
```

Migratiegeschiedenis:

```sql
SELECT MigrationId, ProductVersion
FROM dbo.__EFMigrationsHistory
ORDER BY MigrationId;
```

API-bronmetadata:

```sql
SELECT Id, TenantId, ScopeId, Name, Prefix, IsActive, CreatedAt
FROM platform.Sources;
```

Platformaudit:

```sql
SELECT TOP (100)
    Id,
    CreatedAt,
    Actor,
    Action,
    TenantId,
    Target
FROM platform.Audit
ORDER BY CreatedAt DESC;
```

API-sleutels, wachtwoordhashes, API-sleutelhashes, 2FA-geheimen en herstelcodes horen niet in gedeelde queryresultaten, screenshots of logs.

---

## 5. Architectuur

### 5.1 Applicatielagen

```mermaid
flowchart TD
    UI[React en TypeScript] -->|HTTP en JSON| API[Soc.Api]
    API --> BUSINESS[Soc.Business]
    BUSINESS --> DATA[Soc.Data]
    DATA --> SQL[(SQL Server 2022)]
```

| Laag         | Verantwoordelijkheid                                               |
| ------------ | ------------------------------------------------------------------ |
| Frontend     | Schermen, interactie, navigatie en API-verzoeken                   |
| Soc.Api      | Controllers, HTTP-contracten, middleware en applicatieconfiguratie |
| Soc.Business | Bedrijfslogica, services, DTO's, repositories en securityhelpers   |
| Soc.Data     | EF Core-contexten, entiteiten, mappings en migraties               |
| Soc.Tests    | Unit-, contract- en SQL-integratietests                            |

De frontend communiceert uitsluitend via de API. Authenticatie, autorisatie en klantisolatie worden server-side gecontroleerd.

ASP.NET Core Identity verzorgt gebruikersauthenticatie en sessies. Browsermutaties gebruiken CSRF-bescherming.

Externe API-sleutelvalidatie is een afzonderlijke verantwoordelijkheid.

HTTP is uitsluitend bedoeld voor de lokale ontwikkel- en demo-omgeving.

### 5.2 Repositorystructuur

```text
SOC3-Project/
├── .github/
│   └── workflows/
│       └── docker.yml
├── backend/
│   ├── Soc.Api/
│   │   ├── Controllers/
│   │   └── Program.cs
│   ├── Soc.Business/
│   │   ├── DTOs/
│   │   ├── Services/
│   │   ├── Repositories/
│   │   └── Security/
│   ├── Soc.Data/
│   │   ├── Context/
│   │   ├── Entities/
│   │   ├── Domain/
│   │   └── Migrations/
│   └── Soc.Tests/
├── frontend/
│   ├── src/
│   │   ├── app/
│   │   ├── components/
│   │   ├── features/
│   │   ├── hooks/
│   │   ├── services/
│   │   ├── types/
│   │   └── utils/
│   ├── tests/
│   └── package-lock.json
├── docs/
├── tests/
│   ├── smoke.mjs
│   ├── audit-smoke.mjs
│   └── audit.sql
├── .editorconfig
├── .env.example
├── .gitignore
├── compose.yaml
├── compose.external.yaml
├── Dockerfile
├── SOC3.slnx
└── README.md
```

### 5.3 Belangrijke bronbestanden

| Onderdeel                          | Bestand                                                                                |
| ---------------------------------- | -------------------------------------------------------------------------------------- |
| Applicatieconfiguratie             | [Program.cs](backend/Soc.Api/Program.cs)                                               |
| Authenticatie                      | [AuthController.cs](backend/Soc.Api/Controllers/AuthController.cs)                     |
| Gebruikersbeheer                   | [UsersController.cs](backend/Soc.Api/Controllers/UsersController.cs)                   |
| Gebruikerslogica                   | [UserManagementService.cs](backend/Soc.Business/Services/UserManagementService.cs)     |
| Klantenbeheer                      | [OrganizationsController.cs](backend/Soc.Api/Controllers/OrganizationsController.cs)   |
| Klantenlogica                      | [OrganizationService.cs](backend/Soc.Business/Services/OrganizationService.cs)         |
| Platformlogica en auditregistratie | [SocService.cs](backend/Soc.Business/Services/SocService.cs)                           |
| Auditendpoint                      | [AdministrationController.cs](backend/Soc.Api/Controllers/AdministrationController.cs) |
| Audit uitlezen                     | [AdministrationService.cs](backend/Soc.Business/Services/AdministrationService.cs)     |
| Databasemodel                      | [SocDbContext.cs](backend/Soc.Data/Context/SocDbContext.cs)                            |
| Klantschema's                      | [TenantDbFactory.cs](backend/Soc.Data/Context/TenantDbFactory.cs)                      |
| Migraties                          | [Soc.Data/Migrations](backend/Soc.Data/Migrations)                                     |
| API-sleutelbeheer                  | [ApiKeyService.cs](backend/Soc.Business/Services/ApiKeyService.cs)                     |
| API-sleutelvalidatie               | [ApiKeyValidator.cs](backend/Soc.Business/Services/ApiKeyValidator.cs)                 |
| Validator-interface                | [IApiKeyValidator.cs](backend/Soc.Business/Services/IApiKeyValidator.cs)               |
| Validatieresultaat                 | [ApiKeyValidationResult.cs](backend/Soc.Business/DTOs/ApiKeyValidationResult.cs)       |
| Sleutelformaat en hashing          | [ApiKeys.cs](backend/Soc.Business/Security/ApiKeys.cs)                                 |
| Frontendproxy                      | [vite.config.ts](frontend/vite.config.ts)                                              |
| Native startprofiel                | [launchSettings.json](backend/Soc.Api/Properties/launchSettings.json)                  |

---

## 6. Beveiliging en audit

### 6.1 Externe authenticatie

De authenticatie van externe securitybronnen bestaat uit drie afzonderlijke onderdelen:

| Story  | Verantwoordelijkheid                                                |
| ------ | ------------------------------------------------------------------- |
| US-03A | API-sleutels aanmaken, beheren en intrekken                         |
| US-03B | API-sleutels valideren en de identiteit van de securitybron bepalen |
| US-01  | Externe beveiligingsmeldingen ontvangen en verwerken                |

De verantwoordelijkheden worden bewust gescheiden. Sleutelbeheer, sleutelvalidatie en alertverwerking zijn afzonderlijke onderdelen van de applicatie.

### 6.2 API-sleutelbeheer — US-03A

US-03A gebruikt de bestaande `ApiSource`-entity.

De volledige API-sleutel wordt uitsluitend bij aanmaak teruggegeven. Alleen de SHA-256-hash en bijbehorende metadata worden opgeslagen.

De huidige bronregistratie ondersteunt één sleutel per bron.

| Eigenschap            | Waarde                                |
| --------------------- | ------------------------------------- |
| Sleutelprefix         | `soc_`                                |
| Willekeurige gegevens | 32 cryptografisch willekeurige bytes  |
| Codering              | Base64Url zonder padding              |
| Totale sleutellengte  | 47 tekens                             |
| Zichtbare prefix      | Eerste 12 tekens                      |
| Hashalgoritme         | SHA-256                               |
| Hashrepresentatie     | 64 hoofdletterige hexadecimale tekens |

Sleutelbeheer is uitsluitend beschikbaar voor bevoegde gebruikers.

Het aanmaken en intrekken van API-sleutels wordt geregistreerd in de platformaudit. Sleutelgeheimen en hashes worden niet opgenomen in auditregistraties.

Zie [API_KEYS.md](docs/API_KEYS.md) voor het volledige sleutelcontract en de beheerfunctionaliteit.

### 6.3 Centrale API-sleutelvalidatie — US-03B

US-03B realiseert een centrale en herbruikbare API-sleutelvalidator.

De validator:

1. Controleert annulering van het verzoek.
2. Controleert het exacte sleutelformaat.
3. Berekent de SHA-256-hash.
4. Raadpleegt de geregistreerde securitybron, klant en scope via één EF Core-query.
5. Controleert of de securitybron en klant actief zijn.
6. Controleert of de scope bestaat en bij dezelfde klant hoort.
7. Vergelijkt de opgeslagen hash aanvullend met `CryptographicOperations.FixedTimeEquals`.
8. Retourneert uitsluitend de servergeverifieerde identificatiegegevens.

```mermaid
flowchart TD
    A[API-sleutel ontvangen] --> B{Geldig formaat?}
    B -->|Nee| X[Retourneer null]
    B -->|Ja| C[Bereken SHA-256-hash]
    C --> D[Zoek bron, klant en scope]
    D --> E{Bron en klant actief?}
    E -->|Nee| X
    E -->|Ja| F{Geldige scopekoppeling?}
    F -->|Nee| X
    F -->|Ja| G{Exacte hashvergelijking geslaagd?}
    G -->|Nee| X
    G -->|Ja| H[Retourneer geverifieerde IDs]
```

De validator is beschikbaar via:

```csharp
public interface IApiKeyValidator
{
    Task<ApiKeyValidationResult?> ValidateAsync(
        string? apiKey,
        CancellationToken cancellationToken = default);
}
```

Bij succesvolle validatie wordt uitsluitend het volgende resultaat teruggegeven:

```csharp
public sealed record ApiKeyValidationResult(
    Guid TenantId,
    Guid ScopeId,
    Guid SourceId);
```

Bij ontbrekende, ongeldige, onbekende of ingetrokken sleutels wordt `null` teruggegeven.

Ook een inactieve klant of ongeldige scopekoppeling resulteert in `null`.

Technische databasefouten en annulering worden niet behandeld als ongeldige authenticatie. De betreffende exceptions worden doorgegeven aan de aanroepende applicatielaag.

De validator gebruikt:

- De bestaande `SocDbContext`.
- De bestaande `ApiSource`, `Tenant` en `Scope`.
- De bestaande SHA-256-helper.
- Eén databasequery met inner joins.
- `AsNoTracking` voor de leesoperatie.
- Scoped dependency injection.
- Geen caching van validatieresultaten.

Een ingetrokken sleutel of gedeactiveerde klant wordt bij volgende validatie geweigerd zodra de wijziging in de database is vastgelegd.

De validator introduceert geen nieuw API-endpoint, datamodel, migratie of aanvullende package-referentie.

Een scope heeft momenteel geen afzonderlijke actiefstatus. De validator controleert het bestaan van de scope en de bijbehorende klantkoppeling.

Zie [API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md) voor het volledige validatiecontract, beveiligingskeuzes, testbewijs en openstaande datamodelpunten.

### 6.4 Integratie met US-01

De validator is bedoeld voor hergebruik binnen de toekomstige alert-ingestfunctionaliteit.

Binnen US-01 moet de ingestlaag de API-sleutel uit de `X-API-Key`-header halen en deze zonder normalisatie doorgeven aan de validator.

Bij succesvolle validatie gebruikt de ingestlaag uitsluitend de servergeverifieerde `TenantId`, `ScopeId` en `SourceId`.

Klant-, scope- en bron-ID's uit externe verzoeken mogen niet als bewijs van identiteit worden vertrouwd.

De validator verleent geen gebruikersrollen of beheerdersrechten.

HTTP-foutafhandeling, externe rate limiting, alertopslag en de volledige ingestketen vallen buiten US-03B en worden uitgewerkt binnen US-01.

### 6.5 Platformaudit — US-48A

US-48A versterkt de auditintegriteit van de bestaande beheerfunctionaliteit.

De implementatie gebruikt de bestaande `PlatformAudit`-entity en de tabel `platform.Audit`.

Er wordt geen afzonderlijke auditdatabase, nieuwe auditservice of nieuw autorisatiemodel geïntroduceerd.

#### Auditgegevens

| Veld      | Betekenis                                                     |
| --------- | ------------------------------------------------------------- |
| Id        | Unieke identificatie van de auditregistratie                  |
| CreatedAt | Tijdstip van registratie in UTC                               |
| Actor     | Identificatie van de uitvoerende gebruiker of het systeem     |
| Action    | Uitgevoerde actie                                             |
| TenantId  | Betrokken klant, indien van toepassing                        |
| Target    | Identificatie van het betrokken object, indien van toepassing |

Nieuwe gebruikersgebonden auditregistraties gebruiken de stabiele gebruikers-ID in plaats van de wijzigbare weergavenaam.

Historische auditregistraties worden niet herschreven. Oudere auditrecords kunnen daardoor nog een naam als actor bevatten. Systeemregistraties behouden hun bestaande systeemidentificatie.

#### Centrale registratie

De auditregistratie voor bestaande beheeracties wordt uitgevoerd via `SocService.Log` en `SocService.LogForTenants`.

`LogForTenants` registreert één auditrecord per unieke betrokken klant.

Bij wijzigingen in klanttoegang worden zowel de oude als de nieuwe klantkoppelingen meegenomen.

Wanneer een beheeractie geen klantcontext heeft, wordt één auditregistratie zonder `TenantId` opgeslagen.

#### Transactionele integriteit

De gebruikersbeheeracties gebruiken databasetransacties voor samenhangende wijzigingen.

Bij het aanmaken van gebruikers worden het gebruikersaccount, de klantkoppelingen en auditregistraties gezamenlijk verwerkt.

Bij het aanmaken van klanten worden het klantschema, de klantregistratie, de standaardscope en de auditregistratie binnen dezelfde database-transactie verwerkt.

Bij het mislukken van auditopslag wordt de betreffende transactie niet gecommit.

Eenvoudige wijzigingen die samen met hun auditregistratie in één `SaveChangesAsync` worden opgeslagen, gebruiken de transactionele werking van EF Core.

```mermaid
flowchart TD
    A[Beheeractie] --> B[Server-side autorisatie]
    B --> C[Database-transactie starten]
    C --> D[Beheerwijzigingen uitvoeren]
    D --> E[Auditregistratie opslaan]
    E --> F{Opslag geslaagd?}
    F -->|Ja| G[Commit]
    F -->|Nee| H[Rollback]
```

Het diagram beschrijft beheeracties met een expliciete database-transactie.

#### Autorisatie

De bestaande route voor platformaudit is:

```text
GET /api/v1/audit
```

Uitsluitend bevoegde beheerders mogen de platformaudit uitlezen.

Er zijn geen publieke API-endpoints voor het rechtstreeks aanmaken, wijzigen of verwijderen van auditregistraties.

Deactivatie van klanten en gebruikers en het verwijderen van gebruikers via soft delete mogen historische auditregistraties niet wijzigen of verwijderen.

#### Afbakening

US-48A beperkt zich tot de bestaande beheerfunctionaliteit.

Operationele auditregistratie voor alert ingest, triage, tickets en onderzoeken valt buiten deze story.

De append-only-eigenschap geldt op applicatieniveau. US-48A introduceert geen cryptografisch onveranderbare opslag en biedt geen garantie tegen rechtstreekse wijzigingen door een SQL Server-systeembeheerder.

### 6.6 Auditdekkingsmatrix

| Beheeractie                | Auditactie                   | Klantcontext                       | Doel          |
| -------------------------- | ---------------------------- | ---------------------------------- | ------------- |
| Gebruiker aanmaken         | Gebruiker aangemaakt         | Toegewezen klanten                 | Gebruikers-ID |
| Gebruikersaccount wijzigen | Gebruikersaccount gewijzigd  | Oude en nieuwe klanten             | Gebruikers-ID |
| Gebruikersrechten wijzigen | Gebruikersrechten gewijzigd  | Oude en nieuwe klanten             | Gebruikers-ID |
| Wachtwoord resetten        | Gebruikerswachtwoord gereset | Betrokken klanten                  | Gebruikers-ID |
| Gebruiker activeren        | Gebruiker geactiveerd        | Betrokken klanten                  | Gebruikers-ID |
| Gebruiker deactiveren      | Gebruiker gedeactiveerd      | Betrokken klanten                  | Gebruikers-ID |
| Gebruiker verwijderen      | Gebruiker verwijderd         | Klantkoppelingen vóór verwijdering | Gebruikers-ID |
| Klant aanmaken             | Klant aangemaakt             | Aangemaakte klant                  | Klant-ID      |
| Klantnaam wijzigen         | Klantinstellingen gewijzigd  | Gewijzigde klant                   | Klant-ID      |
| Klant activeren            | Klant geactiveerd            | Betrokken klant                    | Klant-ID      |
| Klant deactiveren          | Klant gedeactiveerd          | Betrokken klant                    | Klant-ID      |
| API-sleutel aanmaken       | API-sleutel aangemaakt       | Klant van de bron                  | Bron-ID       |
| API-sleutel intrekken      | API-sleutel ingetrokken      | Klant van de bron                  | Bron-ID       |
| Inloggen                   | Ingelogd                     | Geen                               | Geen          |
| Inloggen met 2FA           | Ingelogd met 2FA             | Geen                               | Geen          |
| 2FA activeren              | 2FA geactiveerd              | Geen                               | Geen          |

Een account zonder klantkoppeling krijgt bij de betreffende beheeractie één auditregistratie zonder klantcontext.

Een statuswijziging van een gebruiker wordt geregistreerd naast de algemene accountwijziging.

Een herhaald verzoek om een klant op dezelfde status te zetten veroorzaakt geen nieuwe statusregistratie.

De API-sleutelintrekking is eveneens idempotent.

Auditregistraties mogen geen wachtwoorden, volledige API-sleutels, API-sleutelhashes, 2FA-geheimen of herstelcodes bevatten.

### 6.7 Klant- en gebruikersbeheer — US-47

US-47 hergebruikt de bestaande `OrganizationsController`, `UsersController`,
`OrganizationService`, `UserManagementService`, ASP.NET Core Identity en
`SocService.Log`. De beheer-API's blijven beschermd door de bestaande
server-side `Admin`-controle:

| Actie | Endpoint |
|---|---|
| Klanten ophalen, aanmaken en wijzigen | `GET/POST /api/v1/organizations`, `PATCH /api/v1/organizations/{id}` |
| Klant activeren of deactiveren | `POST /api/v1/organizations/{id}/activate` of `/deactivate` |
| Gebruikers ophalen en aanmaken | `GET/POST /api/v1/users` |
| Gebruiker wijzigen of deactiveren | `PATCH /api/v1/users/{id}` met `isActive` |
| Gebruiker soft-verwijderen | `POST /api/v1/users/{id}/remove` |

Gebruikersdeactivatie en soft delete verwijderen het Identity-account niet.
Soft delete zet `IsActive` en `DeletedAt`; bestaande scope-/organisatie-,
audit- en Identity-gegevens blijven behouden. De Identity-security-stamp wordt
bij status-, e-mail- en wachtwoordwijzigingen vernieuwd en bij ieder verzoek
gevalideerd, zodat bestaande sessies na zulke wijzigingen direct vervallen.
Rol- en klanttoegangswijzigingen behouden de sessie; beschermde verzoeken lezen
de actuele rechten uit de database. `IsActive` wordt bovendien bij beschermde
verzoeken opnieuw gecontroleerd.

Klantdeactivatie bewaart tenant, scope, API-bron en historische auditgegevens.
De bestaande `ApiKeyValidator` weigert daarna sleutels van die tenant; andere
actieve tenants blijven werken. Er is in `Soc.Api` nog geen alert-ingestendpoint,
dus het end-to-endscenario dat bewijst dat een gedeactiveerde klant geen nieuwe
alert kan opslaan, is afhankelijk van US-01. US-01 moet hiervoor het
ingestendpoint en het request-/opslagcontract leveren dat een inkomende alert
met de bestaande API-sleutelvalidator aan een actieve tenant koppelt en de alert
opslaat. De huidige US-01-documentatie beschrijft alleen het doorgeven van de
`X-API-Key`-header aan de validator; een HTTP `POST`-route, payloadschema,
tenantresolutie/opslag en afwijzingsresponse ontbreken nog in `Soc.Api`. Deze
contractdetails worden niet door US-47 verzonnen.

De backend begrenst klantnaam, gebruikersnaam en e-mailadres op 120 tekens; de
frontendformulieren hanteren dezelfde limiet. Dit is een applicatievalidatieregel,
geen overeenkomstige kolomlimiet: de bestaande SQL-kolommen laten respectievelijk
450 (`Tenants.Name`), onbeperkt (`AspNetUsers.Name`) en 256
(`AspNetUsers.Email`) tekens toe. Er is geen aanvullende databaselimiet of
bedrijfsregel geïntroduceerd.

Totdat US-45 in deze productietak is geïntegreerd, gebruikt beheer de bestaande
`AppUser.Role`-controle en de huidige klantkoppelingen. De nieuwe
`ScopedRolePicker`, `GET /users/role-scopes`, `POST /users/{id}/scoped-roles`,
`POST /users/{id}/platform-role` en `ManagePlatform`-/`CanReadAudit`-rechten
zijn geen productiefunctionaliteit van deze branch. De definitieve
multirol-/tenant-/scope-integratie blijft daarom open; er is geen tweede
rollenmatrix of extra bevoegdheid toegevoegd.

Deze wijziging voegt geen databasekolommen of migraties toe. Het bestaande
klant-aanmaakpad gebruikt nog de huidige `TenantDbFactory`-schema-provisioning;
de overgang naar het definitieve US-46-contract voor gedeelde operationele
tabellen en `TenantId`-isolatie moet na bevestiging daarvan worden aangesloten.
Auditregistraties gebruiken de huidige velden `Actor`, `Action`, `TenantId` en
`Target`. De aanvullende auditvelden en het definitieve bewaarbeleid blijven
afhankelijk van US-48 en afspraken met de opdrachtgever. De opdrachtgever moet
nog de bewaartermijn, archivering/verwijdering na afloop, beleidsverantwoordelijke
en eventuele contractuele of wettelijke bewaarplichten vaststellen; er is geen
termijn of retentiebeleid verzonnen.

Geautomatiseerde dekking op SQL Server en via HTTP:

| Testmethode | Controle |
|---|---|
| `UserManagement_UpdatesAndDeactivatesAccountWithoutLosingSessionOrHistory` (`UserManagementIntegrationTests.cs`) | HTTP-aanmaak en wijziging, echte Identity-login, directe intrekking van de bestaande sessie, nieuwe login geweigerd, actief account blijft werken, password hash/2FA-/herstelcodegegevens en rolkoppeling behouden, en geheimen ontbreken in responses en audit. |
| `OrganizationManagement_CreatesReadsRenamesAndDeactivatesWithDefaultScope` (`UserManagementIntegrationTests.cs`) | Klant via API aanmaken en uit SQL teruglezen, standaardscope `Algemeen`, gewijzigde naam teruglezen en deactivering controleren. |
| `UserAccessChange_ImmediatelyRevokesAnOldTenantFromAnExistingSession` (`UserManagementIntegrationTests.cs`) | Bestaande sessie verliest direct de oude klanttoegang en krijgt de nieuw toegewezen klanttoegang; andere actieve klanttoegang blijft werken. |
| `ManagementEndpoints_RejectAnonymousAndNonAdminRequestsWithoutChanges` (`UserManagementIntegrationTests.cs`) | 401 voor anoniem, 403 voor niet-beheerders bij ophalen/aanmaken/wijzigen/deactiveren, 400 voor ongeldige invoer en geen database-/auditwijziging na weigering. |
| `OrganizationChanges_RollBackWhenAuditRegistrationFails` en `UserUpdate_RollsBackWhenRequiredAuditRegistrationFails` (`UserManagementIntegrationTests.cs`) | SQL-constraints laten auditopslag falen; organisatiehernoeming/-deactivering en gebruikersdeactivering worden teruggedraaid. |
| `CreateOrganization_RollsBackWhenAuditFails` en `CreateUser_RollsBackWhenAuditFails` (`PlatformAuditIntegrationTests.cs`) | SQL Server-tests voor rollback van klant- en gebruikersaanmaak bij mislukte auditregistratie. |
| `ValidateAsync_DeactivatedTenant_RejectsNextRequest` (`ApiKeyValidatorTests.cs`) | Bestaande echte SQL Server-test voor weigering van een sleutel van een inactieve tenant. |

Frontendformulierdefaults en request-payloads worden getest in
`frontend/tests/adminDialogModel.test.ts`. De huidige formulieren tonen status,
voorkeuren en bestaande klantkoppelingen; meervoudige rollen per scope wachten
op de echte US-45-component en API.

---

## 7. Testen en codekwaliteit

### 7.1 Backendtests

Voer vanuit de hoofdmap uit:

```bash
dotnet restore SOC3.slnx
dotnet build SOC3.slnx
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

Formatteringscontrole:

```bash
dotnet format SOC3.slnx --verify-no-changes
```

De formatteringscontrole kan bestaande afwijkingen signaleren en is nog geen verplichte backend-CI-gate.

### 7.2 SQL-integratietests

De migratietests van US-46A, de API-sleutelvalidatietests van US-03B en de rollback-integratietests van US-48A gebruiken echte SQL Server-data.

Start een lokale testinstantie:

```bash
docker compose up -d --wait sqlserver
```

Stel de verbinding in via `SOC_SQL_TEST_CONNECTION`.

PowerShell:

```powershell
$env:SOC_SQL_TEST_CONNECTION = 'Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True'
```

Bash:

```bash
export SOC_SQL_TEST_CONNECTION='Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True'
```

Deze instellingen gebruiken de standaard lokale Docker-democonfiguratie.

Gebruik uitsluitend een daarvoor bestemde lokale of externe SQL Server-testinstantie.

Het testaccount moet tijdelijke databases kunnen aanmaken en verwijderen.

De integratietests maken geïsoleerde databases aan en verwijderen deze na afloop. De normale ontwikkel-database wordt niet als database voor deze integratietests gebruikt.

Volledige testsuite:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

Alleen migratietests:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~PlatformDomainMigrationTests"
```

Alleen API-sleutelvalidatie:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~ApiKeyValidatorTests"
```

Alleen rollback-integratietests voor platformaudit:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~PlatformAuditIntegrationTests"
```

Zonder `SOC_SQL_TEST_CONNECTION` worden de SQL-integratietests die deze configuratie vereisen overgeslagen.

Een testuitvoering met overgeslagen SQL-tests geldt niet als volledige verificatie van databaseafhankelijke functionaliteit.

### 7.3 Teststrategie US-03B

De API-sleutelvalidatietests bevinden zich in:

[ApiKeyValidatorTests.cs](backend/Soc.Tests/ApiKeyValidatorTests.cs)

De unit- en contracttests controleren onder andere:

- Ontbrekende sleutels.
- Lege sleutels en witruimte.
- Ongeldige sleutellengtes.
- Ongeldige prefix.
- Ongeldige Base64Url-tekens.
- Niet-canonieke opvulbits.
- Afwijzing vóór databasegebruik.
- Annulering.
- Ontbrekende databaseconfiguratie.

De SQL-integratietests controleren onder andere:

- Geldige sleutels voor verschillende klanten.
- Compatibiliteit met gegenereerde API-sleutels.
- Onbekende sleutels met dezelfde zichtbare prefix.
- Ingetrokken securitybronnen.
- Gedeactiveerde klanten.
- Ongeldige scopekoppelingen.
- Ontbrekende klanten.
- Afwijkende opgeslagen hashes.
- Databaseconstraints bij ontbrekende scopes.

De SQL-testfixtures worden rechtstreeks via `SocDbContext` aangemaakt en zijn onafhankelijk van de beheer-API uit US-03A.

De testhashes worden onafhankelijk van de productiehelper berekend.

Zie [API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md) voor alle scenario's en beperkingen van het testbewijs.

### 7.4 Testresultaten US-03B

De lokale verificatie is uitgevoerd op 7 december 2026.

De volledige backendtestsuite is daarnaast onafhankelijk uitgevoerd door de reviewer tegen SQL Server in Docker.

| Controle                                       | Behaald resultaat |
| ---------------------------------------------- | ----------------- |
| Backendbuild                                   | Geslaagd          |
| Unit- en contracttests US-03B                  | 18/18 geslaagd    |
| SQL-integratietests US-03B                     | 9/9 geslaagd      |
| Totaal US-03B-tests                            | 27/27 geslaagd    |
| Volledige backendtestsuite tijdens verificatie | 86/86 geslaagd    |
| Mislukte tests                                 | 0                 |
| Overgeslagen tests                             | 0                 |
| Nieuwe database initialiseren                  | Geslaagd          |
| API-healthcheck                                | Geslaagd          |
| Sprint 1- en US-03A-smoketests                 | Geslaagd          |
| Onafhankelijke verificatie                     | Geslaagd          |
| GitHub Actions op gereviewde commit            | Beide jobs groen  |

De volledige lokale backendtestsuite is tijdens deze verificatie uitgevoerd in 11,2 seconden, inclusief alle SQL-integratietests.

CI-testbewijs:

[GitHub Actions-run #47830316863](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/47830316863)

Commit: `a75b86b`.

Pull request:

[PR #81 — US-03B](https://github.com/TeunHSytrius/SOC3-Project/pull/81)

De genoemde testaantallen zijn historische resultaten van de betreffende verificatie. Latere wijzigingen en merges kunnen het totale aantal tests veranderen.

De volledige externe ingestketen is nog niet gerealiseerd en valt buiten dit testbewijs.

### 7.5 Teststrategie US-48A

| Bestand                                                                                | Verantwoordelijkheid                                                       |
| -------------------------------------------------------------------------------------- | -------------------------------------------------------------------------- |
| [PlatformAuditIntegrationTests.cs](backend/Soc.Tests/PlatformAuditIntegrationTests.cs) | Transactionele rollback bij mislukte auditopslag                           |
| [smoke.mjs](tests/smoke.mjs)                                                           | API-regressietests en aanroepen van auditcontroles                         |
| [audit-smoke.mjs](tests/audit-smoke.mjs)                                               | Auditdekking, historische integriteit, autorisatie en gevoelige informatie |
| [audit.sql](tests/audit.sql)                                                           | Exacte databasecontrole per smoketestuitvoering                            |

De rollback-integratietests veroorzaken bewust een SQL-constraintfout tijdens het opslaan van een auditregistratie.

De tests controleren vervolgens via een nieuwe databasecontext of de oorspronkelijke gegevens ongewijzigd zijn gebleven.

De gecontroleerde scenario's zijn:

- Mislukte auditopslag tijdens het aanmaken van een klant.
- Mislukte auditopslag tijdens het aanmaken van een gebruiker.

Er mogen na de mislukte transactie geen gedeeltelijke klantregistraties, klantschema's, scopes, gebruikers of klantkoppelingen achterblijven.

De tijdelijke testconstraints worden uitsluitend in geïsoleerde testdatabases toegevoegd.

### 7.6 Frontendtests

```bash
npm --prefix frontend ci
npm --prefix frontend run build
npm --prefix frontend run format:check
npm --prefix frontend test
```

De frontendbuild voert TypeScript-controle en de Vite-build uit.

De frontend-unittests staan in `frontend/tests/` en gebruiken de ingebouwde Node.js-testrunner. Er zijn geen aanvullende testdependencies nodig.

`npm --prefix frontend run format:check` controleert vanuit de hoofdmap de
opmaak van de bestanden in `frontend/src` en `frontend/tests` met Prettier.
Bij een afwijking toont Prettier de betreffende bestanden en mislukt de
controle. De controle past zelf geen bestanden aan.

Formatteringsafwijkingen kunnen lokaal worden opgelost met:

```bash
npm --prefix frontend run format
```

Controleer de gewijzigde bestanden voordat je deze commit.

Er bestaat momenteel geen npm-script voor linting. De frontend-unittests
worden nog niet automatisch in CI uitgevoerd.

De frontendformatteringscontrole wordt sinds US-44A automatisch uitgevoerd in GitHub Actions.

### 7.7 API-smoketest

Met een draaiende native backend:

```bash
node tests/smoke.mjs
```

Met een draaiende Docker-demo:

```bash
docker compose --profile test run --rm smoke
```

De smoketest controleert onder andere:

- Authenticatie en sessiebeheer.
- Gebruikersbeheer.
- Klantenbeheer.
- Autorisatie en klantisolatie.
- CSRF-bescherming.
- API-sleutelbeheer.
- Gelijktijdige en herhaalde API-sleutelintrekking.
- Exacte auditdekking van beheeracties.
- Behoud van historische auditregistraties.
- Ontbreken van publieke auditmutaties.
- Bescherming van gevoelige informatie in auditregistraties.

De smoketest maakt fictieve records aan. Gebruik daarom een afzonderlijke ontwikkel- of demodatabase.

Voor operationele endpoints die nog niet zijn gerealiseerd, controleert de smoketest op HTTP 404. Bij implementatie van een nieuw endpoint moeten de relevante verwachtingen worden vervangen door positieve en negatieve tests.

US-03B heeft geen eigen HTTP-endpoint. De validator wordt rechtstreeks getest via unit- en SQL-integratietests.

Syntaxcontrole:

```bash
node --check tests/smoke.mjs
node --check tests/audit-smoke.mjs
```

### 7.8 SQL-auditcontrole uitvoeren

De SQL-auditcontrole staat in `tests/audit.sql`.

Deze controleert de daadwerkelijk opgeslagen auditregistraties van één specifieke smoketestuitvoering.

De API-smoketest en SQL-auditcontrole moeten dezelfde numerieke testuitvoerings-ID gebruiken.

De SQL-auditcontrole moet bovendien worden uitgevoerd tegen dezelfde database die de backend tijdens de smoketest gebruikte.

#### Native backend met SQL Server in Docker

Start de native backend volgens paragraaf 3.3.

Voer vanuit de hoofdmap in een tweede PowerShell-terminal uit:

```powershell
$env:SOC_AUDIT_RUN_ID = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds().ToString()
node tests/smoke.mjs
```

Controleer of de smoketest volledig is geslaagd.

Wanneer de backend gebruikmaakt van de standaard ontwikkel-database `Soc3Dev` op poort `14333`:

```powershell
sqlcmd -S "127.0.0.1,14333" -U sa -C -b -d "Soc3Dev" -v "AuditRunId=$env:SOC_AUDIT_RUN_ID" -i ".\tests\audit.sql"
```

Voer het databasewachtwoord in wanneer daarom wordt gevraagd.

Pas de databasenaam aan wanneer jouw backend een andere database gebruikt.

#### Native backend met SQL Express

Wanneer de backend SQL Express met Windows-authenticatie gebruikt:

```powershell
sqlcmd -S "localhost\SQLEXPRESS" -E -C -b -d "Soc3Dev" -v "AuditRunId=$env:SOC_AUDIT_RUN_ID" -i ".\tests\audit.sql"
```

Gebruik de daadwerkelijke serverinstantie en databasenaam van de backend.

#### Volledige Docker-uitvoering

Voer vanuit PowerShell in de hoofdmap uit:

```powershell
$env:SOC_AUDIT_RUN_ID = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds().ToString()
docker compose --profile test run --rm smoke
```

Wanneer de backend de standaard Docker-database `Soc3Demo` gebruikt:

```powershell
sqlcmd -S "127.0.0.1,14333" -U sa -C -b -d "Soc3Demo" -v "AuditRunId=$env:SOC_AUDIT_RUN_ID" -i ".\tests\audit.sql"
```

Deze uitvoering vereist een lokale installatie van `sqlcmd`.

Binnen GitHub Actions wordt de SQL-auditcontrole uitgevoerd via de SQL Server-container. Het SQL-bestand wordt naar de container gekopieerd en via `sqlcmd -i` uitgevoerd.

#### Belangrijk

- Genereer tussen de API-smoketest en SQL-auditcontrole geen nieuwe testuitvoerings-ID.
- Gebruik een numerieke timestamp van 13 cijfers.
- Controleer de daadwerkelijk gebruikte server en database.
- Gebruik geen productieomgeving voor deze tests.
- Deel geen echte database-inloggegevens.

#### Verwacht resultaat

```text
PASS: testgegevens gevonden.
PASS: exacte auditacties, actoren en klantcontext.
PASS: audit timestamps.
PASS: historische auditregistraties en accountstatus.
PASS: 2FA-auditregistratie.
PASS: bescherming gevoelige informatie.
PASS: US-48A SQL platform audit integrity.
```

De SQL-controle valideert:

- Exacte aantallen auditregistraties per actor, actie, doel en klant.
- Ontbrekende en onverwachte auditregistraties.
- Correcte UTC-tijdstippen.
- Historische registraties na deactivatie en soft delete.
- Verwijdering van klantkoppelingen bij verwijderde gebruikers.
- Auditregistratie van 2FA-activatie.
- Afwezigheid van de gebruikte testwachtwoorden en API-sleutelhash.

De API-smoketest controleert aanvullend de daadwerkelijke gegenereerde 2FA-geheimen, herstelcodes en het volledige API-sleutelgeheim.

De SQL-auditcontrole wijzigt geen applicatiegegevens.

### 7.9 Testresultaten US-48A

Lokale verificatie: **7 december 2026**.

Werkbranch:

```text
feature/US-48A-Auditintegriteit
```

| Controle                                         | Behaald resultaat |
| ------------------------------------------------ | ----------------- |
| Backendbuild                                     | Geslaagd          |
| Backendtests tijdens lokale verificatie          | 61/61 geslaagd    |
| Mislukte tests                                   | 0                 |
| Overgeslagen tests                               | 0                 |
| SQL Server-migratietests                         | 4/4 geslaagd      |
| Rollback-integratietests                         | 2/2 geslaagd      |
| API-smoketest                                    | Geslaagd          |
| US-03A-regressietests                            | Geslaagd          |
| US-48A API-auditcontroles                        | Geslaagd          |
| SQL-auditcontrole                                | Geslaagd          |
| JavaScript-syntaxcontrole                        | Geslaagd          |
| Docker Compose-validatie                         | Geslaagd          |
| Git diff-controle tijdens verificatie            | Geslaagd          |
| GitHub Actions voor de bijgewerkte implementatie | Nog te verifiëren |

De backendtests inclusief SQL-integratietests zijn uitgevoerd in 107,3 seconden.

De succesvolle API-smoketest en bijbehorende SQL-auditcontrole gebruikten testuitvoerings-ID:

```text
1796656921595
```

De SQL-auditcontrole is uitgevoerd tegen de database die door de backend werd gebruikt tijdens de smoketest.

Pull request:

[PR #18 — US-48A](https://github.com/TeunHSytrius/SOC3-Project/pull/18)

De 61 geslaagde backendtests hebben betrekking op de lokaal geteste werkversie van US-48A.

De eerder vastgelegde 86 geslaagde backendtests van US-03B hebben betrekking op een andere werkversie. De testaantallen mogen niet bij elkaar worden opgeteld.

De gecombineerde testsuite na integratie met de actuele ontwikkelbranch moet afzonderlijk worden geverifieerd.

#### Acceptatiecriteria

| Acceptatiecriterium                                                               | Verificatie                                                              | Lokaal resultaat |
| --------------------------------------------------------------------------------- | ------------------------------------------------------------------------ | ---------------- |
| Beheeracties registreren actor, tijdstip, actie, doel en beschikbare klantcontext | API-smoketest en exacte SQL-auditvergelijking                            | Geslaagd         |
| Alleen bevoegde beheerders mogen auditregistraties uitlezen                       | Negatieve API-tests voor niet-ingelogde gebruikers, analisten en klanten | Geslaagd         |
| Geen publieke mutatiemogelijkheden voor auditregistraties                         | Negatieve POST-, PUT-, PATCH- en DELETE-tests                            | Geslaagd         |
| Historische auditregistraties blijven behouden                                    | Vergelijking vóór en na deactivatie en verwijdering                      | Geslaagd         |
| Geen wachtwoorden, 2FA-geheimen of API-sleutels in audit                          | API- en SQL-controles                                                    | Geslaagd         |
| Klantisolatie voor bestaande beheeracties                                         | Exacte auditvergelijking met betrokken en niet-betrokken klanten         | Geslaagd         |
| Geen gedeeltelijke wijzigingen bij mislukte auditopslag                           | SQL Server-rollback-integratietests                                      | Geslaagd         |

De lokale testresultaten gelden niet automatisch als bewijs van een succesvolle GitHub Actions-uitvoering of merge naar `develop`.

### 7.10 Continuous Integration

De workflow staat in:

[.github/workflows/docker.yml](.github/workflows/docker.yml)

| Job                                       | Controles                                                                                                         |
| ----------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| Docker build and smoke test               | Backendtests, Compose-validatie, Docker-build, migratiecontrole, API-health, API-smoketest en SQL-auditcontrole   |
| Native application startup and smoke test | Backendtests met SQL Server, native build, frontendbuild, API-health, API-smoketest via Vite en SQL-auditcontrole |
| Frontend formatting check                 | Opmaak van `frontend/src` en `frontend/tests` met Prettier                                                        |

CI wordt uitgevoerd bij pull requests naar `main` of `develop` en bij pushes naar deze branches.

De Docker-job voert de backendtests uit voordat de volledige applicatie wordt gestart.

De native job start SQL Server voordat de backendtests worden uitgevoerd.

De bijgewerkte native teststap voert de volledige backendtestsuite uit zonder filter op specifieke testklassen:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --no-build
```

Hierdoor worden de migratietests, API-sleutelvalidatietests, rollback-integratietests en toekomstige backendtests meegenomen.

De API-smoketest en SQL-auditcontrole gebruiken binnen iedere CI-job dezelfde testuitvoerings-ID.

Bij mislukte SQL-controles retourneert `sqlcmd` door de optie `-b` een foutstatus aan CI.

De job **Frontend formatting check** installeert de frontendpackages met
`npm ci` en draait `npm run format:check` in `frontend`. Bij een
opmaakafwijking faalt de job. De bestandsnaam staat in het log van de stap
**Check frontend formatting**.

Deze job is toegevoegd binnen US-44A en gemerged via [PR #82](https://github.com/TeunHSytrius/SOC3-Project/pull/82).

Bekijk de actuele resultaten in [GitHub Actions](https://github.com/TeunHSytrius/SOC3-Project/actions).

#### Verplichte statuschecks

Voor `develop` en `main` zijn de volgende statuschecks afgesproken:

- `docker`
- `Native application startup and smoke test`
- `Frontend formatting check`

De repositorybeheerder maakt deze checks per branch verplicht zodra de
nieuwe formatteringscheck daar beschikbaar is.

### 7.11 Codeafspraken

Volg de bestaande `.editorconfig` en frontend-Prettierconfiguratie.

| Onderdeel                          | Conventie                 |
| ---------------------------------- | ------------------------- |
| C#-klassen, methoden en properties | PascalCase                |
| C#-interfaces                      | I + PascalCase            |
| Lokale variabelen en parameters    | camelCase                 |
| Asynchrone methoden                | Async-suffix waar passend |
| React-componenten en types         | PascalCase                |
| TypeScript-functies en variabelen  | camelCase                 |

Gebruik beschrijvende namen en houd verantwoordelijkheden gescheiden.

Pas SOLID, DRY, KISS en separation of concerns pragmatisch toe.

Comments moeten een relevante ontwerpkeuze of reden uitleggen en niet uitsluitend herhalen wat de code doet.

Commit geen echte sleutels, wachtwoorden, databasebestanden, IDE-cache of build-output.

Bestaande dependencykwetsbaarheden en nullabilitywaarschuwingen blijven projectbrede aandachtspunten.

---

## 8. Samenwerken

Trello is leidend voor requirements, acceptatiecriteria, taakverdeling en planning.

GitHub is leidend voor de implementatie, commits, pull requests, code-reviews en technische testresultaten.

### 8.1 Branchstrategie

```text
feature/*  ─┐
bugfix/*   ─┼─> develop ──> main
refactor/* ─┤
docs/*     ─┘
```

| Branch      | Doel                         |
| ----------- | ---------------------------- |
| main        | Stabiele sprintoplevering    |
| develop     | Gezamenlijke ontwikkelbranch |
| feature/\*  | Nieuwe functionaliteit       |
| bugfix/\*   | Bugfixes                     |
| refactor/\* | Onderhoud van bestaande code |
| chore/\*    | Configuratie en onderhoud    |
| docs/\*     | Documentatie                 |

Werk niet rechtstreeks op `main` of `develop`.

### 8.2 Nieuw ticket starten

```bash
git status
git switch develop
git pull --ff-only origin develop
git switch -c feature/us-01-alert-ingest
```

Gebruik het daadwerkelijke storynummer en een korte beschrijvende branchnaam.

Wanneer je werkbranch al bestaat:

```bash
git switch feature/us-01-alert-ingest
git fetch origin
git merge origin/develop
```

Commit of bewaar lokale wijzigingen voordat je de branch bijwerkt.

Los eventuele mergeconflicten op en voer de relevante tests opnieuw uit.

Gebruik geen force push op gedeelde branches.

Bij wijzigingen aan gedeelde bestanden, zoals `README.md`, `tests/smoke.mjs` en `.github/workflows/docker.yml`, moeten bestaande wijzigingen van andere tickets behouden blijven.

### 8.3 Committen

Gebruik Conventional Commits.

| Type     | Toepassing                              |
| -------- | --------------------------------------- |
| feat     | Nieuwe functionaliteit                  |
| fix      | Fout oplossen                           |
| refactor | Code verbeteren zonder gedragswijziging |
| test     | Tests toevoegen of verbeteren           |
| docs     | Documentatie                            |
| chore    | Onderhoud                               |
| ci       | Build- en testconfiguratie              |

Voorbeeld:

```bash
git status
git diff
git add <bestanden>
git diff --cached --check
git commit -m "feat: add alert ingest (US-01)"
git push -u origin feature/us-01-alert-ingest
```

Vervang de voorbeeldbestanden en branchnaam door die van je eigen ticket.

Houd commits beperkt tot de betreffende story.

### 8.4 Pull requests en code-review

Maak een pull request aan met:

- Base: `develop`.
- Compare: je eigen werkbranch.
- Verwijzing naar het Trello-ticket.
- Beschrijving van de wijzigingen.
- Daadwerkelijk uitgevoerde tests.
- Bekende beperkingen en relevante ontwerpkeuzes.
- Eventuele gevolgen voor het FO en TO.

Vermeld hergebruik en AI-ondersteuning waar relevant volgens de geldende project- en opleverafspraken.

Laat minimaal één ander groepslid de PR beoordelen.

Controleer alle reviewgesprekken en CI-resultaten voordat je merget.

Keur je eigen pull request niet goed als vervanging voor een onafhankelijke review.

Nieuwe commits kunnen bestaande goedkeuringen laten vervallen.

| Van        | Naar    | Merge-methode                              |
| ---------- | ------- | ------------------------------------------ |
| Werkbranch | develop | Squash and merge                           |
| develop    | main    | Create a merge commit bij sprintoplevering |

Verwijder een afgeronde werkbranch alleen wanneer niemand deze meer nodig heeft.

### 8.5 Definition of Done

Een ticket is afgerond wanneer:

- [ ] Alle acceptatiecriteria zijn afgedekt.
- [ ] De implementatie volgt de afgesproken architectuur.
- [ ] Relevante builds en tests zijn geslaagd.
- [ ] Security en klantisolatie zijn gecontroleerd waar relevant.
- [ ] Documentatie is bijgewerkt.
- [ ] De pull request is onafhankelijk gereviewd en goedgekeurd.
- [ ] CI is geslaagd.
- [ ] De pull request is gemerged naar develop.
- [ ] Trello bevat de actuele status en het relevante testbewijs.

---

## 9. Problemen oplossen

| Probleem                                           | Oplossing                                                              |
| -------------------------------------------------- | ---------------------------------------------------------------------- |
| Rode C#-referenties                                | Controleer .NET SDK 10, open `SOC3.slnx` en voer restore/build uit     |
| Rode TypeScript-imports                            | Voer `npm ci` uit en controleer de Node-versie                         |
| npm EUSAGE                                         | Controleer de werkmap en `package-lock.json`                           |
| npm EPERM op Windows                               | Stop Vite en esbuild-processen en probeer opnieuw                      |
| Docker niet bereikbaar                             | Start Docker en controleer `docker version`                            |
| SQL Server unhealthy                               | Controleer geheugen, processorarchitectuur en containerlogs            |
| SQL Server niet bereikbaar                         | Controleer host, poort, authenticatie en certificaat                   |
| Bestaande database heeft geen baseline             | Gebruik een nieuwe lege database of volg de baselineprocedure          |
| ConnectionStrings:Soc ontbreekt                    | Configureer User Secrets of `ConnectionStrings__Soc`                   |
| Database niet zichtbaar                            | Controleer of databaseclient en backend dezelfde database gebruiken    |
| SQL-tests worden overgeslagen                      | Stel `SOC_SQL_TEST_CONNECTION` in                                      |
| Tijdelijke testdatabase kan niet worden aangemaakt | Controleer de SQL-rechten van het testaccount                          |
| Poort 8081 bezet                                   | Stop de andere backend of Docker-applicatie                            |
| Frontend bereikt API niet                          | Controleer beide processen, healthcheck en Vite-target                 |
| Smoketest geeft ECONNREFUSED                       | Controleer of de backend draait                                        |
| MODULE_NOT_FOUND bij audit-smoke                   | Controleer of `tests/audit-smoke.mjs` bestaat en correct is gekoppeld  |
| Ongeldige audit test run ID                        | Gebruik de numerieke run-ID van de succesvolle smoketest               |
| Testgegevens van deze uitvoering ontbreken         | Controleer de database en testuitvoerings-ID                           |
| Onverwachte of ontbrekende auditrecords            | Controleer de door `audit.sql` gerapporteerde verschillen              |
| sqlcmd wordt niet herkend                          | Installeer sqlcmd                                                      |
| Frontend formatting check mislukt                  | Bekijk de gerapporteerde bestanden en corrigeer de opmaak met Prettier |

### 9.1 Docker-diagnostiek

```bash
docker compose ps -a
docker compose logs --tail=100 app sqlserver
```

Bij afwijkende Docker-poorten kunnen de waarden uit `.env.example` worden aangepast in een lokale `.env`.

Bij een afwijkende native API-poort moet ook `VITE_API_TARGET` in `frontend/.env.local` worden aangepast.

### 9.2 SQL-auditcontrole vindt geen testgegevens

Controleer of de SQL-auditcontrole tegen dezelfde database wordt uitgevoerd als de API-smoketest.

Een native backend kan bijvoorbeeld SQL Server in Docker op poort `14333` gebruiken, terwijl ook een lokale SQL Express-installatie beschikbaar is.

Dit zijn afzonderlijke SQL Server-instanties. Gegevens uit de ene instantie zijn niet automatisch beschikbaar in de andere.

Controleer daarnaast of de testuitvoerings-ID overeenkomt met de waarde die de smoketest heeft afgedrukt:

```text
Audit test run: ...
```

Gebruik deze oorspronkelijke ID bij de SQL-auditcontrole.

Maak geen nieuwe testuitvoerings-ID aan zonder ook een nieuwe smoketest uit te voeren.

### 9.3 Problemen melden

Vermeld bij een probleem altijd:

- De branch.
- Het uitgevoerde commando.
- De relevante foutmelding.
- De softwareversies.
- De gebruikte database en serverinstantie, indien relevant.

Deel geen volledige connection strings met vertrouwelijke inloggegevens.

Zie [INSTALLATIE.md](docs/INSTALLATIE.md) voor uitgebreide installatie- en probleemoplossingsinstructies.

---

## 10. Documentatie

### 10.1 Technische documentatie

| Document                                                                                  | Onderwerp                                       |
| ----------------------------------------------------------------------------------------- | ----------------------------------------------- |
| [INSTALLATIE.md](docs/INSTALLATIE.md)                                                     | Installatie, ontwikkeling en probleemoplossing  |
| [EF Core-baselineprocedure](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain) | Migraties en upgrades met gegevensbehoud        |
| [API_KEYS.md](docs/API_KEYS.md)                                                           | API-sleutelbeheer en sleutelcontract            |
| [API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md)                                       | API-sleutelvalidatie, beveiliging en testbewijs |
| [Platformaudit](#65-platformaudit--us-48a)                                                | Auditarchitectuur, integriteit en afbakening    |
| [Auditdekkingsmatrix](#66-auditdekkingsmatrix)                                            | Overzicht van auditregistraties                 |
| [SQL-auditcontrole](#78-sql-auditcontrole-uitvoeren)                                      | Uitvoering van databasecontroles                |
| [Testresultaten US-48A](#79-testresultaten-us-48a)                                        | Testbewijs en acceptatiecriteria                |

### 10.2 Projectartefacten

| Artefact                          | Locatie                                                                                |
| --------------------------------- | -------------------------------------------------------------------------------------- |
| Product Backlog en Sprint Backlog | [Trello](https://trello.com/b/wobeDwUi/soc3)                                           |
| Historische planning              | [Taiga](https://tree.taiga.io/project/djominique-soc-groep-3/kanban)                   |
| Sprint 1-increment                | [PR #12](https://github.com/TeunHSytrius/SOC3-Project/pull/12)                         |
| Testbewijs Sprint 1               | [CI-run PR #12](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/45782022014) |
| Functioneel ontwerp               | Actuele vrijgegeven groepsdocumentatie                                                 |
| Technisch ontwerp                 | Actuele vrijgegeven groepsdocumentatie                                                 |
| Pull requests en reviews          | [GitHub](https://github.com/TeunHSytrius/SOC3-Project/pulls)                           |
| Geautomatiseerd testbewijs        | [GitHub Actions](https://github.com/TeunHSytrius/SOC3-Project/actions)                 |

Het FO en TO beschrijven de afgesproken functionaliteit en technische keuzes. Werk deze documenten bij wanneer requirements, ontwerpbeslissingen of implementaties wijzigen.

Deze README vormt het centrale startpunt voor ontwikkelaars en is geen vervanging van het FO, TO, projectdossier of individuele dossier.

---

**SOC3 — Projectgroep 3**
