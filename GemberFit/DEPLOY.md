# Deploying GemberFit on gembernodes

From slice 1b, the API runs as one pod in namespace `gemberfit`, against the cluster's shared
PostgreSQL, at **https://gemberfit.lan.gemberkoekje.nl**. It is reachable only through the LAN
Caddy: at home, or over Tailscale (PLAN.md D1). The manifests go in gembernodes under
`apps/gemberfit/`.

## One-time setup (before the first deploy)

### 1. Two random values

Make a database password (48 hex characters) and a device token (64 hex characters). Hex keeps the
connection string valid. In PowerShell:

```powershell
$b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') })
```

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') })
```

`openssl rand -hex 24` and `openssl rand -hex 32` in Git Bash do the same. Paste each one straight
into the 1Password item (step 3).

### 2. Database and login

Open psql as `postgres`, either with a local psql or through the database pod:

```powershell
psql -h 192.168.1.232 -U postgres -d postgres
```

```powershell
kubectl -n postgresql exec -it postgres-1 -c postgres -- psql
```

Paste the lines below **one at a time**, pressing Enter after each. Pasted as one block, psql can
lose the line breaks, and `\password` then takes everything after it as arguments: the role gets
its password, but the database is never made.

The app's login: not a superuser, and it can't create databases or roles (the defaults).

```sql
CREATE ROLE gemberfit LOGIN;
```

`\password` asks twice: paste the 48-character password both times.

```sql
\password gemberfit
```

```sql
CREATE DATABASE gemberfit OWNER gemberfit;
```

Every login may connect to a new database; after this, only gemberfit may connect to this one.

```sql
REVOKE CONNECT, TEMPORARY ON DATABASE gemberfit FROM PUBLIC;
```

Check: `\l gemberfit` shows owner `gemberfit` and access privileges `gemberfit=CTc/gemberfit` only.
Then `\q`, and log in as the app to prove the password. It asks for the password, and should
print `gemberfit`:

```powershell
kubectl -n postgresql exec -it postgres-1 -c postgres -- psql -h localhost -U gemberfit -d gemberfit -c "select current_user"
```

Marten creates its tables at the first start, which it may do as the database's owner. The nightly
`pg_dumpall` backs the database up from then on (PLAN.md D5).

### 3. The 1Password item

Item **`gemberfit-secrets`** in the **Gembercluster** vault. The field label is the key the pod
sees; the field type doesn't matter. A new field is labelled `text` by default: rename it, or the pod
won't start.

| Field label | Value | Needed from |
|---|---|---|
| `ConnectionStrings__Postgres` | `Host=postgresql.flux-system.svc.cluster.local;Port=5432;Database=gemberfit;Username=gemberfit;Password=<the 48 characters from step 1>` | slice 1b |
| `Auth__DeviceToken` | the 64 characters from step 1 | slice 1b; typed into the phone in 1c |
| `Weather__Latitude` | home latitude in degrees, with a dot (for example `52.37`; two decimals is about 1 km) | slice 4a |
| `Weather__Longitude` | home longitude, the same way | slice 4a |
| `Anthropic__ApiKey` | an API key from https://console.anthropic.com | slice 6 |

The API refuses to start without `ConnectionStrings__Postgres`, or with an `Auth__DeviceToken`
under 32 characters. The later fields are ignored until their slice reads them.

The deployment names each key it passes on (`env` with a `secretKeyRef` per key, no `envFrom`), so a
field in the item reaches the pod only once `apps/gemberfit/deployment.yaml` lists it too. The two
`Weather__` entries are `optional: true`: without them the backend fetches no forecast and plans
indoors. With them, the API refuses to start if either isn't a number with a dot, or is out of range.

The 1Password operator copies the item into the Kubernetes secret within 10 minutes, once the
`OnePasswordItem` from slice 1b exists. Check the keys before the first deploy:

```powershell
kubectl -n gemberfit get secret gemberfit-secrets -o go-template='{{range $k, $v := .data}}{{$k}}{{"\n"}}{{end}}'
```

## Every deploy

1. Merge to `projects` main. The **Build and Push GemberFit** workflow tests, publishes and pushes
   `ghcr.io/gemberkoekje/gemberfit:<commit sha>` (and `:latest`):
   https://github.com/Gemberkoekje/projects/actions/workflows/gemberfit-build-and-push.yml
2. Bump the image tag in gembernodes `apps/gemberfit/deployment.yaml` to that sha and merge. Flux
   rolls it out within a few minutes, or at once with
   `flux reconcile kustomization flux-system --with-source`.

```powershell
kubectl -n gemberfit get pods
```

```powershell
curl.exe https://gemberfit.lan.gemberkoekje.nl/healthz
```

The pod is `Running, 1/1` and `/healthz` answers `ok`. Use `curl.exe`, not `curl`: in Windows
PowerShell, `curl` is `Invoke-WebRequest`.
