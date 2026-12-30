# US-08 SLA-berekening

`SlaCalculator.Assess` levert reactie- en afhandelmetingen uit één
versie van het beleid voor de opgegeven organisatie. De aanroeper levert
per meting het startmoment, eventueel het eindmoment en het peilmoment.
Alerts en onderzoeken kunnen dezelfde berekening gebruiken met hun eigen
lifecycle-tijdstippen.

De berekening gebruikt verstreken tijd en bewaart de beleidsversie,
grensregels en het peilmoment in het resultaat. Een meting zonder
startmoment heeft lege tijden en status `NotStarted`. Bij een afgeronde
meting is het eindmoment het meetpunt. Anders is dat het peilmoment.
Resterende tijd onder nul geeft de overschrijding weer.

## Integratieafspraken

- **Beleid** levert de beleidsversie en de reactie-, afhandel- en
  waarschuwingstermijnen per organisatie. Voor deze oplevering gebruikt
  de applicatie de versiegeschiedenis uit de deploymentconfiguratie.
- **Reactie.** `AssessAlertResponse` meet van ontvangst (`Alert.CreatedAt`)
  tot de eerste behandeling (`Alert.FirstHandledAt`), conform TO §9.1
  en de bevestigde afspraak. Tot de eerste behandeling loopt de
  meting door tot het peilmoment.
- **Afhandeling.** De voorlopige meting loopt vanaf ticketaanmaak tot
  afsluiten. De afsluitactie in US-38 kan
  `InvestigationSlaHistory.StageAsync` aanroepen op de tenantcontext
  waarin het onderzoek wordt afgesloten. Gebruik de bevoegde scope en sla
  het onderzoek en resultaat samen op met `SaveChangesAsync`. Bij
  gelijktijdige wijzigingen beschermt de bestaande `RowVersion` beide.
  Een volgende aanroep met dezelfde scope geeft het opgeslagen resultaat
  terug, inclusief de oorspronkelijke deadlines en beleidsversie.
- **US-04/06/09** kunnen de afzonderlijke deadlines, statussen en
  metingen gebruiken nadat beleid en tijdstippen beschikbaar zijn.
  Voor de React-weergave zet `SlaIndicatorDto.FromAssessment` het
  berekende resultaat om naar `SlaIndicatorData` voor `SlaIndicator`.
  Toegang en tenantselectie blijven bij de aanroepende feature.

SLA-resultaten staan in `workflow.Investigations.HistoricalSlaResultJson`.
Volg voor bestaande installaties de
[workflowmigratie](INSTALLATIE.md#workflowgegevens-overzetten-naar-gedeelde-tabellen).
Bestaande resultaten worden overgenomen. Oude onderzoeken zonder resultaat
krijgen er pas een als betrouwbare lifecycle- en beleidsgegevens beschikbaar zijn.

## Testbewijs

| Kaarttest | Dekking in `SlaCalculatorTests` | Resterende verificatie |
| --- | --- | --- |
| US-08-T01 | Twee organisaties, verschillende versies en onderscheiden startmomenten voor reactie en afhandeling. | Versiekeuze via `SlaPolicyCatalogTests` en de SQL-workflowtest. |
| US-08-T02 | Ingevulde en ontbrekende tijdstippen, afzonderlijke deadlines, status en resterende tijd in de DTO. `slaIndicator.test.ts` controleert de weergavegegevens. | De API-smoketest controleert de status in de lijst en beide metingen in het detail; de SQL-workflowtest controleert dezelfde afwijkende deadline in lijst, detail en rapportage. |
| US-08-T03 | Eén tick vóór, op en na grenzen, veranderde waarschuwingstijd en expliciete grensregels. | De voorlopige grensregels hieronder wachten op bevestiging door US-39. |
| US-08-T04 | Een eerder resultaat behoudt versie, deadline en status na berekening met ander beleid. `InvestigationSlaHistoryTests` controleert ook upgrade, opslag en teruglezen op SQL Server. | De daadwerkelijke afsluitactie valt onder US-38. |

## Tijdelijke beleidsbron en meetcontract

Zolang het klantcontract uit US-39 nog geen afzonderlijke termijnen en
versies levert, leest de applicatie een versiegeschiedenis uit de
deploymentconfiguratie. Er is geen beheerinterface. Voeg een nieuwe
configuratieregel toe voor een beleidswijziging en behoud oudere regels.
De tijdelijke bron kiest de versie op het startmoment van elke meting.
Het toevoegen van een latere versie wijzigt eerdere metingen niet zolang
de oorspronkelijke versies beschikbaar en ongewijzigd blijven. Vervang
de configuratiebron zodra US-39 het klantbeleid levert.

Voorbeeld van configuratie voor een synthetische klant:

```json
{
  "Sla": {
    "Policies": {
      "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee": [
        {
          "Version": "example-v1",
          "EffectiveFrom": "2026-12-01T00:00:00Z",
          "ResponseMinutes": 60,
          "ResponseWarningMinutes": 15,
          "ResolutionMinutes": 1440,
          "ResolutionWarningMinutes": 60
        }
      ]
    }
  }
}
```

Buiten demo zijn klantversies verplicht om deadlines te berekenen. Zonder
versie meldt de rapportage de ontbrekende meting en biedt de werkvoorraad
geen toewijzing met een verzonnen deadline aan. Demo gebruikt de
bestaande reactietermijn per klant en één dag voor afhandeling.

TO §9.1 beschrijft reactietijd vanaf ontvangst tot de eerste behandeling.
Voor deze PR meten we afhandeltijd vanaf het aanmaken van het ticket tot
het afsluiten van het onderzoek. Een bestaande sluitdatum van het ticket dient als
eindmoment bij oudere dossiers zonder onderzoeksafsluiting. De
afhandeldeadline is één tijdstip per ticket, ook bij meerdere alerts.
Waarschuwing en overschrijding gelden vanaf hun grens. Afronding exact op
de deadline telt als op tijd. De rapportage gebruikt UTC en telt open
overschrijdingen als te laat. Reeds vastgelegde onderzoeksresultaten
behouden hun oorspronkelijke versie en geldende deadline. Voor open
tickets gebruiken de indicator en rapportage de opgeslagen ticketdeadline
als die er is, inclusief een gemotiveerde afwijking. De reactiemeting
blijft per alert. De lijst toont reactie voor een losse alert en
afhandeling voor een gekoppeld ticket.

US-39 en de workflow moeten nog bevestigen welke start- en stopmomenten,
grensregels en versieregels definitief gelden. De code en tests gebruiken
de hierboven beschreven werkafspraken tot die bevestiging er is.
