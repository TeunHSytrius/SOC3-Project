SET NOCOUNT ON;
DECLARE @RunId nvarchar(64) = '$(AuditRunId)';
IF LEN(@RunId) <> 13
OR @RunId LIKE '%[^0-9]%' THROW 50000,
'Ongeldige audit test run ID.',
1;
IF OBJECT_ID('platform.Audit', 'U') IS NULL THROW 50001,
'Platformaudit ontbreekt.',
1;
DECLARE @Actor uniqueidentifier;
DECLARE @ManagedUser uniqueidentifier;
DECLARE @RemovedUser uniqueidentifier;
DECLARE @UnassignedUser uniqueidentifier;
DECLARE @Northstar uniqueidentifier;
DECLARE @Delta uniqueidentifier;
DECLARE @TemporaryTenant uniqueidentifier;
DECLARE @ApiKey uniqueidentifier;
SELECT @Actor = Id
FROM platform.AspNetUsers
WHERE Email = 'beheerder@soc.demo';
SELECT @ManagedUser = Id
FROM platform.AspNetUsers
WHERE Email = CONCAT('accounttest-edit-', @RunId, '@soc.demo');
SELECT @RemovedUser = Id
FROM platform.AspNetUsers
WHERE Email = CONCAT('remove-', @RunId, '@soc.demo');
SELECT @UnassignedUser = Id
FROM platform.AspNetUsers
WHERE Email = CONCAT('audit-unassigned-', @RunId, '@soc.demo');
SELECT @Northstar = Id
FROM platform.Tenants
WHERE Name = 'Northstar Finance';
SELECT @Delta = Id
FROM platform.Tenants
WHERE Name = 'Delta Logistics';
SELECT @TemporaryTenant = Id
FROM platform.Tenants
WHERE Name = CONCAT('Hernoemde klant ', @RunId);
SELECT @ApiKey = Id
FROM platform.Sources
WHERE Name = CONCAT('Smoke-test Wazuh ', @RunId)
    AND TenantId = @Northstar;
IF @Actor IS NULL
OR @ManagedUser IS NULL
OR @RemovedUser IS NULL
OR @UnassignedUser IS NULL
OR @Northstar IS NULL
OR @Delta IS NULL
OR @TemporaryTenant IS NULL
OR @ApiKey IS NULL BEGIN
SELECT DB_NAME() AS DatabaseName,
    @RunId AS RunId,
    @Actor AS Actor,
    @ManagedUser AS ManagedUser,
    @RemovedUser AS RemovedUser,
    @UnassignedUser AS UnassignedUser,
    @Northstar AS Northstar,
    @Delta AS Delta,
    @TemporaryTenant AS TemporaryTenant,
    @ApiKey AS ApiKey;
THROW 50002,
'Testgegevens van deze uitvoering ontbreken.',
1;
END;
IF @Northstar = @Delta
OR @Northstar = @TemporaryTenant
OR @Delta = @TemporaryTenant THROW 50003,
'Klanten moeten afzonderlijke IDs hebben.',
1;
PRINT 'PASS: testgegevens gevonden.';
-- Verwachte auditregistraties.
DECLARE @Expected TABLE (
        Actor nvarchar(36) NOT NULL,
        Action nvarchar(100) NOT NULL,
        Target nvarchar(36) NOT NULL,
        TenantId uniqueidentifier NULL,
        RecordCount int NOT NULL
    );
