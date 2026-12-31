# API-contract – API-sleutelbeheer

**Project:** SOC3
**User story:** US-03, inclusief US-03A en US-03B
**Versie:** 1.3
**Datum:** 14 december 2026
**Branch:** `feature/us-03-APIBeheer`
**Implementatiereferentie:** `fad0025`
**Status:** Testing

## 1. Doel

Met API-sleutelbeheer kan een systeembeheerder externe securitytools aansluiten op het SOC-platform.

Iedere API-sleutel wordt gekoppeld aan een klant, scope en securitybron. Hierdoor kan het platform vaststellen namens welke klant en binnen welke scope een securitytool gegevens mag aanleveren.

De beheerder kan:

- API-sleutels aanmaken.
- Geregistreerde sleutels bekijken.
- Sleutels zoeken en filteren.
- De status van sleutels controleren.
- Nieuwe sleutelgeheimen eenmalig bekijken en kopiëren.
- Bestaande sleutels intrekken.

US-03 omvat de volledige levenscyclus van API-sleutels en het bijbehorende validatiecontract.

De daadwerkelijke ontvangst en opslag van alerts vallen onder US-01. Operationele auditlogging en aanvullende klantisolatie vallen mede onder US-48.

## 2. Technische afspraken

| Onderdeel            | Afspraak                                 |
| -------------------- | ---------------------------------------- |
| Sleutelgeneratie     | RandomNumberGenerator                    |
| Willekeurige bytes   | 32 bytes                                 |
| Encoding             | Base64Url zonder padding                 |
| Sleutelprefix        | `soc_`                                   |
| Sleutellengte        | 47 tekens                                |
| Hashalgoritme        | SHA-256                                  |
| Hashformaat          | 64 hexadecimale hoofdletters             |
| Zichtbare prefix     | Eerste 12 tekens                         |
| Normalisatie         | Geen                                     |
| Transportbeveiliging | HTTPS buiten de lokale ontwikkelomgeving |

De volledige API-sleutel, inclusief `soc_`, wordt gehasht met UTF-8 als encoding.

Hoofdletters, kleine letters en whitespace beïnvloeden de hash. Het sleutelgeheim wordt niet genormaliseerd.

De sleutelgeneratie, hashing, formaatvalidatie en prefixbepaling zijn ondergebracht in:

`Soc.Business.Security.ApiKeys`

Zowel het sleutelbeheer als de sleutelvalidator gebruiken dezelfde technische afspraken.

## 3. Datamodel

Voor sleutelbeheer wordt de bestaande `ApiSource`-entity gebruikt in `platform.Sources`.

| Veld      | Beschrijving             |
| --------- | ------------------------ |
| Id        | Unieke bronidentificatie |
| TenantId  | Gekoppelde klant         |
| ScopeId   | Gekoppelde scope         |
| Name      | Naam van de securitytool |
| Hash      | Gehashte API-sleutel     |
| Prefix    | Herkenbare sleutelprefix |
| IsActive  | Status van de sleutel    |
| CreatedAt | Aanmaakdatum             |

De bestaande `Tenant`- en `Scope`-entiteiten worden hergebruikt.

De volgende voorwaarden gelden:

- De klant moet bestaan en actief zijn bij aanmaak.
- De scope moet bestaan.
- De scope moet bij de geselecteerde klant horen.
- Iedere ApiSource bevat één API-sleutel.
- Het volledige sleutelgeheim wordt niet permanent opgeslagen.
- Een ingetrokken sleutel blijft als inactief record aanwezig.
- Historische gegevens blijven behouden.

De bronregistratie en API-sleutel worden tegelijkertijd aangemaakt. Deze ontwerpkeuze sluit aan op het bestaande datamodel, waarin brongegevens en sleutelgegevens binnen dezelfde entity worden opgeslagen.

Er zijn voor deze implementatie geen aanvullende entiteiten, tabellen of databasekolommen geïntroduceerd.

De gezamenlijke registratie van bron en sleutel wijkt af van een interpretatie van de user story waarin de bron vooraf afzonderlijk bestaat. Deze ontwerpkeuze blijft een aandachtspunt voor de PR-review.

Sleutelrotatie met behoud van bronidentiteit en meerdere sleutels per securitybron vallen buiten de huidige implementatie.

## 4. Architectuur

### 4.1 API-laag

| Bestand                                         | Verantwoordelijkheid                           |
| ----------------------------------------------- | ---------------------------------------------- |
| `backend/Soc.Api/Controllers/KeysController.cs` | HTTP-endpoints, gebruikerscontext en responses |

De controller gebruikt de bestaande sessiegebaseerde authenticatie en geeft verzoeken door aan de businesslaag.

### 4.2 Businesslaag

| Bestand                                            | Verantwoordelijkheid                                          |
| -------------------------------------------------- | ------------------------------------------------------------- |
| `backend/Soc.Business/Services/ApiKeyService.cs`   | Aanmaak, metadata, scopes, intrekking en auditlogging         |
| `backend/Soc.Business/Services/ApiKeyValidator.cs` | Validatie van externe API-sleutels                            |
| `backend/Soc.Business/DTOs/ApiKeyDtos.cs`          | Request- en responsecontracten                                |
| `Soc.Business.Security.ApiKeys`                    | Sleutelgeneratie, hashing, formaatvalidatie en prefixbepaling |

