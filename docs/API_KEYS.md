# API-contract – API-sleutelbeheer

**Project:** SOC3
**User story:** US-03A
**Versie:** 1.2
**Datum:** 3 december 2026

## 1. Doel

Met API-sleutelbeheer kan een beheerder externe securitytools aansluiten op het SOC-platform. Iedere API-sleutel wordt gekoppeld aan een klant, scope en securitybron.

De beheerder kan sleutels aanmaken, bekijken en intrekken. De validatie van sleutels en het ontvangen van alerts vallen onder US-03B en US-01.

## 2. Technische afspraken

| Onderdeel          | Afspraak                     |
| ------------------ | ---------------------------- |
| Sleutelgeneratie   | RandomNumberGenerator        |
| Willekeurige bytes | 32 bytes                     |
| Encoding           | Base64Url zonder padding     |
| Sleutelprefix      | `soc_`                       |
| Sleutellengte      | 47 tekens                    |
| Hashalgoritme      | SHA-256                      |
| Hashformaat        | 64 hexadecimale hoofdletters |
| Zichtbare prefix   | Eerste 12 tekens             |
| Normalisatie       | Geen                         |

De volledige API-sleutel, inclusief `soc_`, wordt gehasht met UTF-8 als encoding.

De sleutelgeneratie, hashing en prefixbepaling zijn ondergebracht in de bestaande businesslaag, in `Soc.Business.Security.ApiKeys`.

Deze functionaliteit kan worden hergebruikt door US-03B, zodat beide onderdelen hetzelfde sleutel- en hashformaat hanteren.

## 3. Database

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

De bronregistratie en API-sleutel worden tegelijkertijd aangemaakt. Deze ontwerpkeuze sluit aan op het huidige datamodel, waarin brongegevens en sleutelgegevens binnen dezelfde entity worden opgeslagen.

Hierdoor zijn geen nieuwe entiteiten, tabellen of databasewijzigingen nodig.

De volgende voorwaarden gelden:

- De klant moet vooraf bestaan en actief zijn.
- De scope moet vooraf bestaan.
- De scope moet bij de geselecteerde klant horen.
- Iedere ApiSource bevat één API-sleutel.
- De volledige API-sleutel wordt niet opgeslagen.
- Een ingetrokken sleutel blijft als inactief record aanwezig.

De gezamenlijke registratie van bron en sleutel wijkt af van de letterlijke formulering van de user story over een vooraf bestaande bron. Deze ontwerpkeuze wordt meegenomen in de PR-review.

Sleutelrotatie met behoud van bronidentiteit en meerdere sleutels per securitybron vallen buiten de huidige implementatie.

## 4. Endpoints

Alle endpoints zijn uitsluitend toegankelijk voor bevoegde beheerders.

| Methode | Endpoint                   | Functie                      | Successtatus |
| ------- | -------------------------- | ---------------------------- | ------------ |
| POST    | `/api/v1/keys`             | Sleutel aanmaken             | 201          |
| GET     | `/api/v1/keys`             | Sleuteloverzicht ophalen     | 200          |
| GET     | `/api/v1/keys/{id}`        | Individuele metadata ophalen | 200          |
| POST    | `/api/v1/keys/{id}/revoke` | Sleutel intrekken            | 204          |

### 4.1 API-sleutel aanmaken

**POST** `/api/v1/keys`

Request:

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "scopeId": "22222222-2222-4222-8222-222222222222",
  "name": "Wazuh"
}
```

Requestvelden:

| Veld     | Type   | Verplicht | Beschrijving               |
| -------- | ------ | --------- | -------------------------- |
| tenantId | UUID   | Ja        | ID van een bestaande klant |
| scopeId  | UUID   | Ja        | ID van een bestaande scope |
| name     | String | Ja        | Naam van de securitybron   |

De bronnaam mag maximaal 120 tekens bevatten en mag niet leeg zijn of uitsluitend uit whitespace bestaan.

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
  "createdAt": "2026-12-02T12:00:00Z",
  "apiKey": "[gegenereerde API-sleutel]"
}
```

