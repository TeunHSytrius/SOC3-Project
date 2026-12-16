# US-41 beveiligingscontroles

## Gegevens en opslag

| Gegevens | Bestaande bescherming | Controle |
| --- | --- | --- |
| Identity-wachtwoord | Identity bewaart de wachtwoordhash in de gebruikerstabel. | De SQL Server-test leest de hash terug en verifieert het juiste en een onjuist synthetisch wachtwoord via Identity. |
| Identity-authenticatorsleutel | `ProtectedUserStore` versleutelt de waarde met ASP.NET Core Data Protection. | De SQL Server-test controleert de opgeslagen waarde en leest de sleutel terug via Identity. |
| Sleutelmateriaal voor Data Protection | De installatiehandleiding beschrijft de persistente sleutelmap en toegangsrechten van het serviceaccount. | Controleer de inrichting van de sleutelmap en back-up in de gekozen deployment. |
| Ruwe en genormaliseerde alertpayloads, onderzoekstekst en bewijsstukken | Deze opslaglocaties vragen classificatie per veld en beoordeling van de toegangs- en opslagvereisten. | Leg met het team vast welke opslaggebieden gevoelige gegevens bevatten en toets daarna opslag en bevoegd teruglezen. |

## Testbewijs per criterium

| Test-ID | Herbruikbare controle | Resterend bewijs |
| --- | --- | --- |
| US-41-T01 | `TransportSecurityTests.DirectTls12SetsHeadersAndSecureCookies` controleert de TLS 1.2-verbinding en de toegestane protocollen van Kestrel. De proxytests controleren HTTPS-afdwinging en doorgestuurde headers. | Deploymentcontrole als TLS op een externe reverse proxy eindigt. |
| US-41-T02 | `TransportSecurityTests.ProductionIdentityPersistsAHashAndAProtectedAuthenticatorKey` controleert de Identity-opslag op SQL Server. | Bevestigde classificatie, resterende opslagversleuteling en sleutelbeheer op de deployment. |
| US-41-T03 | Transporttests leveren bewijs voor headers, cookies en proxyconfiguratie. | Aanvullend bewijs voor rollen, tenantisolatie, invoer, CSRF en afhankelijkheden per feature. |
| US-41-T04 | `TransportSecurityTests.ProductionRefusesDemoConfiguration` controleert de configuratiescheiding. `ApiDiagnosticPrivacyTests.DiagnosticsDoNotIncludeSyntheticCredentialsOrRequestData` controleert de API-diagnostiek bij succes en een fout. | Controleer overige logstromen, waaronder database-, proxy- en startup-logs, in een representatieve deployment. |
| US-41-T05 | Gebruik bovenstaande controles in de bewijsmatrix. | Koppel bewijs aan alle geaccepteerde productfeatures vóór definitieve acceptatie. |
