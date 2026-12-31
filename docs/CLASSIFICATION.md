# Classificatie van meldingen (US-07)

Dit document beschrijft hoe een toegewezen analist een melding beoordeelt en een bevestigd incident doorzet naar de Security Coordinator. Het is bedoeld voor de frontend en voor US-06, US-10 en US-38, die op de classificatie aansluiten.

## 1. Uitgangspunten

| Bron                | Regel                                                                                                                                                 |
| ------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------- |
| FO §4.1             | Vier uitkomsten: false positive, verwacht gedrag, nader onderzoek en bevestigd incident.                                                              |
| FO AC-04            | De uitkomst wordt niet opgeslagen zonder toelichting.                                                                                                 |
| US-46B-datacontract | Classificeren gebeurt in `PendingReview` of `UnderReview`. Vanuit beoordeling kan een alert naar `Escalated`.                                         |
| US-37, TO 1.5 §4.2  | Na de intake staat de melding op `PendingReview`, met de analist als eigenaar van de melding en van een open ticket. Classificatie begint pas daarna. |

Niet in scope: een onderzoek aanmaken (US-10), prioriteren en toewijzen (US-06) en afsluiten (US-38).

## 2. Velden en waarden

Alle velden zijn verplicht. Waarden zijn hoofdlettergevoelig. De lijsten staan in `ClassificationRules.cs` en, voor de schermteksten, in `classification.ts`.

| Veld        | Waarden                                                                                                               | Opslag op `Alert`        | Status                      |
| ----------- | --------------------------------------------------------------------------------------------------------------------- | ------------------------ | --------------------------- |
| Uitkomst    | `FalsePositive`, `ExpectedActivity`, `Investigate`, `ConfirmedIncident`                                               | `Triage`                 | Volgens FO en TO            |
| Categorie   | `Malware`, `Phishing`, `UnauthorizedAccess`, `DataLeak`, `NetworkAttack`, `Vulnerability`, `PolicyViolation`, `Other` | `ClassificationCategory` | **Voorstel, te bevestigen** |
| Ernst       | `Low`, `Medium`, `High`, `Critical`                                                                                   | `ClassificationSeverity` | **Voorstel, te bevestigen** |
| Impact      | `None`, `Limited`, `Significant`, `Severe`                                                                            | `ClassificationImpact`   | **Voorstel, te bevestigen** |
| Bevindingen | Tekst, maximaal 4000 tekens                                                                                           | `ClassificationFindings` | —                           |
| Toelichting | Tekst, maximaal 2000 tekens                                                                                           | `ClassificationReason`   | Verplicht volgens FO AC-04  |

`ClassifiedAt` en `ClassifiedById` leggen tijdstip en analist vast. Is `ClassifiedAt` leeg, dan is de classificatie niet volledig, ook als `Triage` uit oudere gegevens een waarde heeft. `Triage` blijft tekst met dezelfde waarden, zodat de controle van US-06 blijft werken.

Ernst is het oordeel van de analist over de dreiging. De prioriteit bepaalt de coordinator in US-06; US-07 wijzigt die niet.

Bestaande klantschema's krijgen de kolommen vóór de overgang naar gedeelde opslag via `004_AlertClassification`, na `003_InvestigationSlaHistory` van US-08. Bestaande waarden blijven De gedeelde workflowtabellen van US-46 krijgen de kolommen via `003_AlertClassification` in `workflow.__SocWorkflowMigrations`, na `002_InvestigationSlaHistory` van US-08. Elke gedeelde migratie wordt afzonderlijk gecontroleerd en uitgevoerd als die nog ontbreekt. Een database met alleen de SLA-migratie krijgt dus nog steeds de classificatiekolommen. Een nieuwe database maakt `workflow.Alerts` direct met deze kolommen aan en registreert beide migraties. Een bestaande database wordt bijgewerkt bij de volgende start van de demo of met `migrate-shared-tenant-storage` (zie [INSTALLATIE.md](INSTALLATIE.md)). De upgrade controleert de kolomdefinities voordat de migratie wordt geregistreerd en is veilig te herhalen.lommen toe.

## 3. Overgangen

| Uitkomst                        | Alertstatus na opslaan | Vervolg                                                                                                |
| ------------------------------- | ---------------------- | ------------------------------------------------------------------------------------------------------ |
| Bevestigd incident              | `UnderReview`          | De analist kan doorzetten. De alert wordt `Escalated` en de coordinator wordt eigenaar van het ticket. |
| Nader onderzoek                 | `UnderReview`          | De toelichting is de onderzoeksbehoefte voor US-10.                                                    |
| False positive, verwacht gedrag | `UnderReview`          | De melding blijft bewaard en open, zie §6.                                                             |

Zolang de melding niet is doorgezet, kan de analist de classificatie aanpassen. Iedere keer komt er een regel in de tickethistorie en de audit.