De response bevat een `Location`-header die verwijst naar de individuele sleutelmetadata.

```http
Location: /api/v1/keys/33333333-3333-4333-8333-333333333333
```

De volledige API-sleutel wordt uitsluitend bij deze succesvolle aanmaak teruggegeven. De beheerder moet deze op dat moment veilig bewaren.

De hash wordt niet teruggegeven.

Alle gegevens in deze voorbeelden zijn fictief.

### 4.2 Sleuteloverzicht ophalen

**GET** `/api/v1/keys`

Requestbody: niet vereist.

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
    "createdAt": "2026-12-02T12:00:00Z"
  }
]
```

Het overzicht bevat zowel actieve als ingetrokken sleutels. De sleutels worden aflopend gesorteerd op aanmaakdatum.

Wanneer er geen sleutels aanwezig zijn, wordt een lege array teruggegeven.

```json
[]
```

De volledige API-sleutel en hash worden niet teruggegeven.

### 4.3 Individuele sleutelmetadata ophalen

**GET** `/api/v1/keys/{id}`

Voorbeeld:

```http
GET /api/v1/keys/33333333-3333-4333-8333-333333333333
```

Requestbody: niet vereist.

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
  "createdAt": "2026-12-02T12:00:00Z"
}
```

De volledige API-sleutel en hash worden niet teruggegeven.

Wanneer de opgegeven sleutel niet bestaat, retourneert de API `404 Not Found`.

### 4.4 API-sleutel intrekken

**POST** `/api/v1/keys/{id}/revoke`

Voorbeeld:

```http
POST /api/v1/keys/33333333-3333-4333-8333-333333333333/revoke
```

Requestbody: niet vereist.

Response – `204 No Content`:

Geen responsebody.

De sleutel wordt ingetrokken door `IsActive` op `false` te zetten. Het record blijft behouden in de database.