De businesslaag controleert zelfstandig de rechten van de gebruiker en de geldigheid van klant- en scopegegevens.

### 4.3 Datalaag

De bestaande `SocDbContext` wordt gebruikt voor toegang tot:

- ApiSource.
- Tenant.
- Scope.
- Platformaudit.

Er wordt geen afzonderlijke database of DbContext geïntroduceerd voor API-sleutelbeheer.

### 4.4 Frontend

| Bestand                                               | Verantwoordelijkheid                                        |
| ----------------------------------------------------- | ----------------------------------------------------------- |
| `frontend/src/features/admin/ApiKeysPage.tsx`         | Overzicht, statistieken, filters en beheeracties            |
| `frontend/src/features/admin/ApiKeysPage.css`         | Styling van het beheerscherm                                |
| `frontend/src/features/admin/CreateApiKeyDialog.tsx`  | Formulier voor het aanmaken van sleutels                    |
| `frontend/src/features/admin/ApiKeyCreatedDialog.tsx` | Eenmalige sleutelweergave en kopieerfunctie                 |
| `frontend/src/features/admin/apiKeyStatus.ts`         | Testbare statusbepaling                                     |
| `frontend/src/services/apiKeyService.ts`              | Communicatie met de sleutelbeheer-API                       |
| `frontend/src/services/api.ts`                        | Gedeelde API-client, authenticatie, CSRF en foutafhandeling |
| `frontend/src/types/apiKey.ts`                        | TypeScript-contracten                                       |
| `frontend/src/app/navigation.ts`                      | Rolgebonden toegang tot de route                            |
| `frontend/src/app/Workspace.tsx`                      | Integratie van het beheerscherm in de applicatie            |

De frontend gebruikt de bestaande componenten en applicatiestructuur.

## 5. API-endpoints

Alle onderstaande endpoints zijn uitsluitend toegankelijk voor bevoegde beheerders.

| Methode | Endpoint                   | Functie                             | Successtatus |
| ------- | -------------------------- | ----------------------------------- | ------------ |
| POST    | `/api/v1/keys`             | Sleutel aanmaken                    | 201          |
| GET     | `/api/v1/keys`             | Sleuteloverzicht ophalen            | 200          |
| GET     | `/api/v1/keys/scopes`      | Beschikbare scopes ophalen          | 200          |
| GET     | `/api/v1/keys/{id}`        | Individuele sleutelmetadata ophalen | 200          |
| POST    | `/api/v1/keys/{id}/revoke` | Sleutel intrekken                   | 204          |

### 5.1 API-sleutel aanmaken

**POST** `/api/v1/keys`

Request:

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "scopeId": "22222222-2222-4222-8222-222222222222",
  "name": "Wazuh"
}
```

| Veld     | Type   | Verplicht | Beschrijving               |
| -------- | ------ | --------- | -------------------------- |
| tenantId | UUID   | Ja        | ID van een bestaande klant |
| scopeId  | UUID   | Ja        | ID van een bestaande scope |
| name     | String | Ja        | Naam van de securitytool   |

De naam mag maximaal 120 tekens bevatten en mag niet leeg zijn of uitsluitend uit whitespace bestaan.

Response – `201 Created`:

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Delta Logistics",
  "scopeId": "22222222-2222-4222-8222-222222222222",
  "name": "Wazuh",
  "prefix": "soc_AbCdEf12",
  "isActive": true,
  "createdAt": "2026-12-14T12:00:00Z",
  "apiKey": "[gegenereerde API-sleutel]"
}
```

De response bevat een Location-header:

```http
Location: /api/v1/keys/33333333-3333-4333-8333-333333333333
```

De volledige API-sleutel wordt uitsluitend bij succesvolle aanmaak teruggegeven.

De hash wordt niet teruggegeven.

Alle gegevens in deze voorbeelden zijn fictief.

### 5.2 Sleuteloverzicht ophalen

**GET** `/api/v1/keys`

Response – `200 OK`:

```json
[
  {
    "id": "33333333-3333-4333-8333-333333333333",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "tenantName": "Delta Logistics",
    "scopeId": "22222222-2222-4222-8222-222222222222",
    "name": "Wazuh",
    "prefix": "soc_AbCdEf12",
    "isActive": true,
    "createdAt": "2026-12-14T12:00:00Z"
  }
]
```

Het overzicht bevat zowel actieve als ingetrokken sleutels.

De sleutels worden aflopend gesorteerd op aanmaakdatum. Bij gelijke aanmaakdatums wordt aanvullend op ID gesorteerd.

Wanneer geen sleutels aanwezig zijn, wordt een lege array teruggegeven.

```json
[]
```

De volledige sleutel en hash worden niet teruggegeven.

### 5.3 Beschikbare scopes ophalen

**GET** `/api/v1/keys/scopes`

Response – `200 OK`:

```json
[
  {
    "id": "22222222-2222-4222-8222-222222222222",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "name": "Algemeen"
  }
]
```

| Veld     | Beschrijving                   |
| -------- | ------------------------------ |
| id       | Unieke scope-identificatie     |
| tenantId | Klant waartoe de scope behoort |
| name     | Naam van de scope              |

