# API-sleutelbeheer

**Project:** SOC3
**Sprint:** 2
**User story:** US-03A
**Datum:** 30 november 2026
**Versie:** 1.0
**Status:** Technisch ontwerp

## Inhoudsopgave

1. Doel
2. Sleutelgeneratie
3. Hashing en databaseopslag
4. Security en autorisatie
5. API-contract
6. Aansluiting op US-03B

## 1. Doel

Dit document beschrijft de technische afspraken voor het aanmaken, opslaan, bekijken, intrekken en valideren van API-sleutels binnen het SOC-platform.

De afspraken zorgen ervoor dat de volgende user stories goed op elkaar aansluiten:

| User story | Verantwoordelijkheid                         |
| ---------- | -------------------------------------------- |
| US-03A     | API-sleutels aanmaken, bekijken en intrekken |
| US-03B     | API-sleutels valideren                       |
| US-01      | Alerts ontvangen en verwerken                |

Er wordt zoveel mogelijk gebruikgemaakt van de bestaande architectuur, database en securityvoorzieningen.

## 2. Sleutelgeneratie

API-sleutels worden door de backend gegenereerd met `RandomNumberGenerator` uit de standaardbibliotheek van .NET.

Er is gekozen voor 32 cryptografisch willekeurige bytes, zodat de kans dat iemand een geldige sleutel kan raden extreem klein is.

De bytes worden omgezet naar Base64Url zonder padding. Vervolgens wordt de vaste prefix `soc_` toegevoegd.

| Onderdeel                   | Afspraak                 |
| --------------------------- | ------------------------ |
| Generator                   | RandomNumberGenerator    |
| Willekeurige bytes          | 32 bytes (256 bits)      |
| Encoding                    | Base64Url zonder padding |
| Vaste prefix                | `soc_`                   |
| Lengte willekeurig gedeelte | 43 tekens                |
| Totale sleutellengte        | 47 tekens                |
| Zichtbare prefix            | Eerste 12 tekens         |

Voorbeeld van een gemaskeerde API-sleutel:

`soc_K8x2mQ7p***********************************`

De eerste 12 tekens worden opgeslagen als herkenningspunt voor de beheerder. Deze prefix hoeft niet uniek te zijn en wordt niet gebruikt voor authenticatie.

## 3. Hashing en databaseopslag

### 3.1 Hashing

De volledige API-sleutel wordt niet opgeslagen in de database. In plaats daarvan wordt een SHA-256-hash opgeslagen.

Er is gekozen voor SHA-256 omdat de sleutels cryptografisch willekeurig worden gegenereerd. Daarnaast bevat de bestaande codebase al een SHA-256-methode in `SocService`, waardoor bestaande functionaliteit hergebruikt kan worden.

| Onderdeel       | Afspraak                               |
| --------------- | -------------------------------------- |
| Hashalgoritme   | SHA-256                                |
| Invoer          | Volledige API-sleutel inclusief `soc_` |
| Encoding invoer | UTF-8                                  |
| Formaat hash    | Hexadecimale hoofdletters              |
| Lengte hash     | 64 tekens                              |
| Normalisatie    | Geen                                   |

API-sleutels zijn hoofdlettergevoelig. De volledige sleutel wordt zonder aanpassingen gehasht.

### 3.2 Databaseopslag

Voor de opslag wordt de bestaande entity `ApiSource` gebruikt. Deze is gekoppeld aan de tabel `platform.Sources`.

| Kolom       | Beschrijving                    |
| ----------- | ------------------------------- |
| `Id`        | Uniek ID van de registratie     |
| `TenantId`  | ID van de gekoppelde klant      |
| `ScopeId`   | ID van de gekoppelde scope      |
| `Name`      | Naam van de securitybron        |
| `Hash`      | SHA-256-hash van de API-sleutel |
| `Prefix`    | Eerste 12 tekens van de sleutel |
| `IsActive`  | Status van de sleutel           |
| `CreatedAt` | Aanmaakdatum en tijdstip        |

Tijdens het databaseonderzoek zijn de volgende bestaande indexen en relaties gecontroleerd:

| Naam                        | Functie                   |
| --------------------------- | ------------------------- |
| `PK_Sources`                | Primary key van ApiSource |
| `IX_Sources_Hash`           | Unieke index op de hash   |
| `IX_Sources_ScopeId`        | Index op ScopeId          |
| `FK_Sources_Scopes_ScopeId` | Foreign key naar Scope    |

De database bevat alle benodigde kolommen voor het gekozen ontwerp. Er worden daarom geen nieuwe tabellen, kolommen of migraties voorgesteld.

### 3.3 Bronregistratie

Binnen het huidige datamodel bevat `ApiSource` zowel de brongegevens als de API-sleutelgegevens.

