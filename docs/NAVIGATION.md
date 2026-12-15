# Rolgebonden navigatie

**Project:** SOC3
**User stories:** US-45B, US-04 en US-03
**Laatste actualisatie:** 14 december 2026

Dit document beschrijft welke navigatie iedere rol ziet, hoe de navigatie is geïmplementeerd, hoe deze wordt getest en welke routes pas beschikbaar komen na verdere realisatie van de ticketworkflow.

De rolwaarden zelf staan in [ROLES.md](ROLES.md).

> De navigatie is een hulpmiddel in de gebruikersinterface en geen beveiligingsgrens. De backend controleert bij ieder verzoek zelfstandig de rechten van de gebruiker.

## 1. Contract

Alle rolgebonden navigatie wordt centraal beheerd in:

`frontend/src/app/navigation.ts`

| Onderdeel                 | Verantwoordelijkheid                                           |
| ------------------------- | -------------------------------------------------------------- |
| `NavigationKey`           | Type voor alle bestaande navigatieroutes                       |
| `navigationItems`         | Alle bestaande routes met label en href                        |
| `allowedPages(user, tenantId, scopeId)`      | Bepaalt de toegestane pagina's voor een gebruiker              |
| `getNavigation(user, tenantId, scopeId)`     | Geeft de menu-items voor AppShell terug                        |
| `canOpenPage(user, page, tenantId, scopeId)` | Controleert of een pagina voor de gebruiker geopend mag worden |

De frontend gebruikt de serverrechten `managePlatform`, `canReadAudit` en `workQueueScopes`.

Wanneer een gebruiker nog verplichte 2FA moet instellen, is uitsluitend de accountpagina beschikbaar.

Een onbekende rol krijgt alleen Dashboard en Account.

In `Workspace.tsx` wordt gecontroleerd of de gebruiker de geselecteerde pagina mag openen.

Het dashboardblok Werkvoorraad gebruikt eveneens `canOpenPage(user, 'alerts', tenantId)`, zodat de navigatie, pagina-afscherming en dashboardweergave dezelfde rolvoorwaarden hanteren.

## 2. Huidige routes per rol

| Rol                                      | Dashboard `/` | Werkvoorraad `/alerts` | Klanten `/customers` | Gebruikers & rollen `/users` | API-sleutels `/keys` | Auditlog `/audit` | Foutenlog `/errors` | Account `/account` |
| ---------------------------------------- | :-----------: | :--------------------: | :------------------: | :--------------------------: | :------------------: | :---------------: | :-----------------: | :----------------: |
| Beheerder                                |       ✓       |           –            |          ✓           |              ✓               |          ✓           |    apart recht   |          ✓          |         ✓          |
| Analist                                  |       ✓       |           ✓            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| Senior analist                           |       ✓       |           ✓            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| Klant                                    |       ✓       |           –            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| Accountmanager                           |       ✓       |           –            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| Ticket Intake Officer                    |       ✓       |           –            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| Security Coordinator                     |       ✓       |           –            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| System Owner                             |       ✓       |           –            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| SOC-teamleider                           |       ✓       |           –            |          –           |              –               |          –           |         –         |          –          |         ✓          |
| 2FA nog niet ingesteld, indien verplicht |       –       |           –            |          –           |              –               |          –           |         –         |          –          |         ✓          |

De tabel beschrijft uitsluitend bestaande en geïmplementeerde navigatieroutes.

Nieuwe routes worden pas toegevoegd wanneer de bijbehorende schermen en backendrechten zijn gerealiseerd.

## 3. Werkvoorraad – US-04

De werkvoorraad is beschikbaar via:

`/alerts`

De navigatieroute heeft het label Werkvoorraad.

De werkvoorraad toont echte records uit:

`GET /api/v1/workqueue`

De toegestane rollen zijn:

- Analist.
- Senior analist.

Werklijst en detail controleren de actuele roltoewijzingen via `RolePolicy.WorkQueueViewFor`. Een analist ziet het eigen werk en een senior analist ziet al het werk binnen de scopes van die seniorrol.

Platformbeheer geeft toegang tot API-sleutelbeheer. Werkvoorraad en auditinzage vereisen een afzonderlijke scope- of auditbevoegdheid.

