# Voortgang US-15 – Oplossing beoordelen en uitvoeren

Branch: `feature/US-15-oplossing-uitvoeren`, vanaf `develop` (0c46cf7).

## Uitvoering

| #   | Bulletpoint                                                                 | Status |
| --- | --------------------------------------------------------------------------- | ------ |
| 1   | Gedeelde ticketvelden gebruiken en uitvoeringsrecords specificeren          | Gereed |
| 2   | Uitvoeringsactie, verplichte gegevens en overgangen met rol-/objectcontrole | Gereed |
| 3   | Uitvoeringsformulier en actie in de detailcontext                           | Open   |
| 4   | Tests voor verboden uitvoering, ontbrekende velden, blokkade en doorzetten  | Open   |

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
