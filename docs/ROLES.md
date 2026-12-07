# Rolcatalogus en SOC-procesrollen (US-45A)

Dit document beschrijft welke rolwaarden het platform accepteert, hoe de SOC-procesrollen uit US-45A zich verhouden tot de bestaande rollen, en wat iedere rol op dit moment mag. Het is bedoeld voor de frontend en voor de vervolgstories US-45 en US-48.

## 1. Rolwaarden

Een gebruiker heeft precies één rol in `AppUser.Role`. De backend accepteert alleen de onderstaande waarden, exact zoals geschreven (hoofdlettergevoelig). Iedere andere waarde geeft `400`.

| Rolwaarde | Soort | 2FA verplicht | Herkomst |
| --- | --- | --- | --- |
| `Analist` | Intern | Ja | Sprint 1 |
| `Senior analist` | Intern | Ja | Sprint 1 |
| `Beheerder` | Intern | Ja | Sprint 1 |
| `Klant` | Extern | Nee | Sprint 1 |
| `Accountmanager` | Extern | Nee | Sprint 1 |
| `Ticket Intake Officer` | Intern | Ja | US-45A |
| `Security Coordinator` | Intern | Ja | US-45A |
| `System Owner` | Intern | Ja | US-45A |
| `SOC-teamleider` | Intern | Ja | US-45A |

De waarden staan centraal in `backend/Soc.Business/Models/SocRoles.cs` (`SocRoles.All` en `SocRoles.InternalRoles`). In de frontend staan ze in `frontend/src/types/soc.ts` (type `Role`) en `frontend/src/types/domain.ts` (keuzelijst in gebruikersbeheer). Wijzig deze drie plekken altijd samen.

`@soc.demo`-accounts zijn in demo-modus vrijgesteld van de 2FA-plicht. Voor alle andere accounts met een interne rol is 2FA verplicht voordat ze klantgegevens kunnen zien.

## 2. Mapping van de procesrollen (te bevestigen teamkeuze)

US-45A noemt zes procesrollen. Vier daarvan zijn nieuwe rolwaarden. Twee vallen samen met een bestaande rol, zodat er geen dubbele rollen met dezelfde rechten ontstaan.

| Procesrol uit US-45A | Rolwaarde | Toelichting |
| --- | --- | --- |
| Ticket Intake Officer | `Ticket Intake Officer` | Nieuwe rolwaarde |
| Security Analyst | `Analist` (en `Senior analist`) | Bestaande analistrol. Er is geen aparte waarde `Security Analyst`; die wordt geweigerd. |
| Security Coordinator | `Security Coordinator` | Nieuwe rolwaarde |
| System Owner | `System Owner` | Nieuwe rolwaarde |
| SOC-teamleider | `SOC-teamleider` | Nieuwe rolwaarde |
| Systeembeheerder | `Beheerder` | Bestaande beheerrol. Er is geen aparte waarde `Systeembeheerder`; die wordt geweigerd. |

**Status:** deze mapping is een voorstel en moet nog door het team worden bevestigd. Wordt een van de twee samengevoegde rollen toch een aparte waarde, voeg die dan toe aan `SocRoles` en aan de frontendtypes, en pas deze tabel aan.

## 3. Wat iedere rol nu mag

US-45A voegt alleen rolwaarden toe. Er zijn geen nieuwe procesrechten bedacht. Rechten volgen uit de bestaande controles:

| Controle | Rollen | Gebruikt voor |
| --- | --- | --- |
| `SocService.Admin()` | Alleen `Beheerder` | Gebruikers, klanten, audit, foutenlog en API-sleutels beheren |
| `SocService.Analyst()` | `Analist`, `Senior analist` | Analistfunctionaliteit |
| Klanttoegang via `RoleAssignment` | Alle rollen met een toegewezen klant | Werkruimtes en klantgegevens binnen de toegewezen klanten |

De vier nieuwe rollen vallen niet onder `Admin()` of `Analyst()`. Zij kunnen dus inloggen, hun account beheren en de klanten zien waaraan ze zijn gekoppeld, maar krijgen geen beheer- of analistrechten. In de frontend zien zij alleen **Dashboard** en **Account**. Dat is bewust: zonder goedgekeurde procesrechten geldt *deny by default*. De navigatie per rol staat in [NAVIGATION.md](NAVIGATION.md).

Een rolwijziging door een beheerder werkt direct, ook in een bestaande sessie, omdat de backend de rol bij ieder verzoek uit de database leest.

## 4. Testdekking

`tests/smoke.mjs` (sectie US-45A) controleert voor iedere nieuwe rol:

- dat een beheerder de rol kan toekennen en de gebruiker kan inloggen met die rol;
- `403` op `users`, `audit`, `errors` en `keys`, en bij het aanmaken van gebruikers en klanten;
- `403` wanneer de gebruiker zichzelf via `PATCH users/{id}` tot `Beheerder` probeert te maken;
- dat 2FA verplicht is voor accounts buiten `@soc.demo`;
- dat een rolwijziging via `PATCH users/{id}` en `POST users/{id}/access` direct zichtbaar is in een bestaande sessie;
- `400` voor onbekende waarden (`SecurityAnalyst`, `Security Analyst`, `Systeembeheerder`, `ticket intake officer`, `admin`) via `POST users`, `PATCH users/{id}` en `POST users/{id}/access`.

`backend/Soc.Tests/RoleValidationTests.cs` legt de catalogus en de uitkomst van `Admin()` en `Analyst()` per rol vast.

## 5. Vervolgscope

Buiten US-45A vallen:

- procesrechten per rol, zoals intake, werkvoorraad en ticketrechten (US-45);
- object- en toewijzingsautorisatie (US-48);
- meerdere rollen per gebruiker en nieuwe tabellen.

Bij US-45 moet ook worden afgestemd hoe deze rollen aansluiten op de rollenmatrix in TO §8.2. Die noemt nu alleen Analyst, Senior Analyst, Customer, Account Manager en Administrator.

`AppUser.Role` heeft in `Soc.Data` nog de standaardwaarde `"Analist"` als tekst. `Soc.Data` kan `SocRoles` uit `Soc.Business` niet gebruiken zonder de laagindeling om te draaien. Verplaats de catalogus naar `Soc.Data` als dat later nodig is.
