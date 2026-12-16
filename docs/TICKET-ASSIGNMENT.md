# US-06 Ticket toewijzen

De toewijzingsservice gebruikt de bestaande klant- en scopebinding, ticketstatus
en `RowVersion`. De aanroepende feature levert een bevoegde scope en haalt
op de server de deadline en beleidsversie uit US-08. Een afwijkende deadline
vereist een motivatie. Toewijzing en audit worden samen opgeslagen.

Voor tests geldt één gekoppelde alert per ticket. `Alert.Triage` moet
`Investigate` of `ConfirmedIncident` zijn, de uitkomsten die volgens het
TO naar onderzoek leiden. Toewijzing is beschikbaar voor open tickets
en tickets in onderzoek. De service zet het ticket op `UnderInvestigation`.

Het formulier en de actie vereisen de koppeling met US-08. De werkvoorraad
moet volgens US-04/45/48 aan de bevoegde System Owner het toegewezen ticket
tonen. `TicketAssignmentValidationTests` controleert de bevoegdheden en
`TicketAssignmentServiceTests` toetst de opslag, deadline, audit en
versiecontrole met een beleidsfixture op SQL Server.
