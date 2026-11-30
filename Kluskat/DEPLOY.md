# Deploying Kluskat on gembernodes

Kluskat runs as one pod in namespace `kluskat`, against the cluster's shared PostgreSQL, at
**https://kluskat.gemberkoekje.nl** (the `*.gemberkoekje.nl` wildcard already points at the
cluster). Manifests live in the gembernodes repo under `apps/kluskat/`.

## One-time setup

### 1. Database and login

```bash
psql -h 192.168.1.232 -U postgres -d postgres
```

```sql
-- The app's login: not a superuser, can't create databases or roles (the defaults).
CREATE ROLE kluskat LOGIN;
\password kluskat
CREATE DATABASE kluskat OWNER kluskat;
-- Every login may connect to a new database; only kluskat may connect to this one.
REVOKE CONNECT, TEMPORARY ON DATABASE kluskat FROM PUBLIC;
```

Make the password with, for example, `openssl rand -hex 24` (hex keeps the connection string
valid). Marten creates its tables at the first start; as the database owner it may.

### 2. Google sign-in (required)

The owner signs in with Google, so production refuses to start without it.

1. In the [Google Cloud console](https://console.cloud.google.com/), make a project named
   **Kluskat**. The consent screen shows the project's app name, so a shared project would greet an
   invited friend with another app's name.
2. **APIs & Services → OAuth consent screen**: External, app name Kluskat, your support address.
   The scopes are the basic `openid`, `email` and `profile`, which need no verification. Then
   **Publish app**: in "Testing" only listed test users can sign in.
3. **Credentials → Create credentials → OAuth client ID**: Web application, authorized redirect
   URI `https://kluskat.gemberkoekje.nl/signin-google` (add `http://localhost:8082/signin-google` to
   try it locally). Copy the client id and secret into the 1Password item (step 4).

### 3. Microsoft sign-in (optional)

For invited people without a Google account; the button only shows when both fields are set.

1. In the [Entra admin center](https://entra.microsoft.com/), **App registrations → New
   registration**: name Kluskat, supported accounts "any organizational directory and personal
   Microsoft accounts" (the sign-in uses the `common` endpoint), redirect URI (Web)
   `https://kluskat.gemberkoekje.nl/signin-microsoft`.
2. **Certificates & secrets → New client secret**. Copy its *value* (shown once) and the
   application (client) id into the 1Password item. The secret expires (at most 24 months): note
   the date, because Microsoft sign-in stops working when it lapses.

### 4. The 1Password item

Item **`kluskat-secrets`** in the **Gembercluster** vault, with these field labels:

- `ConnectionStrings__Postgres`:
  `Host=postgresql.flux-system.svc.cluster.local;Port=5432;Database=kluskat;Username=kluskat;Password=<from step 1>`
- `Auth__Eigenaar`: the owner's Google address. Its first Google sign-in claims the owner's account
  (and with it everything from before accounts); after that the sign-in itself is remembered.
- `Authentication__Google__ClientId` and `Authentication__Google__ClientSecret` (step 2).
- `Authentication__Microsoft__ClientId` and `Authentication__Microsoft__ClientSecret` (step 3,
  optional).

`Auth__Password` is no longer read and can go once accounts are live. Other fields are ignored. A
missing required one keeps the pod in `CreateContainerConfigError`; the deployment marks the
Microsoft pair `optional: true`:

```yaml
            - name: Auth__Eigenaar
              valueFrom:
                secretKeyRef: { name: kluskat-secrets, key: Auth__Eigenaar }
            - name: Authentication__Google__ClientId
              valueFrom:
                secretKeyRef: { name: kluskat-secrets, key: Authentication__Google__ClientId }
            - name: Authentication__Google__ClientSecret
              valueFrom:
                secretKeyRef: { name: kluskat-secrets, key: Authentication__Google__ClientSecret }
            - name: Authentication__Microsoft__ClientId
              valueFrom:
                secretKeyRef: { name: kluskat-secrets, key: Authentication__Microsoft__ClientId, optional: true }
            - name: Authentication__Microsoft__ClientSecret
              valueFrom:
                secretKeyRef: { name: kluskat-secrets, key: Authentication__Microsoft__ClientSecret, optional: true }
```

## Every deploy

1. Push `projects` main. The **Build and Push Kluskat** workflow tests, publishes and pushes
   `ghcr.io/gemberkoekje/kluskat:<commit sha>` (and `:latest`).
2. Bump the image tag in gembernodes `apps/kluskat/deployment.yaml` to that sha and merge.
   Flux rolls it out within a few minutes.

```bash
kubectl -n kluskat get pods                       # Running, 1/1
kubectl -n kluskat logs deploy/kluskat | grep -m1 Startvulling
```

The first start seeds the 64 klussen (staggered); later starts leave the list alone.

## The first deploy with accounts (households, 2026-11-30)

This release moves everything from the one-user days to the owner's household; see DESIGN.md §8.2.

1. Before: steps 2–4 above, and a safety copy of the database. The previous image cannot append to
   the moved streams, so going back means restoring this copy together with the old image.

   ```bash
   MSYS_NO_PATHCONV=1 kubectl -n postgresql exec postgres-1 -c postgres -- pg_dump -d KlusKat > kluskat-voor-accounts.sql
   ```

   It holds the data-protection keys (anyone with them can forge a sign-in cookie): keep it private
   and delete it once the release has settled.
2. One gembernodes PR: the env vars above, `Auth__Password` removed, and the image tag bumped. The
   deployment already uses `strategy: Recreate`, so the old pod is gone before the new one moves
   anything.
3. Expect in the log, once:

   ```text
   Account van de eigenaar aangemaakt: <guid>
   Gegevens van voor de huishoudens verhuisd naar de eigenaar <guid>: public.mt_doc_klusoverzicht 64, public.mt_doc_voltooiing 19+, public.mt_doc_sessie 1, public.mt_doc_profiel 1, public.mt_streams 64, public.mt_events 85+
   ```

   A start that stops with "Authentication:Google:… are not set" or "Auth:Eigenaar is not set"
   touched nothing: the configuration is checked before the database.
4. On every device: the old cookie is turned away, so sign in once with Google. The log then shows
   `Aanmelding google:… gekoppeld aan de eigenaar <guid>`, and the profile reads as before.

## On the phone

Open https://kluskat.gemberkoekje.nl, sign in with Google, then **Add to Home Screen** (Safari: Share → Add to
Home Screen; Chrome: ⋮ → Install app). It opens full-screen with the cat icon, and the sign-in
lasts a year.
