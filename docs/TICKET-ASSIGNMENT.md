# US-06 Ticket toewijzen

De toewijzingsservice gebruikt de bestaande klant- en scopebinding, ticketstatus
en `RowVersion`. De aanroepende feature levert een bevoegde scope en haalt
op de server de deadline en beleidsversie uit US-08. Een afwijkende deadline
vereist een motivatie. Toewijzing en audit worden samen opgeslagen.

Een ticket kan meerdere gekoppelde alerts hebben. De workflow levert
server-side de alert-ID na controle van de volledige classificatie. De
toewijzingsservice controleert de ticket- en scopebinding van die alert
en accepteert `Investigate` en `ConfirmedIncident`. De audit bewaart de
gekozen alert-ID. De deadlinebron bij meerdere alerts moet nog worden
afgesproken. Toewijzing is beschikbaar voor open tickets en tickets in
onderzoek. De service zet het ticket op `UnderInvestigation`.

Het formulier en de actie vereisen de koppeling met US-08. De werkvoorraad
moet volgens US-04/45/48 aan de bevoegde System Owner het toegewezen ticket
tonen. Op het huidige `develop` en in de open werkvoorraad-PR #89
krijgt deze rol een 403. Stem de wijziging van de gedeelde roltoegang af
en test de toegang met een toegewezen en een vreemd ticket.
`TicketAssignmentValidationTests` controleert de bevoegdheden en
`TicketAssignmentServiceTests` toetst de opslag, deadline, audit en
versiecontrole met een beleidsfixture op SQL Server.