De oude demo-alertpagina is vervangen door de daadwerkelijke werkvoorraadfunctionaliteit.

Zie [WORKQUEUE.md](WORKQUEUE.md) voor het API-contract en de werking van de werkvoorraad.

## 4. API-sleutelbeheer – US-03

API-sleutelbeheer is beschikbaar via:

`/keys`

De navigatieroute heeft het label API-sleutels.

De route vereist een actieve platformtoewijzing en naleving van de bestaande authenticatie- en 2FA-voorwaarden. De frontend leest die bevoegdheid uit `permissions.managePlatform`.

Het beheerscherm ondersteunt:

- Bekijken van geregistreerde API-sleutels.
- Selecteren van klant en scope.
- Aanmaken van API-sleutels.
- Eenmalige weergave en kopieermogelijkheid.
- Zoeken en filteren.
- Bekijken van sleutelstatussen.
- Intrekken van sleutels.

De frontend beperkt toegang via de serverrechten in `allowedPages` en `canOpenPage`.

De backend controleert de daadwerkelijke bevoegdheden bij alle sleutelbeheerendpoints.

De route is geïntegreerd in `Workspace.tsx`.

Zie [API_KEYS.md](API_KEYS.md) voor het volledige API-contract, de beveiligingsmaatregelen en het testbewijs.

## 5. Integratie in de applicatie

| Bestand                                             | Verantwoordelijkheid                      |
| --------------------------------------------------- | ----------------------------------------- |
| `frontend/src/app/navigation.ts`                    | Centrale navigatieconfiguratie            |
| `frontend/src/app/Workspace.tsx`                    | Pagina-afscherming en weergave            |
| `frontend/src/components/AppShell.tsx`              | Applicatiestructuur en navigatie          |
| `frontend/src/components/AppMenu.tsx`               | Weergave van navigatie-items              |
| `frontend/src/features/dashboard/DashboardPage.tsx` | Dashboard en rolgebonden werkvoorraadblok |
| `frontend/src/features/workqueue/WorkQueuePage.tsx` | Werkvoorraadpagina                        |
| `frontend/src/features/admin/ApiKeysPage.tsx`       | API-sleutelbeheer                         |

De navigatieconfiguratie is leidend voor de frontend.

Paginaspecifieke beveiligingscontroles mogen de centrale backendautorisatie niet vervangen.

### 5.1 Vernieuwen

De bestaande vernieuwingsactie binnen Workspace wordt hergebruikt.

Voor het API-sleutelbeheer wordt aanvullend een refreshversie bijgehouden. Hierdoor kan de sleutelmetadata opnieuw worden opgehaald wanneer de beheerder op Vernieuwen klikt.

Na aanmaak of intrekking worden de sleutelgegevens en de bestaande workspacegegevens opnieuw opgehaald.

### 5.2 Klantselectie

De applicatie gebruikt de bestaande globale klantselectie.

Het API-sleuteloverzicht sluit hierop aan door de geregistreerde sleutels op de geselecteerde klant te filteren.

Deze frontendfilter vormt geen beveiligingsmaatregel. De backend blijft verantwoordelijk voor autorisatie en klantisolatie.

## 6. Geautomatiseerde tests

De navigatietests zijn opgenomen in:

`frontend/tests/navigation.test.ts`

Voor iedere bestaande rol wordt een testgebruiker gebruikt.

De verwachte navigatieroutes zijn afzonderlijk vastgelegd in de tests en worden niet automatisch afgeleid uit de productieconfiguratie.

Hierdoor worden onbedoelde wijzigingen in het navigatiecontract zichtbaar.

De tests controleren:

- Iedere bestaande rol heeft een testfixture.
- Iedere rol ziet precies de verwachte navigatieroutes.
- Iedere rol kan alleen toegestane pagina's openen.
- Beheerfuncties ontbreken bij niet-beheerders.
- Werkvoorraad is uitsluitend beschikbaar voor de toegestane operationele rollen.
- API-sleutelbeheer is uitsluitend beschikbaar voor beheerders.
- Verplichte 2FA beperkt toegang tot Account.
- Onbekende rollen krijgen alleen Dashboard en Account.
- Onbekende pagina's zijn niet toegankelijk.
- Een ontbrekende gebruiker krijgt geen toegang.

