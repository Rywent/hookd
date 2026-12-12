# Docker deployment

[Documentation](../README.md)

## First start

Requires Docker with Compose, OpenSSL and a POSIX shell. Run from the repository root:

```sh
sh docker/setup-secrets.sh
docker compose up -d --build --wait
```

The API listens on `http://127.0.0.1:5072`. PostgreSQL has no published host port.
EF Core migrations run automatically before the API starts.

```sh
curl http://127.0.0.1:5072/health
docker compose logs -f api
```

`/health` checks that the application is running. It does not check database access
or delivery progress. All webhook endpoints require the generated API key:

```sh
curl -H "X-Api-Key: $(cat .secrets/api_key)" \
  "http://127.0.0.1:5072/api/WebhookTasks/attempts?date=2026-12-11"
```

See the [HTTP API](../api/README.md) for task creation and response downloads.

## Credentials

The setup script creates four files in `.secrets/`:

| File | Purpose |
| --- | --- |
| `api_key` | Authenticates requests to Hookd. |
| `postgres_password` | PostgreSQL administrator password. |
| `hookd_database_password` | Password for the application's database role. |
| `database_connection` | Connection string using the application role. |

Running the script again preserves existing credentials. If files are missing or
inconsistent, it stops rather than replacing them. Replacing a password file
does not change the password in an existing database.

Compose mounts only the secrets each service needs. Hookd reads its key and
connection string from `/run/secrets`; local .NET User Secrets are not used in
the container. The application database role cannot create databases or roles
and is not a superuser.

The `.secrets/` directory has mode `700`. Individual files have mode `444` so
non-root container processes can read their assigned mounts. Keep credentials
out of Git and include them in your backups. The setup script writes values
without trailing newlines, as required by the file configuration provider.

## Deployment settings

Copy `.env.example` to `.env` to change the Compose settings:

```sh
cp .env.example .env
```

| Variable | Default | Purpose |
| --- | --- | --- |
| `HOOKD_BIND_ADDRESS` | `127.0.0.1` | Host interface for the API port. |
| `HOOKD_PORT` | `5072` | Published API port. |
| `HOOKD_IMAGE_TAG` | `local` | Tag for the locally built image. |
| `HOOKD_CONFIG_FILE` | `./docker/appsettings.Production.json` | Application configuration file. |
| `HOOKD_SECRETS_DIR` | `./.secrets` | Directory containing the four secret files. |
| `HOOKD_NETWORK_SUBNET` | `172.30.240.0/24` | Network for the API's outbound connections. |
| `HOOKD_DATABASE_SUBNET` | `172.30.241.0/24` | Internal API-to-database network. |

Change the subnets if they overlap an existing network on your server.
For a custom secrets directory, pass the same path to the setup script:

```sh
sh docker/setup-secrets.sh /srv/hookd/secrets
```

Set `HOOKD_SECRETS_DIR=/srv/hookd/secrets` in `.env` before starting Compose.

Worker, timeout and storage settings belong in `docker/appsettings.Production.json`,
not `.env`. See [configuration](../configuration/README.md). After editing that
file or `.env`, recreate the API container:

```sh
docker compose up -d --force-recreate --wait api
```

## Networking

The default API binding is local to the server. For remote access, use an SSH
tunnel or a reverse proxy with HTTPS. HTTPS redirection is disabled inside the
container; TLS must be handled before requests reach it.

Inside the API container, `localhost` refers to Hookd itself. Use
`host.docker.internal` and the receiver's published port to reach another backend
on the Docker host. For example, a backend on port `5000` uses
`http://host.docker.internal:5000`.

The default blocked origins cover Hookd's Compose service name, container
loopback addresses and `http://host.docker.internal:5072`. If you change
`HOOKD_PORT`, update that blocked origin too. Add any public URL or other hostname
used to reach this installation. The policy matches configured origins; it does
not discover every hostname or IP address pointing to Hookd. Use trusted receiver URLs.

## Data and updates

Named volumes keep PostgreSQL data, response files and logs across container
recreation. Hookd runs as a non-root user with a read-only container filesystem;
response storage and logs use writable volumes.

Back up the database, response storage and matching secret files before updating:

```sh
docker compose build --pull
docker compose up -d --wait
```

`docker compose down` removes containers and networks but keeps the volumes.
Adding `--volumes` deletes the database, saved responses and logs. A PostgreSQL
major version change requires a database upgrade, not just a new image tag.

File logs roll at 10 MiB and retain seven files. Docker container logs are also
bounded. Response files do not yet have automatic retention or cleanup.

Run one Hookd application instance per database. `WorkerCount` controls concurrent
delivery loops within that instance; startup recovery assumes exclusive access.
