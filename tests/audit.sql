SET NOCOUNT ON;

IF OBJECT_ID(N'platform.Audit', N'U') IS NULL
    THROW 50000, 'Platformaudit tabel ontbreekt.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM platform.Audit
    WHERE [Action] = N'Klantstatus gewijzigd'
      AND TenantId IS NOT NULL
      AND Target = CONVERT(nvarchar(36), TenantId)
)
    THROW 50001, 'Klantstatusaudit mist klantcontext of doel.', 1;

DECLARE @LatestManagedUser uniqueidentifier;
SELECT TOP (1) @LatestManagedUser = Id
FROM platform.AspNetUsers
WHERE Email LIKE N'accounttest-edit-%@soc.demo'
ORDER BY Email DESC;

IF @LatestManagedUser IS NULL
    THROW 50002, 'API-smoketest gebruiker ontbreekt voor SQL-auditcontrole.', 1;

DECLARE @Northstar uniqueidentifier =
    (SELECT TOP (1) Id FROM platform.Tenants WHERE Name = N'Northstar Finance');
DECLARE @Delta uniqueidentifier =
    (SELECT TOP (1) Id FROM platform.Tenants WHERE Name = N'Delta Logistics');

IF @Northstar IS NULL OR @Delta IS NULL OR @Northstar = @Delta
    THROW 50003, 'Twee afzonderlijke klanten ontbreken voor de SQL-isolatiecontrole.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM platform.Audit
    WHERE [Action] IN (N'Gebruikersaccount gewijzigd', N'Gebruikersrechten gewijzigd')
      AND Target = CONVERT(nvarchar(36), @LatestManagedUser)
      AND TenantId = @Northstar
      AND Actor IS NOT NULL
      AND CreatedAt IS NOT NULL
)
OR NOT EXISTS (
    SELECT 1
    FROM platform.Audit
    WHERE [Action] IN (N'Gebruikersaccount gewijzigd', N'Gebruikersrechten gewijzigd')
      AND Target = CONVERT(nvarchar(36), @LatestManagedUser)
      AND TenantId = @Delta
)
    THROW 50004, 'Gebruikersaudit mist oude of nieuwe klantcontext.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM platform.Audit
    WHERE [Action] = N'Gebruiker verwijderd'
      AND TenantId = @Northstar
      AND Target = (
          SELECT TOP (1) CONVERT(nvarchar(36), Id)
          FROM platform.AspNetUsers
          WHERE Email LIKE N'remove-%@soc.demo'
          ORDER BY Email DESC
      )
)
    THROW 50005, 'Auditrecord blijft niet bewaard bij gebruikersdeactivatie.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM platform.Tenants tenant
    JOIN platform.Audit audit
      ON audit.TenantId = tenant.Id
     AND audit.Target = CONVERT(nvarchar(36), tenant.Id)
    WHERE tenant.Name LIKE N'Hernoemde klant %'
      AND tenant.IsActive = 0
      AND audit.[Action] = N'Klantstatus gewijzigd'
)
    THROW 50007, 'Auditrecord blijft niet bewaard bij klantdeactivatie.', 1;

IF EXISTS (
    SELECT 1
    FROM platform.Audit
    WHERE Target LIKE N'%TestAccount2026!%'
       OR Target LIKE N'%NewAccount2026!%'
       OR Target LIKE N'%otpauth://%'
)
    THROW 50006, 'Platformaudit bevat mogelijk een geheim.', 1;

PRINT 'PASS: SQL-auditcontext over twee klanten, bewaarbaarheid en secrets.';