Uitvoeren vanuit de hoofdmap:

```powershell
npm --prefix frontend test
```

Voor de productiebuild:

```powershell
npm --prefix frontend run build
```

## 7. Handmatige verificatie

### 7.1 Beheerder

1. Log in met een bestaand beheerdersaccount uit de demo-omgeving.
2. Controleer of Dashboard zichtbaar is.
3. Controleer of Klanten zichtbaar is.
4. Controleer of Gebruikers & rollen zichtbaar is.
5. Controleer of API-sleutels zichtbaar is.
6. Controleer of Auditlog en Foutenlog zichtbaar zijn.
7. Controleer of Account zichtbaar is.
8. Controleer of Werkvoorraad niet beschikbaar is.
9. Open API-sleutels en controleer of het beheerscherm wordt weergegeven.

### 7.2 Operationele rollen

1. Log in met een testaccount met de rol Analist.
2. Controleer of Dashboard, Werkvoorraad en Account zichtbaar zijn.
3. Controleer of API-sleutels en overige beheerfuncties ontbreken.
4. Herhaal deze controle voor Senior analist. Controleer dat Security Coordinator en SOC-teamleider zonder analisttoewijzing geen werkvoorraad zien.

### 7.3 Overige rollen

Controleer voor de volgende rollen of uitsluitend Dashboard en Account beschikbaar zijn:

- Klant.
- Accountmanager.
- Ticket Intake Officer.
- System Owner.

### 7.4 Verplichte 2FA

1. Gebruik een testaccount waarvoor 2FA verplicht is maar nog niet is ingesteld.
2. Log in.
3. Controleer of uitsluitend Account beschikbaar is.
4. Controleer of beheerpagina's en werkvoorraad niet geopend kunnen worden.
5. Voltooi de 2FA-configuratie.
6. Controleer of de normale rolgebonden navigatie beschikbaar komt.

### 7.5 Directe API-toegang

Het verbergen van navigatielinks is niet voldoende voor autorisatie.

Controleer daarom ook met een onbevoegd testaccount of directe verzoeken naar beheerendpoints worden geweigerd.

Voor API-sleutelbeheer omvat dit onder andere:

```http
GET /api/v1/keys
GET /api/v1/keys/scopes
GET /api/v1/keys/{id}
POST /api/v1/keys
POST /api/v1/keys/{id}/revoke
```

Verwacht wordt dat een geldige, maar onbevoegde gebruiker geen toegang krijgt.

De bijbehorende API-controles zijn opgenomen in `tests/smoke.mjs`.

### 7.6 Toetsenbordnavigatie

1. Druk op Tab om door de beschikbare menulinks te navigeren.
2. Controleer of de focus zichtbaar is.
3. Druk op Enter om een geselecteerde pagina te openen.
4. Controleer of de actieve link `aria-current="page"` krijgt.
5. Controleer bij tabletbreedte of het navigatiemenu via de knop Menu openen bereikbaar is.
6. Controleer of het menu sluit na het selecteren van een pagina.

Deze stappen vormen de handmatige verificatieprocedure. De resultaten moeten bij uitvoering afzonderlijk worden vastgelegd.

## 8. Integratie en testresultaten

### 8.1 Integratie US-04 en US-03

**Datum:** 14 december 2026
**Mergecommit:** `d84b866`

De featurebranch van US-03 is gesynchroniseerd met develop, inclusief de werkvoorraadfunctionaliteit van US-04.

De volgende onderdelen zijn gecombineerd:

- Werkvoorraadpagina.
- API-sleutelbeheer.
- Rolgebonden navigatie.
- Navigatietests.
- Smoketests van beide tickets.

De oude demo-alertfunctionaliteit is niet opnieuw geïntroduceerd.

De rolverdeling van US-04 is behouden en uitgebreid met de API-sleutelroute voor beheerders.