De scopes worden gesorteerd op naam en ID.

De frontend gebruikt deze gegevens om:

- Alleen scopes van de geselecteerde klant aan te bieden.
- De naam van een gekoppelde scope weer te geven.
- De geldigheid van een klant-scopekoppeling te bepalen.

Historische scopes van inactieve klanten blijven beschikbaar voor het weergeven van bestaande sleutels.

Dit endpoint verleent geen toestemming om sleutels voor inactieve klanten aan te maken. De backend controleert dit bij aanmaak afzonderlijk.

### 5.4 Individuele sleutelmetadata ophalen

**GET** `/api/v1/keys/{id}`

Voorbeeld:

```http
GET /api/v1/keys/33333333-3333-4333-8333-333333333333
```

Response – `200 OK`:

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Delta Logistics",
  "scopeId": "22222222-2222-4222-8222-222222222222",
  "name": "Wazuh",
  "prefix": "soc_AbCdEf12",
  "isActive": true,
  "createdAt": "2026-12-14T12:00:00Z"
}
```

Wanneer de sleutel niet bestaat, retourneert de API `404 Not Found`.

De volledige API-sleutel en hash worden niet teruggegeven.

### 5.5 API-sleutel intrekken

**POST** `/api/v1/keys/{id}/revoke`

Voorbeeld:

```http
POST /api/v1/keys/33333333-3333-4333-8333-333333333333/revoke
```

Response – `204 No Content`.

Er wordt geen responsebody teruggegeven.

De sleutel wordt ingetrokken door `IsActive` op `false` te zetten. Het record blijft behouden.

Bij het opnieuw ophalen van metadata is de gewijzigde status zichtbaar:

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Delta Logistics",
  "scopeId": "22222222-2222-4222-8222-222222222222",
  "name": "Wazuh",
  "prefix": "soc_AbCdEf12",
  "isActive": false,
  "createdAt": "2026-12-14T12:00:00Z"
}
```

Herhaalde intrekking retourneert eveneens `204 No Content`, zonder aanvullende intrekkingsregistratie in de auditlog.

Wanneer de sleutel niet bestaat, retourneert de API `404 Not Found`.

Binnen het bestaande sleutelbeheer kan een ingetrokken sleutel niet opnieuw worden geactiveerd.

## 6. Authenticatie en autorisatie

De sleutelbeheerendpoints gebruiken de bestaande sessiegebaseerde authenticatie.

Alleen actieve gebruikers met een geldige platformtoewijzing en de vereiste beveiligingsvoorwaarden mogen sleutels beheren. Het oude rollabel is geen autorisatiebron. Intrekking werkt ook in een bestaande sessie.

De frontend beperkt de navigatieroute `/keys` tot deze gebruikers.

De backend controleert de bevoegdheden onafhankelijk van de frontend. Verborgen navigatie is geen beveiligingsgrens.

### 6.1 CSRF-bescherming

Voor POST-requests wordt via de bestaande API-client een CSRF-token opgehaald:

```http
GET /api/v1/auth/csrf
```

Response:

```json
{
  "token": "[csrf-token]"
}
```

Het token wordt meegestuurd in de requestheader:

```http
X-CSRF-TOKEN: [csrf-token]
```

Bij requests met een JSON-body wordt ook de volgende header gebruikt:

```http
Content-Type: application/json
```

De bestaande sessie- en antiforgerycookies blijven behouden.

### 6.2 Statuscodes

| Statuscode | Betekenis                                                       |
| ---------- | --------------------------------------------------------------- |
| 200        | Metadata of scopes opgehaald                                    |
| 201        | Sleutel aangemaakt                                              |
| 204        | Sleutel ingetrokken                                             |
| 400        | Ongeldige invoer, klant-scopekoppeling of CSRF-token            |
| 401        | Geen geldige gebruikerssessie                                   |
| 403        | Onvoldoende rechten of niet voldaan aan beveiligingsvoorwaarden |
| 404        | Klant, scope of sleutel niet gevonden                           |
| 409        | Inactieve klant of toepasselijk conflict                        |
| 500        | Interne serverfout                                              |

### 6.3 Foutafhandeling

Voorbeeld van een ongeldige klant-scopekoppeling:

```json
{
  "message": "De scope behoort niet bij deze klant.",
  "traceId": "[trace-id]"
}
```

De frontend gebruikt de bestaande foutafhandeling van de applicatie.

Een HTTP 401-response wordt behandeld als een verlopen of ongeldige gebruikerssessie.

De trace-ID kan worden gebruikt bij het onderzoeken van fouten.

Fouten uit bestaande modelvalidatie kunnen een afwijkend responseformaat hebben.

## 7. Frontendfunctionaliteit

Het API-sleutelbeheer is beschikbaar via:

`/keys`

Zie [NAVIGATION.md](NAVIGATION.md) voor de rolgebonden navigatie.

### 7.1 Overzicht

Het beheerscherm toont:

- Securitytool.
- Klant.
- Scope.
- Sleutelprefix.
- Status.
- Aanmaakdatum.
- Mogelijkheid tot intrekking.

