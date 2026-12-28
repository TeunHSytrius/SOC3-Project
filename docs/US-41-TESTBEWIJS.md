# US-41 beveiligingscontroles

## Gegevens en opslag

| Gegevens | Bestaande bescherming | Controle |
| --- | --- | --- |
| Identity-wachtwoord | Identity bewaart de wachtwoordhash in de gebruikerstabel. | De SQL Server-test leest de hash terug en verifieert het juiste en een onjuist synthetisch wachtwoord via Identity. |
| Identity-authenticatorsleutel | `ProtectedUserStore` versleutelt de waarde met ASP.NET Core Data Protection. | De SQL Server-test controleert de opgeslagen waarde en leest de sleutel terug via Identity. |
| Sleutelmateriaal voor Data Protection | Buiten demo zijn een persistente map en RSA-certificaat verplicht. Onversleutelde sleutels uit een eerdere installatie worden herverpakt vóór opstart. | `ConfiguredCertificateEncryptsPersistedKeysAndAllowsRestart` en `ExistingPlaintextKeysMustBeRewrappedAndRemainUsable` controleren opslag, migratie en herstart. |
| `Alert.RawPayload`, `Alert.NormalizedPayload`, IP-adressen en observables | Vertrouwelijke klantgegevens. Payloads kunnen identificerende informatie en door bronnen meegestuurde secrets bevatten. | Scherm toegang af met de bestaande tenant- en scopebinding. Controleer databaseopslag, back-ups en logstromen met synthetische payloads. |
| Onderzoekstekst, tijdlijn, bewijsinhoud en klantcontracten | Vertrouwelijke klantgegevens. Onderzoekstekst en bewijs kunnen persoonsgegevens of infrastructuurdetails bevatten. | Controleer versleuteling van de opslag en herstel met synthetische data. Houd bij lees- en exporttests de bestaande klantgrens aan. |
| Roltoewijzingen, accountgegevens en auditrecords | Intern en vertrouwelijk. Identiteiten, klantrelaties en auditdetails geven informatie over de organisatie. | Controleer de bestaande toegang en beperk diagnoses tot de noodzakelijke metadata. |

## Opslagversleuteling en sleutelbeheer ter afstemming

1. **SQL Server.** Gebruik Transparent Data Encryption voor de gedeelde
   SOC-database. Daarmee vallen platformgegevens, klantdata in de
   afzonderlijke schema's en databaseback-ups onder databaseversleuteling.
   Gebruik de bestaande tenant- en scoperechten voor toegang via de
   applicatie. De databasebeheerder beheert en bewaart het TDE-certificaat
   en de privésleutel in afzonderlijk beveiligde opslag, samen met
   herstelhistorie. Bewaar eerdere certificaten zolang er bijbehorende
   back-ups worden bewaard.
   [Microsoft Learn over TDE en herstel](https://learn.microsoft.com/en-us/sql/relational-databases/security/encryption/transparent-data-encryption?view=sql-server-ver16)
2. **Bewijsbestanden en exports.** Gebruik afzonderlijke versleutelde
   bestandsopslag voor bestanden en hun back-ups. Beperk lees- en
   schrijftoegang tot bevoegde accounts en houd exports met klantgegevens
   binnen dezelfde opslagafspraken. SQL-back-ups en bestandsback-ups moeten
   samen een herstelbaar dossier opleveren.
3. **Applicatiesleutels.** Gebruik het configureerbare RSA-certificaat
   voor nieuwe Data Protection-sleutels. Lever certificaat en wachtwoord
   via de deploymentgeheimen aan. Beperk de sleutelmap tot de applicatie
   en bewaar die map en het certificaat in afzonderlijk beschermde,
   herstelbare opslag. Test bij certificaatvervanging dat gegevens onder
   eerder gebruikte sleutels leesbaar blijven.
   [Microsoft Learn over sleutelversleuteling](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-encryption-at-rest?view=aspnetcore-10.0)

Het voorstel behandelt payloads, onderzoekstekst, bewijs en
klantcontext in contracten, accounts en audits als vertrouwelijk.
Wachtwoorden blijven gehasht via Identity. Stem de opslagomgeving, de
beheerder per sleutelset en de bewaar- en herstelafspraken met het team af.

## Testbewijs per criterium

| Test-ID | Herbruikbare controle | Resterend bewijs |
| --- | --- | --- |
| US-41-T01 | Kestrel-, proxy- en cookietests; afwijzing van optionele SQL-versleuteling en `TrustServerCertificate=True`. Een echte SQL-verbinding slaagt met de verwachte hostnaam en faalt voor een afwijkende naam. | Verifieer de uiteindelijke SQL-certificaatketen en eventuele externe reverse proxy in de deployment. |
| US-41-T02 | Identity-opslag, weigering van ontbrekende opslagconfiguratie en leesbaarheid van bestaande beschermde waarden na herverpakken van sleutels. De deploymentcontrole weigert een onversleutelde SQL-database en accepteert de volledig versleutelde bron en de herstelde database. | In de uiteindelijke omgeving dezelfde TDE-controle uitvoeren en sleutelopslag en bewijsbestanden herstellen. |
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

Voer vóór ingebruikname de verplichte
[deploymentcontrole](INSTALLATIE.md#tls-en-proxyconfiguratie-voor-niet-demo-omgevingen) uit
met `scripts/verify-database-storage.sql`. Die vereist dat de
uiteindelijke SOC-database volledig versleuteld is (status `3`).
Volg TO §10.2 en T14
met synthetische gegevens en een lege, afzonderlijke SQL Server-instantie:

1. Leg de bestaande aantallen vast voor alerts en onderzoeken van twee
   klanten, de koppelingen naar hun bewijsbestanden en de hashes van de
   synthetische bestanden. Maak een volledige SQL-back-up en een
   bijbehorende back-up van de bewijsbestanden.
2. Haal het TDE-certificaat en de privésleutel op uit de herstelopslag.
   Herstel het certificaat op de lege instantie en herstel de volledige
   database. Herstel ook de bewijsbestanden.
3. Herhaal de controle op versleutelingsstatus, aantallen, bestandshashes en
   dossierkoppelingen. Lees beide dossiers terug met hun eigen testaccount.
   Controleer dat de verkeerde klant geen toegang krijgt. Controleer met
   de herstelde Data Protection-sleutelset ook bestaande 2FA-testgegevens.
4. Registreer commit, omgeving, datum, uitkomst en herstelduur. Gebruik
   testbewijs zonder klantgegevens, sleutels of verbindingsgegevens.
   T14 toetst herstel van de volledige database. Herstel van één
   klantschema is een afzonderlijke procedure.

### Geautomatiseerde databasecontrole

De native GitHub Actions-job voert `tests/restore-encrypted-db.sh` uit.
De deploymentcontrole weigert eerst de onversleutelde database. Daarna
versleutelt de job de tijdelijke database met synthetische gegevens, maakt
een back-up met checksum, importeert het testcertificaat op een tweede
SQL Server en herstelt de database daar. De test vergelijkt aantallen
platformgebruikers, klanten en migraties, draait `DBCC CHECKDB` en
controleert de versleutelingsstatus op de bron en na herstel. De omgevingsbeheerder
voert de herstelproef voor bewijsbestanden en de productiekeyset uit
op de uiteindelijk gekozen opslag.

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