Bij het aanmaken van een nieuwe sleutel wordt een nieuw `ApiSource`-record aangemaakt. De beheerder selecteert een bestaande klant en scope en geeft een naam op voor de securitybron.

Er is gekozen voor deze aanpak omdat:

- De bestaande database hergebruikt kan worden.
- Er geen extra tabellen en relaties nodig zijn.
- Iedere sleutel afzonderlijk beheerd en ingetrokken kan worden.
- De implementatie binnen de huidige architectuur blijft.

Bij het vervangen van een API-sleutel krijgt de registratie een nieuw ID. Het ondersteunen van meerdere sleutels binnen één vaste bronregistratie valt buiten het huidige ontwerp.

De gekozen aanpak moet nog worden getoetst aan de ticketeis dat een sleutel gekoppeld wordt aan een bestaande bron.

## 4. Security en autorisatie

### 4.1 Autorisatie

Alleen actieve gebruikers met de bestaande rol `Beheerder` mogen API-sleutels aanmaken, bekijken en intrekken.

De bestaande authenticatie, autorisatie, tweestapsverificatie en CSRF-bescherming worden hergebruikt.

Alle controles worden uitgevoerd in de backend en zijn niet afhankelijk van de frontend.

### 4.2 Klant- en scopecontrole

Voordat een sleutel wordt aangemaakt, controleert de backend of:

- De klant bestaat en actief is.
- De scope bestaat.
- De scope bij de opgegeven klant hoort.
- De naam van de securitybron geldig is.

De bestaande database bevat een foreign key naar `Scope`, maar controleert niet automatisch of de scope bij de opgegeven klant hoort.

Deze controle wordt daarom uitgevoerd in de businesslaag.

### 4.3 Eenmalige sleutelweergave

De volledige API-sleutel wordt alleen teruggegeven in de response van een succesvolle aanmaak.

Bij het later ophalen van API-sleutels wordt uitsluitend metadata teruggegeven. De volledige sleutel en hash mogen niet opnieuw worden opgevraagd.

Wanneer een beheerder de oorspronkelijke sleutel kwijtraakt, moet de oude sleutel worden ingetrokken en een nieuwe worden aangemaakt.

Daarnaast gelden de volgende afspraken:

- De volledige sleutel wordt niet opgeslagen in de database.
- Sleutels en hashes mogen niet voorkomen in logs of foutmeldingen.
- API-responses worden niet gecachet.
- Buiten de lokale ontwikkelomgeving wordt HTTPS gebruikt.

### 4.4 Intrekken

Een API-sleutel wordt ingetrokken door `IsActive` op `false` te zetten.

Het database-record wordt niet verwijderd, zodat de metadata en auditgeschiedenis beschikbaar blijven.

Een ingetrokken sleutel kan niet opnieuw worden geactiveerd.

Wanneer dezelfde sleutel opnieuw wordt ingetrokken, verandert de status niet en wordt geen extra succesvolle intrekkingsactie gelogd.

Een sleutel moet ook ingetrokken kunnen worden wanneer de gekoppelde klant niet meer actief is.

### 4.5 Auditlogging

Voor het registreren van beheeracties wordt de bestaande `PlatformAudit` gebruikt.

De volgende acties worden geregistreerd:

- API-sleutel aangemaakt.
- API-sleutel ingetrokken.

Per actie worden de volgende gegevens opgeslagen:

| Veld        | Inhoud                          |
| ----------- | ------------------------------- |
| `Actor`     | Naam van de beheerder           |
| `Action`    | Uitgevoerde actie               |
| `TenantId`  | ID van de klant                 |
| `Target`    | ID van de ApiSource-registratie |
| `CreatedAt` | Datum en tijdstip               |

De wijziging aan de sleutel en de auditregistratie worden samen opgeslagen. Wanneer de opslag mislukt, mogen er geen gedeeltelijke wijzigingen achterblijven.

De volledige API-sleutel en hash worden niet opgenomen in de auditlog.

## 5. API-contract

### 5.1 Endpoints

| Methode | Endpoint                   | Functie                          |
| ------- | -------------------------- | -------------------------------- |
| POST    | `/api/v1/keys`             | API-sleutel aanmaken             |
| GET     | `/api/v1/keys`             | Alle sleutelmetadata ophalen     |
| GET     | `/api/v1/keys/{id}`        | Metadata van één sleutel ophalen |
| POST    | `/api/v1/keys/{id}/revoke` | API-sleutel intrekken            |

De endpoints volgen de bestaande `/api/v1`-structuur van het platform.

Voor het intrekken wordt een POST-endpoint gebruikt, omdat dit aansluit op de bestaande aanpak voor het deactiveren van klanten.

### 5.2 API-sleutel aanmaken

**Endpoint:** `POST /api/v1/keys`

De beheerder levert de volgende gegevens aan:

| Veld       | Type   | Verplicht |
| ---------- | ------ | --------- |
| `tenantId` | Guid   | Ja        |
| `scopeId`  | Guid   | Ja        |
| `name`     | String | Ja        |

De overige gegevens, waaronder de geheime sleutel, hash, status en aanmaakdatum, worden door de backend bepaald.

Bij succesvolle aanmaak wordt HTTP `201 Created` teruggegeven, inclusief de metadata en de volledige API-sleutel in het veld `apiKey`.

### 5.3 API-sleutels ophalen

**Endpoints:**

- `GET /api/v1/keys`
- `GET /api/v1/keys/{id}`

De beheerder kan zowel actieve als ingetrokken sleutels bekijken.

De volgende metadata wordt teruggegeven:

| Veld         | Type           |
| ------------ | -------------- |
| `id`         | Guid           |
| `tenantId`   | Guid           |
| `tenantName` | String         |
| `scopeId`    | Guid           |
| `name`       | String         |
| `prefix`     | String         |
| `isActive`   | Boolean        |
| `createdAt`  | DateTimeOffset |

De velden `hash` en `apiKey` worden niet teruggegeven.

Bij succesvolle verwerking wordt HTTP `200 OK` teruggegeven.

### 5.4 API-sleutel intrekken

**Endpoint:** `POST /api/v1/keys/{id}/revoke`

De API-sleutel wordt gevonden op basis van het meegegeven ID.

Bij succesvolle intrekking wordt HTTP `204 No Content` teruggegeven.

Wanneer de sleutel al ingetrokken is, wordt eveneens HTTP 204 teruggegeven zonder de status opnieuw te wijzigen.

### 5.5 HTTP-statuscodes

| Statuscode                | Betekenis                                 |
| ------------------------- | ----------------------------------------- |
| 200 OK                    | Metadata succesvol opgehaald              |
| 201 Created               | API-sleutel aangemaakt                    |
| 204 No Content            | API-sleutel ingetrokken of al ingetrokken |
| 400 Bad Request           | Ongeldige invoer of klant-scopecombinatie |
| 401 Unauthorized          | Geen geldige gebruikerssessie             |
| 403 Forbidden             | Onvoldoende rechten                       |
| 404 Not Found             | Klant, scope of API-sleutel niet gevonden |
| 409 Conflict              | Aanmaken voor een inactieve klant         |
| 500 Internal Server Error | Onverwachte serverfout                    |

De bestaande centrale foutafhandeling wordt hergebruikt. De bestaande CSRF-controle kan muterende requests eerder weigeren.

### 5.6 Request- en responsemodellen

Voor de beheer-API worden afzonderlijke DTO's gebruikt.

| DTO                      | Verantwoordelijkheid                                  |
| ------------------------ | ----------------------------------------------------- |
| `CreateApiKeyRequest`    | Gegevens ontvangen voor het aanmaken van een sleutel  |
| `CreateApiKeyResponse`   | Metadata en de eenmalige volledige sleutel teruggeven |
| `ApiKeyMetadataResponse` | Alleen metadata teruggeven                            |

De database-entity `ApiSource` wordt niet rechtstreeks teruggegeven vanuit de controller. Hiermee wordt voorkomen dat gevoelige gegevens zoals de hash per ongeluk worden meegestuurd.

## 6. Aansluiting op US-03B

US-03B is verantwoordelijk voor het valideren van API-sleutels die door externe securitytools worden meegestuurd.

De validator moet gebruikmaken van hetzelfde sleutel- en hashformaat als US-03A.

Bij het valideren wordt gecontroleerd of:

1. De API-sleutel aanwezig is en het juiste formaat heeft.
2. De berekende hash overeenkomt met een opgeslagen hash.
3. De API-sleutel actief is.
4. De gekoppelde klant bestaat en actief is.
5. De gekoppelde scope bestaat en bij de klant hoort.

Na succesvolle validatie worden de gecontroleerde klant-, scope- en bron-ID's beschikbaar gesteld aan de aanroepende functionaliteit.

US-01 gebruikt deze gegevens bij het ontvangen van alerts. Klant- en scopegegevens die door externe securitytools worden meegestuurd, worden niet vertrouwd als identiteit van de bron.

Door deze afspraken kan US-03B onafhankelijk van de beheer-API worden ontwikkeld en getest.

## Gerelateerde tickets

- [US-03 – API-sleutels beheren](https://trello.com/c/VLEFdDFz)
- [US-03A – API-sleutels veilig aanmaken, tonen en intrekken](https://trello.com/c/wBumwV9T)
- [US-03B – API-sleutels en klant-/scopecontext centraal valideren](https://trello.com/c/55JcXer6)

---

Dit document vormt het uitgangspunt voor de implementatie. Na de realisatie wordt het gecontroleerd aan de hand van de daadwerkelijke code en aangevuld met requestvoorbeelden, responsevoorbeelden en testresultaten.
