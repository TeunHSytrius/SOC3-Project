# Installatie en probleemoplossing

[Terug naar README](../README.md)

## 0. Lokale installatie om te programmeren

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

Controleer bij problemen `dotnet --list-sdks`, `node --version` en `npm --version` in de IDE-terminal. Herhaal restore/install wanneer dependencies wijzigen. Gebruik `npm ci` om de vastgelegde dependencyversies te installeren. De databaseverbinding en het daadwerkelijk opstarten zijn aparte stappen hieronder. Gebruik Node 24 zoals vastgelegd in `frontend/.nvmrc`; wijzig de lockfile alleen bij bewuste dependencywijzigingen en commit deze samen met `package.json`.

## 1. Installatie — Windows, macOS en Linux

### 1.1 Wat heb je nodig?

- Toegang tot de private GitHub-repository SOC3-Project.
- [Git](https://git-scm.com/downloads) en [Docker Desktop](https://www.docker.com/products/docker-desktop/) op Windows/macOS. Op Linux kan ook Docker Engine met de Compose v2-plugin.
- Internet om de images en dependencies op te halen.
- Bij voorkeur 16 GB RAM, met circa 6–8 GB beschikbaar voor Docker, en voldoende vrije schijfruimte (richtwaarde 15 GB).
- Voor de gewone demo hoef je geen Node.js, .NET SDK, SQL Server of DataGrip apart te installeren.

| Laptop | Route |
| --- | --- |
| Windows Intel/AMD | Docker Desktop met WSL 2 en Linux-containers |
| Mac Intel | Docker Desktop voor Intel |
| Mac Apple Silicon (M1 en nieuwer) | Docker Desktop voor Apple Silicon, amd64-emulatie voor SQL Server |
| Windows ARM/Snapdragon of Linux ARM | Probeer amd64-emulatie; gebruik anders de externe SQL-route hieronder |
| Linux Intel/AMD | Docker Engine + Compose v2 of Docker Desktop |

Windows: schakel hardwarevirtualisatie in indien nodig, gebruik WSL 2 en start Docker Desktop. Controleer met `wsl --status` in PowerShell. Gebruik Linux-containers, geen Windows-containers. Op Mac: installeer de juiste Docker Desktop-versie; op Apple Silicon kan Rosetta-emulatie helpen als de optie beschikbaar is. Microsoft ondersteunt SQL Server Linux-containers officieel uitsluitend op x86-64; Rosetta/QEMU/Prism-emulatie is niet ondersteund. Zie [Microsoft-documentatie](https://learn.microsoft.com/en-us/sql/linux/containers/deploy?view=sql-server-ver16). Er is daarom geen garantie dat SQL Server lokaal op iedere ARM-laptop draait.

### 1.2 Eerste keer starten

Open Docker Desktop en wacht tot de engine actief is. Open PowerShell, Terminal of een Linux-shell:

```bash
git --version
docker version
docker compose version
git clone https://github.com/TeunHSytrius/SOC3-Project.git
cd SOC3-Project
docker compose up --build --wait --wait-timeout 360
```

Gebruik bij een bestaande kopie vanuit de hoofdmap:

```bash
git status
git switch develop
git pull --ff-only origin develop
docker compose up --build --wait --wait-timeout 360
```

Het commando bouwt de frontend en backend en wacht op de SQL Server-healthcheck. De demo past bij het starten eerst de EF Core-migraties toe en initialiseert daarna de klantschema’s en demoaccounts. Een volume van vóór de migraties vereist eerst de [baselineprocedure](#ef-core-baseline-voor-platform-en-domain). Bij een succesvolle start staan app en sqlserver op healthy. Open [http://localhost:8081](http://localhost:8081). Log in met een groepsaccount uit de [README](../README.md) en het initiële wachtwoord `Demo2026!`.

```bash
docker compose ps
```

Healthcheck in de browser: [http://localhost:8081/api/v1/health](http://localhost:8081/api/v1/health). Verwacht `{"status":"ok"}`. In Windows PowerShell kan ook `curl.exe http://localhost:8081/api/v1/health`; in macOS/Linux `curl -fsS http://localhost:8081/api/v1/health`.

### 1.3 Problemen oplossen

Voer eerst vanuit de hoofdmap uit (op alle platforms):

```bash
docker compose ps -a
docker compose logs --tail=100 app sqlserver
```

Als de build faalt: `docker compose --progress plain build`. Deel de foutmelding vanaf de eerste echte error, plus je besturingssysteem en processor. Deel geen wachtwoorden of API-sleutels.

| Probleem | Wat te doen |
| --- | --- |
| git clone geeft 403/404 | Controleer of je toegang tot de private repo hebt en of Git is ingelogd. |
| Docker daemon niet bereikbaar | Start Docker Desktop en controleer docker version. |
| compose onbekend | Installeer/actualiseer Compose v2; gebruik docker compose met spatie. |
| Windows-containerimage fout | Schakel naar Linux-containers. |
| Exited 137 / out of memory | Geef Docker meer geheugen of sluit zware programma's. |
| SQL Server unhealthy | Controleer sqlserver-logs, processor, geheugen en wachtwoord van het bestaande volume. |
| Exec format error / emulatiecrash | Controleer ARM-emulatie; gebruik de externe SQL-route indien nodig. |
| Port already allocated | Wijzig alleen de conflicterende hostpoort in .env (zie 1.4). |
| npm- of C#-buildfout | Deel de buildlog; dit is mogelijk een code-/dependencyprobleem en niet je laptop. |
| Init mislukt / onvolledige demo | Deel de app-logs. Wis geen database om de fout te verbergen. |
| Website niet bereikbaar | Wacht op healthy, controleer de gekozen poort en gebruik localhost. |
| Smoketest health: HTTP 400 | De interne Compose-hostnaam app moet in AllowedHosts staan. Dit is ingesteld in compose.yaml; haal de nieuwste versie op en bouw opnieuw. |

Normaal stoppen: `docker compose down`. Het databasevolume en de 2FA-sleutels blijven behouden. Gebruik **geen** `docker compose down -v`: daarmee verwijder je de opgeslagen data.

### 1.4 Andere poorten gebruiken (alleen bij conflict)

Maak in de hoofdmap een bestand .env op basis van .env.example. Bijvoorbeeld:

```dotenv
SOC_APP_PORT=8082
SOC_SQL_PORT=14334
```

Start opnieuw met `docker compose up --build --wait --wait-timeout 360`. Open dan http://localhost:8082 en gebruik DataGrip-poort 14334. Pas ook het Vite API-target en eventuele handmatige API-verzoeken aan als je een andere app-poort gebruikt. De interne containerpoorten blijven 8080 en 1433. Wijzig SOC_SQL_PASSWORD niet bij een bestaand SQL-volume zonder het SQL-wachtwoord zelf te wijzigen.

### 1.5 Alternatief wanneer SQL Server niet lokaal draait

Gebruik bij voorkeur een groepslaptop met Intel/AMD waarop Docker werkt, of een beschikbare x86-64-VM. Er zijn twee mogelijkheden:

**A. Alleen de demo bekijken:** draai de volledige applicatie op die machine en gebruik de browser daar, een schermdeling of een beveiligde SSH-tunnel (alleen als een SSH-server en toegang al zijn geregeld):

```bash
ssh -N -L 8081:127.0.0.1:8081 gebruiker@adres-van-demo-host
```

Open op je eigen laptop http://localhost:8081. Deel de demo niet via een publiek geopende HTTP-poort.

**B. Zelf de app lokaal draaien met externe SQL Server:** de repository bevat compose.external.yaml. Regel eerst met de groep een bereikbare SQL Server 2022 op x86-64, een eigen lege demodatabase en een account met rechten om daarin tabellen/schema's aan te maken. Gebruik nooit de productiedatabase of een database die een andere onafhankelijke demo gebruikt. Configureer in je lokale .env de echte connectiestring, bijvoorbeeld (vervang alle voorbeeldwaarden):

```dotenv
SOC_EXTERNAL_SQL_CONNECTION=Server=sql-demo.example,1433;Database=Soc3DevHamza;User Id=socdev;Password=VUL_EIGEN_WACHTWOORD_IN;Encrypt=True;TrustServerCertificate=False
```

Gebruik een geldig vertrouwd SQL-certificaat. Bij een beveiligde tunnel naar een lokale poort kan de servernaam host.docker.internal zijn; stem de TLS-configuratie af met de beheerder. Start vervolgens:

```bash
docker compose stop app
docker compose -f compose.external.yaml up --build --wait --wait-timeout 360
```

Hierbij wordt alleen de app lokaal gebouwd (native architectuur); er start geen lokale SQL Server-container. De backend initialiseert de eigen demodatabase. Stop met `docker compose -f compose.external.yaml down`. Er is geen externe host voor jullie ingericht: deze route vereist een beschikbare SQL Server of VM. Geen SQLite-fallback; de SQL Server-architectuur blijft behouden.

### 1.6 DataGrip (optioneel)

| Instelling | Standaardwaarde |
| --- | --- |
| Type | Microsoft SQL Server |
| Host | 127.0.0.1 |
| Port | 14333 (of SOC_SQL_PORT) |
| User | sa |
| Password | SocDemo!2026Local (of bestaande SOC_SQL_PASSWORD) |
| Database | Soc3Demo |
| Encrypt | true |
| Trust server certificate | true, uitsluitend voor lokale demo |

De backend maakt de demo-database en de benodigde schema's automatisch aan. Download de JDBC-driver en klik Test Connection. Selecteer `platform`, `domain` en de bestaande `tenant_...`-schema's in het schema-overzicht. Het zijn schema's binnen één database, geen afzonderlijke databases.

```sql
SELECT Id, Name, SchemaName, IsActive, ResponseMinutes
FROM platform.Tenants;
```

### 1.7 Test zonder Node.js op je laptop

```bash
docker compose --profile test run --rm smoke
```

Deze test gebruikt de Node-container en maakt fictieve testrecords aan. Gebruik de standaard generieke testaccounts; activeer daarop geen 2FA. GitHub Actions bevat daarnaast een automatische Docker-build en smoketest op een schone x86-64-runner. Controleer [Actions](https://github.com/TeunHSytrius/SOC3-Project/actions) voor het werkelijke resultaat; een workflowbestand betekent niet dat de build is geslaagd.


## 2. Ontwikkelen zonder Docker

De backend en frontend kunnen rechtstreeks op je laptop draaien. Je hebt dan wel een bereikbare Microsoft SQL Server nodig. Docker is niet vereist voor de applicatie en er is geen SQLite-fallback.

### 2.1 Benodigdheden

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [Node.js](https://nodejs.org/) 24 LTS (aanbevolen).
- [Git](https://git-scm.com/downloads).
- Microsoft SQL Server 2022 Developer voor lokale ontwikkeling, of een bestaande bereikbare SQL Server.
- Optioneel: [DataGrip](https://www.jetbrains.com/datagrip/) of [SQL Server Management Studio (SSMS)](https://learn.microsoft.com/en-us/ssms/install/install).

Windows x64: installeer SQL Server Developer, activeer indien nodig TCP/IP en configureer de gekozen authenticatie. Linux x64: gebruik een ondersteunde Linux-distributie voor SQL Server. macOS en ARM: de .NET- en Node-applicatie kunnen lokaal draaien, maar SQL Server 2022 heeft geen native macOS/ARM-serverversie. Gebruik een bereikbare SQL Server op een ondersteunde x64-host, bijvoorbeeld een eigen database op een afgesproken groepsserver. SSMS is een Windows-client; DataGrip kan op macOS, Windows en Linux worden gebruikt. DataGrip en SSMS installeren op zichzelf geen databaseserver.

### 2.2 Database instellen

Maak op de gekozen SQL Server een eigen lege ontwikkel-database aan, bijvoorbeeld `Soc3DevTeun`, en regel een account met voldoende rechten voor schema- en tabelinitialisatie in uitsluitend die database. Gebruik geen productiegegevens of gezamenlijke database zonder overleg. Controleer host, poort (vaak 1433), authenticatie en certificaat.

Voer vanuit de hoofdmap één van de onderstaande opdrachten uit. Vervang alle voorbeeldwaarden; bewaar geen echt wachtwoord in de repository.

**SQL-authenticatie, lokale testserver:**

```bash
dotnet user-secrets set "ConnectionStrings:Soc" "Server=127.0.0.1,1433;Database=Soc3DevTeun;User Id=socdev;Password=VUL_EIGEN_WACHTWOORD_IN;Encrypt=True;TrustServerCertificate=True" --project backend/Soc.Api/Soc.Api.csproj
```

**Windows-authenticatie, lokale SQL Server (alleen wanneer je Windows-account toegang heeft):**

```powershell
dotnet user-secrets set "ConnectionStrings:Soc" "Server=localhost;Database=Soc3DevTeun;Integrated Security=True;Encrypt=True;TrustServerCertificate=True" --project backend/Soc.Api/Soc.Api.csproj
```

Bij een externe SQL Server gebruik je de werkelijke host en poort en een geldig vertrouwd certificaat: `Encrypt=True;TrustServerCertificate=False`. Gebruik een beveiligd netwerk of VPN en open de SQL-poort niet publiek. User Secrets worden per gebruiker buiten Git opgeslagen; ze zijn bedoeld voor ontwikkeling en niet versleuteld. Deel de uitvoer van `dotnet user-secrets list` niet.

Je kunt ook de omgevingsvariabele `ConnectionStrings__Soc` gebruiken. De naam van de connection string blijft in alle omgevingen gelijk.

### 2.3 Backend starten

Open terminal 1 vanuit de hoofdmap:

```bash
dotnet restore SOC3.slnx
dotnet run --project backend/Soc.Api/Soc.Api.csproj --launch-profile "Local Development"
```

Het ontwikkelprofiel start uitsluitend op localhost:8081 en zet `Demo__Enabled=true` zodat de API eerst de EF Core-migraties toepast en daarna de klantschema’s en demoaccounts initialiseert. De productiestandaard in appsettings.json blijft uitgeschakeld. De lokale sleutels voor Data Protection blijven in de standaard gebruikersopslag van ASP.NET Core; verwijder ze niet als je 2FA wilt behouden.

Controleer [http://localhost:8081/api/v1/health](http://localhost:8081/api/v1/health): verwacht HTTP 200 met status ok. Als de database niet bereikbaar is, controleer eerst de SQL Server-service, TCP/IP, poort, account, database en certificaat.

### 2.4 Frontend starten

Open terminal 2 vanuit de hoofdmap:

```bash
cd frontend
npm ci
npm run dev
```

Open [http://localhost:5173](http://localhost:5173). Vite proxyt /api naar http://127.0.0.1:8081. Bij een afwijkende API-poort wijzig je de lokale `VITE_API_TARGET` in frontend/.env.local. Houd backend en frontend gelijktijdig actief. Gebruik de lokale demoaccounts uit de README.

Stop beide processen met Ctrl+C. De SQL Server-data blijft behouden.

### 2.5 Database bekijken in DataGrip of SSMS

Maak een Microsoft SQL Server-verbinding met dezelfde server, poort, database en authenticatie als je backend:

| Instelling | Native SQL Server | Docker SQL Server |
| --- | --- | --- |
| Host | localhost of afgesproken SQL-host | 127.0.0.1 |
| Poort | doorgaans 1433; controleer werkelijke poort | 14333, tenzij aangepast |
| Database | eigen gekozen database, bijv. Soc3DevTeun | Soc3Demo |
| Authenticatie | eigen SQL-account of Windows-authenticatie | sa |
| Encrypt | true | true |
| Trust server certificate | uitsluitend true bij bewust gekozen lokale demo | true voor lokale demo |

In DataGrip: New Data Source > Microsoft SQL Server > vul gegevens in > Download Driver indien nodig > Test Connection. Selecteer de juiste database en de schema's platform, domain en tenant_... in het schema-overzicht.

In SSMS: Connect > Database Engine > servernaam (bij een afwijkende poort: host,poort) > authenticatie > Connect. Open Databases > gekozen database > Tables. SSMS is alleen voor Windows.

Controleer de database bijvoorbeeld met:

```sql
SELECT DB_NAME() AS CurrentDatabase;

SELECT TABLE_SCHEMA, TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_SCHEMA, TABLE_NAME;

SELECT Id, Name, SchemaName, IsActive
FROM platform.Tenants;
```

De huidige beheerfunctionaliteit gebruikt platform-tabellen. De oorspronkelijke domeinentiteiten zijn toegevoegd in domain; de operationele alertschermen bevatten nog voorbeeldgegevens. Zie de README voor de actuele Sprint 1-scope.

### EF Core-baseline voor platform en domain

Gebruik een eigen SQL Server-database en stel `ConnectionStrings:Soc` in volgens
de instructies hierboven. Installeer `dotnet-ef` 10.0.0 voor de EF-commando's.

De standaard demo-opstart via Docker en het native ontwikkelprofiel passen de
migraties automatisch toe vóór het aanmaken van demogegevens en klantschema’s.
Voor een lege database buiten de demo-opstart voer je de migraties apart uit
vanuit de hoofdmap.

```bash
dotnet ef database update --project backend/Soc.Data --startup-project backend/Soc.Api --context SocDbContext
```

Neem voor een bestaande `EnsureCreatedAsync()`-database eerst een herstelbare
back-up. Oefen de procedure op een aparte kopie. Stop schrijvende applicaties
tijdens de wijziging. Het SQL-account moet de volledige tabeldefinities kunnen
lezen, migratiegeschiedenis kunnen schrijven en op dezelfde SQL Server een
tijdelijke referentiedatabase kunnen aanmaken en verwijderen.

```bash
dotnet run --project backend/Soc.Api --no-launch-profile -- adopt-baseline
```

Geef de verbinding mee via `ConnectionStrings__Soc` of via User Secrets in de
Development-omgeving. Voor een bestaande lokale Docker-database gebruik je
dezelfde Compose-configuratie als bij de installatie.

```bash
docker compose stop app
docker compose up -d --wait sqlserver
docker compose run --rm --build --no-deps app adopt-baseline
docker compose up --wait --wait-timeout 360
```

Het commando vergelijkt `platform` en `domain` met de gemigreerde referentie.
Bij een ouder schema met alleen `platform` worden de domeintabellen
aangemaakt. Ontbrekende historische platformkolommen worden toegevoegd.
Daarbij krijgen bestaande tenants alleen bij een ontbrekende kolom
`ResponseMinutes` de historische waarde 60. De bekende oude defaultconstraint
`DF_Tenants_ResponseMinutes` met waarde 60 wordt verwijderd zodat de
kolomdefinitie overeenkomt met de baseline. Eerder opgeslagen waarden
blijven behouden. De schema-aanpassingen en baselineregistratie vinden plaats
in één transactie. Bij verschillen volgt een fout en worden wijzigingen aan
de doeldatabase teruggedraaid. Onderzoek afwijkingen op de testkopie voordat
je opnieuw probeert. De standaard demo-opstart geeft bij een bestaand
SOC-schema zonder baseline een melding met de upgrade-instructie.

Controleer na afloop `dbo.__EFMigrationsHistory` en vergelijk de relevante
gebruikers-, klant- en domeinrecords met de controle vóór de wijziging. Voer
latere upgrades uit met `dotnet ef database update`. Gebruik voor terugval na
een afgeronde upgrade de eerder gemaakte back-up volgens de herstelprocedure
van jouw SQL Server. Een downgrade tot migratie `0` verwijdert de tabellen
van de baseline.

### TLS en proxyconfiguratie voor niet-demo-omgevingen

De Compose-bestanden en het native ontwikkelprofiel zijn bedoeld voor de
lokale demo. Deze route gebruikt HTTP op loopback en kan demoaccounts maken.
`Demo__Enabled=true` wordt alleen in `Development` geaccepteerd. Zet voor
een gedeelde testomgeving of productie `ASPNETCORE_ENVIRONMENT=Production`
en `Demo__Enabled=false`. Een niet-demo-app weigert HTTP met status 403 vóór
de API, statische bestanden en cookie-uitgifte. Laat een eventuele publieke
HTTP-naar-HTTPS-redirect door de reverse proxy afhandelen.

**TLS op Kestrel.** Configureer een HTTPS-endpoint en een vertrouwd
servercertificaat. Stel `AllowedHosts` in op de publieke hostnaam. Een
voorbeeldconfiguratie zonder geheimen is:

```dotenv
ASPNETCORE_ENVIRONMENT=Production
Demo__Enabled=false
AllowedHosts=soc.example.org
Kestrel__Endpoints__Public__Url=https://0.0.0.0:8443
Kestrel__Certificates__Default__Path=/run/secrets/soc-tls.pfx
DataProtection__KeyPath=/var/lib/soc/keys
```

Kestrel gebruikt TLS 1.2 of 1.3. Laat endpoint-specifieke protocoloverrides weg.
Maak alleen de HTTPS-poort publiek bereikbaar. Lever het wachtwoord van het
certificaat via `Kestrel__Certificates__Default__Password` vanuit de
geheimenopslag van de omgeving aan.

**TLS op een reverse proxy.** Configureer TLS 1.2 of 1.3 op de proxy. Stel
`Security__TrustedProxy` in op het IP-adres van de directe proxy zoals de
applicatie dat ziet, bijvoorbeeld `10.0.0.10`. De applicatie verwerkt één hop.
Behoud de oorspronkelijke `Host`, overschrijf `X-Forwarded-Proto` en
`X-Forwarded-For` met waarden bepaald door de proxy en verwijder door de
client aangeleverde forwarded headers. Gebruik geen
`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Maak de backend alleen
bereikbaar voor de proxy. Bij HTTP tussen proxy en backend is die hop
zichtbaar op het interne netwerk. Gebruik daar HTTPS als het verkeer over
een gedeeld of onvoldoende vertrouwd netwerk gaat. De applicatie kan de
TLS-versie aan de publieke kant van de proxy niet zelf controleren. Verifieer
TLS-instellingen en redirects daarom bij de deployment.

**Secrets en sleutels.** Lever `ConnectionStrings__Soc` vanuit de
geheimenopslag aan en gebruik voor een externe SQL Server een vertrouwd
certificaat met `Encrypt=True;TrustServerCertificate=False`. Gebruik de
demowachtwoorden uitsluitend in de lokale demo. Zet geen echte
verbindingsgegevens, wachtwoorden of sleutels in Git of CI-uitvoer.
Gebruik voor Data Protection een blijvende map met toegang voor alleen
het serviceaccount. Bij meerdere instanties moeten die instanties dezelfde
sleutelset kunnen lezen. Versleutel de sleutelopslag en de back-up op omgevingsniveau. Verlies van deze sleutels kan sessies en met Data
Protection beveiligde 2FA-gegevens onbruikbaar maken.

De niet-demo-app stuurt HSTS op HTTPS en gebruikt een Content Security Policy
voor de gebundelde React-app en de API op dezelfde origin. De CSP blokkeert
onder meer externe scripts en insluiten in een iframe. Sessiecookies en
CSRF-cookies gebruiken `Secure`, `HttpOnly` en `SameSite=Lax`.

Controleer de niet-demo-instellingen met:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter FullyQualifiedName~TransportSecurityTests
```

Deze tests gebruiken een tijdelijke Kestrel-host en een testcertificaat.
Ze controleren directe TLS 1.2, de proxy-instellingen, HTTP-afwijzing en
de headers en cookies. De bestaande native en Docker-smoketests oefenen
de lokale demo uit.

[ASP.NET Core achter een proxy](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0)

### 2.6 Testen op een lokale testomgeving

Benodigd: Git, .NET 10 SDK, Node.js 24 met npm, Docker Compose v2 en SQL
Server 2022. Installeer voor de SQL-auditcontrole ook `sqlcmd`. Gebruik alleen
fictieve demo- en testgegevens en een eigen, niet-productie testomgeving.

Gebruik voor een controle vanuit een schone checkout een aparte map. Geef bij
een nieuwe Windows-checkout `git -c core.autocrlf=false clone <bron> <testmap>`
op en kies in de testmap de te controleren branch of commit. De repository
schrijft LF-regeleinden voor de frontend voor. Controleer bij onverwachte
Prettier-meldingen de checkout met
`git ls-files --eol frontend/src frontend/tests`. Als daar `w/crlf` staat,
herhaal de controle in de schone checkout met LF.

#### Backend en SQL Server-integratietests

Start een bereikbare SQL Server. Voor de meegeleverde lokale Docker-instantie:

```powershell
docker compose up -d --wait sqlserver
$env:SOC_SQL_TEST_CONNECTION = 'Server=127.0.0.1,14333;User Id=sa;Password=SocDemo!2026Local;Encrypt=True;TrustServerCertificate=True'
dotnet restore SOC3.slnx
dotnet build SOC3.slnx --no-restore
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

Als SQL Server Express lokaal op Windows draait, kun je ook Windows-authenticatie
gebruiken. Voer de build- en testcommando's hierboven uit nadat je deze variabele
in dezelfde terminal hebt ingesteld:

```powershell
$env:SOC_SQL_TEST_CONNECTION = 'Server=lpc:.\SQLEXPRESS;Integrated Security=True;Encrypt=Optional;Connect Timeout=8'
```

De getoonde inloggegevens zijn uitsluitend de fictieve lokale Compose-
testconfiguratie. Vervang ze niet door productiegegevens. Het SQL-account moet
tijdelijke databases kunnen aanmaken en verwijderen. De tests gebruiken
geïsoleerde databases met willekeurige namen (onder andere
`SocMigrationTest_` en `SocAuditTest_`) en ruimen deze na afloop op; de
ontwikkel- of demodatabase wordt niet als SQL-testdatabase gebruikt.

Verwacht: backendbuild en tests slagen zonder mislukte of overgeslagen tests.
Zonder `SOC_SQL_TEST_CONNECTION` worden SQL Server-tests expliciet overgeslagen;
zo'n uitvoering is geen volledige verificatie van databasetests. Filter
desgewenst op één bestaande SQL-suite:

```powershell
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~PlatformDomainMigrationTests"
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~ApiKeyValidatorTests"
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~PlatformAuditIntegrationTests"
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~TenantWorkflowModelTests"
```

Als `DirectTls12SetsHeadersAndSecureCookies` lokaal faalt tijdens de
TLS-handshake, leg de fout apart vast. Herhaal de test desgewenst met
`dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter "FullyQualifiedName~DirectTls12SetsHeadersAndSecureCookies"`.
Rapporteer deze uitkomst als een mislukte backendtest.

#### Frontend en formattering

Voer vanuit de repositoryhoofdmap uit. Gebruik op Windows in PowerShell
`npm.cmd` waar hieronder `npm` staat als PowerShell het script `npm.ps1`
blokkeert.

```powershell
npm --prefix frontend ci
npm --prefix frontend run build
npm --prefix frontend test
npm --prefix frontend run format:check
```

Verwacht: TypeScript/Vite-build en alle Node.js-unittests slagen; Prettier
rapporteert geen afwijkingen in `frontend/src` en `frontend/tests`. De
formatteringscontrole wijzigt geen bestanden. Gebruik niet automatisch
`npm --prefix frontend run format` voor een repositorybrede afwijking:
beoordeel eerst de gerapporteerde bestanden en houd de wijziging binnen de
afgesproken scope.

#### API-smoke en opgeslagen platformaudit

De API-smoketest maakt fictieve records aan en vereist een draaiende demo-app
met een eigen demodatabase. Kies voor elke schone run een nieuwe lokale
Compose-projectnaam en vrije poorten. Gebruik dezelfde terminal voor de
API- en SQL-controle zodat de uitvoerings-ID gelijk blijft.

```powershell
$project = "soc44-test-$([Guid]::NewGuid().ToString('N').Substring(0, 8))"
$env:SOC_APP_PORT = '48081'
$env:SOC_SQL_PORT = '44333'
$env:SOC_SQL_PASSWORD = "SocTest!$([Guid]::NewGuid().ToString('N'))"
$env:SQLCMDPASSWORD = $env:SOC_SQL_PASSWORD
$env:SOC_AUDIT_RUN_ID = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds().ToString()
docker compose -p $project up -d --build --wait --wait-timeout 180 app
docker compose -p $project --profile test run --rm smoke
sqlcmd -S "127.0.0.1,$env:SOC_SQL_PORT" -U sa -C -b -d "Soc3Demo" -v "AuditRunId=$env:SOC_AUDIT_RUN_ID" -i ".\tests\audit.sql"
```

Voer elk commando uit nadat de vorige stap is geslaagd. Verwacht de
`PASS`-regels die staan beschreven in
[de SQL-auditinstructies in de README](../README.md#78-sql-auditcontrole-uitvoeren).
De API-smoke controleert authenticatie, beheerautorisatie, klantisolatie,
CSRF, API-sleutelbeheer en bestaande platformaudit; hij bewijst geen
operationele alertworkflow.

Stop de demo na afloop met `docker compose -p $project down`. Sluit de
testterminal om de tijdelijke omgevingsvariabelen te verwijderen.

Voor de HTTPS-browsercheck met Playwright/Chromium, het tijdelijke test-
certificaat en de productieconfiguratie: volg de bestaande job
**Verify the production build over HTTPS in Chromium** in
[`docker.yml`](../.github/workflows/docker.yml). Deze CI-check is geen
onderdeel van `npm test` en vereist een eigen geïsoleerde testdatabase.

`dotnet format SOC3.slnx --verify-no-changes` kan aanvullend lokaal worden
uitgevoerd voor C#. Het is geen afzonderlijke verplichte formatteringsjob in
de bestaande workflow.