De eerste classificatie legt ook `FirstHandledAt` vast, tenzij een eerdere stap al een eerste behandeling heeft geregistreerd. Daarmee stopt de reactietijdmeting van US-08 (TO §9.1).

### Aansluiting op US-06

De coordinator kan een ticket alleen toewijzen als de gekozen melding een volledige classificatie heeft: een uitkomst `Investigate` of `ConfirmedIncident`, `ClassifiedAt`, een toelichting en `FirstHandledAt`. Een uitkomst zonder tijdstip of toelichting, bijvoorbeeld uit oudere gegevens, wordt geweigerd met `409`. `ClassificationServiceTests.ClassifiedIncidentCanBeAssignedByTheCoordinator` test de keten van classificeren, doorzetten en toewijzen.

## 4. Rechten

| Situatie                                              | Resultaat                          |
| ----------------------------------------------------- | ---------------------------------- |
| Toegewezen `Analist` of `Senior analist`, na intake   | Classificeren en doorzetten        |
| Senior analist die niet is toegewezen                 | Lezen; classificeren geeft `403`   |
| Coordinator of teamleider binnen de scope             | Lezen; classificeren geeft `403`   |
| System Owner, ook als eigenaar van het ticket (US-06) | Lezen en classificeren geven `403` |
| Niet-toegewezen analist, andere klant of andere scope | `404`                              |
| Nog niet door de intake doorgezet, of al doorgezet    | `409`                              |

De System Owner ziet in de beperkte werkvoorraad van US-06 alleen ticket- en SLA-gegevens. Bevindingen en toelichting van de analist horen daar niet bij; de detailweergave toont het classificatiepaneel dan ook niet.

Toegewezen betekent dat de gebruiker eigenaar is van de alert én het ticket. Na het doorzetten leidt de coordinator het ticket en verliest een analist de toegang, volgens [WORKQUEUE.md](WORKQUEUE.md) §3.

## 5. Endpoints

Alle paden beginnen met `/api/v1/workqueue/{organizationId}/{alertId}/classification`.

| Methode | Pad         | Resultaat                                                                                                                |
| ------- | ----------- | ------------------------------------------------------------------------------------------------------------------------ |
| `GET`   | —           | De classificatie, `canClassify`, `canHandover`, beschikbare coordinators en de versies                                   |
| `POST`  | —           | Slaat de classificatie op. `400` bij ongeldige invoer, `409` bij een verouderde `alertRowVersion`                        |
| `POST`  | `/handover` | Zet een bevestigd incident door met `coordinatorId`, `explanation`, `alertRowVersion` en `ticketRowVersion`. Geeft `204` |

De classificatie, de tickethistorie en de klantaudit worden samen opgeslagen. Auditacties: `Classificatie geraadpleegd`, `Melding geclassificeerd` en `Ticket overgedragen naar coordinator`.

## 6. Open punten

1. **Ruis afsluiten.** US-07-AC04 vereist een bevestigde afsluitroute voor `FalsePositive` en `ExpectedActivity`. Tot die bevestiging blijft de melding open en is dit onderdeel van T04 geblokkeerd.
2. **Waarden.** De lijsten voor categorie, ernst en impact zijn een voorstel en moeten door het team of de opdrachtgever worden bevestigd. Tot dan is T02 geslaagd met voorlopige waarden.
3. **Senior analist.** Bevestigen of een senior ook zonder toewijzing mag classificeren.
4. **Nader onderzoek.** US-06 accepteert `Investigate` en `ConfirmedIncident` voor toewijzing. US-07 zet alleen `ConfirmedIncident` door, omdat US-10 het onderzoek start. Het team bevestigt of een coordinator ook een ticket met `Investigate` mag toewijzen dat niet is doorgezet.
5. **Eerste behandeling.** Classificeren vult `FirstHandledAt` als die nog leeg is. TO §12.3 laat nog open wat als eerste behandeling geldt; het team bevestigt deze keuze.
6. **Rechten US-45.** De werkvoorraad bepaalt de leesbare objecten zonder de beperkte ticketweergave. Voor schrijven controleert `ClassificationService` daarnaast `RolePolicy.AllowsAsync` voor `ClassifyAlert` in de concrete tenant en scope en de actuele objecttoewijzing.
7. **Workflowcontract US-37.** US-37 staat nog niet op `develop`. De controles op status, eigenaar en ontvanger staan daarom in `ClassificationService` en volgen hetzelfde contract. De SQL-tests leggen de toestand na de intake vast met een fixture. Na de merge van US-37 gebruiken service en tests het gedeelde `WorkflowTransitionService` en de echte intake.
8. **Technisch ontwerp.** TO 1.5 beschrijft US-07 nog niet: routes (§7.1), API-contract, velden (§6.1), auditacties (§8.4), upgrades (§10.2) en verificatie (§11) ontbreken. TO 1.5 §6 beschrijft nog schema's per klant; sinds US-46 (#93) gebruikt `develop` gedeelde tabellen met `TenantId`, en US-07 volgt `develop`. Dit document levert de input voor die TO-update.
