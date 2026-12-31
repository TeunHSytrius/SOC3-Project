-- Run only from a controlled deployment session, never from an HTTP endpoint.
-- Set SOC.AuditUserId to a verified uniqueidentifier in the same SQL session.
SET XACT_ABORT ON;
DECLARE @target uniqueidentifier = TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'SOC.AuditUserId'));
EXEC sys.sp_set_session_context @key=N'SOC.AuditUserId', @value=NULL;
IF @target IS NULL THROW 51001, 'Missing audit account.', 1;
BEGIN TRANSACTION;
DECLARE @result int;
EXEC @result = sys.sp_getapplock @Resource = 'SOC.PlatformAccess',
    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
IF @result < 0 THROW 51002, 'Platform access lock unavailable.', 1;

IF EXISTS (
    SELECT 1 FROM platform.PlatformRoleAssignments r
    JOIN platform.AspNetUsers u ON u.Id = r.UserId
    WHERE r.CanReadAudit = 1 AND u.IsActive = 1 AND u.DeletedAt IS NULL
) THROW 51003, 'An active auditor already exists.', 1;

UPDATE r SET CanReadAudit = 1
FROM platform.PlatformRoleAssignments r
JOIN platform.AspNetUsers u ON u.Id = r.UserId
WHERE r.UserId = @target AND u.IsActive = 1 AND u.DeletedAt IS NULL AND u.TwoFactorEnabled = 1;
IF @@ROWCOUNT <> 1 THROW 51004, 'Select an active platform administrator with 2FA.', 1;

INSERT platform.Audit (Id, CreatedAt, Actor, Action, Target)
VALUES (NEWID(), SYSDATETIMEOFFSET(), CONCAT(N'DBA: ', ORIGINAL_LOGIN()),
    N'Eerste auditbevoegdheid ingericht', CONVERT(nvarchar(36), @target));
COMMIT TRANSACTION;
