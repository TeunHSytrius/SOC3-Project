# Rolgebonden navigatie (US-45B)

Dit document beschrijft welke navigatie iedere rol nu ziet, hoe je die navigatie demonstreert, en welke routes pas na de echte ticketworkflow komen. De rolwaarden zelf staan in [ROLES.md](ROLES.md).

> De navigatie is een hulpmiddel in de UI en geen beveiligingsgrens. De backend controleert bij ieder verzoek zelf de rechten.

## 1. Contract

Alle navigatie komt uit `frontend/src/app/navigation.ts`:

| Onderdeel | Doel |
| --- | --- |
| `navigationItems` | Alle bestaande routes met label en `href` |
| `roleNavigation` | Per rol de routes die in het menu staan. Het type `Record<Role, ...>` dwingt af dat iedere rol een regel heeft. |
| `allowedPages(user)` | De routes van de rol. Zonder ingestelde 2FA is dat alleen Account. Een onbekende rol krijgt Dashboard en Account. |
| `getNavigation(user)` | De menu-items voor `AppShell` |
| `canOpenPage(user, page)` | Afscherming in `Workspace.tsx`. Een pagina die niet in het menu staat, wordt niet getoond. |

Het dashboardblok Werkvoorraad gebruikt `canOpenPage(user, 'alerts')`, zodat menu, pagina's en dashboard niet uit elkaar kunnen lopen.

## 2. Huidige routes per rol

| Rol | Dashboard `/` | Werkvoorraad `/alerts` | Klanten `/customers` | Gebruikers & rollen `/users` | Auditlog `/audit` | Foutenlog `/errors` | Account `/account` |
| --- | :-: | :-: | :-: | :-: | :-: | :-: | :-: |
| Beheerder | ✓ | – | ✓ | ✓ | ✓ | ✓ | ✓ |
| Analist | ✓ | ✓ | – | – | – | – | ✓ |
| Senior analist | ✓ | ✓ | – | – | – | – | ✓ |
| Klant | ✓ | – | – | – | – | – | ✓ |
| Accountmanager | ✓ | – | – | – | – | – | ✓ |
| Ticket Intake Officer | ✓ | – | – | – | – | – | ✓ |
| Security Coordinator | ✓ | ✓ | – | – | – | – | ✓ |
| System Owner | ✓ | – | – | – | – | – | ✓ |
| SOC-teamleider | ✓ | ✓ | – | – | – | – | ✓ |
| 2FA nog niet ingesteld (alle rollen) | – | – | – | – | – | – | ✓ |

Werkvoorraad toont echte records uit `GET /api/v1/workqueue` (US-04). De link volgt precies de rollen die de API toelaat, zie [WORKQUEUE.md](WORKQUEUE.md). De Beheerder is platformbeheerder en heeft geen werkvoorraad.

## 3. Demonstreren

**Met fixtures (geautomatiseerd).** `frontend/tests/navigation.test.ts` heeft een vaste testgebruiker per rol. De tests controleren de zichtbare links, de verborgen links, de afscherming van pagina's en de 2FA-situatie.

```bash
cd frontend
npm test
```

**In de browser.** De demo-initialisatie maakt alleen accounts aan voor de bestaande rollen (zie README §4.1). Zo test je een procesrol:

1. Log in als `teun@soc.demo` (Beheerder).
2. Maak onder **Gebruikers & rollen** een `@soc.demo`-account aan met de gewenste rol. In demo-modus is daarvoor geen 2FA nodig.
3. Log in met dat account en controleer de links uit de tabel hierboven. `System Owner` ziet bijvoorbeeld alleen Dashboard en Account, `SOC-teamleider` ook Werkvoorraad.

**Toetsenbord (desktop en tablet).**

1. Druk op Tab: de focus gaat langs de menulinks in de volgorde van de tabel hierboven.
2. Druk op Enter op een link: die pagina opent en de link krijgt `aria-current="page"`.
3. Op tabletbreedte bereik je eerst de knop **Menu openen**. Enter opent het menu, Tab gaat door de links, en kiezen sluit het menu.

## 4. Routes die pas na de echte ticketworkflow komen

De onderstaande routes bestaan **nog niet**. Ze staan daarom niet in `roleNavigation` en zijn niet als gerealiseerd aangeduid. De namen en de verdeling zijn een voorstel. Ze worden vastgesteld in US-45, samen met de backendrechten (US-45) en de objectautorisatie (US-48).

| Voorstel route | Doel | Verwachte rollen | Hangt af van |
| --- | --- | --- | --- |
| Intake | Nieuwe meldingen beoordelen en als ticket registreren | Ticket Intake Officer | Ticketmodel en intake-endpoints |
| Werkvoorraad-acties | Toegewezen tickets onderzoeken en bijwerken vanuit de werkvoorraad (de lijst zelf bestaat sinds US-04) | Analist, Senior analist | Actieformulieren van de proceskaarten, toewijzing |
| Coördinatie | Tickets toewijzen, prioriteren en escaleren | Security Coordinator, SOC-teamleider | Toewijzings- en escalatierechten |
| Systeemtickets | Tickets bekijken en opvolgen voor eigen systemen | System Owner | Koppeling tussen systeem en eigenaar, objectautorisatie |
| Teamoverzicht | Bezetting en voortgang van het SOC-team | SOC-teamleider | Rapportage-endpoints |

Zo voeg je een route toe:

1. Bouw de pagina.
2. Zorg dat het backend-endpoint de rechten zelf controleert.
3. Voeg een sleutel toe aan `NavigationKey` en `navigationItems`.
4. Zet de sleutel bij de juiste rollen in `roleNavigation`.
5. Voeg een `case` toe in `Workspace.tsx`.
6. Werk `expectedLinks` bij in `navigation.test.ts` en de tabel in dit document.
