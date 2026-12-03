# API-contract – API-sleutelbeheer

**Project:** SOC3
**User story:** US-03A
**Versie:** 1.1
**Datum:** 2 december 2026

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

De bronregistratie en API-sleutel worden tegelijkertijd aangemaakt. Deze ontwerpkeuze sluit aan op het huidige datamodel en vereist geen databasewijzigingen.

De klant en scope moeten vooraf bestaan. De scope moet bij de geselecteerde klant horen.

Deze aanpak vereist nog verduidelijking van de ticketeis over een vooraf bestaande bron. Sleutelrotatie met behoud van bronidentiteit valt buiten deze implementatie.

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

De volledige sleutel wordt uitsluitend bij deze succesvolle aanmaak teruggegeven. De bronnaam is verplicht en mag maximaal 120 tekens bevatten.

De gegevens in de voorbeelden zijn fictief.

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

Het overzicht bevat zowel actieve als ingetrokken sleutels. Wanneer er geen sleutels aanwezig zijn, wordt een lege array teruggegeven.

### 4.3 Individuele sleutelmetadata ophalen

**GET** `/api/v1/keys/{id}`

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

### 4.4 API-sleutel intrekken

**POST** `/api/v1/keys/{id}/revoke`

Requestbody: niet vereist.

Response – `204 No Content`:

Geen responsebody.

De sleutel wordt ingetrokken door `IsActive` op `false` te zetten. Herhaalde intrekking retourneert eveneens `204 No Content`, zonder aanvullende auditregistratie.

### 4.5 Aandachtspunten voor frontendbeheer

- Gebruik de bestaande gebruikerssessie voor authenticatie.
- Stuur bij POST-requests een geldige `X-CSRF-TOKEN` mee.
- Toon de volledige API-sleutel uitsluitend na succesvolle aanmaak.
- Bewaar het sleutelgeheim niet in localStorage of sessionStorage.
- Gebruik de prefix als herkenbare sleutelidentificatie in het overzicht.
- Vernieuw de metadata na aanmaak of intrekking.
- Verwerk `204 No Content` zonder JSON-parsing.
- Klant- en scope-ID's moeten overeenkomen met bestaande records. Een afzonderlijk endpoint voor het selecteren van scopes valt buiten US-03A.

### 4.6 API-sleutel intrekken

**POST** `/api/v1/keys/{id}/revoke`

Er is geen requestbody nodig.

De sleutel wordt ingetrokken door `IsActive` op `false` te zetten. Het record blijft behouden.

Herhaalde intrekking retourneert eveneens `204 No Content`, zonder een extra auditregistratie.

## 5. Statuscodes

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

## 6. Beveiliging

- Alleen actieve gebruikers met de rol `Beheerder` mogen sleutels beheren.
- De bestaande authenticatie, 2FA en CSRF-bescherming worden hergebruikt.
- De backend controleert de klantstatus en klant-scopekoppeling.
- Alleen de hash, prefix en metadata worden permanent opgeslagen.
- Sleutelgeheimen en hashes worden niet opgenomen in logs of foutmeldingen.
- API-responses worden niet gecachet.
- Buiten de lokale ontwikkelomgeving wordt HTTPS gebruikt.

## 7. Auditlogging

Het aanmaken en intrekken van API-sleutels wordt geregistreerd via de bestaande platformaudit.

| Veld      | Inhoud                                |
| --------- | ------------------------------------- |
| Actor     | Naam beheerder                        |
| Action    | API-sleutel aangemaakt of ingetrokken |
| TenantId  | Gekoppelde klant                      |
| Target    | ID van ApiSource                      |
| CreatedAt | Tijdstip                              |

De sleutelwijziging en auditregistratie worden binnen dezelfde database-transactie opgeslagen.

## 8. Aansluiting op andere user stories

US-03B gebruikt hetzelfde sleutel- en hashformaat voor het valideren van API-sleutels. De validator controleert de hash, sleutelstatus, klantstatus en scopekoppeling.

Na succesvolle validatie worden uitsluitend de geverifieerde `TenantId`, `ScopeId` en `SourceId` teruggegeven aan US-01.

## 9. Verificatie

**Testdatum:** 3 december 2026
**Testomgeving:** Lokale ontwikkelomgeving, SQL Server (Soc3Dev).

| Test                                  | Resultaat |
| ------------------------------------- | --------- |
| Backendbuild                          | Geslaagd  |
| Unit tests API-sleutels               | 19/19     |
| Volledige .NET-testsuite              | 51/51     |
| API-smoketests                        | Geslaagd  |
| Autorisatie en CSRF                   | Geslaagd  |
| Klant- en scopevalidatie              | Geslaagd  |
| Exacte SHA-256-opslag                 | Geslaagd  |
| Eenmalige sleutelweergave             | Geslaagd  |
| Gelijktijdige en herhaalde intrekking | Geslaagd  |
| SQL-auditcontrole                     | Geslaagd  |
| Geheimhouding in gecontroleerde logs  | Geslaagd  |

De opgeslagen hash is onafhankelijk berekend en rechtstreeks vergeleken met het SQL-record. Aanmaak en intrekking leveren ieder één auditregistratie op.

Een geforceerde transactierollback is niet afzonderlijk getest. Bestaande dependencywaarschuwingen blijven een projectbreed aandachtspunt.

De gezamenlijke registratie van bron en sleutel is een bewuste ontwerpkeuze binnen het bestaande datamodel. Deze keuze wordt meegenomen in de PR-review.

## Referenties

- [US-03 – API-sleutels beheren](https://trello.com/c/VLEFdDFz)
- [US-03A – API-sleutelbeheer](https://trello.com/c/wBumwV9T)
- [US-03B – API-sleutelvalidatie](https://trello.com/c/55JcXer6)
- Technisch ontwerp SOC, versie 1.3.