Bij het opnieuw ophalen van de sleutelmetadata is de gewijzigde status zichtbaar:

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Delta Logistics",
  "scopeId": "22222222-2222-4222-8222-222222222222",
  "name": "Wazuh",
  "prefix": "soc_AbCdEf12",
  "isActive": false,
  "createdAt": "2026-12-02T12:00:00Z"
}
```

Herhaalde intrekking retourneert eveneens `204 No Content`, zonder aanvullende auditregistratie.

Wanneer de sleutel niet bestaat, retourneert de API `404 Not Found`.

De daadwerkelijke weigering van ingetrokken sleutels bij externe API-aanroepen valt onder US-03B.

### 4.5 Aandachtspunten voor frontendbeheer

Voor de toekomstige frontendimplementatie gelden de volgende afspraken:

- Gebruik de bestaande gebruikerssessie voor authenticatie.
- Gebruik het bestaande klantbeheer voor het ophalen van klanten.
- Stuur bij POST-requests een geldige `X-CSRF-TOKEN` mee.
- Toon de volledige API-sleutel uitsluitend na succesvolle aanmaak.
- Bied de beheerder de mogelijkheid de sleutel direct te kopiëren.
- Bewaar het sleutelgeheim niet in localStorage of sessionStorage.
- Toon de prefix als herkenbare weergave van de sleutel.
- Gebruik het ID voor het ophalen en intrekken van een sleutel.
- Toon de status op basis van `isActive`.
- Vraag een bevestiging voordat een sleutel wordt ingetrokken.
- Vernieuw de metadata na aanmaak of intrekking.
- Verwerk `204 No Content` zonder JSON-parsing.
- Gebruik de bestaande foutafhandeling van de applicatie.
- Klant- en scope-ID's moeten overeenkomen met bestaande records.

Een afzonderlijk endpoint voor het selecteren van scopes en de realisatie van het frontendbeheer vallen buiten US-03A.

### 4.6 Authenticatie en CSRF

De sleutelbeheerendpoints gebruiken de bestaande sessiegebaseerde authenticatie.

Voor POST-requests moet eerst een CSRF-token worden opgehaald via:

```http
GET /api/v1/auth/csrf
```

Response – `200 OK`:

```json
{
  "token": "[csrf-token]"
}
```

Het token wordt vervolgens meegestuurd in de requestheader:

```http
X-CSRF-TOKEN: [csrf-token]
```

Bij requests met een JSON-body wordt ook de volgende header meegestuurd:

```http
Content-Type: application/json
```

De bestaande sessie- en antiforgerycookies moeten bij de requests worden behouden.

## 5. Statuscodes en foutafhandeling

| Statuscode | Betekenis                                                            |
| ---------- | -------------------------------------------------------------------- |
| 200        | Metadata opgehaald                                                   |
| 201        | Sleutel aangemaakt                                                   |
| 204        | Sleutel ingetrokken                                                  |
| 400        | Ongeldige invoer, klant-scopekoppeling of CSRF-token                 |
| 401        | Geen geldige gebruikerssessie                                        |
| 403        | Onvoldoende rechten of niet voldaan aan beveiligingsvoorwaarden      |
| 404        | Klant, scope of sleutel niet gevonden                                |
| 409        | Inactieve klant of gelijktijdige wijziging die verwerking verhindert |
| 500        | Interne serverfout                                                   |

### 5.1 Voorbeeld foutresponse

Wanneer een scope niet bij de geselecteerde klant hoort, retourneert de API `400 Bad Request`.

```json
{
  "message": "De scope behoort niet bij deze klant.",
  "traceId": "[trace-id]"
}
```

Wanneer geen geldige gebruikerssessie aanwezig is, retourneert de API `401 Unauthorized`.

```json
{
  "message": "Authenticatie vereist of mislukt.",
  "traceId": "[trace-id]"
}
```

De frontend kan de melding gebruiken om de gebruiker te informeren. De trace-ID kan worden gebruikt bij het onderzoeken van fouten.

Fouten uit de bestaande modelvalidatie kunnen een afwijkend responseformaat hebben.

## 6. Beveiliging

- Alleen actieve gebruikers met de rol `Beheerder` mogen sleutels beheren.
- De bestaande authenticatie, 2FA en CSRF-bescherming worden hergebruikt.
- De backend controleert de klantstatus en klant-scopekoppeling.
- Sleutels worden gegenereerd met `RandomNumberGenerator`.
- Alleen de hash, prefix en metadata worden permanent opgeslagen.
- De volledige sleutel wordt uitsluitend bij aanmaak teruggegeven.
- Metadataresponses bevatten geen volledige sleutel of hash.
- Sleutelgeheimen en hashes worden niet opgenomen in auditregistraties of foutmeldingen.
- API-responses bevatten `Cache-Control: no-store`.
- Buiten de lokale ontwikkelomgeving moet HTTPS worden gebruikt.

De volledige API-sleutel wordt niet genormaliseerd voordat deze wordt gehasht. Hoofdletters, kleine letters en whitespace beïnvloeden de hash.

De controle van een aangeleverde sleutel bij externe API-aanroepen valt onder US-03B.

## 7. Auditlogging

Het aanmaken en intrekken van API-sleutels wordt geregistreerd via de bestaande platformaudit.

| Veld      | Inhoud                                |
| --------- | ------------------------------------- |
| Actor     | Naam beheerder                        |
| Action    | API-sleutel aangemaakt of ingetrokken |
| TenantId  | Gekoppelde klant                      |
| Target    | ID van ApiSource                      |
| CreatedAt | Tijdstip                              |

De volgende acties worden geregistreerd:

- `API-sleutel aangemaakt`
- `API-sleutel ingetrokken`

De sleutelwijziging en auditregistratie worden binnen dezelfde database-transactie opgeslagen.

Bij het intrekken van een sleutel wordt alleen een auditregistratie toegevoegd wanneer de sleutel daadwerkelijk van actief naar inactief verandert.

Herhaalde en gelijktijdige intrekking leiden hierdoor niet tot dubbele intrekkingsregistraties.

De volledige API-sleutel en hash worden niet opgenomen in de auditregistraties.

## 8. Aansluiting op andere user stories

### 8.1 US-03B – API-sleutelvalidatie

US-03B gebruikt hetzelfde sleutel- en hashformaat voor het valideren van API-sleutels.

De validator moet controleren:

- Of een API-sleutel aanwezig en geldig is.
- Of de hash overeenkomt met een bestaand ApiSource-record.
- Of de securitybron actief is.
- Of de gekoppelde klant bestaat en actief is.
- Of de gekoppelde scope bestaat.
- Of de scope bij de klant hoort.

De bestaande `ApiKeys.Hash()`-methode kan hiervoor worden hergebruikt.

De validator mag niet vertrouwen op onbevestigde klant-, scope- of bron-ID's uit een extern request.

Na succesvolle validatie worden uitsluitend de servergeverifieerde identificatiegegevens teruggegeven:

| Veld     | Betekenis                   |
| -------- | --------------------------- |
| TenantId | Geverifieerde klant         |
| ScopeId  | Geverifieerde scope         |
| SourceId | ID van het ApiSource-record |

### 8.2 US-01 – Alert ingest

De huidige implementatie gebruikt Tenant en Scope uit het platformschema. US-03B en US-01 zijn afhankelijk van de definitieve keuze voor het leidende klant- en alertmodel binnen US-46.

## 9. Verificatie

**Testdatum:** 3 december 2026
**Testomgeving:** Lokale ontwikkelomgeving
**Database:** SQL Server, Soc3Dev
**Testframework:** xUnit
**API-smoketests:** Node.js

### 9.1 Unit tests

De unit tests zijn opgenomen in:

- `backend/Soc.Tests/ApiKeyTests.cs`
- `backend/Soc.Tests/ApiKeyDtoTests.cs`

De tests zijn geschreven volgens het Arrange, Act, Assert-principe.

| Onderdeel        | Testgevallen | Geslaagd |
| ---------------- | ------------ | -------- |
| Sleutelgeneratie | 3            | 3        |
| Hashing          | 7            | 7        |
| Prefixbepaling   | 9            | 9        |
| DTO-beveiliging  | 3            | 3        |
| Totaal           | 22           | 22       |

De volgende eigenschappen zijn gecontroleerd:

- Correct sleutelformaat en sleutellengte.
- Generatie van 32 willekeurige bytes.
- Verschillende sleutels bij meerdere aanroepen.
- Correcte SHA-256-hashing.
- Hexadecimale hashweergave in hoofdletters.
- Reproduceerbaarheid van hashes.
- Hoofdlettergevoeligheid.
- Geen normalisatie van whitespace.
- Correcte prefixbepaling.
- Afhandeling van ongeldige invoer.
- Geen sleutelgeheim in de ToString()-weergave.
- Geen sleutelgeheim of hash in de metadataresponse.
- Correcte serialisatie van de aanmaakresponse.

De US-03A-tests kunnen afzonderlijk worden uitgevoerd:

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj \
  --filter "FullyQualifiedName~ApiKeysTests|FullyQualifiedName~ApiKeyDtoTests"
```