DECLARE @ActorId nvarchar(36);
DECLARE @ManagedUserId nvarchar(36);
DECLARE @RemovedUserId nvarchar(36);
DECLARE @UnassignedUserId nvarchar(36);
DECLARE @TemporaryTenantId nvarchar(36);
DECLARE @ApiKeyId nvarchar(36);
SET @ActorId = LOWER(CONVERT(nvarchar(36), @Actor));
SET @ManagedUserId = LOWER(CONVERT(nvarchar(36), @ManagedUser));
SET @RemovedUserId = LOWER(CONVERT(nvarchar(36), @RemovedUser));
SET @UnassignedUserId = LOWER(CONVERT(nvarchar(36), @UnassignedUser));
SET @TemporaryTenantId = LOWER(CONVERT(nvarchar(36), @TemporaryTenant));
SET @ApiKeyId = LOWER(CONVERT(nvarchar(36), @ApiKey));
INSERT INTO @Expected (Actor, Action, Target, TenantId, RecordCount)
VALUES (
        @ActorId,
        'Gebruiker aangemaakt',
        @ManagedUserId,
        @Northstar,
        1
    ),
    (
        @ActorId,
        'Gebruikersrechten gewijzigd',
        @ManagedUserId,
        @Northstar,
        2
    ),
    (
        @ActorId,
        'Gebruikersrechten gewijzigd',
        @ManagedUserId,
        @Delta,
        2
    ),
    (
        @ActorId,
        'Gebruikersaccount gewijzigd',
        @ManagedUserId,
        @Northstar,
        1
    ),
    (
        @ActorId,
        'Gebruikersaccount gewijzigd',
        @ManagedUserId,
        @Delta,
        4
    ),
    (
        @ActorId,
        'Gebruikerswachtwoord gereset',
        @ManagedUserId,
        @Northstar,
        1
    ),
    (
        @ActorId,
        'Gebruikerswachtwoord gereset',
        @ManagedUserId,
        @Delta,
        1
    ),
    (
        @ActorId,
        'Gebruiker geactiveerd',
        @ManagedUserId,
        @Delta,
        1
    ),
    (
        @ActorId,
        'Gebruiker gedeactiveerd',
        @ManagedUserId,
        @Delta,
        2
    ),
    (
        @ActorId,
        'Gebruiker aangemaakt',
        @RemovedUserId,
        @TemporaryTenant,
        1
    ),
    (
        @ActorId,
        'Gebruiker verwijderd',
        @RemovedUserId,
        @TemporaryTenant,
        1
    ),
    (
        @ActorId,
        'Gebruiker aangemaakt',
        @UnassignedUserId,
        NULL,
        1
    ),
    (
        @ActorId,
        'Gebruiker verwijderd',
        @UnassignedUserId,
        NULL,
        1
    ),
    (
        @ActorId,
        'Klant aangemaakt',
        @TemporaryTenantId,
        @TemporaryTenant,
        1
    ),
    (
        @ActorId,
        'Klantinstellingen gewijzigd',
        @TemporaryTenantId,
        @TemporaryTenant,
        1
    ),
    (
        @ActorId,
        'Klant geactiveerd',
        @TemporaryTenantId,
        @TemporaryTenant,
        1
    ),
    (
        @ActorId,
        'Klant gedeactiveerd',
        @TemporaryTenantId,
        @TemporaryTenant,
        2
    ),
    (
        @ActorId,
        'API-sleutel aangemaakt',
        @ApiKeyId,
        @Northstar,
        1
    ),
    (
        @ActorId,
        'API-sleutel ingetrokken',
        @ApiKeyId,
        @Northstar,
        1
    );
-- Werkelijke auditregistraties.
SELECT LOWER(Actor) AS Actor,
    Action,
    LOWER(Target) AS Target,
    TenantId,
    COUNT(*) AS RecordCount INTO #Actual
FROM platform.Audit
WHERE LOWER(Target) IN (
        SELECT Target
        FROM @Expected
    )
GROUP BY LOWER(Actor),
    Action,
    LOWER(Target),
    TenantId;
-- Controle op ontbrekende auditregistraties.
IF EXISTS (
    SELECT Actor,
        Action,
        Target,
        TenantId,
        RecordCount
    FROM @Expected
    EXCEPT
    SELECT Actor,
        Action,
        Target,
        TenantId,
        RecordCount
    FROM #Actual
) BEGIN
SELECT Actor,
    Action,
    Target,
    TenantId,
    RecordCount
FROM @Expected
EXCEPT
SELECT Actor,
    Action,
    Target,
    TenantId,
    RecordCount
FROM #Actual;
    THROW 50004,
    'Verwachte auditrecords ontbreken.',
    1;
END;
-- Controle op onverwachte auditregistraties.
IF EXISTS (
    SELECT Actor,
        Action,
        Target,
        TenantId,
        RecordCount
    FROM #Actual
    EXCEPT
    SELECT Actor,
        Action,
        Target,
        TenantId,
        RecordCount
    FROM @Expected
) BEGIN
SELECT Actor,
    Action,
    Target,
    TenantId,
    RecordCount
FROM #Actual
EXCEPT
SELECT Actor,
    Action,
    Target,
    TenantId,
    RecordCount
FROM @Expected;
THROW 50005,
'Onverwachte actor, actie of klantcontext.',
1;
END;
PRINT 'PASS: exacte auditacties, actoren en klantcontext.';
-- Controle op tijdstippen.
IF EXISTS (
    SELECT 1
    FROM platform.Audit
    WHERE LOWER(Target) IN (
            SELECT Target
            FROM @Expected
        )
        AND (
            CreatedAt IS NULL
            OR DATEPART(TZOFFSET, CreatedAt) <> 0
        )
) THROW 50006,
'Ongeldig audittijdstip.',
1;
PRINT 'PASS: audit timestamps.';
-- Controle op historische auditregistraties en accountstatus.
IF NOT EXISTS (
    SELECT 1
    FROM platform.AspNetUsers
    WHERE Id = @ManagedUser
        AND IsActive = 0
) THROW 50007,
'Gebruiker is niet gedeactiveerd.',
1;
IF NOT EXISTS (
    SELECT 1
    FROM platform.AspNetUsers
    WHERE Id = @RemovedUser
        AND IsActive = 0
        AND DeletedAt IS NOT NULL
) THROW 50008,
'Gebruiker is niet verwijderd.',
1;
IF NOT EXISTS (
    SELECT 1
    FROM platform.AspNetUsers
    WHERE Id = @UnassignedUser
        AND IsActive = 0
        AND DeletedAt IS NOT NULL
) THROW 50009,
'Gebruiker zonder klant is niet verwijderd.',
1;
IF NOT EXISTS (
    SELECT 1
    FROM platform.Tenants
    WHERE Id = @TemporaryTenant
        AND IsActive = 0
        AND DeactivatedAt IS NOT NULL
) THROW 50010,
'Klant is niet gedeactiveerd.',
1;
IF EXISTS (
    SELECT 1
    FROM platform.Assignments
    WHERE UserId IN (@RemovedUser, @UnassignedUser)
) THROW 50011,
'Verwijderde gebruikers hebben nog klantkoppelingen.',
1;
PRINT 'PASS: historische auditregistraties en accountstatus.';
-- Controle op tweefactorauthenticatie.
DECLARE @TwoFactorAuditCount int;
SELECT @TwoFactorAuditCount = COUNT(*)
FROM platform.Audit
WHERE LOWER(Actor) = @RemovedUserId
    AND Action = '2FA geactiveerd'
    AND TenantId IS NULL
    AND Target IS NULL;
