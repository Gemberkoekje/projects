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

The owner signs in with Google, so production refuses to start without it. About ten minutes,
in the Google Cloud console (the "Google Auth Platform" pages; older consoles call them
APIs & Services → OAuth consent screen and Credentials).

1. **A project of its own.** https://console.cloud.google.com/projectcreate, name `Kluskat`, no
   organization. Then pick it in the project picker at the top. The consent screen shows the
   project's app name, so a shared project (such as DatumPrikker's) would greet an invited friend
   with another app's name.
2. **The consent screen.** https://console.cloud.google.com/auth/overview → **Get started**:
   - App information: app name `Kluskat`, user support e-mail: your address.
   - Audience: **External**.
   - Contact information: your address. Agree to the policy and **Create**.
   - Don't upload a logo: a logo needs Google's brand verification, the name alone doesn't.
   - Branding (https://console.cloud.google.com/auth/branding), App domain: home page
     `https://kluskat.gemberkoekje.nl/Over`, privacy policy
     `https://kluskat.gemberkoekje.nl/Privacy`, terms of service
     `https://kluskat.gemberkoekje.nl/Voorwaarden`; authorized domain `gemberkoekje.nl`. These
     pages are open without signing in and show the `Auth__Eigenaar` address as the contact.
   - Data access (https://console.cloud.google.com/auth/scopes): add nothing. Kluskat asks only
     for `openid`, `email` and `profile`, the basic scopes that need no verification.
3. **The client.** https://console.cloud.google.com/auth/clients → **Create client**:
   - Application type: **Web application**, name `Kluskat web`.
   - Authorized JavaScript origins: none.
   - Authorized redirect URIs: `https://kluskat.gemberkoekje.nl/signin-google`, plus
     `http://localhost:8082/signin-google` if you want to try it locally.
   - **Create**, then copy the **Client ID** and the **Client secret** straight into the 1Password
     item (step 4). Newer consoles show the secret only once; a lost one is replaced with
     "Add secret" on the client's page.
4. **Publish.** https://console.cloud.google.com/auth/audience → Publishing status **Testing** →
   **Publish app** → confirm, so it reads **In production**. In "Testing" only listed test users
   can sign in, and an invited friend would be refused by Google before Kluskat even sees her.

### 3. Microsoft sign-in (optional)

For invited people without a Google account; the button only shows when both fields are set. Done
the same way as DatumPrikker's registration.

1. https://entra.microsoft.com → **Applications → App registrations → New registration** (or in
   the Azure portal: https://portal.azure.com/#view/Microsoft_AAD_RegisteredApps/ApplicationsListBlade).
   - Name: `Kluskat`.
   - Supported account types: **Accounts in any organizational directory (Any Microsoft Entra ID
     tenant - Multitenant) and personal Microsoft accounts (e.g. Skype, Xbox)**. Kluskat signs in
     through the `common` endpoint, which needs this choice; "personal accounts only" fails.
   - Redirect URI: platform **Web**, `https://kluskat.gemberkoekje.nl/signin-microsoft`.
   - **Register**.
2. On the app's **Overview**, copy the **Application (client) ID**: that is the client id.
3. **Certificates & secrets → Client secrets → New client secret**: description `kluskat`, expiry
   24 months, **Add**. Copy the **Value** column (not the Secret ID) right away: it is hidden once
   you leave the page.
4. Put a reminder in your calendar a week before that expiry date: Microsoft sign-in stops working
   when the secret lapses (Google sign-in is unaffected). Renewing is step 3 again plus the new
   value in 1Password and a restart.

No API permissions are needed beyond the default `User.Read`.

### 4. The 1Password item

Item **`kluskat-secrets`** in the **Gembercluster** vault. Add the new fields with exactly these
labels (the label is the key the pod sees; the field type does not matter):

| Field label | Value | |
|---|---|---|
| `ConnectionStrings__Postgres` | `Host=postgresql.flux-system.svc.cluster.local;Port=5432;Database=kluskat;Username=kluskat;Password=<from step 1>` | exists |
| `Auth__Eigenaar` | the owner's Google address | new, required |
| `Authentication__Google__ClientId` | from step 2 | new, required |
| `Authentication__Google__ClientSecret` | from step 2 | new, required |
| `Authentication__Microsoft__ClientId` | from step 3 | new, optional |
| `Authentication__Microsoft__ClientSecret` | from step 3 | new, optional |
| `Auth__Password` | the old password | keep until the deploy is done, then delete |

`Auth__Eigenaar` is only used until the owner's first Google sign-in: that sign-in claims the
owner's account (and with it everything from before accounts), and from then on the sign-in itself
is remembered. Other fields are ignored.

The 1Password operator copies the item into the Kubernetes secret within 10 minutes (its log says
`Updating kubernetes secret 'kluskat-secrets'`). Check that the new keys are there before you
deploy:

```bash
kubectl -n kluskat get secret kluskat-secrets -o go-template='{{range $k, $v := .data}}{{$k}}{{"\n"}}{{end}}'
```

A missing required field keeps the pod in `CreateContainerConfigError`. The deployment marks the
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
   `ghcr.io/gemberkoekje/kluskat:<commit sha>` (and `:latest`):
   https://github.com/Gemberkoekje/projects/actions/workflows/kluskat-build-and-push.yml
2. Bump the image tag in gembernodes `apps/kluskat/deployment.yaml` to that sha and merge. The PR's
   "Images exist" check waits for an image that is still building. Flux rolls it out within a few
   minutes, or at once with `flux reconcile kustomization flux-system --with-source`.

```bash
kubectl -n kluskat get pods                       # Running, 1/1
kubectl -n kluskat logs deploy/kluskat | grep -m1 Startvulling
```

The first start seeds the 64 klussen (staggered); later starts leave the list alone.

## The first deploy with accounts (households, 2026-11-30)

This release moves everything from the one-user days to the owner's household (DESIGN.md §8.2). A
checklist, in order:

### Before

- [ ] Google sign-in set up and **published** (step 2).
- [ ] Microsoft sign-in set up, if wanted now (step 3; it can also come later).
- [ ] The new fields in the 1Password item, and the `kubectl … get secret` check above lists them
      (step 4).
- [ ] A safety copy of the database, right before the deploy. The previous image cannot append to
      the moved streams, so going back means restoring this copy:

      ```bash
      MSYS_NO_PATHCONV=1 kubectl -n postgresql exec postgres-1 -c postgres -- pg_dump -d KlusKat > kluskat-voor-accounts.sql
      grep -c "^COPY" kluskat-voor-accounts.sql   # 10 or more; the file is about 100 KB
      ```

      It holds the data-protection keys (anyone with them can forge a sign-in cookie): keep it
      private, outside any repository.

### Deploy

- [ ] Merge the projects PR and wait for the workflow (link above) to push the image.
- [ ] One gembernodes PR: the env vars above in `apps/kluskat/deployment.yaml`, the
      `Auth__Password` env var removed, the image tag set to the merge sha, and the field list in the
      comment of `apps/kluskat/kluskat-secrets.yaml` updated. The deployment already uses
      `strategy: Recreate`, so the old pod is gone before the new one moves anything.
- [ ] Merge it, and optionally `flux reconcile kustomization flux-system --with-source`.

### Check

```bash
kubectl -n kluskat get pods                                          # Running, 1/1
kubectl -n kluskat logs deploy/kluskat | grep -E "eigenaar|verhuisd"
```

Expect these two lines, once:

```text
Account van de eigenaar aangemaakt: <guid>
Gegevens van voor de huishoudens verhuisd naar de eigenaar <guid>: public.mt_doc_klusoverzicht 64, public.mt_doc_voltooiing 19+, public.mt_doc_sessie 1, public.mt_doc_profiel 1, public.mt_streams 64, public.mt_events 85+
```

(The `+`: completions and events from after 2026-11-30.) A pod that stops at start with
"Authentication:Google:… are not set" or "Auth:Eigenaar is not set" touched nothing, because the
configuration is checked before the database: fix the field, wait for the operator's sync, then
`kubectl -n kluskat rollout restart deployment kluskat`.

### Sign in on every device

- [ ] Open https://kluskat.gemberkoekje.nl (or the home-screen app). The old cookie is turned away,
      so the sign-in page shows. **Inloggen met Google**, and pick the account in `Auth__Eigenaar`;
      any other Google account gets "Dit account kent Kluskat nog niet".
- [ ] The log shows `Aanmelding google:… gekoppeld aan de eigenaar <guid>` (first device only).
- [ ] The profile reads as before: on 2026-11-30 that was level 4, 300 XP, 19 klussen, a 3-week
      streak, 3 trophies and the feestmuts.
- [ ] Beheer says "Aangemeld als" with your name.

Not tried yet: signing in from inside an installed home-screen app on an iPhone. If the sign-in
does not stick there, sign in in the browser instead and say so.

### Afterwards

- [ ] Delete the `Auth__Password` field from the 1Password item.
- [ ] After a week without surprises, delete `kluskat-voor-accounts.sql`.
- [ ] The calendar reminder for the Microsoft secret, if you made one in step 3.

### If it goes wrong

Stop the writes first, then restore together; don't run the old image against the moved data.
Flux would undo a manual scale-down, so suspend it while the pod is down:

```bash
flux suspend kustomization flux-system
kubectl -n kluskat scale deployment kluskat --replicas=0
```

The safety copy holds everything from before the deploy. `flux resume kustomization flux-system`
undoes the suspend.

## On the phone

Open https://kluskat.gemberkoekje.nl, sign in with Google, then **Add to Home Screen** (Safari:
Share → Add to Home Screen; Chrome: ⋮ → Install app). It opens full-screen with the cat icon, and the sign-in
lasts a year.
