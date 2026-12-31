# US-06 Ticket toewijzen

De Security Coordinator kiest een System Owner binnen de klant en scope
van het ticket, een prioriteit en eventueel een afwijkende deadline. De
server valideert de huidige `RowVersion` en slaat de wijziging en audit
samen op. Na toewijzing staat het ticket op `UnderInvestigation`.

## Deadline en audit

Het klantbeleid levert de oorspronkelijke deadline. Het ticket bewaart
de geldende deadline in `Cases.Deadline`. Bij een afwijking is een
motivatie verplicht. De audit bewaart beide deadlines, de beleidsversie,
de gebruikte alert-ID en een aanduiding dat een motivatie is ingevuld.
De motivatie zelf staat in de interne tickettijdlijn.
De indicator en rapportage meten
afhandeling tegen de deadline op het ticket. De indicator laat bij een
afwijking ook de oorspronkelijke beleidsdeadline zien. Bij een nieuwe
toewijzing zonder afwijking geldt de beleidsdeadline.

## Classificatiecontract ter bevestiging

De alert waarmee de Coordinator de toewijzing opent moet aan dat ticket
en dezelfde scope gekoppeld zijn. Op basis van de huidige gegevens
controleren formulier en mutatie beide `FirstHandledAt` en een
opgeslagen uitkomst `Investigate` of `ConfirmedIncident`. Ook als er
meerdere alerts hangen, kan een andere alert de controles voor de
geselecteerde alert niet overnemen. De afhandeldeadline blijft per
ticket berekend.

US-07 levert de toelichting (`ClassificationReason`) en het signaal dat
de classificatie volledig is (`ClassifiedAt`). Formulier en mutatie
eisen die nu ook; een uitkomst zonder tijdstip of toelichting geeft
`409`. Zie [CLASSIFICATION.md](CLASSIFICATION.md) §3. Of de
geselecteerde alert mag leiden bij meerdere gekoppelde alerts, moet
US-37 nog bevestigen.

## Toegang System Owner

De werkvoorraad gebruikt de bestaande klant- en scopebinding en filtert
op de actuele ticketeigenaar. De eigenaar krijgt nummer, klant, status,
prioriteit, eigenaar, deadline en SLA-tijden van het eigen ticket.
Alertbron, vrije tekst, payload en alert- en tickethistorie zitten
buiten deze toegang. Bij gecombineerde rollen bepaalt de [werkvoorraadmatrix](WORKQUEUE.md#3-rol--en-objecttoegang) per object welke gegevens zichtbaar zijn.

## Testbewijs

| Kaarttest | Dekking in deze PR |
| --- | --- |
| US-06-T01 / AC01 | `TicketAssignmentValidationTests` controleert de Coordinator. `TicketAssignmentServiceTests` weigert onvolledig opgepakte of ongeldige alerts en toetst beide toegestane uitkomsten. De classificatietoelichting wacht op US-07/37. |
| US-06-T02 / AC02 | `TicketAssignmentValidationTests` controleert zelftoewijzing, rol, klant en scope. |
| US-06-T03 / AC03 | `TicketAssignmentServiceTests` verifieert de verplichte motivatie en de audit met beide deadlines. De SQL-workflowtest vergelijkt lijst, detail en rapportage. |
| US-06-T04 / AC04 | `WorkQueueTests` en `tests/smoke.mjs` controleren toewijzing, uitvoeringsstatus en beperkte werkvoorraadtoegang. |
| US-06-T05 / AC05 | `TicketAssignmentServiceTests` weigert een verouderde versie en verifieert dat geen extra auditregel wordt opgeslagen. |