Daarnaast worden statistieken weergegeven voor het aantal geregistreerde, actieve, ingetrokken en geblokkeerde sleutels.

### 7.2 Zoeken en filteren

De beheerder kan zoeken op:

- Naam van de securitytool.
- Naam van de klant.
- Scope.
- Sleutelprefix.

Daarnaast kan worden gefilterd op klant en sleutelstatus.

De klantselectie wordt gekoppeld aan de bestaande globale klantfilter van de applicatie.

### 7.3 Sleutel aanmaken

De beheerder selecteert:

1. Een actieve klant.
2. Een scope die bij deze klant hoort.
3. De naam van de securitytool.

Na succesvolle aanmaak wordt het volledige sleutelgeheim eenmalig weergegeven.

De beheerder kan het geheim kopiëren en veilig bewaren.

Het sleutelgeheim wordt niet opgeslagen in localStorage of sessionStorage.

Na het sluiten van de eenmalige sleutelweergave wordt het geheim uit de bijbehorende frontendstate verwijderd.

Bij een onzekere uitkomst van het aanmaakverzoek wordt niet automatisch opnieuw een sleutel gegenereerd. De beheerder wordt geïnformeerd om eerst het overzicht te controleren.

### 7.4 Sleutel intrekken

Voordat een sleutel wordt ingetrokken, vraagt de applicatie om bevestiging.

Na succesvolle intrekking worden de sleutelmetadata en de bestaande workspacegegevens, waaronder auditgegevens, vernieuwd.

De API-client ondersteunt de `204 No Content`-response zonder JSON-parsing.

### 7.5 Statusbepaling

De frontend onderscheidt drie statussen.

| Status      | Voorwaarden                                                                           |
| ----------- | ------------------------------------------------------------------------------------- |
| Actief      | Sleutel actief, klant actief en geldige klant-scopekoppeling                          |
| Ingetrokken | Sleutel is inactief gemaakt                                                           |
| Geblokkeerd | Sleutel actief, maar klant ontbreekt, klant is inactief of scopekoppeling is ongeldig |

De status Ingetrokken heeft voorrang op de andere statussen.

De statusbepaling is ondergebracht in:

`frontend/src/features/admin/apiKeyStatus.ts`

De tabel, statistieken en statusfilters gebruiken dezelfde statuslogica.

Deze correctie is vastgelegd in commit `fad0025`.

De frontendstatus is gebaseerd op beschikbare metadata en vormt geen bewijs dat een aangeleverd sleutelgeheim geldig is.

De backendvalidator blijft verantwoordelijk voor daadwerkelijke sleutelvalidatie.

## 8. API-sleutelvalidatie – US-03B

De bestaande `ApiKeyValidator` controleert API-sleutels centraal.

De validator:

1. Controleert of het sleutelgeheim aanwezig is en het verwachte formaat heeft.
2. Berekent de SHA-256-hash.
3. Zoekt het bijbehorende ApiSource-record.
4. Controleert of de sleutel actief is.
5. Controleert of de klant bestaat en actief is.
6. Controleert of de gekoppelde scope bestaat.
7. Controleert of de scope bij dezelfde klant hoort.
8. Vergelijkt de berekende en opgeslagen hash exact.
9. Retourneert uitsluitend de servergeverifieerde context.

De exacte hashvergelijking gebruikt `CryptographicOperations.FixedTimeEquals`.

Hierdoor is de validatie niet uitsluitend afhankelijk van de vergelijking binnen SQL Server.

### 8.1 Validatieresultaat

| Veld     | Beschrijving               |
| -------- | -------------------------- |
| TenantId | Geverifieerde klant        |
| ScopeId  | Geverifieerde scope        |
| SourceId | Geverifieerde securitybron |

Bij een ongeldige sleutel retourneert de validator geen geldige context.

Er wordt geen sleutelgeheim of hash doorgegeven in het validatieresultaat.

De validator vertrouwt niet op onbevestigde klant-, scope- of bronidentificaties uit een extern request.

De validator raadpleegt de actuele databasegegevens bij validatie. Er wordt geen afzonderlijke sleutelcache gebruikt.

Hierdoor kan een ingetrokken sleutel of gedeactiveerde klant bij de volgende validatie worden geweigerd.

De daadwerkelijke werking binnen de volledige ingestketen moet worden geverifieerd met US-01.

## 9. Beveiligingsmaatregelen

| Onderdeel        | Maatregel                                            |
| ---------------- | ---------------------------------------------------- |
| Autorisatie      | Alleen bevoegde beheerders                           |
| Authenticatie    | Bestaande gebruikerssessie                           |
| 2FA              | Bestaande 2FA-beveiligingsvoorwaarden                |
| CSRF             | Bestaande antiforgerybescherming                     |
| Sleutelgeneratie | Cryptografisch willekeurige sleutel                  |
| Opslag           | SHA-256-hash en niet-geheime metadata                |
| Sleutelweergave  | Alleen bij succesvolle aanmaak                       |
| Klantisolatie    | Servergeverifieerde klant- en scopecontext           |
| Intrekking       | Inactief maken van ApiSource                         |
| Auditlogging     | Aanmaak en intrekking registreren                    |
| Caching          | Cache-Control bevat de no-store-directive            |
| Transport        | HTTPS buiten de lokale ontwikkelomgeving             |
| Frontendopslag   | Geen sleutelgeheim in localStorage of sessionStorage |

