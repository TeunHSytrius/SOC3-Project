# US-46B — Datacontract voor alerts, tickets en onderzoeken

Dit document beschrijft het klantschemamodel uit US-46B en de bron voor
de migratie. Voor nieuwe workflowcode is het gedeelde schema
`workflow` met `TenantId` per record leidend.
[Datamodel en overgang](INSTALLATIE.md#workflowgegevens-overzetten-naar-gedeelde-tabellen)


Nieuwe workflowfuncties gebruiken het GUID-model in `TenantDbContext`. Elke tenant heeft een eigen schema in dezelfde SQL Server-database. `ResearchCase` blijft de EF-entiteit voor het ticket in de bestaande tabel `Cases`. Onderzoek krijgt een eigen entiteit `Investigation`.

## Bestaande modellen en identificatie

| Schema | Bestaand model | Regel voor nieuwe workflowfuncties |
| --- | --- | --- |
| `platform` | `Tenant`, `Scope`, `AppUser`, `RoleAssignment`, `ApiSource` met GUID-sleutels | `Tenant` kiest het fysieke schema. Een `Scope` bepaalt de werkruimte binnen die tenant. `AppUser` is de identiteit voor toewijzing. Autoriseer via de bestaande klant- en scopetoegang. |
| `domain` | `Alert`, `Ticket`, `Research`, `Customer`, `Employee` met int-sleutels | De bestaande tabellen en relaties blijven beschikbaar. `Customer` is een domeincontact en is via `CustomerOrganization` aan een of meer domeinorganisaties gekoppeld. `Employee` is een domeinmedewerker. Koppel beide via gecontroleerde gegevens aan respectievelijk de juiste tenantcontext en gebruiker. |
| `tenant_<guid>` | `Alerts`, `Cases`, `CaseEvents`, `Observables` met GUID-sleutels | De bestaande alert en case zijn het vertrekpunt voor de workflow. `ResearchCase` vervult de ticketrol. Gebruik `Investigations` voor onderzoeksstatus en -resultaat. |

De enumwaarden voor alertstatussen en prioriteiten hebben in beide modellen dezelfde namen. De domain-alert slaat zelf geen workflowstatus of prioriteit op. De domain-ticketentiteit slaat `SlaStatus` op. In de tenantvariant heeft het ticket een workflowstatus, inclusief `WaitingForCustomer`. De losse domain-`AssignmentStatus` wordt voor nieuwe alerts afgeleid van `OwnerId`. De status voor onderzoek staat los van de ticketstatus. SLA-statussen blijven voor de betreffende vervolgstories.

## ERD voor één klantschema

```mermaid
erDiagram
    TICKET o|--o{ ALERT : "groepeert binnen dezelfde scope"
    TICKET ||--o| INVESTIGATION : "heeft binnen dezelfde scope"
    ALERT {
        Guid Id PK
        Guid ScopeId FK "onderdeel van de ticketrelatie"
        Guid CaseId FK "optioneel"
        Guid OwnerId "optioneel"
        PriorityLevel Priority "optioneel"
        DateTimeOffset Deadline "optioneel"
        string Triage "optioneel"
        AlertStatus Status
    }
    TICKET {
        Guid Id PK
        Guid ScopeId UK "unieke combinatie met Id"
        Guid OwnerId "optioneel"
        PriorityLevel Priority "optioneel"
        DateTimeOffset Deadline "optioneel"
        TicketStatus Status
    }
    INVESTIGATION {
        Guid Id PK
        Guid ScopeId FK "onderdeel van de ticketrelatie"
        Guid CaseId FK "verplicht, uniek samen met ScopeId"
        Guid OwnerId "optioneel"
        bytes RowVersion
        InvestigationStatus Status
        DateTimeOffset CreatedAt
        DateTimeOffset CompletedAt "optioneel"
    }
```

- **Alert.** Een nieuwe melding krijgt `Status = New` en een verplichte `ScopeId`. `OwnerId`, `Priority`, `Deadline`, `Triage` en `CaseId` kunnen leeg blijven. Een ingevulde deadline ligt op of na `CreatedAt`.
- **Ticket.** Een ticket kan nul of meer alerts verzamelen. Een alert hoort bij maximaal één ticket. Een nieuw ticket begint als `Open`. Eigenaar, prioriteit en deadline mogen tijdens intake leeg zijn. Een ingevulde ticketdeadline ligt op of na `CreatedAt`. De database staat een leeg ticket toe zodat intake het ticket kan opslaan vóór de koppeling met een alert. Een workflow die aan het einde van intake een bronalert vereist, controleert dat in de afhandeling van intake.
- **Onderzoek.** De mapping kiest maximaal één onderzoek per ticket als doorlopend onderzoeksdossier. Extra handelingen horen in de tijdlijn. Als parallelle onderzoeken per ticket nodig blijken, moet die cardinaliteit eerst opnieuw worden afgesproken. Een nieuw onderzoek begint als `Open` en heeft direct een ticket. `Summary`, `Conclusion` en `CompletedAt` mogen leeg zijn. Onderzoeksvelden die historisch in `Cases` zijn opgeslagen blijven beschikbaar voor de integratie.
- **Klantgrens.** Een fysieke foreign key wijst naar `Cases` in hetzelfde SQL-schema. Voor alerts én onderzoeken verwijst `(ScopeId, CaseId)` naar `(ScopeId, Id)`. Beide delen moeten overeenkomen. Een ticket in een ander schema of een andere scope kan daardoor geen koppeling krijgen.
- **Toegangsgrens.** `ScopeId` en eventuele `OwnerId` worden door de aanroepende applicatie gevalideerd tegen `platform`. De applicatie kiest het klantschema op basis van de geautoriseerde tenant. De foreign keys tussen de workflowtabellen bewaken relaties binnen de gekozen databasecontext.

### Verantwoordelijkheid per entiteit

| Onderdeel | Leidend in de nieuwe workflow |
| --- | --- |
| Alert | Bronmelding, triage, alertprioriteit en de velden voor de eerste behandeling. `Alert.OwnerId` is de behandelaar van de melding. |
| Ticket | Processtatus, ticketprioriteit en `ResearchCase.Deadline` voor het ticket. `ResearchCase.OwnerId` is de ticketverantwoordelijke. `Owner` is een oud weergaveveld. Tijdlijnregels en observables blijven via het bestaande ticket-ID en de scope gekoppeld en vormen het gedeelde dossier. |
| Onderzoek | `Investigation.OwnerId` is de onderzoeksverantwoordelijke. `Investigation.Summary` en `Investigation.Conclusion` zijn leidend voor nieuwe onderzoeksgegevens. De gelijknamige velden op `ResearchCase` zijn historische waarden voor de integratie. Nieuwe onderzoeksfuncties schrijven hun samenvatting en conclusie op `Investigation`. |

Een lege verantwoordelijke betekent dat toewijzing nog moet volgen. Een
ingevulde verantwoordelijke verwijst naar de betreffende `AppUser`. De
aanroepende applicatie controleert de bevoegdheid voor de scope. Een deadline
voor de eerste alertbehandeling en een ticketdeadline worden afzonderlijk
vastgelegd. De vervolgstories bepalen hoe die worden berekend.

SQL Server vernieuwt `Investigation.RowVersion` bij elke update. Een wijziging
met een verouderde versie levert een `DbUpdateConcurrencyException` op. De
toekomstige onderzoeks-API geeft dan HTTP 409 terug en laat de gebruiker het
actuele onderzoek opnieuw laden, volgens hetzelfde patroon als voor alerts en
tickets.

### Statusovergangen voor vervolgstories

| Entiteit | Afgesproken verloop |
| --- | --- |
| Alert | `New` → `PendingReview` → `UnderReview`. Uit beoordeling kan een alert naar `Escalated` of `Dismissed`. Een geëscaleerde alert kan naar `Resolved`. |
| Ticket | `Open` → `UnderInvestigation` → `UnderReview` → `Resolved` → `Closed`. Vanuit onderzoek kan het ticket naar `WaitingForCustomer` en daarna terug naar `UnderInvestigation`. |
| Onderzoek | `Open` → `InProgress` → `Completed`. Bij afronden legt de workflow een conclusie en eindtijd vast. |

EF bewaart de statussen per entiteit als tekst. Het onderstaande voorstel
verbindt de velden met vijf procesfasen. Classificatie en toewijzing hebben
eigen velden en hoeven geen extra statuscode te krijgen. Stem de termen af
met het actuele TO voordat vervolgstories de overgangen afdwingen.

| Procesfase | Velden en status |
| --- | --- |
| Intake | Alert `New`, ticket `Open`. De koppeling en latere velden mogen nog leeg zijn. |
| Classificatie | Alert `PendingReview` / `UnderReview`. Leg triage en prioriteit vast. |
| Toewijzing | Leg de verantwoordelijke vast in het relevante `OwnerId`. |
| Onderzoek | Ticket `UnderInvestigation`, onderzoek `InProgress`. Het ticket kan tussentijds op de klant wachten. |
| Afronding | Onderzoek `Completed`, ticket na beoordeling `Resolved` en `Closed`. Alert eindigt in `Resolved` of wordt tijdens beoordeling `Dismissed`. |

## Koppelregels voor de US-46-integratie

1. Bepaal voor elk `domain.Customer` de juiste tenant en scope via de bevestigde organisatiekoppeling. Een klant met meerdere organisatiekoppelingen kan per record aanvullende context vereisen. Leg de gekozen GUID’s vast in een gecontroleerde koppeltabel.
2. Koppel `domain.Employee` expliciet aan `platform.AppUser` en controleer de roltoewijzing voor de betreffende scope. Bewaar ontbrekende of dubbelzinnige matches voor handmatige beoordeling.
3. Bewaar bestaande GUID’s uit klantschema’s. Geef een domeinrecord pas een nieuwe GUID nadat klant en scope vaststaan. Bewaar de bronentiteit en int-ID naast de nieuwe GUID zodat relaties reproduceerbaar kunnen worden gekoppeld. Gelijke int-nummers in verschillende tabellen zeggen op zichzelf niets over identiteit.
4. Maak van `domain.Ticket` een ticket en controleer de bestaande alertkoppeling. Koppel `domain.Research` via het gemapte ticket en verifieer dat de extra verwijzing naar de oude alert daarmee overeenstemt. Zet onderzoekstekst in het onderzoek. Neem bestaande `Cases`-onderzoeksvelden, events, observables, notities en bewijsstukken mee in de integratie. Laat conflicterende relaties en onbekende statuswaarden beoordelen.
5. Voeg bij bestaande klantschema’s `Investigations` met `RowVersion` en onderzoeksverantwoordelijke toe. Maak alertprioriteit en alertdeadline en de ticketeigenaar, de oude weergavenaam van de eigenaar en de ticketprioriteit nullbaar. Voeg de optionele `Cases.Deadline` en de controle op aanmaaktijd toe. Beoordeel daarnaast de CLR-naam `ResearchCase` en tabelnaam `Cases` bij de gezamenlijke overgang naar een consistente ticketnaam. Bewaar bestaande waarden. Zet bekende placeholderwaarden alleen om naar NULL na een bevestigde migratieregel. Controleer per tenant aantallen, sleutels, relaties en inhoud vóór en na de gezamenlijke upgrade.

US-46B levert de EF-mapping voor nieuw ingerichte klantschema’s. De gezamenlijke upgrade van gevulde installaties en het overzetten van domeinrecords vallen onder de resterende US-46-integratie. US-46A blijft de baseline voor `platform` en `domain`.

### Integratievolgorde US-46

1. Pas de platform- en domeinmigraties toe. Behoud bestaande Identity-records, tenant- en scope-ID’s en de platformregistraties voor API-bronnen (US-03), roltoewijzingen (US-45) en audit (US-48).
2. Upgrade de klantschema’s met de genummerde tenantmigratie. Controleer bestaande scopekoppelingen, auditregels en de werking van de nieuwe workflowtabellen vóór een gegevensimport.
3. Beoordeel het rapport van `plan-domain-import`. Breng bevestigde bron-ID’s in kaart en houd records met een onzekere klant of scope achter voor beoordeling. Verifieer na een latere import de koppelingen, aantallen en zichtbaarheid per klant.
4. Integreer vervolgwijzigingen van US-03, US-45, US-48 en US-39 vanuit de bijgewerkte schema’s. Link API-bronnen en gebruikers pas nadat hun scope is bevestigd. Behoud oude auditregels en onderzoekshistorie. Feature-eigen kolommen en gedrag blijven bij de betreffende kaarten.

## Testen

`TenantWorkflowModelTests` controleert de EF-mapping en test op echte SQL Server een verse database met twee klantschema’s. De test bewaart een ongeclassificeerde alert en een ticket zonder alert, eigenaar, prioriteit of deadline. Daarna koppelt de test twee alerts en één onderzoek aan hetzelfde ticket en controleert afwijzing van scope- en klantoverschrijdende koppelingen, een tweede onderzoek en ongeldige deadlines. Twee databasecontexten tonen aan dat een verouderde onderzoeksupdate wordt geweigerd.

## Importbeslissingen en bronvelden

Een klantbinding is alleen bruikbaar voor een bronklant met maximaal één
organisatie. Bij meerdere organisaties vereist elk bronrecord handmatige
beoordeling. De import kan in dat geval geen organisatie afleiden uit
`CustomerId`. Een latere, expliciete binding per record vereist bewijs
van de bronorganisatie én de doelscope.

| Bron | Overgenomen | Blijft in de bron voor beoordeling |
| --- | --- | --- |
| Alert | Titel, omschrijving, brontype, aanmaaktijd, bevestigde scope | Medewerker-ID staat in het register en wordt pas gekoppeld na bevestiging van de Identity-gebruiker en diens scopetoegang. |
| Ticket | Alertrelatie, aanmaaktijd, deadline. Een bestaande oplostijd levert status `Resolved` op. | Beschrijving, oorspronkelijke `ResolvedAt` en SLA-waarde, notities en het medewerker-ID van de oplosser. `ClosedAt` blijft gereserveerd voor een echte afsluitdatum. |
| Onderzoek | Ticketrelatie, aanmaaktijd en onderzoekstekst als samenvatting | Onderzoeksprioriteit, bewijsstukken en medewerker-ID. De onderzoeksprioriteit wordt niet als ticketprioriteit geïnterpreteerd. |

`ImportedWithFindings` en `AlreadyImportedWithFindings` betekenen dat de
operationele records zijn aangemaakt, met broninformatie die nog moet worden
beoordeeld. Gebruik de oude ticket- en onderzoeks-ID’s in het importregister
om die gegevens terug te vinden. Leg voor een vervolgimport eerst vast waar
de historische velden thuishoren en valideer de rechten op bewijsstukken.

Na de platformbaseline volgen de tenantmigraties 001 (workflowtabellen) en
002 (historische onderzoekstekst). US-03 kan daarna bronregistraties aan
gevalideerde scopes koppelen. US-45 gebruikt de behouden platformrollen voor
toewijzing. US-48 kan auditkoppelingen op de bewaarde scope-ID’s controleren.
US-39 kan daarna onderzoeksmutaties op `Investigation` en `RowVersion` baseren.
