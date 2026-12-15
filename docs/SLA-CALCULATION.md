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

- **US-39** levert de beleidsversie en de reactie-, afhandel- en
  waarschuwingstermijnen per organisatie. Bevestig ook of waarschuwing
  en overschrijding op de grens beginnen, en of afronding exact op de
  deadline op tijd is. De berekening verlangt deze keuzes expliciet.
- **US-07/37 en US-38** leveren de bevestigde start- en eindmomenten.
  Bij afsluiten moet de integratie het resultaat inclusief beleidsversie
  opslaan. Een bestaand resultaat behoudt zo de oorspronkelijke cijfers.
- **US-04/06/09** kunnen de afzonderlijke deadlines, statussen en
  metingen gebruiken nadat beleid en tijdstippen beschikbaar zijn.
  Toegang en tenantselectie blijven bij de aanroepende feature.

## Testbewijs

| Kaarttest | Dekking in `SlaCalculatorTests` | Resterende verificatie |
| --- | --- | --- |
| US-08-T01 | Twee organisaties, verschillende versies en onderscheiden startmomenten voor reactie en afhandeling. | Ophalen van toepasselijk US-39-beleid. |
| US-08-T02 | Ingevulde en ontbrekende tijdstippen, deadlines, resterende tijd en status. | Koppeling aan alert en onderzoek en weergave van de indicator. |
| US-08-T03 | Eén tick vóór, op en na grenzen, veranderde waarschuwingstijd en expliciete grensregels. | Testen met de bevestigde meetregels. |
| US-08-T04 | Een eerder resultaat behoudt versie, deadline en status na berekening met ander beleid. | Opslag en teruglezen van het historische resultaat op SQL Server. |
