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
- **Reactie.** `AssessAlertResponse` meet van ontvangst (`Alert.CreatedAt`)
  tot de eerste behandeling (`Alert.FirstHandledAt`), conform TO §9.1
  en de bevestigde afspraak. Tot de eerste behandeling loopt de
  meting door tot het peilmoment.
- **Afhandeling.** De start, de stop en de afhandeltermijn moeten nog
  worden bevestigd. US-38 roept `InvestigationSlaHistory.StageAsync` aan op de tenantcontext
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

De tenantupgrade voegt met `003_InvestigationSlaHistory` een nullable
opslagveld toe. Voer bij bestaande installaties de
`upgrade-tenant-schemas`-procedure uit vóór de applicatie de bijgewerkte
tenantmodellen gebruikt. Oude onderzoeken krijgen pas een resultaat
wanneer betrouwbare lifecycle- en beleidsgegevens beschikbaar zijn.

## Testbewijs

| Kaarttest | Dekking in `SlaCalculatorTests` | Resterende verificatie |
| --- | --- | --- |
| US-08-T01 | Twee organisaties, verschillende versies en onderscheiden startmomenten voor reactie en afhandeling. | Ophalen van toepasselijk US-39-beleid. |
| US-08-T02 | Ingevulde en ontbrekende tijdstippen, afzonderlijke deadlines, status en resterende tijd in de DTO. `slaIndicator.test.ts` controleert de weergavegegevens. | Koppeling aan alerts en onderzoeken via de gebruikende features. |
| US-08-T03 | Eén tick vóór, op en na grenzen, veranderde waarschuwingstijd en expliciete grensregels. | Testen met de bevestigde meetregels. |
| US-08-T04 | Een eerder resultaat behoudt versie, deadline en status na berekening met ander beleid. `InvestigationSlaHistoryTests` controleert ook upgrade, opslag en teruglezen op SQL Server. | De daadwerkelijke afsluitactie valt onder US-38. |