Alle 22 tests zijn geslaagd binnen de volledige testsuite.

### 9.2 Regressietests

Na het verwerken van de reviewfeedback is de volledige .NET-testsuite opnieuw uitgevoerd, inclusief de aanvullende DTO-tests.

```bash
dotnet test backend/Soc.Tests/Soc.Tests.csproj
```

Resultaat:

```text
Total: 54
Succeeded: 54
Failed: 0
Skipped: 0
```

De backendbuild en volledige smoketest zijn eveneens geslaagd.

Tijdens de re-review zijn alle 54 backendtests ook door de reviewer succesvol uitgevoerd.

De bestaande dependency- en nullabilitywaarschuwingen blijven projectbrede aandachtspunten.

### 9.3 API-smoketests

De bestaande smoketest is uitgebreid in:

`tests/smoke.mjs`

De eerdere controle waarbij `/api/v1/keys` een 404-response moest geven, is vervangen door functionele tests voor sleutelbeheer.

| Testscenario                          | Resultaat |
| ------------------------------------- | --------- |
| Aanmaken als beheerder                | Geslaagd  |
| Metadataoverzicht ophalen             | Geslaagd  |
| Individuele metadata ophalen          | Geslaagd  |
| Geen geheim of hash in metadata       | Geslaagd  |
| Onbevoegde toegang weigeren           | Geslaagd  |
| Inactieve gebruikers weigeren         | Geslaagd  |
| Ontbrekende CSRF-token weigeren       | Geslaagd  |
| Ongeldige klant- en scope-ID's        | Geslaagd  |
| Onbekende klant of scope              | Geslaagd  |
| Verkeerde klant-scopekoppeling        | Geslaagd  |
| Inactieve klant weigeren              | Geslaagd  |
| Ongeldige bronnaam weigeren           | Geslaagd  |
| Onbekende sleutel weigeren            | Geslaagd  |
| Sleutel intrekken                     | Geslaagd  |
| Gelijktijdige intrekking              | Geslaagd  |
| Herhaalde intrekking                  | Geslaagd  |
| Auditregistraties                     | Geslaagd  |
| Geen sleutelgeheimen in auditresponse | Geslaagd  |
| Geen sleutelgeheimen in foutresponse  | Geslaagd  |
| Cachebeveiliging                      | Geslaagd  |
| Bestaande Sprint 1-functionaliteit    | Geslaagd  |

