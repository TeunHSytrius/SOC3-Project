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

Het commando bouwt de frontend en backend en wacht op de SQL Server-healthcheck. De demo past bij het starten eerst de EF Core-migraties toe en initialiseert daarna de gedeelde workflowtabellen en demoaccounts. Een bestaande installatie met legacy-klantschema’s doorloopt de gedocumenteerde migratie naar gedeelde tabellen. Een volume van vóór de migraties vereist eerst de [baselineprocedure](#ef-core-baseline-voor-platform-en-domain). Bij een succesvolle start staan app en sqlserver op healthy. Open [http://localhost:8081](http://localhost:8081). Log in met een groepsaccount uit de [README](../README.md) en het initiële wachtwoord `Demo2026!`.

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

De backend maakt de demo-database en de benodigde schema's automatisch aan. Download de JDBC-driver en klik Test Connection. Selecteer `platform`, `domain` en `workflow` in het schema-overzicht. Het zijn schema's binnen één database, geen afzonderlijke databases.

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

Het ontwikkelprofiel start uitsluitend op localhost:8081 en zet `Demo__Enabled=true` zodat de API eerst de EF Core-migraties toepast en daarna de gedeelde workflowopslag en demoaccounts initialiseert. De productiestandaard in appsettings.json blijft uitgeschakeld. De lokale sleutels voor Data Protection blijven in de standaard gebruikersopslag van ASP.NET Core; verwijder ze niet als je 2FA wilt behouden.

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

In DataGrip: New Data Source > Microsoft SQL Server > vul gegevens in > Download Driver indien nodig > Test Connection. Selecteer de juiste database en de schema's platform, domain en workflow in het schema-overzicht.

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
de instructies hierboven. Installeer `dotnet-ef` 10.0.16 voor de EF-commando's.

De standaard demo-opstart via Docker en het native ontwikkelprofiel passen de
migraties automatisch toe vóór het aanmaken van demogegevens en gedeelde workflowtabellen.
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

### Rolmigraties en gedeelde workflowopslag

US-48 voegt `20261231153046_OperationalAudit` toe aan de EF-migraties voor
`platform.Audit`. De gedeelde opslag past `004_OperationalAudit` toe op
`workflow.Audit` via de bestaande startupprocedure. Beide stappen voegen
nullable kolommen toe. Historische records worden ongewijzigd behouden.
Zie [operationele audit](AUDIT.md) voor de velden en het bewaarbeleid.

De upgrade vanaf `InitialPlatformAndDomain` doorloopt achtereenvolgens
`20261210104334_AddScopedRoles` en `20261211112215_ExplicitRoleAssignments`.
De eerste migratie introduceert de tussentabel. De tweede neemt geldige
toewijzingen over en verwijdert die tabel. Beide migraties blijven afzonderlijk
behouden omdat hun versies al op de gedeelde featurebranch staan. Herschrijven
of samenvoegen kan de migratiegeschiedenis laten afwijken van databases die een
van beide migratie-ID's al hebben vastgelegd; EF Core voert een reeds toegepaste
migratie niet opnieuw uit. Dat kan bestaande upgrades verstoren. Voeg latere
wijzigingen daarom als nieuwe migratie toe. Controleer de toegepaste versies
met `SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;`.

Controleer na de upgrade Identity, 2FA, een bestaande login en de
[roltoewijzingen](ROLES.md#5-meerdere-rollen-us-45). Volg buiten de demo
daarna de [overgang naar gedeelde workflowtabellen](#workflowgegevens-overzetten-naar-gedeelde-tabellen).
Behoud de oude klantschema’s voor verificatie en herstel.

### Eerste auditaccount bij een bestaande installatie

De upgrade geeft bestaande beheerders geen auditinzage. Als er al een actieve
auditbeheerder is, laat die de andere accounts via het [platformcontract](ROLES.md#5-meerdere-rollen-us-45)
beheren. Alleen als er geen actieve auditbeheerder is, voert een bevoegde
databasebeheerder de volgende stappen uit op de bedoelde database.

1. Maak een herstelbare back-up. Leg de keuze voor één bestaande actieve
   platformbeheerder vast en controleer diens gebruikers-ID, identiteit en
   werkende 2FA met een tweede bevoegde persoon. Gebruik geen demoaccount.
2. Gebruik een afgeschermde SQL-sessie met een herleidbare beheerlogin.
   Voer vanuit de projectmap in SQLCMD-modus onderstaande batch uit met de
   gecontroleerde GUID. Het script weigert een ontbrekende of ongeschikte
   gebruiker en stopt zodra er al een actieve auditbeheerder is.

```sql
DECLARE @id uniqueidentifier = 'VERVANG-DOOR-GECONTROLEERDE-GUID';
EXEC sys.sp_set_session_context @key=N'SOC.AuditUserId', @value=@id;
GO
:r backend/Soc.Data/Scripts/BootstrapAudit.sql
```

3. Controleer in `platform.Audit` de actie `Eerste auditbevoegdheid ingericht`,
   de beheerlogin en de doel-ID. Verifieer na een 2FA-login toegang tot
   `GET /api/v1/audit` voor het gekozen account en `403` voor een beheerder
   zonder auditrecht. Sluit de SQL-sessie. Het [script](../backend/Soc.Data/Scripts/BootstrapAudit.sql)
   kent uitsluitend auditinzage toe en schrijft het auditrecord in dezelfde transactie.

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
DataProtection__KeyEncryptionCertificatePath=/run/secrets/soc-data-protection.pfx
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

**SQL Server-certificaat.** Lever `ConnectionStrings__Soc` vanuit de
geheimenopslag aan met `Encrypt=True;TrustServerCertificate=False`.
Buiten de demo weigert de applicatie optionele SQL-versleuteling en
`TrustServerCertificate=True`. Maak de uitgevende certificaatautoriteit
vertrouwd op de applicatiehost en gebruik de servernaam uit het certificaat.
[Microsoft Learn over SQL-certificaatvalidatie](https://learn.microsoft.com/en-us/sql/connect/ado-net/encryption-and-certificate-validation)

**Databaseopslag vóór ingebruikname.** Schakel TDE in volgens de
SQL Server-procedure. Laat de deployment stoppen als deze controle
tegen de uiteindelijke SOC-database faalt. Gebruik de ODBC-versie van
`sqlcmd` met betrouwbare certificaatvalidatie. Lever zo nodig
`SQLCMDPASSWORD` vanuit de geheimenopslag aan het deploymentproces.

```bash
sqlcmd -S "$SOC_SQL_HOST" -d "$SOC_SQL_DATABASE" -U "$SOC_SQL_DEPLOY_USER" -N -b -i scripts/verify-database-storage.sql
```

De controle vereist de volledig versleutelde status `3`. Gebruik een
bevoegd deploymentaccount dat de TDE-status mag lezen, bij SQL Server
2022 `VIEW SERVER SECURITY STATE`. Archiveer de testuitkomst bij de
release. Voor bewijsbestanden en hun back-ups geldt een aparte
herstelcontrole op de gekozen opslag.
[Microsoft Learn over de TDE-status en rechten](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-database-encryption-keys-transact-sql)

**Data Protection-sleutels.** Buiten de demo zijn een persistente
sleutelmap en een PFX met RSA-privésleutel verplicht. Lever het wachtwoord
via `DataProtection__KeyEncryptionCertificatePassword` vanuit de
geheimenopslag. Gebruik een sleutelmap met toegang voor het
serviceaccount, met dezelfde sleutelset en hetzelfde certificaat voor
alle instanties van de deployment. Houd de opslag en back-ups
versleuteld en lever echte geheimen buiten Git aan.

Upgrade bestaande onversleutelde sleutels vóór de nieuwe app start.
Stop alle instanties die naar de map schrijven en maak een apart
beveiligde, herstelbare back-up van de sleutelmap. Gebruik dezelfde
sleutelmap, applicatienaam en certificaatconfiguratie voor het commando:

```bash
dotnet run --project backend/Soc.Api --no-launch-profile -- protect-data-protection-keys
```

Het commando versleutelt de bestaande sleutelwaarden met het
geconfigureerde certificaat en bewaart de sleutel-ID's en geldigheidsdatums.
Het kan veilig opnieuw worden uitgevoerd. Verifieer na een herstart
een bestaande 2FA-aanmelding met een testaccount. Bewaar ook het
certificaat en de privésleutel in de afgesproken herstelopslag. Als in de
sleutelmap bestanden onder een ander certificaat staan, houd dat
certificaat beschikbaar en test de rotatieprocedure vóór vervanging.
De applicatie weigert buiten de demo nog onversleutelde sleutelbestanden.
[Microsoft Learn over sleutelversleuteling](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-encryption-at-rest?view=aspnetcore-10.0)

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
beveiligde cookies. De SQL-integratietests gebruiken een SQL Server met
een certificaat dat de testhost vertrouwt. De bestaande native en Docker-smoketests oefenen
de lokale demo uit.

[ASP.NET Core achter een proxy](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0)

### Workflowgegevens overzetten naar gedeelde tabellen

De workflow gebruikt `workflow.Alerts`, `workflow.Cases` en de overige
workflowtabellen voor alle klanten. In iedere tabel identificeert de
combinatie `(TenantId, Id)` een record. Relaties naar scope, ticket en
alert omvatten de klant-ID. De API opent een context voor één bevoegde
klant, met een filter op die klant-ID. `platform.Tenants.SchemaName`
blijft beschikbaar als verwijzing naar de bron van de migratie.

Stop de API en andere schrijvers, maak een herstelbare back-up en oefen
op een kopie. Pas eerst alle `SocDbContext`-migraties voor `platform` en `domain` toe. Herstel
eventuele ongeldige legacy scopes vóór de overgang met de procedure
hieronder. Voer daarna met de bestaande databaseverbinding uit:

```bash
dotnet run --project backend/Soc.Api --no-launch-profile -- migrate-shared-tenant-storage
```

Het commando werkt de oude schema's eerst bij en kopieert vervolgens
alle workflowrecords in één transactie. Het behoudt record-ID's en
relaties, vergelijkt aantallen en registreert de voltooiing pas na een
geslaagde kopie. De legacy migratie `003_InvestigationSlaHistory` bereidt
de SLA-kolom in de bronschema's voor. Eerder opgeslagen SLA-resultaten
worden met het onderzoek gekopieerd. SQL Server geeft gekopieerde records
nieuwe `RowVersion`-waarden. Open de werkvoorraad opnieuw na de overgang.

Voer hetzelfde commando ook uit bij een database die al gedeelde tabellen
heeft, vóór je de nieuwe applicatieversie start. Stap
`002_InvestigationSlaHistory` voegt zo nodig de optionele kolom
`workflow.Investigations.HistoricalSlaResultJson` toe en registreert dit in
`workflow.__SocWorkflowMigrations`. De kopie wordt overgeslagen en bestaande
onderzoeken en SLA-resultaten blijven behouden. Een nieuwe installatie
maakt de kolom direct aan. Het commando kan veilig opnieuw worden uitgevoerd.

Een onverwachte kolom
of ongeldige klant- en scopebinding stopt de overgang. Controleer de
melding en corrigeer de bron voordat je verdergaat.

Laat de oude schema's staan tijdens verificatie. Zet bij terugval de
back-up terug en start de vorige applicatieversie in overleg met de
beheerder. Beoordeel eerst eventuele wijzigingen die zijn geschreven
nadat de nieuwe versie in gebruik is genomen. Nieuwe demo's maken
de gedeelde opslag direct aan. Een bestaande lokale demo loopt
automatisch door dezelfde migratie voordat de werkvoorraad opent.

### Oude klantschema’s voorbereiden voor de overgang

`upgrade-tenant-schemas` en `recover-tenant-investigation` zijn alleen beschikbaar vóór de overgang. Na registratie van de gedeelde opslag weigert de applicatie beide commando’s.

Maak een herstelbare back-up, stop schrijvende processen en oefen de upgrade
op een kopie. Registreer zo nodig eerst de US-46A-baseline en pas alle
`SocDbContext`-migraties toe. Upgrade daarna de bestaande klantschema’s vanuit de
hoofdmap met dezelfde databaseverbinding:

```bash
dotnet run --project backend/Soc.Api --no-launch-profile -- upgrade-tenant-schemas
```

De platformmigraties omvatten ook de US-45-rolmigratie. Zie het rollencontract voor behoud van accounts en de afzonderlijke auditbevoegdheid. [Rollen en migratie](ROLES.md#5-meerdere-rollen-us-45)

Per klantschema worden de bestaande kolommen aangepast en wordt zo nodig
`Investigations` aangemaakt. Historische onderzoekstekst uit `Cases` wordt
ook naar `Investigations` gekopieerd als de scope bij de tenant hoort en het
ticket nog geen onderzoek heeft. De aanmaaktijd van het ticket is de vroegst
bekende datum. Alleen bij een afsluitdatum én een conclusie wordt het
onderzoek als afgerond overgenomen. De bronwaarden blijven bewaard.
De wijzigingen en registratie in
`__SocTenantMigrations` zitten in één transactie per klant. Bij een fout kun je
de oorzaak oplossen en het commando opnieuw uitvoeren. Afgeronde migratiestappen worden overgeslagen. De gewijzigde workflowkolommen en deadlineconstraints van `Alerts` en `Cases` en de structuur van `Investigations` worden opnieuw gevalideerd. Afwijkingen veroorzaken een rollback.
De uitvoer meldt oude cases met een ontbrekende of ongeldige scope als `HeldForReview InvalidLegacyCaseScope`.

Controleer bij die melding eerst de tenant en corrigeer de scope op basis
van de brongegevens. Herstel vóór de overgang het onderzoek van de gemelde case:

```bash
dotnet run --project backend/Soc.Api --no-launch-profile -- recover-tenant-investigation TENANT_GUID CASE_GUID
```

Dit commando vereist een geldige scope en laat een bestaand onderzoek staan.
Gebruik bij `ImportRegistrationMismatch` het importregister en de gemelde
doel-ID’s om de afwijking te onderzoeken. De import maakt geregistreerde
records ook bij een afwijking niet opnieuw aan. Herstel de back-up als de complete
deployment moet worden teruggedraaid. De lokale demo gebruikt hetzelfde
upgradepad bij het openen van een bestaande demodatabase.

Bereid de gedeelde opslag voor voordat je de domeinimport uitvoert. Voor
de voorbereiding van de domeinimport gebruik je een lokaal JSON-bestand
met gecontroleerde koppelingen. Iedere entry bevat `customerId` (int),
`tenantId` (GUID) en `scopeId` (GUID). Geef alleen bevestigde koppelingen op.

```bash
dotnet run --project backend/Soc.Api --no-launch-profile -- plan-domain-import koppelingen.json
```

Deze voorcontrole schrijft een JSON-rapport met bron-ID’s, beoogde klant en
scope en gevonden afwijkingen. Records met ontbrekende, dubbelzinnige of
ongeldige koppelingen blijven staan voor handmatige beoordeling. Het commando
voert geen data-import uit. Bewaar echte koppelbestanden en rapporten buiten Git.

Voer na beoordeling van het rapport op dezelfde installatie uit:

```bash
dotnet run --project backend/Soc.Api --no-launch-profile -- import-domain koppelingen.json
```

De import maakt alerts, bijbehorende tickets en onderzoeken aan als de scope
en klant zijn bevestigd en de bronrelaties overeenkomen. Het register
`platform.__SocDomainWorkflowImports` koppelt de bron-ID’s aan de nieuwe
GUID’s, zodat opnieuw uitvoeren geen dubbele records aanmaakt. De oude
tabellen blijven beschikbaar. Onzekere eigenaar- en behandelaarsverwijzingen
worden met hun oude ID gerapporteerd. De nieuwe eigenaar blijft leeg.

De import houdt records met een vertrouwelijkheidsniveau hoger dan
`Public` of met conflicterende relaties in de bron. Het doelmodel kan de
oude vertrouwelijkheidsniveaus nog niet afdwingen. Notities, bewijsstukken en
bronvelden waarvoor geen gelijkwaardige doelkolom bestaat, blijven beschikbaar
in de oude tabellen voor een afzonderlijk beoordeelde omzetting.

### 2.6 Testen zonder Docker

Voer vanuit de hoofdmap de backendtests, frontendtests en frontendbuild uit. Stel voor een volledige uitvoering eerst `SOC_SQL_TEST_CONNECTION` in zoals hieronder beschreven.

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj
cd frontend
npm test
npm run build
cd ..
```

De migratietests gebruiken een aparte SQL Server-testinstantie. Stel
`SOC_SQL_TEST_CONNECTION` in met de verbinding naar die instantie en een
account dat tijdelijke databases mag aanmaken en verwijderen. De tests maken
zelf databases met een willekeurige naam die begint met `SocMigrationTest_`
en ruimen die na afloop op. GitHub Actions voert deze tests uit op de SQL
Server van de CI-run. Zonder deze variabele worden de tests die een SQL Server
nodig hebben overgeslagen.

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj --filter FullyQualifiedName~PlatformDomainMigrationTests
```

Start de backend met het ontwikkelprofiel en voer vervolgens vanuit de hoofdmap uit:

```bash
node tests/smoke.mjs
```

De smoketest gebruikt standaard http://localhost:8081 en maakt fictieve records aan. Gebruik een aparte demodatabase. Activeer geen 2FA op de generieke smoke-testaccounts. De native en Docker-demo gebruiken dezelfde EF Core-migraties voor `platform` en `domain`.