IF @TwoFactorAuditCount <> 1 THROW 50012,
'2FA-audit ontbreekt of is onjuist.',
1;
PRINT 'PASS: 2FA-auditregistratie.';
-- Controle op gevoelige informatie.
IF EXISTS (
    SELECT 1
    FROM platform.Audit
    WHERE CONCAT(Actor, Action, Target) LIKE '%TestAccount2026!%'
        OR CONCAT(Actor, Action, Target) LIKE '%NewAccount2026!%'
        OR CONCAT(Actor, Action, Target) LIKE '%AuditUnassigned2026!%'
        OR CONCAT(Actor, Action, Target) LIKE '%otpauth://%'
) THROW 50013,
'Gevoelige informatie gevonden in audit.',
1;
IF EXISTS (
    SELECT 1
    FROM platform.Audit AS audit
        CROSS JOIN platform.Sources AS source
    WHERE source.Id = @ApiKey
        AND CHARINDEX(
            source.Hash,
            CONCAT(audit.Actor, audit.Action, audit.Target)
        ) > 0
) THROW 50014,
'API-sleutelhash gevonden in audit.',
1;
PRINT 'PASS: bescherming gevoelige informatie.';
DROP TABLE #Actual;
PRINT 'PASS: US-48A SQL platform audit integrity.';

-- US-48: the run-specific coordinator assigned the ticket and the team lead read its SLA report.
DECLARE @Coordinator uniqueidentifier = (
    SELECT Id FROM platform.AspNetUsers WHERE Email = CONCAT('procesrol-1-', @RunId, '@soc.demo')
);
DECLARE @TeamLead uniqueidentifier = (
    SELECT Id FROM platform.AspNetUsers WHERE Email = CONCAT('procesrol-3-', @RunId, '@soc.demo')
);
IF NOT EXISTS (
    SELECT 1
    FROM workflow.Audit AS audit
    JOIN workflow.Cases AS ticket
        ON ticket.TenantId = audit.TenantId AND ticket.ScopeId = audit.ScopeId AND ticket.Id = audit.ObjectId
    WHERE audit.TenantId = @Northstar AND TRY_CONVERT(uniqueidentifier, audit.Actor) = @Coordinator
        AND audit.Action = N'TicketAssigned' AND audit.ActorType = N'User'
        AND audit.Result = N'Succeeded' AND audit.ObjectType = N'Ticket'
        AND DATEPART(TZOFFSET, audit.CreatedAt) = 0 AND ISJSON(audit.Target) = 1
        AND JSON_VALUE(CASE WHEN ISJSON(audit.Target) = 1 THEN audit.Target END, '$.HasOverrideReason') = N'true'
        AND JSON_VALUE(CASE WHEN ISJSON(audit.Target) = 1 THEN audit.Target END, '$.OverrideReason') IS NULL
) THROW 50015, 'US-48: gestructureerde toewijzingsaudit ontbreekt of bevat een vrije motivatie.', 1;
IF NOT EXISTS (
    SELECT 1
    FROM workflow.Audit AS audit
    JOIN platform.Scopes AS scope ON scope.TenantId = audit.TenantId AND scope.Id = audit.ScopeId
    WHERE audit.TenantId = @Northstar AND TRY_CONVERT(uniqueidentifier, audit.Actor) = @TeamLead
        AND audit.Action = N'SLA-rapportage geraadpleegd' AND audit.ActorType = N'User'
        AND audit.Result = N'Succeeded' AND audit.ObjectType = N'SlaReport'
) THROW 50016, 'US-48: SLA-inzage binnen de geverifieerde scope ontbreekt.', 1;
PRINT 'PASS: US-48 tickettoewijzing en SLA-inzage in klantaudit.';