Uitvoeren:

```bash
SOC_URL=http://localhost:8081 node tests/smoke.mjs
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

### 9.4 SQL-controles

De opgeslagen gegevens zijn rechtstreeks gecontroleerd in de lokale Soc3Dev-database.

| Controle                         | Resultaat |
| -------------------------------- | --------- |
| ApiSource-record aanwezig        | Geslaagd  |
| Hashlengte van 64 tekens         | Geslaagd  |
| Correct hexadecimaal hashformaat | Geslaagd  |
| Correcte klantkoppeling          | Geslaagd  |
| Correcte scopekoppeling          | Geslaagd  |
| Prefixlengte van 12 tekens       | Geslaagd  |
| IsActive na intrekking           | False     |
| Eén aanmaakregistratie           | Geslaagd  |
| Eén intrekkingsregistratie       | Geslaagd  |

Voor de opslagcontrole is gebruikgemaakt van de volgende query:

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
LEFT JOIN platform.Tenants AS t ON s.TenantId = t.Id
LEFT JOIN platform.Scopes AS sc ON s.ScopeId = sc.Id
WHERE s.Name LIKE 'Smoke-test Wazuh %'
ORDER BY s.CreatedAt DESC;
```

Hierbij is bewust geen volledige hash opgevraagd of weergegeven.

Voor de auditcontrole is gebruikgemaakt van:

```sql
SELECT
    a.Actor,
    a.Action,
    a.TenantId,
    a.Target,
    a.CreatedAt
FROM platform.Audit AS a
INNER JOIN platform.Sources AS s
    ON a.Target = CONVERT(NVARCHAR(36), s.Id)
WHERE s.Name = 'Smoke-test Wazuh 1796332580004'
ORDER BY a.CreatedAt ASC;
```

De query retourneerde één aanmaakregistratie en één intrekkingsregistratie voor dezelfde securitybron.

### 9.5 Aanvullende securityverificatie

Naast de smoketests is een afzonderlijke integratiecontrole uitgevoerd met de beheer-API, SQL Server en de vastgelegde backendlogs.

Tijdens deze controle is een nieuwe testsleutel gegenereerd. De volledige sleutel is tijdelijk in het geheugen van het testscript gehouden.

