# SOC3 — SOC-casemanagementplatform

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![React 19](https://img.shields.io/badge/Frontend-React%2019%20%2B%20TypeScript-149ECA?logo=react&logoColor=white)
![SQL Server 2022](https://img.shields.io/badge/Database-SQL%20Server%202022-CC2927)
![GitHub Actions](https://img.shields.io/github/actions/workflow/status/TeunHSytrius/SOC3-Project/docker.yml?branch=develop&label=Develop%20CI)

**De Haagse Hogeschool · HBO-ICT Software Engineering · Semester 3 · Projectgroep 3**

SOC3 is een casemanagementplatform voor een Security Operations Centre (SOC). Het platform is bedoeld voor het ontvangen, beoordelen en afhandelen van beveiligingsmeldingen en het vastleggen van onderzoeken, met strikte scheiding van klantgegevens.

Het project wordt iteratief ontwikkeld. Het technische fundament is gerealiseerd in Sprint 1. Sprint 2 richt zich op uitbreiding van het datamodel, beveiliging, auditfunctionaliteit en het operationele SOC-proces.

[Trello](https://trello.com/b/wobeDwUi/soc3) · [Pull requests](https://github.com/TeunHSytrius/SOC3-Project/pulls) · [GitHub Actions](https://github.com/TeunHSytrius/SOC3-Project/actions) · [Installatiehandleiding](docs/INSTALLATIE.md)

## Inhoudsopgave

1. [Projectstatus](#1-projectstatus)
2. [Snelstart](#2-snelstart)
3. [Lokaal ontwikkelen](#3-lokaal-ontwikkelen)
4. [Demoaccounts en database](#4-demoaccounts-en-database)
5. [Architectuur](#5-architectuur)
6. [Testen en codekwaliteit](#6-testen-en-codekwaliteit)
7. [Samenwerken](#7-samenwerken)
8. [Problemen oplossen](#8-problemen-oplossen)
9. [Documentatie](#9-documentatie)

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
| [US-24](https://trello.com/c/52SyyA0g) | Login, logout en sessiebeheer                       |
| [US-25](https://trello.com/c/DjqXj2BE) | TOTP-tweestapsverificatie en herstelcodes           |
| [US-26](https://trello.com/c/hr4kbJRQ) | Platformaudit en auditoverzicht                     |
| [US-31](https://trello.com/c/xTqfEn7L) | Applicatiestructuur, navigatie en klantcontext      |
| [US-36](https://trello.com/c/bdHC7c1e) | Geïntegreerde SQL Server-databasebasis              |

Het dashboard bevat een alertoverzicht met zoeken, filters, paginering en detailweergave op voorbeeldgegevens.

De tabel beschrijft de opgeleverde basisscope. Raadpleeg Trello voor de volledige acceptatiecriteria en vervolgwerkzaamheden.

### 1.2 Sprint 2 — Actuele stand

Momentopname: **7 december 2026**.

| Story                                   | Functionaliteit                                | Status                                                               |
| --------------------------------------- | ---------------------------------------------- | -------------------------------------------------------------------- |
| [US-27A](https://trello.com/c/ADGt1JGc) | Auditfilters en sortering                      | [Gemerged #14](https://github.com/TeunHSytrius/SOC3-Project/pull/14) |
| US-04A                                  | Alertfilters en sortering op voorbeeldgegevens | [Gemerged #17](https://github.com/TeunHSytrius/SOC3-Project/pull/17) |
| [US-03A](https://trello.com/c/wBumwV9T) | API-sleutelbeheer                              | [Gemerged #19](https://github.com/TeunHSytrius/SOC3-Project/pull/19) |
| [US-03B](https://trello.com/c/55JcXer6) | Centrale API-sleutelvalidatie                  | Geïmplementeerd; definitieve verificatie en review volgen            |
| US-46A                                  | EF Core-baseline en upgradeprocedure           | [Gemerged #78](https://github.com/TeunHSytrius/SOC3-Project/pull/78) |
| US-46B                                  | Datamodel voor alerts, tickets en onderzoeken  | [PR #79](https://github.com/TeunHSytrius/SOC3-Project/pull/79)       |
| US-41A                                  | HTTPS en beveiligingsheaders                   | [PR #80](https://github.com/TeunHSytrius/SOC3-Project/pull/80)       |
| US-45A                                  | SOC-procesrollen en basisrechten               | [PR #16](https://github.com/TeunHSytrius/SOC3-Project/pull/16)       |
| US-48A                                  | Uitbreiding auditdekking                       | [PR #18](https://github.com/TeunHSytrius/SOC3-Project/pull/18)       |

`develop` bevat de geïntegreerde ontwikkelversie. `main` bevat de stabiele sprintversie. Functionaliteit op een werkbranch is pas opgeleverd nadat de bijbehorende pull request is goedgekeurd en gemerged.

Raadpleeg Trello voor de volledige planning.

### 1.3 Externe authenticatie

De authenticatie van externe securitybronnen bestaat uit drie afzonderlijke onderdelen:

| Story  | Verantwoordelijkheid                                                |
| ------ | ------------------------------------------------------------------- |
| US-03A | API-sleutels aanmaken, beheren en intrekken                         |
| US-03B | API-sleutels valideren en de identiteit van de securitybron bepalen |
| US-01  | Externe beveiligingsmeldingen ontvangen en verwerken                |

US-03A gebruikt de bestaande `ApiSource`-entity. De volledige API-sleutel wordt uitsluitend bij aanmaak teruggegeven; alleen de SHA-256-hash en metadata worden opgeslagen. De huidige bronregistratie ondersteunt één sleutel per bron.

US-03B controleert het sleutelformaat, de hash, de status van de bron en klant en de geldigheid van de scopekoppeling. Bij succesvolle validatie worden uitsluitend de servergeverifieerde `TenantId`, `ScopeId` en `SourceId` teruggegeven.

De validator is beschikbaar via `IApiKeyValidator` en introduceert geen nieuw API-endpoint of datamodel.

Technische documentatie:

- [API-sleutelbeheer — US-03A](docs/API_KEYS.md)
- [API-sleutelvalidatie — US-03B](docs/API_KEY_VALIDATION.md)

### 1.4 Vervolgwerk

| Onderwerp               | Vervolg                                                |
| ----------------------- | ------------------------------------------------------ |
| Operationeel SOC-proces | Alert ingest, triage, ticketafhandeling en onderzoeken |
| Rollen en autorisatie   | [US-45](https://trello.com/c/4bK0Jydi)                 |
| Datamodel               | [US-46](https://trello.com/c/NrUO2Gjd)                 |
| Gebruikersbeheer        | [US-47](https://trello.com/c/Z3aV3yEd)                 |
| Audit en tenantisolatie | [US-48](https://trello.com/c/oDklQQlg)                 |

Het huidige platform- en domeinmodel bestaan naast elkaar. De definitieve koppeling tussen gebruikers, medewerkers, klanten, organisaties en operationele gegevens wordt verder uitgewerkt binnen US-46.

De operationele alertschermen bevatten nog voorbeeldgegevens. Volledige SLA-bewaking en het vijfstappenproces zijn vervolgwerk.

---

## 2. Snelstart

### 2.1 Benodigdheden

| Onderdeel  | Versie of toepassing             |
| ---------- | -------------------------------- |
| Git        | Versiebeheer                     |
| .NET SDK   | 10                               |
| Node.js    | 24 LTS                           |
| SQL Server | 2022                             |
| Docker     | Desktop of Engine met Compose v2 |
| IDE        | Rider, Visual Studio of VS Code  |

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

De SQL Server-container gebruikt een x86-64-image. Op Apple Silicon en andere ARM-systemen is emulatie mogelijk, maar niet officieel ondersteund door Microsoft. Zie de [installatiehandleiding](docs/INSTALLATIE.md) voor alternatieven.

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

User Secrets worden buiten Git opgeslagen, maar zijn niet versleuteld. Deel geen echte wachtwoorden of uitvoer van `dotnet user-secrets list`.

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
- Foreign keys, unieke constraints en klantisolatie.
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

Interne demoaccounts met een `@soc.demo`-adres hoeven binnen de demo-modus 2FA niet verplicht in te stellen. Gebruik voor handmatige 2FA-tests een afzonderlijk testaccount, zodat de generieke smoke-testaccounts beschikbaar blijven.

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

Huidige database en tabellen:

```sql
SELECT DB_NAME() AS CurrentDatabase;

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

API-sleutels en hashes horen niet in gedeelde queryresultaten, screenshots of logs.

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

ASP.NET Core Identity verzorgt gebruikersauthenticatie en sessies. Browsermutaties gebruiken CSRF-bescherming. Externe API-sleutelvalidatie is een afzonderlijke verantwoordelijkheid.

HTTP is uitsluitend bedoeld voor de lokale ontwikkel- en demo-omgeving.

### 5.2 Repositorystructuur

```text
SOC3-Project/
├── .github/
│   └── workflows/            CI-configuratie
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
│   └── smoke.mjs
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

| Onderdeel                 | Bestand                                                                              |
| ------------------------- | ------------------------------------------------------------------------------------ |
| Applicatieconfiguratie    | [Program.cs](backend/Soc.Api/Program.cs)                                             |
| Authenticatie             | [AuthController.cs](backend/Soc.Api/Controllers/AuthController.cs)                   |
| Gebruikersbeheer          | [UsersController.cs](backend/Soc.Api/Controllers/UsersController.cs)                 |
| Klantenbeheer             | [OrganizationsController.cs](backend/Soc.Api/Controllers/OrganizationsController.cs) |
| Databasemodel             | [SocDbContext.cs](backend/Soc.Data/Context/SocDbContext.cs)                          |
| Migraties                 | [Soc.Data/Migrations](backend/Soc.Data/Migrations)                                   |
| API-sleutelbeheer         | [ApiKeyService.cs](backend/Soc.Business/Services/ApiKeyService.cs)                   |
| API-sleutelvalidatie      | [IApiKeyValidator.cs](backend/Soc.Business/Services/IApiKeyValidator.cs)             |
| Sleutelformaat en hashing | [ApiKeys.cs](backend/Soc.Business/Security/ApiKeys.cs)                               |
| Frontendproxy             | [vite.config.ts](frontend/vite.config.ts)                                            |
| Native startprofiel       | [launchSettings.json](backend/Soc.Api/Properties/launchSettings.json)                |

---

## 6. Testen en codekwaliteit

### 6.1 Backendtests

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

De formatteringscontrole kan bestaande afwijkingen signaleren en is nog geen verplichte CI-gate.

### 6.2 SQL-integratietests

De migratietests van US-46A en de API-sleutelvalidatietests van US-03B gebruiken echte SQL Server-data.

Start een lokale testinstantie:

```bash
docker compose up -d --wait sqlserver
```

Stel de verbinding in via `SOC_SQL_TEST_CONNECTION`.

PowerShell:

```powershell
$env:SOC_SQL_TEST_CONNECTION = 'Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True'
```

Bash of macOS:

```bash
export SOC_SQL_TEST_CONNECTION='Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True'
```

Gebruik uitsluitend een daarvoor bestemde lokale of externe SQL Server-testinstantie. Het testaccount moet tijdelijke databases kunnen aanmaken en verwijderen.

De tests maken geïsoleerde databases aan en verwijderen deze na afloop. De normale ontwikkel-database wordt niet als testdatabase gebruikt.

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

Zonder `SOC_SQL_TEST_CONNECTION` worden de SQL-integratietests overgeslagen. Dit geldt niet als volledige verificatie van databaseafhankelijke functionaliteit.

**### 6.3 Teststatus US-03B

De lokale verificatie van de oorspronkelijke implementatie is uitgevoerd op 7 december 2026.

| Controle                       | Behaald resultaat |
| ------------------------------ | ----------------- |
| Backendbuild                   | Geslaagd          |
| US-03B-tests                   | 22/22 geslaagd    |
| Volledige backendtestsuite     | 81/81 geslaagd    |
| Mislukte of overgeslagen tests | 0                 |
| Nieuwe database initialiseren  | Geslaagd          |
| API-healthcheck                | Geslaagd          |
| Sprint 1- en US-03A-smoketests | Geslaagd          |

Na een aanvullende code-review is de validatietestdekking uitgebreid naar 27 testgevallen, waaronder 9 SQL-integratietests.

De verwachte omvang van de volledige backendtestsuite is daarmee 86 testgevallen. De definitieve resultaten van deze uitbreiding moeten nog worden bevestigd.

Zie [API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md) voor de scenario's, het testbewijs en de beperkingen van de verificatie.
### 6.3 Teststatus US-03B

De lokale verificatie is uitgevoerd op 7 december 2026. De volledige backendtestsuite is daarnaast onafhankelijk uitgevoerd door de reviewer tegen SQL Server in Docker.

| Controle                       | Behaald resultaat |
| ------------------------------ | ----------------- |
| Backendbuild                   | Geslaagd          |
| Unit- en contracttests US-03B  | 18/18 geslaagd    |
| SQL-integratietests US-03B     | 9/9 geslaagd      |
| US-03B-tests                   | 27/27 geslaagd    |
| Volledige backendtestsuite     | 86/86 geslaagd    |
| Mislukte of overgeslagen tests | 0                 |
| Nieuwe database initialiseren | Geslaagd          |
| API-healthcheck                | Geslaagd          |
| Sprint 1- en US-03A-smoketests  | Geslaagd          |
| GitHub Actions                 | Beide jobs groen  |

De volledige lokale backendtestsuite is uitgevoerd in 11,2 seconden, inclusief alle SQL-integratietests.

CI-testbewijs: [GitHub Actions-run #47830316863](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/47830316863) op commit `a75b86b`.

Zie [API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md) voor de scenario's, het testbewijs en de beperkingen van de verificatie.
### 6.4 Frontendtests

```bash
npm --prefix frontend ci
npm --prefix frontend run build
npm --prefix frontend run format:check
npm --prefix frontend test
```

De frontendbuild voert TypeScript-controle en de Vite-build uit.

De frontend-unittests staan in `frontend/tests/` en gebruiken de ingebouwde Node.js-testrunner. Er zijn geen aanvullende testdependencies nodig.

Voor formattering wordt Prettier gebruikt. Er bestaat momenteel geen npm-script voor linting. De frontend-unittests worden nog niet automatisch in CI uitgevoerd.

### 6.5 API-smoketest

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
- Gebruikers- en klantenbeheer.
- Autorisatie en klantisolatie.
- CSRF-bescherming.
- API-sleutelbeheer en auditlogging.

De smoketest maakt fictieve records aan. Gebruik daarom een afzonderlijke ontwikkel- of demodatabase.

Voor operationele endpoints die nog niet zijn gerealiseerd, controleert de smoketest op HTTP 404. Bij implementatie van een nieuw endpoint moeten de relevante verwachtingen worden vervangen door positieve en negatieve tests.

US-03B heeft geen eigen HTTP-endpoint. De validator wordt rechtstreeks getest via unit- en SQL-integratietests. De volledige externe ingestketen volgt binnen US-01.

### 6.6 Continuous Integration

De workflow staat in [.github/workflows/docker.yml](.github/workflows/docker.yml).

| Job                                       | Controles                                                                                |
| ----------------------------------------- | ---------------------------------------------------------------------------------------- |
| Docker build and smoke test               | Backendtests, Compose-validatie, Docker-build, migratiecontrole, API-health en smoketest |
| Native application startup and smoke test | SQL-integratietests, native build, frontendbuild, API-health en smoketest via Vite       |

CI wordt uitgevoerd bij pull requests naar `main` of `develop` en bij pushes naar deze branches.

De native job start SQL Server voordat de migratie- en validatietests worden uitgevoerd.

Bekijk de actuele resultaten in [GitHub Actions](https://github.com/TeunHSytrius/SOC3-Project/actions).

### 6.7 Codeafspraken

Volg de bestaande `.editorconfig` en frontend-Prettierconfiguratie.

| Onderdeel                          | Conventie                 |
| ---------------------------------- | ------------------------- |
| C#-klassen, methoden en properties | PascalCase                |
| C#-interfaces                      | I + PascalCase            |
| Lokale variabelen en parameters    | camelCase                 |
| Asynchrone methoden                | Async-suffix waar passend |
| React-componenten en types         | PascalCase                |
| TypeScript-functies en variabelen  | camelCase                 |

Gebruik beschrijvende namen en houd verantwoordelijkheden gescheiden. Pas SOLID, DRY en KISS pragmatisch toe.

Comments moeten een relevante ontwerpkeuze of reden uitleggen en niet uitsluitend herhalen wat de code doet.

Commit geen sleutels, wachtwoorden, databasebestanden, IDE-cache of build-output.

Bestaande dependencykwetsbaarheden en nullabilitywaarschuwingen blijven projectbrede aandachtspunten.

---

## 7. Samenwerken

Trello is leidend voor requirements, acceptatiecriteria, taakverdeling en planning.

GitHub is leidend voor de implementatie, commits, pull requests, code-reviews en technische testresultaten.

### 7.1 Branchstrategie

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

### 7.2 Nieuw ticket starten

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

Commit of bewaar lokale wijzigingen voordat je de branch bijwerkt. Los eventuele mergeconflicten op en voer de relevante tests opnieuw uit.

Gebruik geen force push op gedeelde branches.

### 7.3 Committen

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

### 7.4 Pull requests en code-review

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

Controleer alle reviewgesprekken en CI-resultaten voordat je merget. Keur je eigen pull request niet goed als vervanging voor een onafhankelijke review.

Nieuwe commits kunnen bestaande goedkeuringen laten vervallen.

| Van        | Naar    | Merge-methode                              |
| ---------- | ------- | ------------------------------------------ |
| Werkbranch | develop | Squash and merge                           |
| develop    | main    | Create a merge commit bij sprintoplevering |

Verwijder een afgeronde werkbranch alleen wanneer niemand deze meer nodig heeft.

### 7.5 Definition of Done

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

## 8. Problemen oplossen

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
| Database niet zichtbaar                            | Controleer of de databaseclient en backend dezelfde database gebruiken |
| SQL-tests worden overgeslagen                      | Stel `SOC_SQL_TEST_CONNECTION` in                                      |
| Tijdelijke testdatabase kan niet worden aangemaakt | Controleer de SQL-rechten van het testaccount                          |
| Poort 8081 bezet                                   | Stop de andere backend of Docker-applicatie                            |
| Frontend bereikt API niet                          | Controleer beide processen, healthcheck en Vite-target                 |
| Smoketest geeft ECONNREFUSED                       | Controleer of de backend draait op poort 8081                          |

Docker-diagnostiek:

```bash
docker compose ps -a
docker compose logs --tail=100 app sqlserver
```

Bij afwijkende Docker-poorten kunnen de waarden uit `.env.example` worden aangepast in een lokale `.env`.

Bij een afwijkende native API-poort moet ook `VITE_API_TARGET` in `frontend/.env.local` worden aangepast.

Vermeld bij een probleem altijd de branch, het uitgevoerde commando, de relevante foutmelding en de softwareversies.

Zie [INSTALLATIE.md](docs/INSTALLATIE.md) voor uitgebreide installatie- en probleemoplossingsinstructies.

---

## 9. Documentatie

### Technische documentatie

| Document                                                                                  | Onderwerp                                       |
| ----------------------------------------------------------------------------------------- | ----------------------------------------------- |
| [INSTALLATIE.md](docs/INSTALLATIE.md)                                                     | Installatie, ontwikkeling en probleemoplossing  |
| [EF Core-baselineprocedure](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain) | Migraties en upgrades met gegevensbehoud        |
| [API_KEYS.md](docs/API_KEYS.md)                                                           | API-sleutelbeheer en sleutelcontract            |
| [API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md)                                       | API-sleutelvalidatie, beveiliging en testbewijs |

### Projectartefacten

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
