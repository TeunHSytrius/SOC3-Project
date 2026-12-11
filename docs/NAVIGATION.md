# Rolgebonden navigatie (US-45B)

Dit document beschrijft welke navigatie iedere rol nu ziet, hoe je die navigatie demonstreert, en welke routes pas na de echte ticketworkflow komen. De rolwaarden zelf staan in [ROLES.md](ROLES.md).

> De navigatie is een hulpmiddel in de UI en geen beveiligingsgrens. De backend controleert bij ieder verzoek zelf de rechten.

## 1. Contract

Alle navigatie komt uit `frontend/src/app/navigation.ts`:

| Onderdeel | Doel |
| --- | --- |
| `navigationItems` | Alle bestaande routes met label en `href` |
| `allowedPages(user, tenantId)` | Gebruikt de door de backend berekende `permissions`. Bij verplichte 2FA-instelling blijft Account over. Ontbrekende bevoegdheden geven alleen de basisnavigatie. |
| `getNavigation(user, tenantId)` | De menu-items voor `AppShell` |
| `canOpenPage(user, page, tenantId, scopeId)` | Controleert of een pagina binnen de gekozen klantcontext kan worden geopend. Bij een gekozen scope controleert de functie ook die afbakening. |

`canViewDemoAlerts` leest uit hetzelfde contract, zodat het menu, de pagina's en de alerts-demo niet uit elkaar kunnen lopen.

Bij een analistrol verschijnt Alerts binnen de toegewezen klantcontext. De bestaande alerts zijn demo-inhoud op klantniveau. Operationele endpoints controleren zowel klant als scope. Het Auditlog vereist een afzonderlijke platformbevoegdheid.

## 2. Huidige routes per rol

| Rol | Dashboard `/` | Alerts `/alerts` | Klanten `/customers` | Gebruikers & rollen `/users` | Auditlog `/audit` | Foutenlog `/errors` | Account `/account` |
| --- | :-: | :-: | :-: | :-: | :-: | :-: | :-: |
| Platformbeheerder zonder aanvullende rechten | ✓ | – | ✓ | ✓ | – | ✓ | ✓ |
| Analist | ✓ | ✓ | – | – | – | – | ✓ |
| Senior analist | ✓ | ✓ | – | – | – | – | ✓ |
| Klant | ✓ | – | – | – | – | – | ✓ |
| Accountmanager | ✓ | – | – | – | – | – | ✓ |
| Ticket Intake Officer | ✓ | – | – | – | – | – | ✓ |
| Security Coordinator | ✓ | – | – | – | – | – | ✓ |
| System Owner | ✓ | – | – | – | – | – | ✓ |
| SOC-teamleider | ✓ | – | – | – | – | – | ✓ |
| 2FA nog niet ingesteld (alle rollen) | – | – | – | – | – | – | ✓ |

Alerts toont demofixtures uit US-04A en US-05A bij een geselecteerde klant met een actieve werkvoorraadbevoegdheid. De navigatie gebruikt daarvoor `permissions.workQueueScopes` uit `auth/me`. Zodra een scherm een specifieke scope selecteert, kan het dezelfde navigatiefunctie met tenant en scope aanroepen. Bij een platformbeheerder verschijnen extra links wanneer die bevoegdheden afzonderlijk zijn toegekend.

## 3. Demonstreren

**Met fixtures (geautomatiseerd).** `frontend/tests/navigation.test.ts` heeft een vaste testgebruiker per rol. De tests controleren de zichtbare links, de verborgen links, de afscherming van pagina's en de 2FA-situatie.

```bash
cd frontend
npm test
```

**In de browser.** De demo-initialisatie maakt alleen accounts aan voor de bestaande rollen (zie README §4.1). Zo test je een procesrol:

1. Log in als `teun@soc.demo` (Beheerder).
2. Maak onder **Gebruikers & rollen** een `@soc.demo`-account aan met de gewenste rol. In demo-modus is daarvoor geen 2FA nodig.
3. Log in met dat account en controleer dat alleen Dashboard en Account zichtbaar zijn.

**Toetsenbord (desktop en tablet).**

1. Druk op Tab: de focus gaat langs de menulinks in de volgorde van de tabel hierboven.
2. Druk op Enter op een link: die pagina opent en de link krijgt `aria-current="page"`.
3. Op tabletbreedte bereik je eerst de knop **Menu openen**. Enter opent het menu, Tab gaat door de links, en kiezen sluit het menu.

## 4. Routes die pas na de echte ticketworkflow komen

De onderstaande routes staan gepland voor de operationele ticketworkflow. De namen en rolverdeling zijn voorstellen en wachten op bevestiging van de procesrechten en objectautorisatie (US-48).

| Voorstel route | Doel | Verwachte rollen | Hangt af van |
| --- | --- | --- | --- |
| Intake | Nieuwe meldingen beoordelen en als ticket registreren | Ticket Intake Officer | Ticketmodel en intake-endpoints |
| Werkvoorraad | Toegewezen tickets onderzoeken en bijwerken | Analist, Senior analist | Echte tickets in plaats van demofixtures, toewijzing |
| Coördinatie | Tickets toewijzen, prioriteren en escaleren | Security Coordinator, SOC-teamleider | Toewijzings- en escalatierechten |
| Systeemtickets | Tickets bekijken en opvolgen voor eigen systemen | System Owner | Koppeling tussen systeem en eigenaar, objectautorisatie |
| Teamoverzicht | Bezetting en voortgang van het SOC-team | SOC-teamleider | Rapportage-endpoints |

Zo voeg je een route toe:

1. Bouw de pagina.
2. Zorg dat het backend-endpoint de rechten zelf controleert.
3. Voeg een sleutel toe aan `NavigationKey` en `navigationItems`.
4. Voeg de route toe aan `allowedPages` zodra de benodigde backendbevoegdheid beschikbaar is.
5. Voeg een `case` toe in `Workspace.tsx`.
6. Werk `expectedLinks` bij in `navigation.test.ts` en de tabel in dit document.
