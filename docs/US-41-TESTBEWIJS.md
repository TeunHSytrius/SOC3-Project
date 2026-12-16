# US-41 beveiligingscontroles

## Gegevens en opslag

| Gegevens | Bestaande bescherming | Controle |
| --- | --- | --- |
| Identity-wachtwoord | Identity bewaart de wachtwoordhash in de gebruikerstabel. | De SQL Server-test leest de hash terug en verifieert het juiste en een onjuist synthetisch wachtwoord via Identity. |
| Identity-authenticatorsleutel | `ProtectedUserStore` versleutelt de waarde met ASP.NET Core Data Protection. | De SQL Server-test controleert de opgeslagen waarde en leest de sleutel terug via Identity. |
| Sleutelmateriaal voor Data Protection | De persistente sleutelmap kan nieuwe sleutels beschermen met een RSA-certificaat dat buiten Git wordt aangeleverd. | `ConfiguredCertificateEncryptsPersistedKeysAndAllowsRestart` leest het sleutelbestand en verifieert herstel na herstart. |
| `Alert.RawPayload`, `Alert.NormalizedPayload`, IP-adressen en observables | Vertrouwelijke klantgegevens. Payloads kunnen identificerende informatie en door bronnen meegestuurde secrets bevatten. | Scherm toegang af met de bestaande tenant- en scopebinding. Controleer databaseopslag, back-ups en logstromen met synthetische payloads. |
| Onderzoekstekst, tijdlijn, bewijsinhoud en klantcontracten | Vertrouwelijke klantgegevens. Onderzoekstekst en bewijs kunnen persoonsgegevens of infrastructuurdetails bevatten. | Controleer versleuteling van de opslag en herstel met synthetische data. Houd bij lees- en exporttests de bestaande klantgrens aan. |
| Roltoewijzingen, accountgegevens en auditrecords | Intern en vertrouwelijk. Identiteiten, klantrelaties en auditdetails geven informatie over de organisatie. | Controleer de bestaande toegang en beperk diagnoses tot de noodzakelijke metadata. |

## Testbewijs per criterium

| Test-ID | Herbruikbare controle | Resterend bewijs |
| --- | --- | --- |
| US-41-T01 | `TransportSecurityTests.DirectTls12SetsHeadersAndSecureCookies` controleert de TLS 1.2-verbinding en de toegestane protocollen van Kestrel. De proxytests controleren HTTPS-afdwinging en doorgestuurde headers. De app weigert optionele SQL-versleuteling buiten de demo. De SQL Server-test controleert versleuteling van de gebruikte sessie. | Deploymentcontrole als TLS op een externe reverse proxy eindigt. |
| US-41-T02 | `TransportSecurityTests.ProductionIdentityPersistsAHashAndAProtectedAuthenticatorKey` controleert de Identity-opslag op SQL Server. | Database- en back-upversleuteling en herstelbewijs van de deployment. |
| US-41-T03 | Transporttests leveren bewijs voor headers, cookies en proxyconfiguratie. | Aanvullend bewijs voor rollen, tenantisolatie, invoer, CSRF en afhankelijkheden per feature. |
| US-41-T04 | `TransportSecurityTests.ProductionRefusesDemoConfiguration` controleert de configuratiescheiding. `ApiDiagnosticPrivacyTests.DiagnosticsDoNotIncludeSyntheticCredentialsOrRequestData` controleert de API-diagnostiek bij succes en een fout. | Controleer overige logstromen, waaronder database-, proxy- en startup-logs, in een representatieve deployment. |
| US-41-T05 | Gebruik bovenstaande controles in de bewijsmatrix. | Koppel bewijs aan alle geaccepteerde productfeatures vóór definitieve acceptatie. |

## Dreigingsmodel voor de huidige code

