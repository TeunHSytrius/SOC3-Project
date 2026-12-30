SET NOCOUNT ON;

IF NOT EXISTS (
    SELECT 1
    FROM sys.dm_database_encryption_keys
    WHERE database_id = DB_ID() AND encryption_state = 3
)
    THROW 51002, 'SOC database must be fully encrypted before deployment.', 1;

SELECT 'SOC database encryption verified.' AS Result;
