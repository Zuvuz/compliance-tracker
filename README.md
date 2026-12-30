# Compliance Tracker

A tracker that helps an organisation keep track of the standards and regulations (ISO/IEC 27001, CRA, AI Act and its own policies) that it and its products must meet.

- Architecture: Clean Architecture in .NET 10 (`Domain`, `Application`, `Infrastructure`, `Web`)
- Web: ASP.NET Core MVC
- Database: PostgreSQL with EF Core
- Sign-in: Keycloak via OpenID Connect
- Tests: Reqnroll (BDD) with PostgreSQL and Keycloak in Testcontainers

Project documentation (scope, domain model, class diagram, decisions) is in [`docs/`](docs/README.md). The design rules for the pages are in [docs/design-rules.md](docs/design-rules.md) (US-168).

## Getting started

You need [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Docker Desktop](https://www.docker.com/products/docker-desktop/).

### 1. Passwords for the local environment

Copy `.env.example` to `.env` and choose your own passwords. `.env` is never committed.

```
POSTGRES_PASSWORD=choose-a-password
KEYCLOAK_ADMIN_PASSWORD=choose-another-password
```

### 2. Start PostgreSQL and Keycloak

```bash
docker compose up -d
```

| Service | Address | Notes |
|---|---|---|
| PostgreSQL | `localhost:5433` | Database `compliance_tracker`, user `postgres` |
| Keycloak | `http://localhost:8180` | Admin user `admin`, password from `.env` |

The first start creates the realm `compliance-tracker` from [`keycloak/compliance-tracker-realm.json`](keycloak/compliance-tracker-realm.json), with the client `compliance-tracker-web` and self-registration enabled. Data survives `docker compose down` / `up`.

### 3. Connection string and client secret

Both are read from environment variables, never from files in the repo.

1. In Keycloak (`http://localhost:8180`), open the realm **compliance-tracker** → **Clients** → **compliance-tracker-web** → **Credentials**, and copy the **Client secret**.
2. Set the two variables (Windows; open a new terminal and restart Visual Studio afterwards):

```bash
setx ConnectionStrings__ComplianceTracker "Host=localhost;Port=5433;Database=compliance_tracker;Username=postgres;Password=<POSTGRES_PASSWORD>"
```

```bash
setx Authentication__Keycloak__ClientSecret "<client secret>"
```

### 4. Create the database tables

Nothing to do: when the app runs locally (Development), it creates the tables and runs new migrations
by itself at start-up (`Database:MigrateOnStartup` in `appsettings.Development.json`).

To run them by hand instead, e.g. outside Development:

```bash
dotnet tool install --global dotnet-ef
```

```bash
dotnet ef database update --project src/ComplianceTracker.Infrastructure
```

### 5. Run the app

```bash
dotnet run --project src/ComplianceTracker.Web --launch-profile https
```

Open `https://localhost:7068`, click **Sign in**, and choose **Register** to create a user in Keycloak. After the first sign-in you create your organisation.

## Roles and the system admin

The person who creates an organisation is its **organisation admin**. They invite colleagues from **Users** in the top bar with a role (Organisation admin, Compliance manager, Developer or Auditor). The table "What may each role do?" on that page shows the permissions. Users and **Settings** (the AI feedback consent) are only shown to the organisation admin.

The **system admin** is the owner of the tracker. They see all organisations and their members under **System**, and can change roles, but cannot see the organisations' data. It is a Keycloak realm role, so the app can never give it:

1. Open Keycloak's admin console (http://localhost:8180, user `admin`).
2. Choose the realm `compliance-tracker`, then **Users**, then your user, then **Role mapping**, then **Assign role**, and choose `system-admin`.
3. Sign out of the tracker and in again.

A new Keycloak gets the role and the "realm roles" mapper from `keycloak/compliance-tracker-realm.json`. A Keycloak created before that has neither. Either add them by hand (**Realm roles**: create `system-admin`. **Clients**: open `compliance-tracker-web`, then **Client scopes**, then the dedicated scope, then **Add mapper**, **By configuration**, **User Realm Role**, with the token claim name `roles` and "Add to ID token" on), or delete the realm so it is imported again.

### Linking a project to a GitHub Project (US-107)

On the **Product requirements** tab, the GitHub address can be a repository (`owner/name`), an organisation's GitHub Project (`github.com/orgs/<org>/projects/<number>`), or an organisation (`github.com/<org>`), whose projects you then choose from. A GitHub Project needs a fine-grained token with read access to the organisation's **Projects** and to the **Issues** of its repositories. GitHub cannot limit a token to one project, so use a machine user that is only a member of that project if the others must stay out of reach. The tracker itself only reads the linked project.

### Security alerts from GitHub (US-121)

A project linked to a repository can fetch the repository's **code scanning** alerts (CodeQL and other tools that upload SARIF to GitHub) and **Dependabot** alerts: **Fetch from GitHub** on the **Scans** tab, and with the scheduled sync. Both are free for public repositories; code scanning in a private repository needs GitHub's paid security features. Dependabot alerts must be switched on in the repository under **Settings → Code security**. A private repository's token needs read access to **Code scanning alerts** and **Dependabot alerts**. The tracker only reads.

### Feedback from users (US-063)

Every page has **Send feedback** in the footer. The system admin sees the feedback under **System**, then **Feedback from users**, and can make a GitHub issue of it. That needs a fine-grained GitHub token with only **Issues: read and write** on the tracker's own repository. Set it as an environment variable, never in a file in the repo:

```powershell
$env:Feedback__GitHubToken = "<the token>"
```

The repository is `Zuvuz/compliance-tracker` unless `Feedback__Repository` says otherwise. Without a token, the feedback is kept and the page says so.

### Evidence from tests (US-058)

Tag a scenario with the requirement it proves, e.g. `@cra-I.2(d)`. Run the tests with a TRX logger and upload the file on the project's **Evidence** tab (**Upload test results**):

```bash
dotnet test tests/ComplianceTracker.Specs --logger "trx;LogFileName=results.trx"
```

Passing scenarios become suggested evidence on the Compliance tab; a person accepts or rejects them. The tracker's own specs write their tags into the TRX file (`RequirementTagsHook`), because xUnit leaves them out.

## The local AI (optional)

AI suggestions (US-020) need a local model server. Without one, the app works, and "Suggest mappings" says the AI is not available.

1. Install [Ollama](https://ollama.com/download).
2. Download the two default models:

```bash
ollama pull nomic-embed-text
```

```bash
ollama pull qwen2.5:3b
```

The models are set in the `Ai` section of `appsettings.json` and can be changed without code changes. For example, to use a bigger chat model, or another server with an OpenAI-compatible API (vLLM, LM Studio, llama.cpp):

```bash
setx Ai__ChatModel "qwen2.5:7b"
```

```bash
setx Ai__Provider "OpenAICompatible"
```

```bash
setx Ai__BaseUrl "http://my-gpu-server:8000"
```

Every suggestion stores which models and prompt version made it, so results from different models can be compared.


**How good a suggestion must be (US-105):** suggestions below `Ai:MinimumScoreForStories` and `Ai:MinimumScoreForEvidence` (both 0.5) are not shown. Set them as environment variables, e.g. `Ai__MinimumScoreForEvidence=0.6`. Each suggestion keeps the limit it was made with.

## Running the whole tracker in Docker

The whole system starts over HTTPS with one command (US-017):

```bash
docker compose --profile full up -d --build
```

| What | Address |
|---|---|
| The tracker | `https://localhost:8443` |
| Its own Keycloak | `https://keycloak.localhost:8543` (admin: `admin` and `KEYCLOAK_ADMIN_PASSWORD`) |

How it works:

- **Certificates:** the `certs` service makes what is missing in `./certs`: a local certificate authority, a certificate for `localhost` and `keycloak.localhost`, and one for the database (`postgres-full`). The folder is never committed, and the authority exists only on your machine. To avoid the browser warning, trust `certs/ca.crt` once: on Windows, double-click it → **Install Certificate** → **Current User** → **Trusted Root Certification Authorities**. Delete `./certs` to make new ones.
- **Keycloak:** the Docker stack has its own Keycloak, so the development Keycloak on port 8180 is not changed. Create users there with **Register**. Every user sets up a one-time password (an authenticator app) at the first sign-in, wrong passwords lock the account for a while, and passwords need at least 12 characters (US-089). A Keycloak that already runs is not changed by the realm file; see [docs/keycloak-sikkerhed.md](docs/keycloak-sikkerhed.md).
- **Client secret:** the first start stops the web app with a message that `ClientSecret` is missing. Copy the secret from `https://keycloak.localhost:8543` → realm **compliance-tracker** → **Clients** → **compliance-tracker-web** → **Credentials** into `KEYCLOAK_CLIENT_SECRET` in `.env`, and run the command again.
- **Database:** the Docker stack has its own database, `postgres-full`, apart from the development database on port 5433. It only accepts connections over TLS (US-084). The web app, the migrations and the backup verify its certificate (`SSL Mode=VerifyFull`), which the `certs` service makes as `certs/db.crt`. It has no port on your machine. To look inside, use `docker compose --profile full exec postgres-full psql -U postgres -d compliance_tracker`.
- **Time zone:** the whole installation uses one time zone, Danish time (`Europe/Copenhagen`) unless `TIME_ZONE` in `.env` names another, e.g. `Europe/London` (US-247). The times you read and type and the nightly backup follow it, whatever zone the server is in. It is read at start; with an unknown name the web app stops with a message that names the setting. Outside Docker the setting is `Installation:TimeZone`.
- **Migrations:** they run in their own container (`migrate`) before the web app starts. If a migration fails, the web app is not started; see `docker compose logs migrate`.
- **The web app:** it requires HTTPS for both itself and Keycloak, just like in production. It runs as the non-root user `app`, and the images have no secrets in them. `https://localhost:8443/health` says whether it can reach the database.
- **The AI (optional):** the web app looks for Ollama at `http://host.docker.internal:11434` (set `AI_BASE_URL` in `.env` to change it). Ollama must then listen on more than `127.0.0.1`.

`docker compose up -d` without `--profile full` still starts only PostgreSQL and the development Keycloak, for running the app from Visual Studio.

CI builds both images on every pull request. It starts the whole system and checks that sign-in sends you to Keycloak over HTTPS. It also scans the images with Trivy. When a change is merged to `main`, the web image is published as `ghcr.io/zuvuz/compliance-tracker` with the commit SHA and `latest`.

## Reporting a vulnerability

See [SECURITY.md](SECURITY.md). Each installation also serves the contact at `/.well-known/security.txt`; an installation run by someone else sets its own in the `SecurityContact` settings (US-093).

## Running the tests

```bash
dotnet test
```

Docker Desktop must be running: the integration tests start their own PostgreSQL and Keycloak containers with Testcontainers, so they do not use your local environment. The Keycloak scenario takes about a minute the first time, because the image is downloaded.

### Test coverage (US-140)

Every build measures how much of the code the tests run, and fails if a project falls under its minimum in `build/minimum-coverage.json`. The coverage of each PR is in its job summary, and the HTML report is saved as the artifact `coverage-report-<commit>`. To see it locally:

```bash
dotnet test --settings coverlet.runsettings --collect "XPlat Code Coverage" --results-directory coverage
python build/coverage_gate.py coverage
dotnet tool restore
dotnet reportgenerator "-reports:coverage/**/coverage.cobertura.xml" -targetdir:coverage-report -reporttypes:Html
```

Then open `coverage-report/index.html`. Migrations, generated files (also the Razor views and the `.feature.cs` files) and `Program.cs` are not counted.

## Backups

With the whole system (`--profile full`), the `backup` service backs up the database (`postgres-full`) every night at 02:00 (in the installation's time zone, `TIME_ZONE`) to `./backups` and keeps 30 days. To restore one:

```bash
./scripts/restore.sh backups/compliance_tracker_2026-10-25.dump
```

`docker compose --profile backup up -d` backs up the development database instead, to `./backups/dev`. Restore one of those with `--dev`.

The procedure, what is in a backup, and how the restore is tested are described in [docs/backup-og-gendannelse.md](docs/backup-og-gendannelse.md) (US-014).

## Stopping and resetting

```bash
docker compose down
```

To delete all local data as well (database, Keycloak users and settings):

```bash
docker compose down --volumes
```
