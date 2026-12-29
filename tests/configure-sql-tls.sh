#!/usr/bin/env bash
set -euo pipefail

[[ "${GITHUB_ACTIONS:-}" == true ]]
tls_dir="$RUNNER_TEMP/soc-ci-sql-tls"
mkdir -p "$tls_dir"
umask 077

openssl req -x509 -newkey rsa:2048 -nodes -days 1 -sha256 -subj '/CN=SOC CI test CA' \
  -addext 'basicConstraints=critical,CA:TRUE' -addext 'keyUsage=critical,keyCertSign,cRLSign' \
  -keyout "$tls_dir/ca.key" -out "$tls_dir/ca.crt" >/dev/null 2>&1
openssl req -new -newkey rsa:2048 -nodes -subj '/CN=localhost' \
  -keyout "$tls_dir/sql.key" -out "$tls_dir/sql.csr" >/dev/null 2>&1
cat > "$tls_dir/extensions.cnf" <<'CONFIG'
subjectAltName = DNS:localhost,IP:127.0.0.1
basicConstraints = critical,CA:FALSE
keyUsage = critical,digitalSignature,keyEncipherment
extendedKeyUsage = serverAuth
CONFIG
openssl x509 -req -in "$tls_dir/sql.csr" -CA "$tls_dir/ca.crt" -CAkey "$tls_dir/ca.key" \
  -CAcreateserial -days 1 -sha256 -extfile "$tls_dir/extensions.cnf" -out "$tls_dir/sql.crt" >/dev/null 2>&1
sudo install -m 0644 "$tls_dir/ca.crt" /usr/local/share/ca-certificates/soc-ci-sql.crt
sudo update-ca-certificates
rm "$tls_dir/ca.key"

cat > "$tls_dir/mssql.conf" <<'CONFIG'
[network]
tlscert = /var/opt/mssql/soc-ci-sql.crt
tlskey = /var/opt/mssql/soc-ci-sql.key
tlsprotocols = 1.2
CONFIG
chmod 644 "$tls_dir/sql.crt" "$tls_dir/mssql.conf"
sudo chown 10001:0 "$tls_dir/sql.key"

cat > "$tls_dir/compose.yaml" <<YAML
services:
  sqlserver:
    volumes:
      - "$tls_dir/mssql.conf:/var/opt/mssql/mssql.conf:ro"
      - "$tls_dir/sql.crt:/var/opt/mssql/soc-ci-sql.crt:ro"
      - "$tls_dir/sql.key:/var/opt/mssql/soc-ci-sql.key:ro"
YAML
echo "COMPOSE_FILE=$GITHUB_WORKSPACE/compose.yaml:$tls_dir/compose.yaml" >> "$GITHUB_ENV"