De verwachte SHA-256-hash is onafhankelijk berekend met Node.js en rechtstreeks vergeleken met de opgeslagen hash in SQL Server.

Resultaat:

```text
PASS: Authentication and SQL fixture.
PASS: Stored hash matches SHA-256 exactly.
PASS: Secret cannot be retrieved via metadata.
PASS: Revocation persisted in SQL Server.
PASS: No API key secret in captured backend logs.
PASS: US-03A SQL and security verification.
```

Hiermee is voor de uitgevoerde scenario's aangetoond dat:

- De juiste SHA-256-hash wordt opgeslagen.
- De volledige sleutel niet in het hashveld wordt opgeslagen.
- De sleutel niet opnieuw kan worden opgehaald via de metadata-endpoints.
- De intrekking permanent wordt opgeslagen.
- De gecontroleerde backendlogs geen volledige sleutel of bijbehorende hash bevatten.

De testsleutel is na afloop ingetrokken.

### 9.6 Beperkingen van de verificatie

Een geforceerde transactierollback is niet afzonderlijk getest.

De SQL- en backendlogcontroles zijn lokaal uitgevoerd. Deze aanvullende controles zijn nog niet opgenomen als afzonderlijke geautomatiseerde CI-test.

De logverificatie heeft betrekking op de vastgelegde testuitvoering.

De daadwerkelijke validatie en weigering van ingetrokken sleutels bij externe API-aanroepen wordt getest binnen US-03B.

## 10. Acceptatiecriteria

| Acceptatiecriterium                               | Beoordeling                              |
| ------------------------------------------------- | ---------------------------------------- |
| Alleen bevoegde beheerders mogen sleutels beheren | Geïmplementeerd en getest                |
| Cryptografisch willekeurige sleutelgeneratie      | Geïmplementeerd en getest                |
| Eenmalige sleutelweergave                         | Geïmplementeerd en getest                |
| Uitsluitend gehashte opslag van het sleutelgeheim | Geïmplementeerd en gecontroleerd in SQL  |
| Geldige klant- en scopekoppeling                  | Geïmplementeerd en getest                |
| Registratie van de securitybron                   | Geïmplementeerd, ontwerpkeuze ter review |
| Uitsluitend metadata bij ophalen                  | Geïmplementeerd en getest                |
| Bestaande platformaudit gebruiken                 | Geïmplementeerd en getest                |
| Geen sleutelgeheimen in gecontroleerde logs       | Getest                                   |

De gezamenlijke registratie van bron en sleutel is een bewuste ontwerpkeuze binnen het bestaande datamodel en wordt meegenomen in de PR-review.

## 11. Definition of Done

- [x] Sleutel-/hashformaat en validatiecontract gedocumenteerd.
- [x] Beheer-API en service gerealiseerd.
- [x] Positieve en negatieve API- en SQL-controles uitgevoerd.
- [x] Request- en responsevoorbeelden vastgelegd.
- [x] Unit tests geslaagd.
- [x] Regressietests geslaagd.
- [x] API-smoketests geslaagd.
- [x] Intrekking en onbevoegde toegang getest.
- [x] Eenmalige sleutelweergave en gehashte opslag gecontroleerd.
- [x] API-contract en testresultaten gedocumenteerd.
- [ ] CI-controles geslaagd op de definitieve PR.
- [ ] Pull request gereviewd en goedgekeurd.
- [ ] Pull request gemerged naar develop.

De technische implementatie en lokale verificatie zijn afgerond. De formele afronding volgt na een succesvolle PR-review, CI en merge.

## Referenties

- [US-03 – API-sleutels beheren](https://trello.com/c/VLEFdDFz)
- [US-03A – API-sleutelbeheer](https://trello.com/c/wBumwV9T)
- [US-03B – API-sleutelvalidatie](https://trello.com/c/55JcXer6)
- Technisch ontwerp SOC, versie 1.3.