Sleutelgeheimen en hashes worden niet opgenomen in metadataresponses of door de sleutelbeheerimplementatie toegevoegd aan auditregistraties.

Testbewijs mag geen echte API-sleutels of persoonsgegevens bevatten.

## 10. Auditlogging

Het aanmaken en intrekken van API-sleutels wordt geregistreerd via de bestaande platformaudit.

| Veld      | Inhoud                          |
| --------- | ------------------------------- |
| Actor     | ID van de uitvoerende beheerder |
| Action    | Uitgevoerde beheeractie         |
| TenantId  | Gekoppelde klant                |
| Target    | ID van ApiSource                |
| CreatedAt | Tijdstip                        |

De volgende acties worden geregistreerd:

- `API-sleutel aangemaakt`
- `API-sleutel ingetrokken`

De sleutelwijziging en auditregistratie worden binnen dezelfde database-transactie opgeslagen.

Bij intrekking wordt uitsluitend een auditregistratie toegevoegd wanneer de sleutel daadwerkelijk van actief naar inactief verandert.

Herhaalde en gelijktijdige intrekking leiden hierdoor niet tot dubbele intrekkingsregistraties.

De volledige API-sleutel en hash worden niet opgenomen in de auditregistraties.

Het weergeven van een gebruiksvriendelijke actornaam in de algemene auditinterface valt buiten deze implementatie. De auditregistratie gebruikt een stabiele gebruikersidentificatie.

## 11. Afhankelijkheden en afbakening

| User story | Relatie met US-03                            |
| ---------- | -------------------------------------------- |
| US-03A     | Veilig aanmaken, tonen, ophalen en intrekken |
| US-03B     | Centrale sleutel- en contextvalidatie        |
| US-01      | Ontvangen van alerts via beveiligde API      |
| US-04      | Werkvoorraad en integratie van de navigatie  |
| US-45      | Rollen, autorisatie en navigatie             |
| US-46      | Datamodel en migratiebasis                   |
| US-47      | Klantdeactivering                            |
| US-48      | Operationele auditlogging en klantisolatie   |

US-03 hergebruikt de bestaande `Tenant.IsActive`-eigenschap. De volledige realisatie van US-47 is daarvoor geen voorwaarde.

De volgende onderdelen vallen buiten US-03:

- Het ingestendpoint zelf.
- Opslag en verwerking van alerts.
- Ticketworkflow.
- Volledig klantdeactiveringsbeheer.
- Sleutelrotatie met behoud van bronidentiteit.
- Meerdere sleutels per ApiSource.

Op 14 december 2026 is de featurebranch gesynchroniseerd met develop, inclusief US-04.

De integratie is vastgelegd in commit `d84b866`.

De navigatie en frontendfunctionaliteit van beide tickets zijn behouden.

## 12. Teststrategie

### 12.1 Backendtests

Relevante testbestanden zijn:

- `backend/Soc.Tests/ApiKeyTests.cs`
- `backend/Soc.Tests/ApiKeyDtoTests.cs`
- `backend/Soc.Tests/ApiKeyValidatorTests.cs`

De tests richten zich op:

- Correct sleutelformaat en sleutellengte.
- Cryptografische sleutelgeneratie.
- SHA-256-hashing.
- Reproduceerbaarheid van hashes.
- Hoofdlettergevoeligheid.
- Prefixbepaling.
- DTO-serialisatie.
- Afwezigheid van geheime gegevens in metadata.
- Geldige en ongeldige sleutels.
- Ingetrokken sleutels.
- Inactieve klanten.
- Ongeldige klant-scopekoppelingen.
- Servergeverifieerde context.

Uitvoeren vanuit de hoofdmap:

