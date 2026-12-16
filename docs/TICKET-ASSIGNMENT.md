# US-06 Ticket toewijzen

De toewijzingsservice gebruikt de bestaande klant- en scopebinding, ticketstatus
en `RowVersion`. De aanroepende feature levert een bevoegde scope en haalt
op de server de deadline en beleidsversie uit US-08. Een afwijkende deadline
vereist een motivatie. Toewijzing en audit worden samen opgeslagen.

Een ticket kan meerdere gekoppelde alerts hebben. De workflow levert
server-side de alert-ID na controle van de volledige classificatie. De
toewijzingsservice controleert de ticket- en scopebinding van die alert
en accepteert `Investigate` en `ConfirmedIncident`. De audit bewaart de
gekozen alert-ID. De deadline komt uit de afhandelmeting van het ticket. Toewijzing is beschikbaar voor open tickets en tickets in
onderzoek. De service zet het ticket op `UnderInvestigation`.

`TicketAssignmentValidationTests` controleert de bevoegdheden en
`TicketAssignmentServiceTests` toetst de opslag, deadline, audit en
versiecontrole met een beleidsfixture op SQL Server.

De Coordinator kiest vanuit een geclassificeerde melding een beschikbare
System Owner, prioriteit en eventueel een gemotiveerde afwijkende
deadline. De server gebruikt de gekozen melding voor de gecontroleerde
classificatie. In het huidige model geldt een opgeslagen triage-uitkomst
`Investigate` of `ConfirmedIncident` als bewijs van classificatie. Er is
nog geen afzonderlijk veld voor volledigheid.

De SLA-deadline loopt vanaf ticketaanmaak, ongeacht welke gekoppelde alert
de Coordinator opent. Een System Owner krijgt werkvoorraadtoegang voor
eigen toegewezen tickets in bevoegde scopes. De bestaande lijst- en
detailfilters handhaven die grens ook na overdracht.
