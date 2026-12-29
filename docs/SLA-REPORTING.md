# US-09 SLA-rapportage

`SlaReport.Summarize` gebruikt de resultaten van US-08 en groepeert
de cijfers per organisatie en beleidsversie. De aanroepende service
levert de toegestane scopes vanuit centrale autorisatie en levert
per meting één resultaat. Voor afgesloten onderzoeken gebruikt de
service het opgeslagen resultaat wanneer dat aanwezig is. Voor andere
tickets gebruikt de service dezelfde afhandelmeting en dezelfde geldende
deadline als de werkvoorraad, inclusief een opgeslagen afwijking.

## Werkafspraken voor de rapportage

- De geselecteerde periode begint inclusief en eindigt exclusief.
  De reactiemeting valt in de periode van haar startmoment. Voor
  afhandeling geldt haar eigen startmoment.
- Het percentage op tijd is op tijd afgerond gedeeld door alle afgeronde
  metingen en open overschrijdingen. Open metingen binnen de deadline
  tellen pas mee zodra ze een uitkomst hebben.
- De gemiddelde verstreken tijd betreft afgeronde metingen. Bij een
  lege meetgroep blijven percentage en gemiddelde leeg.
- Oude uitkomsten behouden de versie van hun oorspronkelijke beoordeling.
  De actuele beleidsversie komt uit de geversioneerde deploymentconfiguratie
  tot de SLA-beleidsbron uit US-39 beschikbaar is.
- Extra SLA-export is alleen onderdeel van de oplevering na een
  expliciete afspraak.

`SlaReportTests` gebruikt een vooraf berekende dataset met periodegrenzen,
verschillende beleidsversies, bestaande overschrijdingen, open metingen en
verboden organisatie- en scopecombinaties. De SQL-workflowtest laat zien
dat een teamleider cijfers voor de toegewezen klant krijgt en dat een
vreemde klant wordt geweigerd. Het dashboard gebruikt de bestaande
klantselectie en geeft grenzen van de gekozen kalenderdagen in UTC door.

## Testbewijs

| Onderdeel | Dekking in deze PR |
| --- | --- |
| Actuele afspraken per klant | De API-smoketest controleert de actieve versie en aparte meetgroepen. |
| Periode, aantallen en percentages | `SlaReportTests` gebruikt een vooraf berekende dataset met periodegrenzen, open overschrijdingen en lege resultaten. |
| Versies, klantgrenzen en afwijkende deadline | `SlaPolicyCatalogTests`, de SQL-workflowtest en `tests/smoke.mjs` toetsen het gekozen beleid, weigering van een vreemde klant en de afhandelmeting bij een afwijking. |