```powershell
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

De SQL-integratietests vereisen een geschikte testdatabaseverbinding via `SOC_SQL_TEST_CONNECTION`.

Gebruik hiervoor uitsluitend een ontwikkel- of testomgeving.

### 12.2 Frontendtests

Relevante testbestanden:

| Bestand                               | Onderwerp                        |
| ------------------------------------- | -------------------------------- |
| `frontend/tests/apiKeys.test.ts`      | API-service en foutafhandeling   |
| `frontend/tests/apiKeyStatus.test.ts` | Statusbepaling                   |
| `frontend/tests/navigation.test.ts`   | Rolgebonden navigatie en toegang |

De API-servicetests controleren onder andere:

- Ophalen van sleutelmetadata.
- Ophalen van individuele metadata.
- Ophalen en filteren van scopes.
- Aanmaken van sleutels.
- CSRF-headers.
- Verwerken van HTTP 204.
- Ongeldige JSON-responses.
- Onbevoegde toegang.
- Verlopen sessies.
- Ongeldige klant-scopekoppelingen.
- Afwezigheid van automatische retries bij mislukte sleutelgeneratie.

Deze servicetests gebruiken gemockte HTTP-responses. Ze vervangen geen volledige backend- of browsertests.

De statustests controleren:

- Geldige actieve sleutel.
- Scope van een andere klant.
- Ontbrekende scope.
- Inactieve klant.
- Onbekende klant.
- Voorrang van de ingetrokken status.

Uitvoeren:

```powershell
npm --prefix frontend test
npm --prefix frontend run build
```

### 12.3 API-smoketests

De bestaande smoketest is uitgebreid in:

`tests/smoke.mjs`

De tests omvatten:

- Aanmaken als beheerder.
- Metadata ophalen.
- Beschikbare scopes ophalen.
- Correcte klant-scopekoppeling.
- Historische scopes.
- Onbevoegde toegang.
- Inactieve gebruikers.
- Ontbrekende CSRF-token.
- Ongeldige klant- en scope-ID's.
- Inactieve klanten.
- Ongeldige bronnamen.
- Onbekende sleutels.
- Intrekking.
- Herhaalde en gelijktijdige intrekking.
- Auditregistraties.
- Afwezigheid van sleutelgeheimen in metadata en auditresponses.
- Cachebeveiliging.
- Regressie van bestaande functionaliteit.
- Werkvoorraadfunctionaliteit van US-04.

Uitvoeren tegen een draaiende lokale backend:

```powershell
$env:SOC_URL = "http://localhost:8081"
node tests/smoke.mjs
```

De smoketest maakt testrecords aan. Gebruik daarom geen productieomgeving.

### 12.4 SQL-verificatie

De opgeslagen sleutelmetadata kan worden gecontroleerd met:

```sql
SELECT TOP (5)
    s.Name,
    t.Name AS TenantName,
    sc.Name AS ScopeName,
    s.Prefix,
    LEN(s.Hash) AS HashLength,
    CASE
        WHEN LEN(s.Hash) = 64
            AND s.Hash COLLATE Latin1_General_100_BIN2
                NOT LIKE '%[^0-9A-F]%'
        THEN 1
        ELSE 0
    END AS ValidHashFormat,
    CASE
        WHEN sc.TenantId = s.TenantId THEN 1
        ELSE 0
    END AS ValidScope,
    s.IsActive
FROM platform.Sources AS s
LEFT JOIN platform.Tenants AS t
    ON s.TenantId = t.Id
LEFT JOIN platform.Scopes AS sc
    ON s.ScopeId = sc.Id
WHERE s.Name LIKE 'Smoke-test Wazuh %'
ORDER BY s.CreatedAt DESC;
```

Verwachte resultaten:

| Controle               | Verwacht resultaat |
| ---------------------- | ------------------ |
| HashLength             | 64                 |
| ValidHashFormat        | 1                  |
| ValidScope             | 1                  |
| Prefixlengte           | 12 tekens          |
| IsActive na intrekking | False              |

Met deze query wordt het hashformaat gecontroleerd zonder de volledige hash weer te geven.

Een afzonderlijke vergelijking met een onafhankelijk berekende SHA-256-hash is nodig om te controleren of de opgeslagen hash exact overeenkomt met de gegenereerde testsleutel.

### 12.5 Auditverificatie

```sql
SELECT TOP (20)
    a.Actor,
    a.Action,
    a.TenantId,
    a.Target,
    a.CreatedAt
FROM platform.Audit AS a
INNER JOIN platform.Sources AS s
    ON a.Target = CONVERT(NVARCHAR(36), s.Id)