| Grens | Risico | Maatregel en controle |
| --- | --- | --- |
| Browser en reverse proxy | Onversleuteld verkeer, onbetrouwbare doorgestuurde headers of sessiecookies die buiten HTTPS worden verstuurd. | De productieconfiguratie vereist HTTPS, accepteert doorgestuurde headers van de ingestelde proxy en zet beveiligde cookies. Controleer ook de externe TLS-terminatie per deployment. |
| API naar klantgegevens | Een gebruiker krijgt via een andere scope toegang tot alerts of onderzoeken. | Controleer de actieve rol, klant en scope via de bestaande autorisatie. Hergebruik de SQL Server-tests voor verkeerde scopes en klanten. |
| Onvertrouwde invoer en alertpayloads | Invoer wordt uitgevoerd als SQL of als script weergegeven. | Gebruik parameterbinding voor waarden, begrens invoer en houd alertpayloads als tekst in de interface. Gebruik de API-, frontend- en CSRF-tests bij de betrokken features. |
| Identity en sleutelopslag | Wachtwoorden, 2FA-sleutels of sleutelmateriaal worden leesbaar buiten de applicatie. | Identity gebruikt gehashte wachtwoorden en versleutelde authenticatorsleutels. Bewaar sleutelbestanden en back-ups in de beschermde deploymentopslag. |
| Technische logs en afhankelijkheden | Gevoelige waarden lekken via foutmeldingen of kwetsbare packages. | Gebruik gestructureerde fouttypes en trace-ID’s, voer de tests met synthetische waarden uit en controleer de package-audits. |

## Verificatie van opslag op een niet-demo-omgeving

Behandel vrije tekst, payloads, bewijs en logs met klantcontext volgens
de bovenstaande classificatie. Leg bewaartermijnen en leesrechten vast
voor de features die deze gegevens verwerken.

Wanneer de SQL Server-omgeving Transparent Data Encryption gebruikt,
controleert een databasebeheerder de versleuteling vanuit de SOC-database:

```sql
SELECT encryption_state
FROM sys.dm_database_encryption_keys
WHERE database_id = DB_ID();
```

Verwacht `3` voor een versleutelde database. Verifieer de toegankelijkheid
van het certificaat en de privésleutel vanuit afzonderlijk beschermde
back-upopslag. Herstel een versleutelde testback-up op een geïsoleerde
testinstantie en lees synthetische alerts, onderzoeken en bewijsgegevens
terug via een bevoegde account. Controleer ook een geweigerde leesactie.
[Microsoft Learn over SQL Server TDE](https://learn.microsoft.com/en-us/sql/relational-databases/security/encryption/transparent-data-encryption?view=sql-server-ver16)

## Dependencycontrole

Voer de audit op de te beoordelen commit uit:

```bash
dotnet package list --project SOC3.slnx --vulnerable --include-transitive
cd frontend
npm audit
```

De hertest op 16 december 2026 meldde geen bekende kwetsbaarheden
in NuGet, inclusief transitieve dependencies, of in de npm-audit.
De OpenAPI-route is gecontroleerd via de bestaande Kestrel-test.

De backend gebruikt .NET 10-patchversies voor Identity, EF Core en
PKCS en een bijgewerkte OpenAPI-parser. Houd de ASP.NET Core-runtime bij
deployment ten minste op versie 10.0.16. Bouw containerimages met actuele
basisimages via `docker compose build --pull` en controleer daarna de
effectieve runtimeversie op de deployment.

- [Identity-beveiligingsadvies](https://github.com/advisories/GHSA-fq9x-gv3c-8fxr) en [Identity-storeadvies](https://github.com/advisories/GHSA-47j5-f64q-w7xc)
- [OpenAPI-beveiligingsadvies](https://github.com/advisories/GHSA-v5pm-xwqc-g5wc)
- [PKCS-beveiligingsadvies](https://github.com/advisories/GHSA-846f-f764-76mx) en [aanvullend PKCS-advies](https://github.com/advisories/GHSA-2fmv-rv2c-59x7)