| Controle                                              | Resultaat                   |
| ----------------------------------------------------- | --------------------------- |
| Mergeconflicten                                       | Opgelost                    |
| Frontendbuild                                         | Geslaagd                    |
| Frontendtests                                         | 61 van 61 geslaagd          |
| Backendbuild                                          | Geslaagd met waarschuwingen |
| Formatteringscontrole samengevoegde frontendbestanden | Geslaagd                    |
| Git diff-controle                                     | Geslaagd                    |

### 8.2 Aanvullende statuscorrectie US-03

**Datum:** 14 december 2026
**Commit:** `fad0025`

Na de statuscorrectie van API-sleutelbeheer is de volledige frontendtestsuite opnieuw uitgevoerd.

| Controle                      | Resultaat          |
| ----------------------------- | ------------------ |
| Frontendbuild                 | Geslaagd           |
| Frontendtests                 | 67 van 67 geslaagd |
| Navigatietests                | Geslaagd           |
| Nieuwe API-sleutelstatustests | 6 van 6 geslaagd   |
| Gefaalde frontendtests        | 0                  |
| Overgeslagen frontendtests    | 0                  |

De statuscorrectie heeft geen wijzigingen aangebracht in de bestaande rolverdeling.

De volledige API-smoketest en handmatige integratieverificatie moeten nog opnieuw worden uitgevoerd voor de definitieve oplevering.

## 9. Routes die pas na verdere realisatie beschikbaar komen

De onderstaande routes bestaan nog niet als afzonderlijke gerealiseerde navigatieroutes.

De navigatie toont die routes zodra hun schermen en serverrechten beschikbaar zijn.

De namen en rolverdeling zijn voorstellen en worden vastgesteld binnen de verdere realisatie van de procesfunctionaliteit, US-45 en US-48.

| Voorstel route      | Doel                                                  | Verwachte rollen                     | Afhankelijkheid                                |
| ------------------- | ----------------------------------------------------- | ------------------------------------ | ---------------------------------------------- |
| Intake              | Nieuwe meldingen beoordelen en als ticket registreren | Ticket Intake Officer                | Ticketmodel en intake-endpoints                |
| Werkvoorraad-acties | Toegewezen tickets onderzoeken en bijwerken           | Analist, Senior analist              | Actieformulieren, toewijzing en procesrechten  |
| Coördinatie         | Tickets toewijzen, prioriteren en escaleren           | Security Coordinator, SOC-teamleider | Toewijzings- en escalatierechten               |
| Systeemtickets      | Tickets bekijken en opvolgen voor eigen systemen      | System Owner                         | Systeem-eigenaarkoppeling en objectautorisatie |
| Teamoverzicht       | Bezetting en voortgang van het SOC-team               | SOC-teamleider                       | Rapportage-endpoints                           |

De bestaande werkvoorraadlijst en detailweergave vallen onder US-04 en zijn reeds gerealiseerd.

De toekomstige werkvoorraad-acties verwijzen naar aanvullende operationele handelingen, niet naar de bestaande lijstweergave.

## 10. Nieuwe navigatieroute toevoegen

Bij het toevoegen van een nieuwe route wordt de volgende werkwijze gevolgd:

1. Realiseer het bijbehorende scherm.
2. Realiseer en controleer de backendrechten.
3. Voeg een sleutel toe aan `NavigationKey`.
4. Voeg het label en de href toe aan `navigationItems`.
5. Voeg de route toe aan `allowedPages` op basis van de bijbehorende serverbevoegdheid.
6. Voeg de bijbehorende pagina toe in `Workspace.tsx`.
7. Actualiseer de verwachte routes in `navigation.test.ts`.
8. Voeg positieve en negatieve autorisatietests toe.
9. Actualiseer de navigatietabel in dit document.
10. Controleer de frontendbuild en regressietests.

Een route wordt pas beschikbaar gemaakt wanneer de functionaliteit en vereiste autorisatie zijn gerealiseerd.

## Referenties

- [Rollen en autorisatie](ROLES.md)
- [API-sleutelbeheer](API_KEYS.md)
- [Werkvoorraad](WORKQUEUE.md)
- [Alertdetails](ALERT_DETAILS.md)
- [US-03 – API-sleutels beheren](https://trello.com/c/VLEFdDFz)
- [US-45 – Procesrollen, autorisatie en navigatie](https://trello.com/c/4bK0Jydi)
