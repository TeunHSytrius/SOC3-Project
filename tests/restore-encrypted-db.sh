#!/usr/bin/env bash
set -euo pipefail

# Run only against the seeded GitHub Actions database. The target starts empty.
[[ "${GITHUB_ACTIONS:-}" == true ]]
source_id="$(docker compose ps -q sqlserver)"
[[ -n "$source_id" ]]
target_name="soc-tde-restore-${GITHUB_RUN_ID}-${GITHUB_RUN_ATTEMPT}"
temp_dir="$(mktemp -d)"
chmod 700 "$temp_dir"
cleanup() {
  docker rm -f -v "$target_name" >/dev/null 2>&1 || true
  rm -rf "$temp_dir"
}
trap cleanup EXIT

key_password="Soc!9$(openssl rand -hex 24)"
target_password="Soc!9$(openssl rand -hex 24)"
export MSSQL_SA_PASSWORD="$target_password"
docker run -d --name "$target_name" --env ACCEPT_EULA=Y --env MSSQL_PID=Developer \
  --env MSSQL_SA_PASSWORD mcr.microsoft.com/mssql/server:2022-latest >/dev/null

sql() {
  local container="$1"
  shift
  docker exec -i "$container" sh -ec '
    SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
    export SQLCMDPASSWORD
    exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -l 4 "$@"
  ' sh "$@"
}

ready=false
for attempt in $(seq 1 60); do
  if sql "$target_name" -Q 'SELECT 1' >/dev/null 2>&1; then
    ready=true
    break
  fi
  sleep 2
done
if [[ "$ready" != true ]]; then
  docker logs --tail 30 "$target_name"
  exit 1
fi

counts='SET NOCOUNT ON;
  SELECT COUNT_BIG(*) FROM platform.AspNetUsers;
  SELECT COUNT_BIG(*) FROM platform.Tenants;
  SELECT COUNT_BIG(*) FROM dbo.__EFMigrationsHistory;'
before="$(sql "$source_id" -d Soc3NativeCi -h -1 -W -Q "$counts")"
if sql "$source_id" -d Soc3NativeCi < scripts/verify-database-storage.sql > "$temp_dir/unencrypted.log" 2>&1; then
  echo 'The deployment gate accepted an unencrypted database.' >&2
  exit 1
fi
grep -q 'SOC database must be fully encrypted' "$temp_dir/unencrypted.log"
echo 'Verified that the deployment gate rejects an unencrypted database.'

sql "$source_id" <<SQL
USE master;
IF NOT EXISTS (SELECT 1 FROM sys.symmetric_keys WHERE name = N'##MS_DatabaseMasterKey##')
    CREATE MASTER KEY ENCRYPTION BY PASSWORD = '$key_password';
CREATE CERTIFICATE [SocCiBackupCertificate] WITH SUBJECT = 'Synthetic SOC CI restore';
BACKUP CERTIFICATE [SocCiBackupCertificate] TO FILE = '/var/opt/mssql/data/soc-ci-tde.cer'
    WITH PRIVATE KEY (FILE = '/var/opt/mssql/data/soc-ci-tde.pvk', ENCRYPTION BY PASSWORD = '$key_password');
GO
USE [Soc3NativeCi];
CREATE DATABASE ENCRYPTION KEY WITH ALGORITHM = AES_256
    ENCRYPTION BY SERVER CERTIFICATE [SocCiBackupCertificate];
ALTER DATABASE [Soc3NativeCi] SET ENCRYPTION ON;
GO
DECLARE @tries int = 60;
WHILE NOT EXISTS (SELECT 1 FROM sys.dm_database_encryption_keys
                  WHERE database_id = DB_ID(N'Soc3NativeCi') AND encryption_state = 3)
BEGIN
    IF @tries <= 0 THROW 51000, 'Source database encryption did not complete.', 1;
    WAITFOR DELAY '00:00:01';
    SET @tries -= 1;
END;
BACKUP DATABASE [Soc3NativeCi] TO DISK = '/var/opt/mssql/data/soc-ci-encrypted.bak'
    WITH COPY_ONLY, CHECKSUM, INIT;
SQL

sql "$source_id" -d Soc3NativeCi < scripts/verify-database-storage.sql

for item in soc-ci-tde.cer soc-ci-tde.pvk soc-ci-encrypted.bak; do
  docker cp "$source_id:/var/opt/mssql/data/$item" "$temp_dir/$item"
  docker cp "$temp_dir/$item" "$target_name:/var/opt/mssql/data/$item"
  docker exec -u 0 "$target_name" chown mssql "/var/opt/mssql/data/$item"
done

sql "$target_name" <<SQL
USE master;
CREATE MASTER KEY ENCRYPTION BY PASSWORD = '$key_password';
CREATE CERTIFICATE [SocCiBackupCertificate] FROM FILE = '/var/opt/mssql/data/soc-ci-tde.cer'
    WITH PRIVATE KEY (FILE = '/var/opt/mssql/data/soc-ci-tde.pvk', DECRYPTION BY PASSWORD = '$key_password');
RESTORE VERIFYONLY FROM DISK = '/var/opt/mssql/data/soc-ci-encrypted.bak' WITH CHECKSUM;
RESTORE DATABASE [Soc3RestoredCi] FROM DISK = '/var/opt/mssql/data/soc-ci-encrypted.bak'
    WITH MOVE 'Soc3NativeCi' TO '/var/opt/mssql/data/Soc3RestoredCi.mdf',
         MOVE 'Soc3NativeCi_log' TO '/var/opt/mssql/data/Soc3RestoredCi_log.ldf',
         CHECKSUM, RECOVERY;
GO
DBCC CHECKDB ([Soc3RestoredCi]) WITH NO_INFOMSGS;
SQL

sql "$target_name" -d Soc3RestoredCi < scripts/verify-database-storage.sql
after="$(sql "$target_name" -d Soc3RestoredCi -h -1 -W -Q "$counts")"
[[ "$before" == "$after" ]] || { echo 'Restored record counts differ.'; exit 1; }
echo 'Verified encrypted backup and recovery on a separate SQL Server instance.'
