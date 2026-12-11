#!/bin/sh
set -eu
umask 077

project_dir=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
secrets_dir=${1:-"$project_dir/.secrets"}

if ! command -v openssl >/dev/null 2>&1; then
    printf '%s\n' 'OpenSSL is required to generate secrets.' >&2
    exit 1
fi

mkdir -p "$secrets_dir"
chmod 700 "$secrets_dir"

existing=0
for name in api_key postgres_password hookd_database_password database_connection; do
    if [ -e "$secrets_dir/$name" ]; then
        if [ ! -f "$secrets_dir/$name" ] || [ ! -s "$secrets_dir/$name" ]; then
            printf 'Invalid secret file: %s\n' "$secrets_dir/$name" >&2
            exit 1
        fi
        existing=$((existing + 1))
    fi
done

if [ "$existing" -ne 0 ] && [ "$existing" -ne 4 ]; then
    printf '%s\n' 'The secrets directory is incomplete. Restore the missing files; existing database passwords must not be regenerated.' >&2
    exit 1
fi

if [ "$existing" -eq 0 ]; then
    api_key=$(openssl rand -base64 32)
    postgres_password=$(openssl rand -hex 32)
    database_password=$(openssl rand -hex 32)
    printf '%s' "$api_key" > "$secrets_dir/api_key"
    printf '%s' "$postgres_password" > "$secrets_dir/postgres_password"
    printf '%s' "$database_password" > "$secrets_dir/hookd_database_password"
    printf 'Host=postgres;Port=5432;Database=hookd;Username=hookd;Password=%s' "$database_password" \
        > "$secrets_dir/database_connection"
fi

database_password=$(cat "$secrets_dir/hookd_database_password")
expected_connection="Host=postgres;Port=5432;Database=hookd;Username=hookd;Password=$database_password"
if [ "$(cat "$secrets_dir/database_connection")" != "$expected_connection" ]; then
    printf '%s\n' 'The database connection does not match the stored application password. Restore matching secret files.' >&2
    exit 1
fi

# File-backed Compose secrets keep host permissions; the private parent directory protects host access.
chmod 444 "$secrets_dir/api_key" "$secrets_dir/postgres_password" \
    "$secrets_dir/hookd_database_password" "$secrets_dir/database_connection"
printf 'Secrets ready in %s. Existing values were preserved.\n' "$secrets_dir"
