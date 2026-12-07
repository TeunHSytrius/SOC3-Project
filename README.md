# SOC3 — SOC-casemanagementplatform

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![React 19 en TypeScript](https://img.shields.io/badge/Frontend-React%2019%20%2B%20TypeScript-149ECA?logo=react&logoColor=white)
![SQL Server 2022](https://img.shields.io/badge/Database-SQL%20Server%202022-CC2927)

**De Haagse Hogeschool · HBO-ICT Software Engineering · Semester 3 · Projectgroep 3**

SOC3 is een casemanagementplatform voor een Security Operations Centre (SOC). Het beoogde platform ontvangt beveiligingsmeldingen, ondersteunt de beoordeling en afhandeling daarvan en legt onderzoeken centraal vast, met strikte scheiding van klantgegevens.

Sprint 1 levert het technische fundament: authenticatie, tweestapsverificatie, gebruikers- en klantenbeheer, navigatie, de geïntegreerde databasebasis en platformaudit.

In Sprint 2 zijn het auditoverzicht en het demo-alertoverzicht uitgebreid, is API-sleutelbeheer (US-03A) gerealiseerd en is een EF Core-migratiebasis toegevoegd (US-46A). De centrale API-sleutelvalidatie (US-03B) is geïmplementeerd en lokaal getest op de werkbranch `feature/us-3b`.

De operationele alert- en ticketworkflow is vervolgwerk. Zie hoofdstuk 5 voor de actuele stand.

[Trello — projectbord](https://trello.com/b/wobeDwUi/soc3) · [Pull requests](https://github.com/TeunHSytrius/SOC3-Project/pulls?q=is%3Apr) · [GitHub Actions](https://github.com/TeunHSytrius/SOC3-Project/actions) · [Uitgebreide installatiehandleiding](docs/INSTALLATIE.md)

## Inhoudsopgave

1. [Snelstart](#1-snelstart)
2. [Inloggen en controleren](#2-inloggen-en-controleren)
3. [Database bekijken](#3-database-bekijken)
4. [Projectstructuur en architectuur](#4-projectstructuur-en-architectuur)
5. [Stand van Sprint 1 en 2](#5-stand-van-sprint-1-en-2)
6. [Samenwerken via GitHub en Trello](#6-samenwerken-via-github-en-trello)
7. [Codeafspraken en testen](#7-codeafspraken-en-testen)
8. [Problemen oplossen](#8-problemen-oplossen)
9. [Projectdocumentatie en bijdragen](#9-projectdocumentatie-en-bijdragen)

---

## 1. Snelstart

### Bestaande installatie bijwerken

Heb je de nieuwe SOC3-repository al gekloond? Clone niet opnieuw. Stop eerst de draaiende frontend (Ctrl+C in de Vite-terminal) en bewaar eventuele lokale wijzigingen. Haal daarna de nieuwste commits op van de branch waarop je werkt.

Voor de gezamenlijke ontwikkelbranch:

```bash
git switch develop
git pull --ff-only origin develop
```

Wil je de stabiele versie op `main` gebruiken? Gebruik dan:

```bash
git switch main
git pull --ff-only origin main
```

`git switch` haalt geen nieuwe commits op. Beide branches bevatten de vastgelegde `frontend/package-lock.json`. Voer na het bijwerken vanuit de hoofdmap uit:

```bash
dotnet restore SOC3.slnx
dotnet build SOC3.slnx --no-restore
npm --prefix frontend ci
npm --prefix frontend run build
```

Zit je al in `frontend`? Voer daar alleen `npm ci` en daarna `npm run build` uit; gebruik niet opnieuw `cd frontend`. Gebruik Node.js 24 LTS. Vraagt je Node-versiebeheerder om versie 24 te installeren, bevestig dit dan.

Voer de build pas uit nadat de installatie geslaagd is. Bij `EUSAGE` controleer je de werkmap en of de nieuwste commit met `package-lock.json` lokaal aanwezig is. Bij `EPERM` op `esbuild.exe` (Windows) stop je eerst Vite en eventuele bijbehorende esbuild-processen; sluit zo nodig de IDE en probeer `npm ci` opnieuw. Verwijder de lockfile niet.

### Belangrijk: bestaande databases na US-46A

Sinds US-46A gebruikt het platform EF Core-migraties voor het platform- en domeinschema.

Wanneer je een database gebruikt die eerder via `EnsureCreatedAsync()` is aangemaakt, kan de backend bij het opstarten melden dat de database geen baseline heeft.

Dit betekent niet dat SQL Server of de database kapot is. De applicatie stopt bewust om te voorkomen dat bestaande tabellen zonder controle worden gemigreerd.

Je hebt twee mogelijkheden:

- Gebruik een nieuwe, lege ontwikkel-database. De applicatie past de migraties automatisch toe en initialiseert de demogegevens.
- Behoud de bestaande database en registreer na een herstelbare back-up de baseline volgens de installatiehandleiding.

Zie de [EF Core-baselineprocedure](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain).

Verwijder geen bestaande databases of Docker-volumes om deze melding op te lossen.

### Installatie voor developers (eenmalig)

Wil je zelf programmeren? Installeer ook de lokale SDK en packages, zelfs als je de applicatie via Docker start. Docker installeert dependencies in containers, niet in je lokale IDE.

1. Installeer [Git](https://git-scm.com/downloads), [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (niet alleen de runtime), [Node.js 24 LTS](https://nodejs.org/) inclusief npm en een recente IDE met .NET 10- en `.slnx`-ondersteuning, bijvoorbeeld Rider of Visual Studio. Voor VS Code: gebruik C# Dev Kit.
2. Clone de repository en open `SOC3.slnx` in Rider/Visual Studio (in VS Code: open de hoofdmap).

```bash
git clone https://github.com/TeunHSytrius/SOC3-Project.git
cd SOC3-Project
git switch develop
```

3. Installeer de backend- en frontenddependencies lokaal. Voer dit uit vanuit de hoofdmap:

```bash
dotnet restore SOC3.slnx
dotnet build SOC3.slnx --no-restore
cd frontend
npm ci
npm run build
cd ..
```

Na `dotnet restore` zijn de NuGet-packages beschikbaar voor C#. Na `npm ci` bevat `frontend/node_modules` de React-, TypeScript- en overige frontendpackages. Beide buildcommando's moeten slagen. Je hebt hiervoor geen draaiende SQL Server nodig. Wacht tot de IDE klaar is met indexeren. Ontbrekende referenties en imports horen nu opgelost te zijn, tenzij er een echte code-, SDK- of IDE-fout is.

Controleer bij problemen `dotnet --list-sdks`, `node --version` en `npm --version` in de IDE-terminal. Herhaal restore/install wanneer dependencies wijzigen. Gebruik `npm ci` om de vastgelegde dependencyversies te installeren. De databaseverbinding en het daadwerkelijk opstarten zijn aparte stappen hieronder. De aanbevolen Node-hoofdversie staat in `frontend/.nvmrc` (24); gebruik dezelfde hoofdversie als CI en Docker. Met nvm kun je in de frontendmap `nvm use` uitvoeren als Node 24 al geïnstalleerd is. Op Windows kun je Node 24 rechtstreeks installeren.

### Applicatie opstarten

Kies één van de twee installatieroutes. Beide gebruiken dezelfde ASP.NET Core-backend, React-frontend en SQL Server-datalaag.

|          | Met Docker                                          | Zonder Docker                                                             |
| -------- | --------------------------------------------------- | ------------------------------------------------------------------------- |
| Benodigd | Git, Docker Desktop of Docker Engine met Compose v2 | Git, .NET 10 SDK, Node.js 24 LTS (aanbevolen), npm, bereikbare SQL Server |
| Frontend | http://localhost:8081                               | http://localhost:5173                                                     |
| Backend  | http://localhost:8081                               | http://localhost:8081                                                     |
| Database | SQL Server 2022 in container                        | Eigen lokale of externe SQL Server                                        |
| Gebruik  | Geïntegreerde demo, reproduceerbare testomgeving    | Dagelijks ontwikkelen, debugging en Vite hot reload                       |

### 1.1 Repository ophalen

Open Terminal of PowerShell:

```bash
git clone https://github.com/TeunHSytrius/SOC3-Project.git
cd SOC3-Project
git switch develop
```

Heb je de repository al? Controleer je lokale wijzigingen voordat je wisselt van branch of nieuwe wijzigingen ophaalt:

```bash
git status
git switch develop
git pull --ff-only origin develop
```

`develop` is de gezamenlijke ontwikkelbranch. `main` bevat de stabiele sprintversie. Heb je nog een clone van vóór het opschonen van de geschiedenis? Bewaar lokaal werk en ongepushte commits eerst en clone bij voorkeur opnieuw in een aparte map.

### 1.2 Met Docker starten

Installeer [Git](https://git-scm.com/downloads) en [Docker Desktop](https://www.docker.com/products/docker-desktop/) (of Docker Engine met Compose v2 op Linux). Start Docker met Linux-containers. Node.js, de .NET SDK en een losse SQL Server-installatie zijn voor deze route niet nodig.

Voer vanuit de hoofdmap uit:

```bash
docker compose up --build --wait --wait-timeout 360
docker compose ps
```

Compose start SQL Server, bouwt de applicatie en wacht op de healthchecks. Open **http://localhost:8081** wanneer de services healthy zijn.

Stoppen:

```bash
docker compose down
```

De database en Data Protection-sleutels blijven bewaard in Docker-volumes. Gebruik niet `docker compose down -v` tenzij je bewust alle lokale databasegegevens en sleutels wilt verwijderen.

De SQL Server-container gebruikt een x86-64-image. Op Apple Silicon of andere ARM-machines is emulatie mogelijk, maar niet officieel ondersteund door Microsoft. Zie [de installatiehandleiding](docs/INSTALLATIE.md) als SQL Server niet start.

### 1.3 Zonder Docker starten

Installeer:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [Node.js](https://nodejs.org/) 24 LTS (aanbevolen), inclusief npm.
- SQL Server 2022 Developer op een ondersteunde machine, of toegang tot een bestaande SQL Server met een eigen ontwikkel-database.
- Een IDE naar keuze, bijvoorbeeld Rider, Visual Studio of VS Code.

Controleer de installaties:

```bash
git --version
dotnet --version
node --version
npm --version
```

Windows x64: SQL Server kan rechtstreeks geïnstalleerd worden. Op macOS en ARM kan de applicatie rechtstreeks draaien, maar SQL Server 2022 heeft geen native serverversie voor die systemen. Gebruik een bereikbare SQL Server op een ondersteunde host. DataGrip is een databaseclient, geen databaseserver.

**Stap 1 — Databaseverbinding instellen**

Maak op SQL Server een eigen lege database aan, bijvoorbeeld `Soc3Dev`, en regel een account met voldoende rechten voor de tabel- en schema-initialisatie in die database. Gebruik geen productiedatabase.

Voer vanuit de hoofdmap uit en vervang de voorbeeldwaarden door je eigen gegevens:

```bash
dotnet user-secrets set "ConnectionStrings:Soc" "Server=127.0.0.1,1433;Database=Soc3Dev;User Id=socdev;Password=VUL_EIGEN_WACHTWOORD_IN;Encrypt=True;TrustServerCertificate=True" --project backend/Soc.Api/Soc.Api.csproj
```

Dit voorbeeld is uitsluitend bedoeld voor een lokale testserver. Gebruik bij een externe server een vertrouwd certificaat en `TrustServerCertificate=False`. Windows-authenticatie en alternatieve configuratie worden uitgelegd in [INSTALLATIE.md](docs/INSTALLATIE.md#22-database-instellen).

User Secrets worden buiten Git opgeslagen, maar zijn niet versleuteld. Deel geen wachtwoorden of uitvoer van `dotnet user-secrets list`. De backend leest altijd de configuratiesleutel `ConnectionStrings:Soc`.

**Stap 2 — Backend starten (terminal 1)**

```bash
dotnet restore SOC3.slnx
dotnet run --project backend/Soc.Api/Soc.Api.csproj --launch-profile "Local Development"
```

Het ontwikkelprofiel start de API op http://localhost:8081 en activeert de demo-initialisatie. De backend past eerst de EF Core-migraties voor `platform` en `domain` toe en maakt daarna de klantschema’s en demoaccounts aan.

Controleer eerst http://localhost:8081/api/v1/health. Bij een geslaagde verbinding is het antwoord HTTP 200 met `{"status":"ok"}`.

**Stap 3 — Frontend starten (terminal 2)**

Open een tweede terminal vanuit de hoofdmap:

```bash
cd frontend
npm ci
npm run dev
```

Open **http://localhost:5173**. Vite stuurt verzoeken naar `/api` door naar de backend op http://127.0.0.1:8081. Houd beide processen actief.

De repository bevat `frontend/package-lock.json`. Gebruik `npm ci` voor een reproduceerbare installatie. Alleen wanneer je bewust dependencies toevoegt of wijzigt, gebruik je `npm install` en commit je zowel `package.json` als `package-lock.json`.

Stop beide processen met Ctrl+C. Je database blijft behouden.

### 1.4 Poortconflicten

Gebruik niet beide applicatieroutes tegelijkertijd op poort 8081. Voor Docker kun je `.env.example` kopiëren naar `.env` en de hostpoorten aanpassen:

```dotenv
SOC_APP_PORT=8082
SOC_SQL_PORT=14334
```

Voor native ontwikkeling moet bij een afwijkende API-poort ook het Vite-target worden aangepast via `VITE_API_TARGET` in `frontend/.env.local`. Zie [de uitgebreide handleiding](docs/INSTALLATIE.md).

### 1.5 Dagelijks ontwikkelen (Rider, Visual Studio of VS Code)

Gebruik voor het schrijven van code bij voorkeur de native ontwikkelroute. Docker kan daarbij nog steeds alleen SQL Server draaien. De volledige Docker-demo uit 1.2 is vooral bedoeld voor een geïntegreerde test of demonstratie.

**IDE en dependencies eenmalig instellen**

1. Open in Rider of Visual Studio het bestand `SOC3.slnx` in de hoofdmap. In VS Code open je de hele repositorymap met C#-ondersteuning (bijvoorbeeld C# Dev Kit) en TypeScript-ondersteuning.
2. Controleer of .NET SDK 10 en Node.js 24 LTS (aanbevolen) beschikbaar zijn in je IDE-terminal.
3. Haal de NuGet-packages op en bouw de solution vanuit de hoofdmap:

```bash
dotnet restore SOC3.slnx
dotnet build SOC3.slnx --no-restore
```

4. Installeer de frontendpackages (ook na wijzigingen aan `package.json`):

```bash
cd frontend
npm ci
npm run build
cd ..
```

Open het project als een geheel, niet alleen een losse `.cs`- of `.tsx`-file. Rider moet de solution indexeren en NuGet herstellen; voor TypeScript moet `frontend/node_modules` aanwezig zijn. Als de IDE een andere SDK of Node-interpreter gebruikt dan de terminal, selecteer dan de correcte installatie in de IDE-instellingen. In Rider kun je de .NET SDK en Node.js-interpreter via Settings zoeken. Herlaad de solution indien nodig. Rode onderstrepingen na een geslaagde build kunnen ook een IDE-indexeringsprobleem zijn; fouten in de build zelf moet je oplossen. Installeer geen willekeurige packages om een foutmelding weg te krijgen.

**Start van je werkdag**

```bash
git status
git switch develop
git pull --ff-only origin develop
git switch -c feature/us-46-data-model
```

Gebruik het nummer van jouw Trello-story. Bestaat je werkbranch al, wissel dan naar die branch in plaats van hem opnieuw aan te maken. Zie hoofdstuk 6 voor het bijwerken van een bestaande branch.

**Database starten**

Gebruik je eigen SQL Server zoals in 1.3, of start alleen SQL Server via Docker:

```bash
docker compose up -d --wait sqlserver
```

Voor de standaard lokale Docker-database kun je vanuit de hoofdmap de volgende verbinding instellen:

```bash
dotnet user-secrets set "ConnectionStrings:Soc" "Server=127.0.0.1,14333;Database=Soc3Dev;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True" --project backend/Soc.Api/Soc.Api.csproj
```

Dit is uitsluitend voor de lokale demo met de standaard Docker-instellingen. Heb je de poort of het wachtwoord aangepast, gebruik dan je eigen waarden. Gebruik voor een eigen SQL Server de instellingen uit 1.3. Iedereen werkt met een eigen ontwikkel-database. Draai niet tegelijkertijd de volledige Docker-app op poort 8081.

**Backend (terminal 1, vanuit de hoofdmap)**

```bash
dotnet watch --project backend/Soc.Api/Soc.Api.csproj run --launch-profile "Local Development"
```

De API draait op http://localhost:8081. `dotnet watch` volgt broncodewijzigingen en past ondersteunde wijzigingen toe via Hot Reload of herstart de applicatie wanneer dat nodig is. Wil je breakpoints gebruiken, start dan in Rider het API-project `Soc.Api` met het profiel `Local Development` in Debug-modus in plaats van een tweede API-proces te starten.

**Frontend (terminal 2, vanuit de hoofdmap)**

```bash
cd frontend
npm run dev
```

Open http://localhost:5173. Vite verwerkt wijzigingen aan React/TypeScript tijdens het ontwikkelen en stuurt `/api` door naar de backend op poort 8081. Je hoeft dus niet bij iedere codewijziging Docker opnieuw te bouwen. Gebruik de browserconsole en Network-tab om frontendfouten en HTTP-verzoeken te bekijken; bekijk de backendterminal voor serverfouten.

Stop de ontwikkelprocessen met Ctrl+C. Stop eventueel SQL Server met `docker compose stop sqlserver`. Verwijder geen volumes met `-v` tenzij je bewust lokale gegevens wilt wissen.

**Waar schrijf je nieuwe code?**

| Werk                          | Locatie                                                    |
| ----------------------------- | ---------------------------------------------------------- |
| HTTP-endpoints en statuscodes | `backend/Soc.Api/Controllers`                              |
| Bedrijfslogica                | `backend/Soc.Business/Services`                            |
| Request- en responsemodellen  | `backend/Soc.Business/DTOs`                                |
| Repositories en interfaces    | `backend/Soc.Business/Repositories`                        |
| Securityhelpers               | `backend/Soc.Business/Security`                            |
| EF Core-entiteiten            | `backend/Soc.Data/Entities` en `backend/Soc.Data/Domain`   |
| Databasemapping en context    | `backend/Soc.Data/Context`                                 |
| EF Core-migraties             | `backend/Soc.Data/Migrations`                              |
| Schermen per functionaliteit  | `frontend/src/features`                                    |
| Herbruikbare UI               | `frontend/src/components`                                  |
| API-verzoeken en types        | `frontend/src/services` en `frontend/src/types`            |
| Tests                         | `backend/Soc.Tests`, `frontend/tests` en `tests/smoke.mjs` |

Lees eerst de bijbehorende Trello-story, FO/TO en bestaande implementatie. Volg bestaande patterns voor controllers, services, dependency injection, datatoegang en frontendcomponenten. Voeg geen tweede datamodel of losse databaseverbinding toe zonder teamafspraak. De backend bepaalt de toegangsrechten; de frontend mag niet rechtstreeks met SQL communiceren.

**Databasewijzigingen**

Pas entiteiten en EF Core-mappings samen aan en leg wijzigingen aan `SocDbContext` vast in een EF Core-migratie. Test installatie en upgrade op een eigen SQL Server-database. Voor een bestaande ontwikkel- of demodatabase van vóór de migraties registreer je eerst de baseline volgens de [installatie- en upgradeprocedure](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain).

## 2. Inloggen en controleren

De demo-initialisatie maakt de volgende bestaande demoaccounts aan. Het initiële wachtwoord is voor alle onderstaande lokale demoaccounts `Demo2026!`. Gewijzigde wachtwoorden blijven in de eigen database behouden.

| Demoaccount | E-mailadres        | Demorol        |
| ----------- | ------------------ | -------------- |
| Teun        | teun@soc.demo      | Beheerder      |
| Dominique   | dominique@soc.demo | Senior analist |
| Sergio      | sergio@soc.demo    | Analist        |
| Hamza       | hamza@soc.demo     | Analist        |
| Ruben       | ruben@soc.demo     | Accountmanager |
| Thijs       | thijs@soc.demo     | Klant          |

Deze accounts en rollen zijn bedoeld om functionaliteit te demonstreren en geven niet de actuele groepssamenstelling of Scrum-taakverdeling weer. De demoaccounts zijn uitsluitend voor lokale ontwikkeling. Interne demoaccounts met een `@soc.demo`-adres hoeven 2FA niet verplicht in te stellen zolang de demo-modus actief is; zij kunnen de beschikbare 2FA-functionaliteit wel gebruiken.

| Controle                      | Adres of actie                                        |
| ----------------------------- | ----------------------------------------------------- |
| Applicatie met Docker         | http://localhost:8081                                 |
| Applicatie zonder Docker      | http://localhost:5173                                 |
| Backend en SQL-bereikbaarheid | http://localhost:8081/api/v1/health                   |
| OpenAPI-document              | http://localhost:8081/openapi/v1.json                 |
| Authenticated sessie          | Inloggen en accountpagina openen                      |
| Autorisatie                   | Verschillende demorolaccounts gebruiken               |
| Databaseopslag                | Klant of testgebruiker aanmaken en terugvinden in SQL |

Gebruik voor handmatige 2FA-tests een eigen testaccount, niet de generieke accounts die in de automatische smoketest worden gebruikt.

## 3. Database bekijken

Gebruik [DataGrip](https://www.jetbrains.com/datagrip/) of [SQL Server Management Studio (SSMS)](https://learn.microsoft.com/en-us/ssms/install/install) op Windows. Beide tools verbinden met de daadwerkelijke SQL Server, onafhankelijk van de frontend.

| Instelling               | Met Docker (standaard)                     | Zonder Docker                                                    |
| ------------------------ | ------------------------------------------ | ---------------------------------------------------------------- |
| Database type            | Microsoft SQL Server                       | Microsoft SQL Server                                             |
| Host                     | 127.0.0.1                                  | Eigen SQL-host                                                   |
| Poort                    | 14333                                      | Meestal 1433                                                     |
| Database                 | Soc3Demo                                   | Eigen database, bijvoorbeeld Soc3Dev                             |
| Gebruiker                | sa                                         | Eigen SQL-account of Windows-authenticatie                       |
| Wachtwoord               | SocDemo!2026Local, tenzij lokaal aangepast | Eigen wachtwoord                                                 |
| Encrypt                  | true                                       | true                                                             |
| Trust server certificate | true, alleen voor lokale demo              | Afhankelijk van certificaat; false bij externe vertrouwde server |

**DataGrip:** maak een Microsoft SQL Server-data source aan, vul bovenstaande gegevens in, download de driver indien nodig en kies Test Connection. Selecteer de juiste database en schema's.

**SSMS:** kies Database Engine, vul de servernaam in (bij een afwijkende poort: host,poort), selecteer de juiste authenticatie en open Databases > gekozen database > Tables.

Controleer de beschikbare tabellen:

```sql
SELECT DB_NAME() AS CurrentDatabase;

SELECT TABLE_SCHEMA, TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_SCHEMA, TABLE_NAME;

SELECT Id, Name, SchemaName, IsActive
FROM platform.Tenants;
```

Controleer bij een database waarop de EF Core-migraties zijn toegepast ook de migratiegeschiedenis:

```sql
SELECT MigrationId, ProductVersion
FROM dbo.__EFMigrationsHistory
ORDER BY MigrationId;
```

De applicatie gebruikt één SQL Server-database met meerdere schema's. Het is niet nodig om databasebestanden te downloaden of te committen.

| Schema       | Inhoud                                                                                                                               |
| ------------ | ------------------------------------------------------------------------------------------------------------------------------------ |
| `platform`   | Identity, gebruikers, klantorganisaties, scopes, rolkoppelingen, bronregistraties (`Sources`) en platformaudit                       |
| `domain`     | Geïntegreerde domeinentiteiten voor alerts, tickets, onderzoeken, medewerkers, klanten, organisaties, contracten, notities en bewijs |
| `tenant_...` | Klantgebonden schema's uit de bestaande implementatie                                                                                |

De beheerfunctionaliteit gebruikt de platformtabellen. De oorspronkelijke domeintabellen zijn geïntegreerd, maar nog niet gekoppeld aan de operationele API. De alertschermen werken met voorbeeldmeldingen. De database gebruikt een EF Core-baseline voor `platform` en `domain`. Zie de [upgradeprocedure](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain) voor bestaande installaties zonder migratiegeschiedenis.

### API-sleutels en klantcontext

API-sleutels worden binnen het bestaande platformmodel opgeslagen en gekoppeld aan een securitybron, klant en scope.

| Tabel              | Verantwoordelijkheid                         |
| ------------------ | -------------------------------------------- |
| `platform.Sources` | Securitybronnen, sleutelhashes en bronstatus |
| `platform.Tenants` | Klantorganisaties en klantstatus             |
| `platform.Scopes`  | Scopes en klantkoppelingen                   |

De volledige API-sleutel wordt niet opgeslagen. De database bevat uitsluitend de hash en bijbehorende metadata.

De centrale validator van US-03B controleert de opgeslagen sleutelhash, bronstatus, klantstatus en scopekoppeling. Er worden hiervoor geen nieuwe tabellen of database-entiteiten geïntroduceerd.

## 4. Projectstructuur en architectuur

```text
SOC3-Project/
├── .github/workflows/       Automatische build en tests
├── backend/
│   ├── Soc.Api/            Controllers, beveiliging en applicatieconfiguratie
│   ├── Soc.Business/       Services, DTO's, bedrijfslogica en repositories
│   │   ├── DTOs/
│   │   ├── Services/
│   │   ├── Repositories/
│   │   └── Security/
│   ├── Soc.Data/           EF Core-contexten en entiteiten
│   │   ├── Context/
│   │   ├── Entities/
│   │   ├── Migrations/    EF Core-migraties
│   │   └── Domain/        Geïntegreerd oorspronkelijk domeinmodel
│   └── Soc.Tests/          Backendtests en SQL-integratietests
├── frontend/
│   ├── src/
│   │   ├── app/            Navigatie en werkruimte
│   │   ├── components/     Herbruikbare componenten
│   │   ├── features/       Schermen per functionaliteit
│   │   ├── hooks/          Herbruikbare React-logica
│   │   ├── services/       API- en sessieverzoeken
│   │   ├── types/          TypeScript-types
│   │   └── utils/          Gedeelde hulpfuncties
│   ├── tests/              Frontend-unittests (npm test)
│   ├── .nvmrc
│   ├── package.json
│   └── package-lock.json
├── docs/                   Installatiehandleiding en API-contracten
├── tests/smoke.mjs          API-smoketest
├── .editorconfig
├── .env.example
├── .gitignore
├── compose.yaml
├── compose.external.yaml
├── Dockerfile
├── SOC3.slnx
└── README.md
```

```text
React + TypeScript
        │ HTTP / JSON (/api/v1)
        ▼
ASP.NET Core Web API — Soc.Api
        │
        ▼
Bedrijfslogica — Soc.Business
        │
        ▼
Datalaag — Soc.Data (EF Core)
        │
        ▼
SQL Server 2022
```

De frontend communiceert via de API, niet rechtstreeks met SQL Server. De backend controleert authenticatie en toegangsrechten. ASP.NET Core Identity verzorgt wachtwoordhashing en sessies; de 2FA-implementatie gebruikt authenticatorcodes en herstelcodes. De browsermutaties gebruiken CSRF-bescherming. HTTP is alleen bedoeld voor de lokale demo; productiebeveiliging is vervolgwerk.

Belangrijke bronbestanden:

| Onderdeel                     | Bestand of map                                                                                                                                             |
| ----------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| API-configuratie              | [Program.cs](backend/Soc.Api/Program.cs)                                                                                                                   |
| Authenticatie                 | [AuthController.cs](backend/Soc.Api/Controllers/AuthController.cs)                                                                                         |
| Gebruikersbeheer              | [UsersController.cs](backend/Soc.Api/Controllers/UsersController.cs)                                                                                       |
| Klantenbeheer                 | [OrganizationsController.cs](backend/Soc.Api/Controllers/OrganizationsController.cs)                                                                       |
| Datamodel                     | [SocDbContext.cs](backend/Soc.Data/Context/SocDbContext.cs)                                                                                                |
| Domeinmodel                   | [Soc.Data/Domain](backend/Soc.Data/Domain)                                                                                                                 |
| Databasemigraties             | [Soc.Data/Migrations](backend/Soc.Data/Migrations)                                                                                                         |
| Native startprofiel           | [launchSettings.json](backend/Soc.Api/Properties/launchSettings.json)                                                                                      |
| Frontendproxy                 | [vite.config.ts](frontend/vite.config.ts)                                                                                                                  |
| API-sleutelbeheer (US-03A)    | [KeysController.cs](backend/Soc.Api/Controllers/KeysController.cs), [ApiKeyService.cs](backend/Soc.Business/Services/ApiKeyService.cs)                     |
| API-sleutelformaat en hashing | [ApiKeys.cs](backend/Soc.Business/Security/ApiKeys.cs)                                                                                                     |
| API-sleutelvalidatie (US-03B) | [IApiKeyValidator.cs](backend/Soc.Business/Services/IApiKeyValidator.cs), [ApiKeyValidator.cs](backend/Soc.Business/Services/ApiKeyValidator.cs)           |
| Validatieresultaat            | [ApiKeyValidationResult.cs](backend/Soc.Business/DTOs/ApiKeyValidationResult.cs)                                                                           |
| SQL-integratietests           | [PlatformDomainMigrationTests.cs](backend/Soc.Tests/PlatformDomainMigrationTests.cs), [ApiKeyValidatorTests.cs](backend/Soc.Tests/ApiKeyValidatorTests.cs) |

## 5. Stand van Sprint 1 en 2

### 5.1 Sprint 1 — Technisch fundament

De eerste sprint levert het technische fundament op. De koppeling hieronder verwijst naar de betreffende Trello-stories. De kaartbeschrijvingen onderscheiden de opgeleverde basisscope van de uitgebreidere acceptatiecriteria.

| Story                                  | Realisatie in de huidige code                       |
| -------------------------------------- | --------------------------------------------------- |
| [US-20](https://trello.com/c/BSQtfu7Y) | Klantorganisaties aanmaken, wijzigen en deactiveren |
| [US-21](https://trello.com/c/zhT2kzLv) | Klantgebonden toegang in het huidige beheerplatform |
| [US-22](https://trello.com/c/2vh9l00Z) | Bestaande rollen en backendautorisatie              |
| [US-23](https://trello.com/c/dZ1i7Ude) | Gebruikersbeheer en rol-/organisatiekoppelingen     |
| [US-24](https://trello.com/c/52SyyA0g) | Login, logout en sessiebeheer                       |
| [US-25](https://trello.com/c/DjqXj2BE) | TOTP-tweestapsverificatie en herstelcodes           |
| [US-26](https://trello.com/c/hr4kbJRQ) | Platformaudit en auditoverzicht                     |
| [US-31](https://trello.com/c/xTqfEn7L) | Applicatiestructuur, navigatie en klantcontext      |
| [US-36](https://trello.com/c/bdHC7c1e) | Geïntegreerde SQL Server-databasebasis              |

Het dashboard bevat een alertoverzicht met zoeken, filters, paginering en detailweergave op voorbeeldgegevens uit `frontend/src/features/demo`. Echte ingest, triage, ticketafhandeling, onderzoeken en operationele SLA-bewaking zijn nog niet geïmplementeerd.

### 5.2 Sprint 2 — Actuele stand

Momentopname op 7 december 2026. `main` bevat de stabiele sprintversie; `develop` bevat de geïntegreerde uitbreidingen. Functionaliteit op een werkbranch is pas opgeleverd nadat de bijbehorende PR is goedgekeurd en gemerged.

| Story                                   | Status en gerealiseerde scope                                                                                                                                                 |
| --------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [US-27A](https://trello.com/c/ADGt1JGc) | Gemerged naar `develop` via [PR #14](https://github.com/TeunHSytrius/SOC3-Project/pull/14): auditfilters op gebruiker, actie, klant en datum, inclusief sortering.            |
| US-04A                                  | Gemerged naar `develop` via [PR #17](https://github.com/TeunHSytrius/SOC3-Project/pull/17): status- en datumfilters, sortering en frontendtests voor het demo-alertoverzicht. |
| [US-03A](https://trello.com/c/wBumwV9T) | Gemerged naar `develop` via [PR #19](https://github.com/TeunHSytrius/SOC3-Project/pull/19): veilig API-sleutelbeheer, autorisatie, klant- en scopevalidatie en auditlogging.  |
| [US-03B](https://trello.com/c/55JcXer6) | Centrale API-sleutelvalidator geïmplementeerd en lokaal getest op `feature/us-3b`. Review en merge volgen.                                                                    |
| US-46A                                  | EF Core-baseline en upgradeprocedure met gegevensbehoud gerealiseerd op `develop`.                                                                                            |
| US-45A                                  | Nieuwe SOC-procesrollen; zie [PR #16](https://github.com/TeunHSytrius/SOC3-Project/pull/16) voor de actuele status.                                                           |
| US-48A                                  | Uitbreiding auditdekking; zie [PR #18](https://github.com/TeunHSytrius/SOC3-Project/pull/18) voor de actuele status.                                                          |

Raadpleeg Trello voor alle overige stories en de actuele planning. De alertfunctionaliteit van US-04A gebruikt nog voorbeeldgegevens.

#### API-sleutelbeheer (US-03A)

Bevoegde beheerders kunnen via `/api/v1/keys` sleutels aanmaken, metadata ophalen en sleutels intrekken. De bestaande `ApiSource`-entity wordt hergebruikt; alleen de SHA-256-hash en metadata worden opgeslagen. Het volledige sleutelgeheim wordt uitsluitend bij aanmaak teruggegeven.

De gezamenlijke bron- en sleutelregistratie betekent één sleutel per bron en geen rotatie met behoud van dezelfde bronidentiteit. Deze ontwerpkeuze is tijdens de PR-review geaccepteerd.

Zie [docs/API_KEYS.md](docs/API_KEYS.md) voor het API-contract, ontwerpkeuzes en testbewijs.

#### Centrale API-sleutelvalidatie (US-03B)

US-03B realiseert een herbruikbare validator voor externe securitybronnen.

De validator:

- Controleert het afgesproken sleutelformaat.
- Gebruikt de bestaande SHA-256-hashing.
- Vergelijkt de volledige hash met een opgeslagen `ApiSource`.
- Controleert of de securitybron en klant actief zijn.
- Controleert of de scope bestaat en bij de klant hoort.
- Retourneert uitsluitend de servergeverifieerde `TenantId`, `ScopeId` en `SourceId`.

Een ongeldige of ontbrekende sleutel resulteert in `null`. De validator geeft geen sleutelgeheim, hash of informatie over de reden van afwijzing terug.

Bij iedere validatie worden de actuele databasegegevens geraadpleegd. Een ingetrokken sleutel of gedeactiveerde klant wordt daardoor bij een volgende validatie geweigerd.

De validator is beschikbaar via dependency injection met `IApiKeyValidator`. Er worden geen nieuwe API-endpoints, database-entiteiten of migraties geïntroduceerd.

US-01 gebruikt dit contract later voor de externe ingestketen. De verwerking van alerts en de volledige externe authenticatieketen vallen buiten US-03B.

Zie [docs/API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md) voor het validatiecontract, de technische werking, SQL-integratietests en aansluiting op US-01.

#### Databasebasis en migraties (US-46A)

De bestaande platform- en domeintabellen worden beheerd via een EF Core-baseline.

Nieuwe databases worden reproduceerbaar opgebouwd met migraties. Voor bestaande databases zonder migratiegeschiedenis is een afzonderlijke baselineprocedure beschikbaar die rekening houdt met bestaande gegevens.

De verdere integratie van de platform- en domeinmodellen blijft onderdeel van US-46.

Zie [docs/INSTALLATIE.md](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain) voor installatie, migraties en upgrades.

### 5.3 Afwijkingen en vervolgwerk

| Onderwerp         | Actuele situatie en vervolg                                                                                                                                                                                                     |
| ----------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Rollen            | De bestaande rollen zijn Analist, Senior analist, Beheerder, Klant en Accountmanager. De nieuwe procesrollen en uitgebreide autorisatie volgen in [US-45](https://trello.com/c/4bK0Jydi).                                       |
| Datamodel         | `platform` en `domain` bestaan naast elkaar. De koppeling tussen AppUser/Employee en Tenant/Customer/Organization, de leidende alert-/ticketmodellen en de integratie daarvan volgen in [US-46](https://trello.com/c/NrUO2Gjd). |
| Gebruikersbeheer  | De uitgebreide rol- en organisatiekoppelingen en aanvullende beheercriteria volgen in [US-47](https://trello.com/c/Z3aV3yEd).                                                                                                   |
| Audit en isolatie | Volledige operationele audit, integriteit en tenantisolatie van de domeingegevens volgen in [US-48](https://trello.com/c/oDklQQlg).                                                                                             |
| API-sleutels      | Sleutelbeheer en centrale validatie vormen de basis voor externe authenticatie. De volledige ingestketen volgt in US-01.                                                                                                        |
| Klantcontext      | De sleutelvalidator gebruikt momenteel `Tenant` en `Scope` uit het platformschema. Wijzigingen aan het leidende klantmodel binnen US-46 kunnen gevolgen hebben voor US-03B en US-01.                                            |

De feedback van de opdrachtgever over het vijfstappenproces, SLA en bewaartermijnen is verwerkt in de vervolgstories op Trello. Werk de relevante requirements, het FO en TO bij wanneer afspraken of ontwerpkeuzes veranderen. De huidige versie is een sprintincrement, geen productieklare SOC-oplossing.

## 6. Samenwerken via GitHub en Trello

Trello bevat de Product Backlog, Sprint Backlog, acceptatiecriteria en checklists. GitHub bevat de implementatie, commits, pull requests, reviews en testresultaten.

### 6.1 Branchstrategie

| Branch       | Gebruik                            |
| ------------ | ---------------------------------- |
| `main`       | Stabiele, opgeleverde sprintversie |
| `develop`    | Gezamenlijke ontwikkelbranch       |
| `feature/*`  | Nieuwe functionaliteit             |
| `bugfix/*`   | Bugfixes                           |
| `refactor/*` | Verbeteren van bestaande code      |
| `chore/*`    | Onderhoud en configuratie          |
| `docs/*`     | Documentatie                       |

```text
feature/* ----+
bugfix/* -----+--> develop --> main
docs/* -------+
```

Maak alleen een werkbranch wanneer je daadwerkelijk aan een ticket begint. Werk niet rechtstreeks op `main` of `develop`. Beide branches horen beschermd te zijn.

### 6.2 Werkbranch aanmaken en bijwerken

```bash
git status
git switch develop
git pull --ff-only origin develop
git switch -c feature/us-45-process-roles
```

Gebruik het echte Trello-storynummer en een korte Engelse omschrijving: `feature/us-45-process-roles`, `bugfix/us-47-organization-access`. Voor onderhoud zonder story kan bijvoorbeeld `docs/update-development-guide` worden gebruikt.

Als je al op je werkbranch werkt en develop is bijgewerkt:

```bash
git status
git fetch origin
git merge origin/develop
```

Commit of bewaar je lokale wijzigingen eerst. Los eventuele mergeconflicten op, bouw en test opnieuw. Gebruik geen force push op gedeelde branches. Een rebase op een eigen, niet-gedeelde werkbranch kan ook, maar is niet nodig voor deze workflow.

### 6.3 Committen en pushen

Gebruik beschrijvende Engelse Conventional Commits:

| Type       | Gebruik                                   |
| ---------- | ----------------------------------------- |
| `feat`     | Nieuwe functionaliteit                    |
| `fix`      | Fout oplossen                             |
| `refactor` | Code verbeteren zonder gedrag te wijzigen |
| `test`     | Tests toevoegen of aanpassen              |
| `docs`     | Documentatie                              |
| `chore`    | Onderhoud                                 |
| `ci`       | Automatische build- en testconfiguratie   |

```bash
git status
git diff
git add <bestanden>
git diff --cached
git commit -m "feat: add process role validation (US-45)"
git push -u origin feature/us-45-process-roles
```

Vervang `<bestanden>` door de daadwerkelijke bestandspaden en de branchnaam door die van jouw ticket. Commit geen IDE-cache, `node_modules`, build-output, wachtwoorden of databasebestanden. Houd wijzigingen beperkt tot je eigen story.

### 6.4 Pull requests, reviews en mergen

Open op GitHub een PR met **base `develop`** en **compare jouw werkbranch**. Vermeld de Trello-story en link, wat er is gewijzigd, wat daadwerkelijk is getest en eventuele afwijkingen van het FO/TO of gevolgen voor andere onderdelen. Vermeld hergebruik en AI-ondersteuning waar relevant.

Laat minimaal één ander groepslid de wijziging beoordelen. Met de afgesproken actieve rulesets vervallen eerdere goedkeuringen bij nieuwe commits en moeten reviewgesprekken opgelost zijn. Controleer de GitHub Actions-resultaten en merge geen code met mislukte tests zonder de oorzaak op te lossen. De statuschecks zijn nog niet technisch verplicht in de rulesets.

| Van        | Naar      | Merge-methode                              |
| ---------- | --------- | ------------------------------------------ |
| Werkbranch | `develop` | Squash and merge                           |
| `develop`  | `main`    | Create a merge commit bij sprintoplevering |

Verwijder na het mergen de afgeronde werkbranch als niemand die meer nodig heeft. Werk je lokale `develop` bij voordat je een nieuw ticket begint.

### 6.5 Definition of Done

Controleer de acceptatiecriteria, de backend- en frontendbuild, relevante tests en eventuele gevolgen voor autorisatie, klantisolatie en de database. Werk documentatie bij indien nodig. Zet de Trello-kaart pas op Done wanneer de afgesproken criteria zijn behaald en de PR is goedgekeurd en gemerged. Bewaar PR-links en testbewijs bij de kaart.

## 7. Codeafspraken en testen

Code en commitberichten zijn bij voorkeur Engels; schermteksten en projectdocumentatie mogen Nederlands zijn. De bestaande `.editorconfig` en `frontend/.prettierrc.json` vormen de basis voor de opmaak.

| Onderdeel                          | Conventie                                      |
| ---------------------------------- | ---------------------------------------------- |
| C#-klassen, methoden en properties | PascalCase, bijvoorbeeld UserManagementService |
| C#-interfaces                      | I + PascalCase, bijvoorbeeld ITwoFactorService |
| Lokale variabelen en parameters    | camelCase met beschrijvende namen              |
| Asynchrone methoden                | Async-suffix waar passend                      |
| React-componenten en types         | PascalCase                                     |
| TypeScript-functies en variabelen  | camelCase                                      |

Houd controllers beperkt tot HTTP-verwerking, bedrijfsregels in Soc.Business en datamodellen/contexten in Soc.Data. Splits React-componenten naar verantwoordelijkheid en houd API-verzoeken uit presentatiecomponenten waar mogelijk. Plaats geen servergeheimen in frontendcode.

### 7.1 Backend

Voer vanuit de hoofdmap uit:

```bash
dotnet restore SOC3.slnx
dotnet build SOC3.slnx
dotnet test backend/Soc.Tests/Soc.Tests.csproj
dotnet format SOC3.slnx --verify-no-changes
```

De formatteringscontrole kan bestaande afwijkingen signaleren en is nog geen verplichte CI-gate.

Bij de afronding van US-03A zijn alle 54 backendtests geslaagd. Hiervan zijn 22 tests specifiek gericht op API-sleutelgeneratie, hashing, prefixbepaling en DTO-beveiliging. De resultaten en aanvullende securitycontroles zijn vastgelegd in [docs/API_KEYS.md](docs/API_KEYS.md).

US-46A voegt tests toe voor het databasemodel, de EF Core-baseline en upgrades van bestaande databases.

US-03B voegt 22 tests toe voor de centrale API-sleutelvalidator, waarvan 14 unit- en contracttests en 8 SQL-integratietests.

#### SQL-integratietests uitvoeren

De migratie- en API-sleutelvalidatietests gebruiken echte SQL Server-data. Hiervoor is een bereikbare SQL Server-testinstantie nodig.

Start bijvoorbeeld de lokale SQL Server-container:

```bash
docker compose up -d --wait sqlserver
```

Stel vervolgens de omgevingsvariabele `SOC_SQL_TEST_CONNECTION` in. Onderstaande voorbeelden gebruiken de standaard lokale Docker-configuratie.

PowerShell:

```powershell
$env:SOC_SQL_TEST_CONNECTION = "Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True"
```

Bash / macOS:

```bash
export SOC_SQL_TEST_CONNECTION="Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True"
```

Gebruik uitsluitend een lokale of daarvoor bestemde testinstantie. Het SQL-account moet tijdelijke testdatabases kunnen aanmaken en verwijderen.

De integratietests maken afzonderlijke databases aan en verwijderen deze na afloop:

- `SocMigrationTest_...` voor de migratietests.
- `SocApiKeyTest_...` voor API-sleutelvalidatie.

De testdatabases gebruiken niet de normale ontwikkel-database van de applicatie.

Voer de volledige testsuite uit:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

Alleen de migratietests:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~PlatformDomainMigrationTests"
```

Alleen de API-sleutelvalidatietests:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~ApiKeyValidatorTests"
```

Zonder `SOC_SQL_TEST_CONNECTION` worden de SQL-integratietests overgeslagen. Een geslaagde testsuite met overgeslagen SQL-tests is daarom geen volledige verificatie van databaseafhankelijke functionaliteit.

De fixtures van US-03B worden rechtstreeks via `SocDbContext` opgeslagen. Hiervoor hoeft de beheer-API van US-03A niet te draaien.

#### Testresultaten US-03B

Lokale verificatie op 7 december 2026, inclusief SQL Server-integratietests:

| Onderdeel                      | Resultaat      |
| ------------------------------ | -------------- |
| Backendbuild                   | Geslaagd       |
| US-03B unit- en contracttests  | 14/14 geslaagd |
| US-03B SQL-integratietests     | 8/8 geslaagd   |
| Totaal nieuwe US-03B-tests     | 22/22 geslaagd |
| Volledige backendtestsuite     | 81/81 geslaagd |
| Mislukte backendtests          | 0              |
| Overgeslagen backendtests      | 0              |
| Initialisatie nieuwe database  | Geslaagd       |
| API-healthcheck                | Geslaagd       |
| Sprint 1- en US-03A-smoketests | Geslaagd       |

De bestaande dependency- en nullabilitywaarschuwingen blijven projectbrede aandachtspunten. De volledige backendtestsuite is geslaagd zonder mislukte of overgeslagen tests.

Zie [docs/API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md) voor de teststrategie en validatiescenario's.

### 7.2 Frontend

```bash
cd frontend
npm ci
npm run build
npm run format:check
npm test
cd ..
```

De build voert TypeScript-controle en Vite-build uit. Voor opmaak is Prettier geconfigureerd; er bestaat momenteel geen npm-script voor linting. Gebruik `npm run format` alleen voor bewuste opmaakwijzigingen en controleer de diff.

De frontend-unittests staan in `frontend/tests/` als `*.test.ts`-bestanden en testen pure functies, zoals filter- en sorteerlogica, rechtstreeks op de productiecode. `npm test` draait ze met de ingebouwde testrunner van Node.js, zonder extra dependencies. Hiervoor is Node.js 24 nodig (zie `frontend/.nvmrc`), omdat Node vanaf 22.18 TypeScript zelf kan lezen. `frontend/tests/resolve-ts.mjs` zorgt ervoor dat imports zonder `.ts`-extensie net als in Vite worden gevonden. Met `npm test -- --test-name-pattern="sorts"` draai je alleen tests waarvan de naam het opgegeven woord bevat. De frontendtests draaien nog niet in CI.

### 7.3 Integratie- en smoketest

Met een draaiende Docker-demo:

```bash
docker compose --profile test run --rm smoke
```

Met een draaiende native backend:

```bash
node tests/smoke.mjs
```

De [smoketest](tests/smoke.mjs) controleert onder andere login/logout, gebruikersbeheer, klantenbeheer, geweigerde toegang, klantgebonden werkruimtes, CSRF, audit en de afwezigheid van nog niet opgeleverde operationele endpoints.

De US-03A-uitbreiding controleert daarnaast API-sleutelbeheer: sleutelgeneratie, eenmalige sleutelweergave, beheerdersautorisatie, klant- en scopevalidatie, metadata, herhaalde en gelijktijdige intrekking en auditlogging zonder sleutelgeheimen.

Zie [docs/API_KEYS.md](docs/API_KEYS.md) voor de aanvullende SQL- en securityverificatie.

De centrale validator van US-03B wordt afzonderlijk getest met unit- en SQL-integratietests. Er is hiervoor bewust geen tijdelijk API-endpoint toegevoegd. De volledige externe ingestketen wordt later getest binnen US-01.

De bestaande smoketest blijft relevant als regressiecontrole voor US-03B, zodat wijzigingen aan de gedeelde securityhelper of applicatieconfiguratie bestaande functionaliteit niet onbedoeld beïnvloeden.

De test maakt fictieve records aan; voer hem uit op een eigen demo- of testdatabase. Activeer geen 2FA op de generieke smoke-testaccounts.

### 7.4 GitHub Actions

De [CI-workflow](.github/workflows/docker.yml) draait bij pull requests; de push-triggers controleren `main` en `develop`.

De workflow bevat twee jobs:

| Job                                       | Controles                                                                                            |
| ----------------------------------------- | ---------------------------------------------------------------------------------------------------- |
| Docker build and smoke test               | Backendtests, Compose-validatie, Docker-build, HTTP-readiness, EF Core-baseline en API-smoketest     |
| Native application startup and smoke test | SQL Server-integratietests, native backendbuild, frontendbuild, API-health en API-smoketest via Vite |

In de native job is SQL Server beschikbaar voordat de databaseafhankelijke tests worden uitgevoerd. De migratietests van US-46A en de validatietests van US-03B worden uitgevoerd met `SOC_SQL_TEST_CONNECTION`.

De definitieve CI-resultaten zijn per commit beschikbaar in [GitHub Actions](https://github.com/TeunHSytrius/SOC3-Project/actions).

Let bij nieuwe Sprint 2-endpoints op `tests/smoke.mjs`: deze bevat nog Sprint 1-controles die verwachten dat onder andere `alerts`, `cases` en `ingest/alerts` HTTP 404 teruggeven. Voor `keys` is deze verwachting vervangen door positieve en negatieve tests.

US-03B introduceert geen ingestendpoint. De bestaande 404-verwachting voor `ingest/alerts` blijft daarom behouden totdat US-01 deze functionaliteit realiseert.

Gebruik de smoketest van de actieve branch. Werk de relevante verwachting samen met nieuwe functionaliteit bij en voeg positieve en negatieve tests toe. Verwijder niet alle tests om CI groen te krijgen.

De native startprocedure is toegevoegd in [PR #13](https://github.com/TeunHSytrius/SOC3-Project/pull/13). SQL Server draait in een testcontainer, terwijl de backend via User Secrets en het lokale startprofiel en de frontend via Vite rechtstreeks op de Linux-runner draaien.

Installatie van een native SQL Server en de lokale IDE-/databaseclientconfiguratie op individuele laptops worden hiermee niet getest.

## 8. Problemen oplossen

Bij rode C#-referenties: open `SOC3.slnx`, controleer .NET SDK 10 en voer `dotnet restore SOC3.slnx` en `dotnet build SOC3.slnx` uit. Bij rode React/TypeScript-imports: voer `npm ci` en `npm run build` uit in `frontend` en controleer de Node- en TypeScript-instellingen van je IDE. Zie 1.5 voor de dagelijkse ontwikkelroute.

| Probleem                                    | Controle                                                                                                            |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| Repository niet toegankelijk                | Controleer GitHub-toegang en authenticatie.                                                                         |
| Docker niet bereikbaar                      | Start Docker en controleer `docker version`.                                                                        |
| SQL Server unhealthy                        | Controleer processorarchitectuur, geheugen, logs en wachtwoord van het bestaande volume.                            |
| Poort 8081 bezet                            | Stop de andere applicatie of configureer een afwijkende poort.                                                      |
| ConnectionStrings:Soc ontbreekt             | Stel User Secrets of de omgevingsvariabele `ConnectionStrings__Soc` in.                                             |
| SQL Server niet bereikbaar                  | Controleer service, host, TCP/IP, poort, database, authenticatie en certificaat.                                    |
| Frontend bereikt API niet                   | Controleer de health-URL, beide processen en het Vite API-target.                                                   |
| npm-installatie mislukt                     | Controleer Node.js 24, je werkmap en of `package-lock.json` lokaal aanwezig is. Zie de update-instructies bovenaan. |
| Database niet zichtbaar                     | Controleer in DataGrip/SSMS of je met dezelfde server en database als de backend verbonden bent.                    |
| Bestaande database heeft geen baseline      | Gebruik een nieuwe lege ontwikkel-database of volg de bestaande baselineprocedure uit `docs/INSTALLATIE.md`.        |
| SQL-integratietests worden overgeslagen     | Stel `SOC_SQL_TEST_CONNECTION` in en controleer of SQL Server draait.                                               |
| SQL-testdatabase kan niet worden aangemaakt | Controleer of het testaccount tijdelijke databases mag aanmaken en verwijderen.                                     |
| Smoketest geeft ECONNREFUSED                | Controleer of de backend draait en bereikbaar is op poort 8081.                                                     |

Docker-diagnostiek:

```bash
docker compose ps -a
docker compose logs --tail=100 app sqlserver
```

Vermeld bij een probleem je besturingssysteem, softwareversies, branch, uitgevoerd commando en de foutmelding. Deel geen wachtwoorden, sleutels of connection strings met echte geheimen. Zie [INSTALLATIE.md](docs/INSTALLATIE.md) voor de uitgebreide stappen.

## 9. Projectdocumentatie en bijdragen

### 9.1 Projectartefacten

| Artefact                                 | Locatie of werkwijze                                                                                        |
| ---------------------------------------- | ----------------------------------------------------------------------------------------------------------- |
| Product Backlog en Sprint Backlog        | [Trello](https://trello.com/b/wobeDwUi/soc3)                                                                |
| Historische planning                     | [Taiga](https://tree.taiga.io/project/djominique-soc-groep-3/kanban)                                        |
| Increment Sprint 1                       | [Geïntegreerde PR #12](https://github.com/TeunHSytrius/SOC3-Project/pull/12) en de gezamenlijke main-branch |
| Testbewijs Sprint 1                      | [CI-run PR #12](https://github.com/TeunHSytrius/SOC3-Project/actions/runs/45782022014)                      |
| Functioneel ontwerp en technisch ontwerp | Actuele groepsdocumenten; voeg de vrijgegeven versies of toegankelijke links toe                            |
| Installatiehandleiding                   | [docs/INSTALLATIE.md](docs/INSTALLATIE.md)                                                                  |
| Databasebaseline en upgrades (US-46A)    | [EF Core-baselineprocedure](docs/INSTALLATIE.md#ef-core-baseline-voor-platform-en-domain)                   |
| API-contract en sleutelbeheer (US-03A)   | [docs/API_KEYS.md](docs/API_KEYS.md)                                                                        |
| API-sleutelvalidatie (US-03B)            | [docs/API_KEY_VALIDATION.md](docs/API_KEY_VALIDATION.md)                                                    |

Het FO en TO beschrijven de afgesproken functionaliteit en technische keuzes. Koppel wijzigingen aan de relevante requirements, Trello-stories, PR's en testresultaten. Bewaar feedback en ontwerpwijzigingen bij de bijbehorende projectartefacten; deze README is geen vervanging van het FO/TO of individuele verantwoording.

---

**SOC3 — Projectgroep 3**
