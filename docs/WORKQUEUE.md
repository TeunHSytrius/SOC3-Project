# Werkvoorraad-API (US-04)

Dit document beschrijft de gedeelde lijstquery voor de werkvoorraad: het endpoint, de filters, de rol- en objecttoegang en de audit. Het is bedoeld voor de frontend en voor vervolgstories die records aan de werkvoorraad toevoegen.

## 1. Endpoint

`GET /api/v1/workqueue`

Vereist een ingelogde sessie. Interne rollen moeten 2FA hebben ingesteld; `@soc.demo`-accounts zijn in demo-modus uitgezonderd.

| Parameter | Type | Standaard | Betekenis |
| --- | --- | --- | --- |
| `organizationId` | GUID | alle toegewezen klanten | Beperkt tot één klant. Een klant waar je geen toegang toe hebt geeft `403`. |
| `status` | `New`, `PendingReview`, `UnderReview`, `Escalated`, `Dismissed`, `Resolved` | open alerts | Zonder status worden alleen open alerts getoond (alles behalve `Dismissed` en `Resolved`). |
| `priority` | `Low`, `Moderate`, `High`, `Urgent`, `Immediate` | alle | Alerts zonder prioriteit vallen buiten een prioriteitsfilter. |
| `from`, `to` | ISO 8601-tijdstip met tijdzone | geen | Inclusieve grenzen op de ontvangsttijd. De frontend zet een gekozen dag om naar het begin en einde van die dag in lokale tijd. |
| `sort` | `newest`, `oldest` | `newest` | Sortering op ontvangsttijd. |
| `page` | 1–500 | 1 | Paginanummer. |
| `pageSize` | 1–100 | 25 | Aantal records per pagina. |

Alle filters zijn te combineren. Een onbekende waarde, `from` na `to` of een pagina buiten het bereik geeft `400`. Waarden zijn hoofdlettergevoelig en getallen worden niet als status of prioriteit geaccepteerd.

### Antwoord

```json
{
  "items": [
    {
      "id": "…",
      "number": "ALT-1001",
      "organizationId": "…",
      "organizationName": "Atlas Health",
      "scopeId": "…",
      "title": "Verdachte VPN-aanmelding",
      "source": "Microsoft Sentinel",
      "status": "New",
      "priority": null,
      "ownerId": null,
      "ownerName": null,
      "receivedAt": "2026-12-01T08:00:00+00:00",
      "deadline": null,
      "slaStatus": null,
      "ticketId": null
    }
  ],
  "page": 1,
  "pageSize": 25,
  "totalCount": 1
}
```

Ontbrekende waarden blijven `null` en worden nooit ingevuld. Een lege titel of bron wordt ook `null`. `ownerName` komt uit de gebruiker achter `ownerId`; is die niet te vinden, dan blijft het `null`. `slaStatus` blijft `null` tot US-08 de SLA-indicator levert. `ticketId` verwijst naar het gekoppelde ticket voor de detailroute van US-05.

## 2. Rol- en objecttoegang

De toegang staat op één plek: `WorkQueueService.ViewFor(role)`.

| Rol | Werkvoorraad |
| --- | --- |
| `Analist` (Security Analyst) | Alleen eigen toegewezen werk: de alert, het ticket of het onderzoek heeft deze gebruiker als eigenaar. |
| `Senior analist`, `Security Coordinator`, `SOC-teamleider` | Alle alerts in de toegewezen klanten en scopes. |
| `Beheerder`, `Klant`, `Accountmanager`, `Ticket Intake Officer`, `System Owner` | Geen toegang (`403`). |

**Status:** deze verdeling is een voorstel en geldt tot de rechtenmatrix van US-45 is bevestigd. Een rol zonder regel krijgt geen toegang (*deny by default*).

Klantisolatie: de query loopt alleen over actieve klanten en scopes waaraan de gebruiker via `RoleAssignment` gekoppeld is (`SocService.Workspaces`). Iedere klant heeft een eigen databaseschema, dus records van andere klanten kunnen niet in het resultaat komen.

De werkvoorraad is alleen-lezen. Er is geen vrije zelftoewijzing en geen automatische FIFO-toewijzing; toewijzing volgt de rolprocedure van de proceskaarten.

## 3. Paginering over klanten

Iedere klant levert zijn eerste `page × pageSize` records in de gekozen volgorde. De service voegt die samen in dezelfde volgorde als SQL Server, inclusief de GUID-volgorde bij gelijke tijden, en neemt daaruit de gevraagde pagina. `totalCount` is de som van de tellingen per klant. Daarom is `page` begrensd op 500.

## 4. Audit

Iedere geslaagde raadpleging schrijft een platformauditregel:

| Veld | Waarde |
| --- | --- |
| `Action` | `Werkvoorraad geraadpleegd` |
| `Actor` | ID van de gebruiker |
| `TenantId` | het `organizationId`-filter, of leeg |
| `Target` | bijvoorbeeld `status=New;priority=*;sort=newest;page=1;results=1` |

De auditregel bevat geen titels, namen of andere klantinhoud.

## 5. Frontend

| Bestand | Rol |
| --- | --- |
| `features/workqueue/workQueue.ts` | Types, labels, badgekleuren en `workQueuePath()` (filters naar querystring) |
| `services/workQueueService.ts` | `loadWorkQueue()` |
| `features/workqueue/useWorkQueue.ts` | Laadt een pagina en negeert verouderde antwoorden. Toestanden: laden, fout (met opnieuw proberen) en klaar. |
| `features/workqueue/WorkQueuePage.tsx` | Pagina `/alerts` met filters, tabel, paginering, en lege, fout- en laadtoestand |
| `features/workqueue/WorkQueueDashboard.tsx` | De 5 nieuwste openstaande records op het dashboard |
| `features/workqueue/WorkQueueDetails.tsx` | Detailweergave van een record uit de lijst. Volledige details en geschiedenis volgen uit US-05. |

Het klantfilter is de klantkeuze in de kop van de app (`state.org`). De navigatie toont Werkvoorraad alleen voor de rollen uit §2.

## 6. Tests

`backend/Soc.Tests/WorkQueueTests.cs`:

- unittests voor de rolverdeling, `403` voor rollen zonder werkvoorraad en `400` voor ongeldige invoer;
- SQL Server-integratietests (met `SOC_SQL_TEST_CONNECTION`) voor eigen toewijzing per rol, klantisolatie, gecombineerde en lege filters, sortering en paginering over twee klanten, ontbrekende waarden, en de audit zonder eigenaarswijziging.
