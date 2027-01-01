# Operationele objectautorisatie

De goedgekeurde [US-45-rechtenmatrix](ROLES.md) is leidend. De API haalt bij ieder beschermd verzoek de actuele gebruiker op via `SocService.UserAsync`. Daar gelden accountstatus, sessie en de verplichte 2FA. Platformbeheer verleent geen werkvoorraadrecht.

`OperationalAccess` vertaalt de effectieve scoperollen uit `RolePolicy` naar scopes voor een handeling en naar zichtbare alerts voor lijst en detail. De bestaande lijst gebruikt de selectie vóór filters, sortering en paginering. De gedeelde EF-context begrenst de selectie op tenant. Samengestelde foreign keys borgen dat scope, ticket en gekoppeld onderzoek in dezelfde context liggen.

Classificatie gebruikt dezelfde zichtbaarheid zonder de beperkte System Owner-weergave en controleert afzonderlijk of de analist het ticket en de melding toegewezen heeft gekregen. Overdracht toetst de processtatus en zoekt een actieve coördinator in dezelfde scope. Tickettoewijzing selecteert een alert binnen de scopes waarin de actor mag toewijzen. De mutatie toetst ook ticketstatus, de exacte gekoppelde alert, rijversie en de System Owner in dezelfde scope. SLA-rapportage beperkt haar query tot de toegewezen teamleiderscopes.

De API behoudt de bestaande statuscodes. Zonder sessie volgt 401. Ontbrekende verplichte 2FA of ontbrekend algemeen recht kan 403 geven. Een onzichtbaar object binnen een objectroute geeft dezelfde 404 als een onbekend object. Toekomstige zoek- en exportroutes moeten de serverselectie gebruiken vóór records worden gematerialiseerd.