WHERE s.Name LIKE 'Smoke-test Wazuh %'
ORDER BY a.CreatedAt DESC;
```

Voor een afzonderlijke verificatie moet worden gefilterd op de specifieke testbron.

Verwacht wordt:

- Eén aanmaakregistratie.
- Eén intrekkingsregistratie.
- Correcte actoridentificatie.
- Correcte klantidentificatie.
- Correcte bronidentificatie.
- Geen sleutelgeheim of hash in de auditgegevens.

## 13. Testresultaten

### 13.1 Historisch testbewijs US-03A

**Datum:** 3 december 2026
**Omgeving:** lokale ontwikkelomgeving
**Database:** SQL Server, Soc3Dev
**Testframework:** xUnit

De oorspronkelijke US-03A-verificatie bevatte de volgende resultaten:

| Onderdeel        | Tests | Geslaagd |
| ---------------- | ----: | -------: |
| Sleutelgeneratie |     3 |        3 |
| Hashing          |     7 |        7 |
| Prefixbepaling   |     9 |        9 |
| DTO-beveiliging  |     3 |        3 |
| Totaal           |    22 |       22 |

De volledige toenmalige backendtestsuite bevatte:

| Resultaat    | Aantal |
| ------------ | -----: |
| Totaal       |     54 |
| Geslaagd     |     54 |
| Gefaald      |      0 |
| Overgeslagen |      0 |

De backendbuild en toenmalige API-smoketest zijn geslaagd.

Tijdens de oorspronkelijke re-review zijn de 54 backendtests eveneens succesvol uitgevoerd.

### 13.2 Historische API- en SQL-verificatie

De oorspronkelijke US-03A-verificatie bevatte succesvolle controles op:

- Sleutelgeneratie en aanmaak.
- Ophalen van sleutelmetadata.
- Autorisatie.
- Inactieve gebruikers.
- CSRF.
- Ongeldige klant- en scopegegevens.
- Inactieve klanten.
- Intrekking.
- Herhaalde en gelijktijdige intrekking.
- Auditregistraties.
- Cachebeveiliging.
- Afwezigheid van sleutelgeheimen in metadata en gecontroleerde logs.

De databasecontroles bevestigden destijds:

- Aanwezigheid van het ApiSource-record.
- Hashlengte van 64 tekens.
- Correct hexadecimaal hashformaat.
- Correcte klant- en scopekoppeling.
- Prefixlengte van 12 tekens.
- IsActive op false na intrekking.
- Eén aanmaakregistratie.
- Eén intrekkingsregistratie.

Tijdens de oorspronkelijke securityverificatie werd de SHA-256-hash onafhankelijk berekend met Node.js en vergeleken met de opgeslagen SQL-waarde.

De vastgelegde resultaten waren:

```text
PASS: Authentication and SQL fixture.
PASS: Stored hash matches SHA-256 exactly.
PASS: Secret cannot be retrieved via metadata.
PASS: Revocation persisted in SQL Server.
PASS: No API key secret in captured backend logs.
PASS: US-03A SQL and security verification.
```

De testsleutel is na afloop ingetrokken.

Deze resultaten zijn historisch testbewijs voor US-03A. Zij gelden niet automatisch als een volledige hertest van de huidige featurebranch.

Een geforceerde transactierollback is destijds niet afzonderlijk getest.

### 13.3 Verificatie op 10 december 2026

Tijdens de realisatie van het frontendbeheer zijn de volgende resultaten vastgelegd:

| Controle                               | Resultaat          |
| -------------------------------------- | ------------------ |
| Frontendbuild                          | Geslaagd           |
| Frontendtests                          | 80 van 80 geslaagd |
| API-smoketest inclusief scope-selectie | Geslaagd           |
| Handmatige sleutelgeneratie            | Geslaagd           |
| Handmatige intrekking                  | Geslaagd           |
| Auditcontrole                          | Geslaagd           |

De backendtestsuite bevatte op dat moment:

| Resultaat    | Aantal |
| ------------ | -----: |
| Totaal       |    142 |
| Geslaagd     |    125 |
| Gefaald      |      1 |
| Overgeslagen |     16 |

De overgeslagen SQL-integratietests vereisten een ingestelde SQL-testverbinding.

De test `DirectTls12SetsHeadersAndSecureCookies` faalde. De oorzaak is nog niet definitief vastgesteld.

Ook de projectbrede formatteringscontrole rapporteerde bestaande afwijkingen.

### 13.4 Verificatie na integratie met US-04

**Datum:** 14 december 2026
**Mergecommit:** `d84b866`

| Controle                                              | Resultaat                      |
| ----------------------------------------------------- | ------------------------------ |
| Mergeconflicten                                       | Opgelost                       |
| Frontend productiebuild                               | Geslaagd                       |
| Frontendtests                                         | 61 van 61 geslaagd             |
| Backendbuild                                          | Geslaagd met 37 waarschuwingen |
| Smoketest syntaxcontrole                              | Geslaagd                       |
| Behoud van US-03-smoketests                           | Gecontroleerd                  |
| Behoud van US-04-smoketests                           | Gecontroleerd                  |
| Formatteringscontrole samengevoegde frontendbestanden | Geslaagd                       |
| Git diff-controle                                     | Geslaagd                       |

US-04 vervangt oude demo-alertfunctionaliteit en bijbehorende tests door werkvoorraadfunctionaliteit.

Hierdoor is het aantal frontendtests gewijzigd van 80 naar 61.

De volledige API-smoketest is na deze merge nog niet opnieuw uitgevoerd.

### 13.5 Verificatie statuscorrectie

**Datum:** 14 december 2026
**Commit:** `fad0025`

| Controle                                   | Resultaat          |
| ------------------------------------------ | ------------------ |
| Frontend productiebuild                    | Geslaagd           |
| Frontendtests                              | 67 van 67 geslaagd |
| API-sleutelbeheer servicetests             | 13 van 13 geslaagd |
| Nieuwe statustests                         | 6 van 6 geslaagd   |
| Gefaalde frontendtests                     | 0                  |
| Overgeslagen frontendtests                 | 0                  |
| Formatteringscontrole gewijzigde bestanden | Geslaagd           |
| Git diff-controle                          | Geslaagd           |

De statuscorrectie zorgt ervoor dat een sleutel met een ontbrekende of ongeldige scope niet ten onrechte als actief wordt weergegeven.

De bestaande frontendtests zijn na deze correctie opnieuw succesvol uitgevoerd.

### 13.6 Openstaande verificatie

De volgende onderdelen moeten nog worden gecontroleerd voor de definitieve oplevering van US-03:

- Volledige API-smoketest op de samengevoegde versie.
- Actuele backendtests.
- Actuele SQL-integratietests.
- Volledige browserverificatie van de eenmalige sleutelweergave.
- Hercontrole van sleutelopslag.
- Volledige ingestverificatie met US-01.
- Relevante operationele audit- en isolatiecontroles met US-48.
- Definitieve CI-controles.

De eerder geconstateerde TLS-testfout, kwetsbare dependencies, nullabilitywaarschuwingen en projectbrede formatteringsafwijkingen blijven aandachtspunten.

## 14. Acceptatiecriteria

De acceptatiecriteria worden gevolgd zoals vastgelegd op de Trello-kaart van US-03.

| ID         | Acceptatiecriterium                                                                               | Huidige beoordeling                                                  |
| ---------- | ------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------- |
| US-03-AC01 | Bevoegde beheerder kan een sleutel aanmaken voor een geldige klant, scope en bron                 | Geïmplementeerd; definitieve acceptatiecontrole open                 |
| US-03-AC02 | Volledige sleutel alleen bij aanmaak zichtbaar; uitsluitend hash en metadata opgeslagen           | Geïmplementeerd; actuele volledige verificatie open                  |
| US-03-AC03 | Ongeldige, ontbrekende of ingetrokken sleutel, inactieve klant of ongeldige scope wordt geweigerd | Validator geïmplementeerd; ingestverificatie open                    |
| US-03-AC04 | Uitsluitend servergeverifieerde klant-, scope- en broncontext wordt doorgegeven                   | Validator geïmplementeerd; ingestverificatie open                    |
| US-03-AC05 | Alleen bevoegde beheerders mogen sleutels beheren; aanmaak en intrekking worden geaudit           | Eerder getest en afgevinkt op Trello; regressiecontrole blijft nodig |

### 14.1 Acceptatietests

| Test-ID   | Criterium | Verificatie                                                 | Status op Trello |
| --------- | --------- | ----------------------------------------------------------- | ---------------- |
| US-03-T01 | AC01      | Aanmaken via beheerscherm, metadata en juiste SQL-koppeling | Open             |
| US-03-T02 | AC02      | Eenmalige weergave, herladen, lijst/detail en hashopslag    | Open             |
| US-03-T03 | AC03      | Geldige ingest en weigering van negatieve sleutelvarianten  | Open             |
| US-03-T04 | AC04      | Verkeerde klant/scope en vervalste ingestcontext            | Open             |
| US-03-T05 | AC05      | Onbevoegd beheer geweigerd; bevoegde acties geaudit         | Afgevinkt        |

Per acceptatietest wordt vastgelegd:

- Test-ID.
- Testbestand, testnaam of handmatige stappen.
- Commit of pull request.
- Testomgeving.
- Datum.
- Verwacht resultaat.
- Werkelijk resultaat.
- Geslaagd, gefaald of geblokkeerd.
- Verwijzing naar het testbewijs.

Een acceptatietest wordt uitsluitend afgevinkt wanneer alle vereiste varianten aantoonbaar zijn gecontroleerd.

Het actuele testbewijs wordt toegevoegd aan de Trello-kaart.

## 15. Definition of Done

### Implementatie

- [x] Bestaande ApiSource, Tenant en Scope hergebruikt.
- [x] Sleutelgeneratie en hashing geïmplementeerd.
- [x] Eenmalige sleutelresponse geïmplementeerd.
- [x] Centrale sleutelvalidator geïmplementeerd.
- [x] Ophalen van sleutelmetadata geïmplementeerd.
- [x] Ophalen van beschikbare scopes geïmplementeerd.
- [x] Frontendbeheer gerealiseerd.
- [x] Intrekking gerealiseerd.
- [x] Platformaudit aangesloten.
- [x] Rolgebonden navigatie aangesloten.
- [x] Statuscorrectie gerealiseerd.
- [x] Integratie met US-04 verwerkt.

### Verificatie en oplevering

- [x] Frontendbuild geslaagd.
- [x] Frontendtests geslaagd.
- [x] Backendbuild na integratie met US-04 geslaagd.
- [x] Relevante statustests geslaagd.
- [x] API-contract en bestaande testresultaten beschreven.
- [ ] Alle actuele acceptatietests aantoonbaar geslaagd.
- [ ] Actuele backend- en SQL-integratietests geslaagd.
- [ ] Volledige API-smoketest na integratie geslaagd.
- [ ] Klantisolatie en ingestketen volledig geverifieerd.
- [ ] Relevante beveiligingsrisico's gecontroleerd.
- [ ] Geen blokkerende bugs.
- [ ] CI-controles geslaagd op de definitieve PR.
- [ ] Testbewijs en PR-link toegevoegd aan Trello.
- [ ] Pull request gereviewd en goedgekeurd.
- [ ] Pull request gemerged naar develop.

De technische implementatie van het sleutelbeheer is gerealiseerd.

US-03 blijft in Testing totdat de vereiste verificatie is voltooid. De formele afronding vindt plaats na succesvolle review, CI en merge.

## Referenties

- [US-03 – API-sleutels beheren](https://trello.com/c/VLEFdDFz)
- [US-03A – API-sleutels veilig aanmaken, tonen en intrekken](https://trello.com/c/wBumwV9T)
- [US-03B – API-sleutels en klant-/scopecontext centraal valideren](https://trello.com/c/55JcXer6)
- [US-01 – Alerts ontvangen via beveiligde API](https://trello.com/c/yqg143CE)
- [US-48 – Audit en klantisolatie](https://trello.com/c/oDklQQlg)
- [Rolgebonden navigatie](NAVIGATION.md)
- [Rollen en autorisatie](ROLES.md)
- [Werkvoorraad](WORKQUEUE.md)
- Technisch ontwerp SOC.
