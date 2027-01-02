# Voortgang US-15 – Oplossing beoordelen en uitvoeren

Branch: `feature/US-15-oplossing-uitvoeren`, vanaf `develop` (0c46cf7).

## Uitvoering

| #   | Bulletpoint                                                                 | Status |
| --- | --------------------------------------------------------------------------- | ------ |
| 1   | Gedeelde ticketvelden gebruiken en uitvoeringsrecords specificeren          | Gereed |
| 2   | Uitvoeringsactie, verplichte gegevens en overgangen met rol-/objectcontrole | Gereed |
| 3   | Uitvoeringsformulier en actie in de detailcontext                           | Gereed |
| 4   | Tests voor verboden uitvoering, ontbrekende velden, blokkade en doorzetten  | Gereed |

## Logboek

### 1. Gedeelde ticketvelden en uitvoeringsrecords

- De uitvoering wordt een `CaseEvent` bij het bestaande ticket, zoals TO 1.5 §5.2 en bijlage A beschrijven. Er is geen nieuwe tabel of migratie nodig.
- `ExecutionDtos.cs` bevat het request voor vastleggen en terugsturen en het antwoord voor de detailpagina.
- `ExecutionRules.cs` controleert de verplichte velden en het tijdstip, en legt het JSON-formaat vast dat US-38 terugleest.
- `docs/EXECUTION.md` beschrijft velden, opslag, overgangen en open punten.

### 2. Uitvoeringsactie, overgangen en audit

- `ExecutionService` legt de uitvoering vast en zet het ticket op `UnderReview`, met de analist van de melding als eigenaar. Bij blokkade of afwijzing gaat het ticket met reden terug naar een gekozen coordinator en blijft het `UnderInvestigation`.
- Alleen de toegewezen System Owner met `RecordExecution` in de scope van het ticket kan dit. De ticketversie wordt gecontroleerd; een verouderde versie geeft 409.
- Elke actie wordt geaudit in de klantaudit en in `platform.Audit`. Geweigerde pogingen worden vastgelegd via `AuditOperation`.
- `ExecutionController` biedt `GET`, `POST` en `POST return` onder `/api/v1/workqueue/{org}/{alert}/execution`.
- De tickethistorie in de werkvoorraad toont een leesbare regel voor uitvoeringen en terugsturen.

### 3. Uitvoeringsformulier in de detailpagina

- Het paneel `ExecutionPanel` staat in de detailpagina van de werkvoorraad en volgt het patroon van de classificatie uit US-07.
- Iedereen die het ticket ziet, ziet de vastgelegde uitvoeringen. Alleen de toegewezen System Owner (`canRecord`) krijgt het formulier en het terugstuurdeel.
- Het formulier bevat beoordeling, type actie, acties, doel, tijdstip, resultaat en bewijsreferentie. Het terugstuurdeel bevat reden, coordinator en toelichting. De knoppen blijven uitgeschakeld tot de verplichte velden gevuld zijn. Bij 409 vraagt de melding om te vernieuwen.
- Typen, labels en validatie staan in `execution.ts`, met unit-tests in `frontend/tests/execution.test.ts`.
- `npm run format:check`, `npm test` (98 tests geslaagd) en `npm run build` zijn geslaagd.

### 4. Tests

- `ExecutionServiceTests` draait op SQL Server en volgt de echte keten van intaketoestand, classificatie en overdracht (US-07) tot toewijzing (US-06). De tests dekken T01 tot en met T04: wie mag vastleggen, opslag van alle velden, de overgang naar de analist, terugsturen en audit.
- `ExecutionRulesTests` test de validatie, de tijdcontrole, het JSON-formaat, de historieregel en de labels zonder database.
- Alle 30 tests voor US-15 zijn geslaagd. De 9 tests die lokaal falen, vragen een vertrouwd SQL-certificaat en raken US-15 niet. Zie [US-15-TESTBEWIJS.md](US-15-TESTBEWIJS.md).
- Nog open: de browsercontrole bij de review.
