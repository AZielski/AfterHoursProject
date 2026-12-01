# Zaliczenie — drone threat reporting system

**Language:** [English](#english) · [Polski](#polski)

---

<a id="english"></a>

## English

Zaliczenie is a system for reporting and assessing drone threats. Residents report sightings
from a mobile app (photo or video plus GPS), simulated base stations stream encrypted radar and
sensor data, an AI heuristic pre-classifies every report and radar track, and officers in a web
panel review the classifications, raise and close alerts, and manage users.

### Contents

1. [Architecture](#en-architecture)
2. [Required tools](#en-tools)
3. [Running the system step by step](#en-run)
4. [Addresses and test accounts](#en-addresses)
5. [Running the mobile app](#en-mobile)
6. [Tests](#en-tests)
7. [Code coverage and SonarQube](#en-sonar)
8. [Design decisions](#en-decisions)
9. [Troubleshooting](#en-troubleshooting)

<a id="en-architecture"></a>

### 1. Architecture

The whole system is orchestrated by **.NET Aspire** (`Zaliczenie.AppHost`). One command starts
every service, container and simulator.

| Project | Role |
|---|---|
| `Zaliczenie.AppHost` | Aspire orchestrator: PostgreSQL, Keycloak, Redis, API, web panel, base station simulators, mobile app, dev tunnel |
| `Zaliczenie.ApiService` | ASP.NET Core REST API (controllers → services → repositories), EF Core + PostgreSQL, SignalR hub, background workers |
| `Zaliczenie.Web` | Blazor Server panel for operators, officers and admins |
| `Zaliczenie.Mobile` | .NET MAUI app (Android, iOS) for residents |
| `Zaliczenie.BaseStation` | Base station simulator: registers its devices, streams encrypted telemetry and health reports, simulates drone and bird flights |
| `Zaliczenie.Contracts` | DTOs and shared logic (e.g. `GeoMath`, IoT envelope crypto) used by the API, panel, app and stations |
| `Zaliczenie.ServiceDefaults` | Shared Aspire defaults: OpenTelemetry, health checks, service discovery, resilience, security headers |
| `Zaliczenie.MauiServiceDefaults` | The same defaults for the MAUI app (without ASP.NET Core) |
| `Zaliczenie.ApiService.Tests` | xUnit unit, database and integration tests |
| `Zaliczenie.Tests.Python` | End-to-end tests of the web panel (pytest + Playwright) |

Infrastructure started by the AppHost:

- **PostgreSQL**: a container locally (with pgAdmin); in Azure, a Flexible Server with zone-redundant high availability.
- **Keycloak**: simulates the *mObywatel* identity provider (realm `mobywatel-mock`, imported from `Zaliczenie.AppHost/Realms`).
- **Redis**: cache for dashboard analytics.
- **Dev tunnel**: makes the API reachable from the Android emulator.

<a id="en-tools"></a>

### 2. Required tools

| Tool | Version used | Needed for |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download) | 11.0.100 | everything |
| [Aspire CLI](https://aspire.dev) | 17.0.0 | `aspire run`, managing resources |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | 29.x | PostgreSQL, Keycloak and Redis containers; database tests (Testcontainers) |
| HTTPS developer certificate | — | `dotnet dev-certs https --trust` |
| .NET workloads `android` (and `ios` on macOS) | 37.x / 27.x | the mobile app only |
| Android SDK + emulator | API 24+ | the mobile app only |
| Visual Studio 2026 / Rider / VS Code | optional | IDE |
| [Python](https://www.python.org/) + pip | 3.12+ (tested with 3.15) | end-to-end tests only |
| [SonarQube](https://www.sonarsource.com/products/sonarqube/) + `dotnet-sonarscanner` | scanner 12.x | code analysis only |

Install the mobile workloads with:

```powershell
dotnet workload install android
```

<a id="en-run"></a>

### 3. Running the system step by step

1. **Start Docker Desktop** and wait until it is running.

2. **Trust the HTTPS development certificate** (once per machine):

   ```powershell
   dotnet dev-certs https --trust
   ```

3. **Set the two AppHost secrets** (once per machine). They are stored in user secrets, not in the
   repository:

   ```powershell
   dotnet user-secrets set "Parameters:iot-master-key" "<any random text, at least 32 characters>" --project Zaliczenie.AppHost
   ```

   ```powershell
   dotnet user-secrets set "Parameters:keycloak-admin-secret" "zaliczenie-admin-dev-secret" --project Zaliczenie.AppHost
   ```

   - `iot-master-key` is the master key from which the API and the base stations derive per-device
     encryption keys (HKDF). It must be at least 32 characters.
   - `keycloak-admin-secret` is the secret of the `zaliczenie-admin` client in the imported realm.
     The API uses it to manage users in Keycloak. It must match the value in
     `Zaliczenie.AppHost/Realms/mobywatel-mock-realm.json`.

   If you skip this step, the Aspire dashboard asks for the missing values on start-up.

4. **Start the whole system** from the repository root:

   ```powershell
   aspire run
   ```

   Alternatively: `dotnet run --project Zaliczenie.AppHost`, or run `Zaliczenie.AppHost` from the IDE.
   On first start Docker downloads the images and Keycloak imports the realm; this can take a few
   minutes. The API applies EF Core migrations automatically on start-up.

5. **Open the Aspire dashboard** (its URL is printed in the console). It shows the state, logs,
   traces and metrics of every resource.

6. **Open the web panel** at <https://localhost:7225> and sign in with one of the
   [test accounts](#en-addresses).

<a id="en-addresses"></a>

### 4. Addresses and test accounts

| Service | Address |
|---|---|
| Web panel | <https://localhost:7225> |
| API | <https://localhost:7518> |
| Swagger UI (Development only) | <https://localhost:7518/swagger> |
| OpenAPI document (Development only) | <https://localhost:7518/openapi/v1.json> |
| Keycloak | <http://localhost:8080> (admin console credentials are in the Aspire dashboard, under the `keycloak` resource) |
| Aspire dashboard | printed by `aspire run` |

Test accounts in the `mobywatel-mock` realm. **These are development-only credentials** defined in
the realm file; never use them outside a local environment:

| Login | Roles | Password |
|---|---|---|
| `jan.kowalski` | resident | `Test123!` |
| `maria.nowak` | resident | `Test123!` |
| `anna.operator` | operator | `Test123!` |
| `piotr.oficer` | officer, operator | `Test123!` |
| `admin` | admin | `Test123!` |

What each role can do:

- **resident**: submits reports and sees their own reports (mobile app);
- **operator**: dashboard, reports, situation map, devices, alerts (acknowledging);
- **officer**: everything an operator can do, plus reviewing AI classifications, classifying reports and closing alerts;
- **admin**: everything an officer can do, plus user management (roles, blocking).

To call the API from Swagger, click **Authorize**, select the `openid` and `profile` scopes and sign
in with a test account.

<a id="en-mobile"></a>

### 5. Running the mobile app

The AppHost starts the Android emulator and the mobile app together with the rest of the system
(`AddMauiProject` + `AddAndroidEmulator`). The app reaches the API through the Aspire dev tunnel
(`api-tunnel`). It needs the `android` workload and an Android emulator (API 24 or later).

The app targets Android and iOS only; the Windows and Mac Catalyst targets were removed.

<a id="en-tests"></a>

### 6. Tests

#### .NET tests (unit, database, integration)

Docker must be running: the database and integration tests start their own PostgreSQL container
(Testcontainers). The application does **not** need to be running.

```powershell
dotnet test Zaliczenie.ApiService.Tests
```

Only the unit tests (no Docker needed):

```powershell
dotnet test Zaliczenie.ApiService.Tests --filter "Category!=Database&Category!=Integration"
```

| Category | What it covers |
|---|---|
| unit (`Unit/`) | pure logic: geometry, IoT crypto, status transitions, the AI heuristic classifier, controller responses |
| `Database` (`Repositories/`, `Services/`) | repositories and services against a real PostgreSQL; each test gets its own fresh database |
| `Integration` (`Integration/`) | the whole API over HTTP (`WebApplicationFactory`): routing, authorization, status codes, security headers |

#### End-to-end tests of the web panel (Python + Playwright)

These tests drive a real browser against a **running** system, so start it first with `aspire run`.

```powershell
cd Zaliczenie.Tests.Python
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
playwright install chromium
pytest
```

Optional environment variables: `WEB_URL` (default `https://localhost:7225`), `API_URL` (default
`https://localhost:7518`), `TEST_PASSWORD` (default `Test123!`).

<a id="en-sonar"></a>

### 7. Code coverage and SonarQube

`sonar.ps1` runs the whole analysis: it starts the scanner, builds the solution, runs the tests
with code coverage (coverlet, OpenCover format, settings in `coverage.runsettings`) and sends the
results to SonarQube.

```powershell
dotnet tool install --global dotnet-sonarscanner
```

```powershell
$env:SONAR_TOKEN = "<token from SonarQube: My Account → Security>"
```

```powershell
./sonar.ps1
```

By default it uses the project key `zaliczenie` and `http://localhost:9000`; both can be changed
with `-ProjectKey` and `-HostUrl`. Docker must be running so that all tests (and their coverage)
are included.

Excluded from analysis: the EF Core `Migrations` folder (generated code). Excluded from coverage:
tests, the Python test project and `Program.cs`.

<a id="en-decisions"></a>

### 8. Design decisions

#### Architecture and orchestration

- **.NET Aspire as the single entry point.** One `aspire run` starts the database, identity
  provider, cache, API, panel, simulators and the mobile app, with service discovery, health
  checks and OpenTelemetry wired in through `ServiceDefaults`.
- **Layered API: controllers → services → repositories.** Controllers only map results to HTTP;
  business logic lives in services; data access lives in repositories built on `RepositoryBase<T>`.
  Shared DTOs live in `Zaliczenie.Contracts`, so the API, panel, app and stations use the same types.
- **Services return status enums, not message strings.** For example `AdminServiceResultStatus`,
  `ReportServiceResultStatus`, `IotServiceResultStatus`, `ReviewOutcome`, `ThreatOutcome`.
  The controller maps each status to exactly one HTTP code, so a status can't be mistaken for a
  success.
- **A separate `MauiServiceDefaults` project.** `ServiceDefaults` depends on ASP.NET Core, which can't
  target Android or iOS (NETSDK1082), so the MAUI app has its own copy of the defaults.

#### Identity and security

- **Keycloak simulates the *mObywatel* identity provider.** The realm (clients, roles, test users)
  is imported from a file on Keycloak's first start, so the setup is reproducible.
- **Four roles:** `resident`, `operator`, `officer`, `admin`, enforced with authorization policies
  (`Resident`, `Panel`, `Officer`, `Admin`).
- **Blocked accounts are rejected on every request.** `[RequireActiveUser]` checks `IsActive` in the
  database, so blocking takes effect immediately, not when the token expires.
- **User management goes through the Keycloak Admin API.** The `zaliczenie-admin` client uses the
  `kc-admin-api` scope and the `view-realm` role. Keycloak (the source of truth for signing in) is
  updated first, and the local database only after that succeeds; if Keycloak fails, the API
  returns `502` instead of leaving the two out of sync. An admin can't block themselves or remove
  their own admin role.
- **The panel refreshes tokens itself.** `CookieTokenRefresher` uses the refresh token stored in the
  authentication cookie; if refreshing fails, the user is signed out instead of seeing `401` errors.
- **`X-Dev-User` header for development and tests only.** It lets the mobile app and the E2E tests
  act as a given user without Keycloak. It is registered **and** selected only in the
  `Development` environment, so in production it is ignored.
- **Swagger signs in through Keycloak** with a public client (`swagger`) and PKCE, and is available
  only in Development.
- **Hardening after a penetration test:**
  - security headers on every response (`X-Content-Type-Options`, `X-Frame-Options`,
    `Referrer-Policy`, CSP `frame-ancestors 'none'`);
  - HSTS outside Development, and no `Server` header;
  - per-IP rate limiting on the anonymous IoT endpoint (120 requests per minute);
  - LIKE wildcards (`%`, `_`) escaped in user search;
  - Keycloak failures returned as `502` instead of `500`.

#### Data and the database

- **EF Core with PostgreSQL**, snake_case naming, and a retrying execution strategy. Because of that
  strategy, manual transactions are wrapped in `CreateExecutionStrategy().ExecuteAsync(...)`.
- **Mapping in SQL, not in memory.** Reads that need related data (e.g. `AlertDto`) are `Select`
  projections, so EF generates JOINs instead of loading entities with missing navigations.
- **Officer reviews are protected against double review.** The AI classification row is locked
  (`SELECT ... FOR UPDATE`) inside a transaction, so two officers can't review the same item.
- **Idempotent report submission.** Each report carries a `ClientReportId`. A retry returns the
  existing report with `200`; a new report returns `201 Created` with a `Location` header.
- **"Nothing yet" is `200` with an empty list, never `404`.** The panel and the app treat any
  non-success status as an error.
- **Media files** are stored locally with a SHA-256 checksum that is verified on upload.
- **Azure:** PostgreSQL is configured as a Flexible Server with zone-redundant high availability;
  locally the same resource runs as a container.

#### Threat assessment and IoT

- **AI heuristic classifier** (`HeuristicThreatClassifier`) runs in a background worker fed by a
  queue. For reports it uses keywords, time of day, nearby witnesses, radar confirmation, video
  and a GPS-spoofing flag; for tracks it uses sensor confirmations, speed, altitude and distance to
  the base station.
- **Alerts:** a classification of level 3 or higher raises or escalates an alert; only an officer
  can close one (an AI suggestion never closes an alert).
- **Encrypted IoT envelopes:** AES-GCM with per-device keys derived by HKDF from the master key,
  a replay guard, and a ±2 minute clock-skew window.
- **Track association:** a radar detection joins the nearest active track seen in the last
  10 seconds within 300 m; otherwise it starts a new track. A track is assessed at its 5th point
  and then every 15 points, and marked lost after 20 seconds of silence.

#### API

- **API versioning** with `Asp.Versioning`. The version is read from the `X-Api-Version` header or
  the `api-version` query parameter, and v1 is assumed when none is given, so existing clients
  keep working without changing URLs.
- **The `AV0029` and `AV0030` analyzer rules are switched off** (in `.globalconfig`). The fix they
  suggest needs `Asp.Versioning.OpenApi`, whose every released version requires
  Microsoft.OpenApi 2.x, while `Microsoft.AspNetCore.OpenApi` 11 requires 3.x. Re-enable them
  once Asp.Versioning supports Microsoft.OpenApi 3.
- **Accurate `ProducesResponseType`.** Every endpoint documents only the statuses it really returns,
  with `ProblemDetails` for errors produced by `Problem(...)`.

#### Dashboard and caching

- **The dashboard is split into two parts:**
  - `GET /panel/dashboard`: operational counters (alerts, pending reports, tracks, devices).
    Always read from the database.
  - `GET /panel/dashboard/trends?hours=`: analytics over a time window. Cached in **Redis** for
    60 seconds; the response carries `GeneratedAtUtc`, shown in the panel.
- **Caching sits in the service (`IDistributedCache`), not in output caching.** That way
  authorization and the active-user check still run on every request. If Redis is unavailable,
  the data is computed from the database.
- **The panel updates live over SignalR.** Events refresh the counters immediately; trends come
  from the cache.

#### Quality and testing

- **Database tests use a template database.** One PostgreSQL container is started (Testcontainers),
  migrations run once into a template, and every test gets its own copy
  (`CREATE DATABASE ... TEMPLATE`). Connection pooling is off for test databases, because a
  separate pool per database would exceed PostgreSQL's connection limit.
- **Integration tests** use `WebApplicationFactory` with a test authentication handler and an
  in-memory cache instead of Redis.
- **Coverage includes `async` code.** The `CompilerGeneratedAttribute` exclusion would remove every
  `async` method (state machines), so it is not used.
- **Logging calls with arguments are guarded by `logger.IsEnabled(...)`** (CA1873), so the
  arguments are only evaluated when the log level is enabled.

<a id="en-troubleshooting"></a>

### 9. Troubleshooting

| Problem | Cause and fix |
|---|---|
| Keycloak: "Client not found", or a new client/role is missing | Keycloak imports the realm only on **first** start; later changes to the realm file are ignored because the data lives in a volume. Stop the AppHost, delete the volume `zaliczenie.apphost-*-keycloak-data` (Docker Desktop → Volumes) and start again. This removes everything changed in the Keycloak console. |
| `id_token_hint` error after resetting Keycloak | The browser still has cookies from the old Keycloak. Clear cookies for `localhost`. |
| `FileNotFoundException` for an assembly, or missing `*.deps.json` in `bin` | Damaged build output, usually from building while the AppHost was building or running. Stop the AppHost and run `dotnet build Zaliczenie.slnx --no-incremental`. |
| Build fails with "file is being used by another process" | An application is still running. Stop the AppHost (or one resource: `aspire resource apiservice stop`) before building. |
| Database or integration tests fail to start | Docker is not running. |
| `Brak Iot:MasterKey (min. 32 znaki)` | The `iot-master-key` parameter is missing or shorter than 32 characters; see step 3. |

---

<a id="polski"></a>

## Polski

Zaliczenie to system do zgłaszania i oceny zagrożeń ze strony dronów. Mieszkańcy zgłaszają
obserwacje z aplikacji mobilnej (zdjęcie lub film i GPS), symulowane stacje bazowe przesyłają
zaszyfrowane dane z radaru i czujników, heurystyka AI wstępnie klasyfikuje każde zgłoszenie
i każdą trasę radarową, a oficerowie w panelu webowym weryfikują klasyfikacje, podnoszą
i zamykają alerty oraz zarządzają użytkownikami.

### Spis treści

1. [Architektura](#pl-architektura)
2. [Wymagane narzędzia](#pl-narzedzia)
3. [Uruchomienie krok po kroku](#pl-uruchomienie)
4. [Adresy i konta testowe](#pl-adresy)
5. [Uruchomienie aplikacji mobilnej](#pl-mobile)
6. [Testy](#pl-testy)
7. [Pokrycie kodu i SonarQube](#pl-sonar)
8. [Decyzje projektowe](#pl-decyzje)
9. [Rozwiązywanie problemów](#pl-problemy)

<a id="pl-architektura"></a>

### 1. Architektura

Całym systemem zarządza **.NET Aspire** (`Zaliczenie.AppHost`). Jedno polecenie uruchamia
wszystkie usługi, kontenery i symulatory.

| Projekt | Rola |
|---|---|
| `Zaliczenie.AppHost` | Orkiestrator Aspire: PostgreSQL, Keycloak, Redis, API, panel webowy, symulatory stacji bazowych, aplikacja mobilna, tunel deweloperski |
| `Zaliczenie.ApiService` | REST API w ASP.NET Core (kontrolery → serwisy → repozytoria), EF Core + PostgreSQL, hub SignalR, procesy w tle |
| `Zaliczenie.Web` | Panel Blazor Server dla operatorów, oficerów i administratorów |
| `Zaliczenie.Mobile` | Aplikacja .NET MAUI (Android, iOS) dla mieszkańców |
| `Zaliczenie.BaseStation` | Symulator stacji bazowej: rejestruje swoje urządzenia, wysyła zaszyfrowaną telemetrię i raporty stanu, symuluje przeloty dronów i ptaków |
| `Zaliczenie.Contracts` | DTO i wspólna logika (np. `GeoMath`, szyfrowanie kopert IoT) używane przez API, panel, aplikację i stacje |
| `Zaliczenie.ServiceDefaults` | Wspólne ustawienia Aspire: OpenTelemetry, health checki, service discovery, odporność na błędy, nagłówki bezpieczeństwa |
| `Zaliczenie.MauiServiceDefaults` | Te same ustawienia dla aplikacji MAUI (bez ASP.NET Core) |
| `Zaliczenie.ApiService.Tests` | Testy jednostkowe, bazodanowe i integracyjne (xUnit) |
| `Zaliczenie.Tests.Python` | Testy end-to-end panelu webowego (pytest + Playwright) |

Infrastruktura uruchamiana przez AppHost:

- **PostgreSQL**: lokalnie kontener (z pgAdminem); w Azure Flexible Server z wysoką dostępnością między strefami.
- **Keycloak**: symuluje dostawcę tożsamości *mObywatel* (realm `mobywatel-mock`, importowany z `Zaliczenie.AppHost/Realms`).
- **Redis**: cache dla statystyk dashboardu.
- **Tunel deweloperski**: udostępnia API emulatorowi Androida.

<a id="pl-narzedzia"></a>

### 2. Wymagane narzędzia

| Narzędzie | Używana wersja | Potrzebne do |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download) | 11.0.100 | wszystkiego |
| [Aspire CLI](https://aspire.dev) | 17.0.0 | `aspire run`, zarządzanie zasobami |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | 29.x | kontenery PostgreSQL, Keycloak i Redis; testy bazodanowe (Testcontainers) |
| Deweloperski certyfikat HTTPS | — | `dotnet dev-certs https --trust` |
| Workloady .NET `android` (i `ios` na macOS) | 37.x / 27.x | tylko aplikacja mobilna |
| Android SDK + emulator | API 24+ | tylko aplikacja mobilna |
| Visual Studio 2026 / Rider / VS Code | opcjonalnie | IDE |
| [Python](https://www.python.org/) + pip | 3.12+ (testowane na 3.15) | tylko testy end-to-end |
| [SonarQube](https://www.sonarsource.com/products/sonarqube/) + `dotnet-sonarscanner` | skaner 12.x | tylko analiza kodu |

Workloady mobilne instaluje się poleceniem:

```powershell
dotnet workload install android
```

<a id="pl-uruchomienie"></a>

### 3. Uruchomienie krok po kroku

1. **Uruchom Docker Desktop** i poczekaj, aż będzie gotowy.

2. **Zaufaj deweloperskiemu certyfikatowi HTTPS** (raz na komputer):

   ```powershell
   dotnet dev-certs https --trust
   ```

3. **Ustaw dwa sekrety AppHosta** (raz na komputer). Trafiają do user secrets, nie do
   repozytorium:

   ```powershell
   dotnet user-secrets set "Parameters:iot-master-key" "<dowolny losowy tekst, co najmniej 32 znaki>" --project Zaliczenie.AppHost
   ```

   ```powershell
   dotnet user-secrets set "Parameters:keycloak-admin-secret" "zaliczenie-admin-dev-secret" --project Zaliczenie.AppHost
   ```

   - `iot-master-key` to klucz główny, z którego API i stacje bazowe wyprowadzają klucze
     szyfrujące dla poszczególnych urządzeń (HKDF). Musi mieć co najmniej 32 znaki.
   - `keycloak-admin-secret` to sekret klienta `zaliczenie-admin` z importowanego realmu. API
     używa go do zarządzania użytkownikami w Keycloaku. Musi być zgodny z wartością w
     `Zaliczenie.AppHost/Realms/mobywatel-mock-realm.json`.

   Jeśli pominiesz ten krok, dashboard Aspire poprosi o brakujące wartości przy starcie.

4. **Uruchom cały system** z katalogu głównego repozytorium:

   ```powershell
   aspire run
   ```

   Alternatywnie: `dotnet run --project Zaliczenie.AppHost` albo uruchom `Zaliczenie.AppHost`
   z IDE. Przy pierwszym starcie Docker pobiera obrazy, a Keycloak importuje realm; może to potrwać
   kilka minut. API samo stosuje migracje EF Core przy starcie.

5. **Otwórz dashboard Aspire** (jego adres jest wypisany w konsoli). Pokazuje stan, logi, ślady
   i metryki wszystkich zasobów.

6. **Otwórz panel webowy** pod adresem <https://localhost:7225> i zaloguj się jednym z
   [kont testowych](#pl-adresy).

<a id="pl-adresy"></a>

### 4. Adresy i konta testowe

| Usługa | Adres |
|---|---|
| Panel webowy | <https://localhost:7225> |
| API | <https://localhost:7518> |
| Swagger UI (tylko Development) | <https://localhost:7518/swagger> |
| Dokument OpenAPI (tylko Development) | <https://localhost:7518/openapi/v1.json> |
| Keycloak | <http://localhost:8080> (dane do konsoli administracyjnej są w dashboardzie Aspire, przy zasobie `keycloak`) |
| Dashboard Aspire | wypisywany przez `aspire run` |

Konta testowe w realmie `mobywatel-mock`. **To dane wyłącznie deweloperskie**, zdefiniowane
w pliku realmu; nie używaj ich poza środowiskiem lokalnym:

| Login | Role | Hasło |
|---|---|---|
| `jan.kowalski` | resident | `Test123!` |
| `maria.nowak` | resident | `Test123!` |
| `anna.operator` | operator | `Test123!` |
| `piotr.oficer` | officer, operator | `Test123!` |
| `admin` | admin | `Test123!` |

Co może każda rola:

- **resident** (mieszkaniec): wysyła zgłoszenia i widzi własne zgłoszenia (aplikacja mobilna);
- **operator**: dashboard, zgłoszenia, mapa sytuacji, urządzenia, alerty (przyjmowanie);
- **officer** (oficer): wszystko co operator, a do tego weryfikacja klasyfikacji AI, klasyfikowanie zgłoszeń i zamykanie alertów;
- **admin**: wszystko co oficer, a do tego zarządzanie użytkownikami (role, blokowanie).

Aby wywołać API ze Swaggera, kliknij **Authorize**, zaznacz zakresy `openid` i `profile`
i zaloguj się kontem testowym.

<a id="pl-mobile"></a>

### 5. Uruchomienie aplikacji mobilnej

AppHost uruchamia emulator Androida i aplikację mobilną razem z resztą systemu
(`AddMauiProject` + `AddAndroidEmulator`). Aplikacja łączy się z API przez tunel deweloperski
Aspire (`api-tunnel`). Potrzebny jest workload `android` i emulator Androida (API 24 lub nowszy).

Aplikacja jest budowana tylko na Androida i iOS; platformy Windows i Mac Catalyst zostały
usunięte.

<a id="pl-testy"></a>

### 6. Testy

#### Testy .NET (jednostkowe, bazodanowe, integracyjne)

Docker musi działać: testy bazodanowe i integracyjne uruchamiają własny kontener PostgreSQL
(Testcontainers). Sama aplikacja **nie** musi być uruchomiona.

```powershell
dotnet test Zaliczenie.ApiService.Tests
```

Tylko testy jednostkowe (bez Dockera):

```powershell
dotnet test Zaliczenie.ApiService.Tests --filter "Category!=Database&Category!=Integration"
```

| Kategoria | Co sprawdza |
|---|---|
| jednostkowe (`Unit/`) | czysta logika: geometria, kryptografia IoT, przejścia statusów, heurystyczny klasyfikator AI, odpowiedzi kontrolerów |
| `Database` (`Repositories/`, `Services/`) | repozytoria i serwisy na prawdziwym PostgreSQL; każdy test dostaje własną, świeżą bazę |
| `Integration` (`Integration/`) | całe API przez HTTP (`WebApplicationFactory`): routing, autoryzacja, kody statusu, nagłówki bezpieczeństwa |

#### Testy end-to-end panelu webowego (Python + Playwright)

Te testy sterują prawdziwą przeglądarką i wymagają **działającego** systemu, więc najpierw uruchom
go poleceniem `aspire run`.

```powershell
cd Zaliczenie.Tests.Python
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
playwright install chromium
pytest
```

Opcjonalne zmienne środowiskowe: `WEB_URL` (domyślnie `https://localhost:7225`), `API_URL`
(domyślnie `https://localhost:7518`), `TEST_PASSWORD` (domyślnie `Test123!`).

<a id="pl-sonar"></a>

### 7. Pokrycie kodu i SonarQube

`sonar.ps1` wykonuje całą analizę: uruchamia skaner, buduje solucję, uruchamia testy z pomiarem
pokrycia (coverlet, format OpenCover, ustawienia w `coverage.runsettings`) i wysyła wyniki do
SonarQube.

```powershell
dotnet tool install --global dotnet-sonarscanner
```

```powershell
$env:SONAR_TOKEN = "<token z SonarQube: My Account → Security>"
```

```powershell
./sonar.ps1
```

Domyślnie używa klucza projektu `zaliczenie` i adresu `http://localhost:9000`; oba można zmienić
parametrami `-ProjectKey` i `-HostUrl`. Docker musi działać, żeby uwzględnić wszystkie testy (i ich
pokrycie).

Wyłączone z analizy: folder `Migrations` z EF Core (kod generowany). Wyłączone z pokrycia: testy,
projekt testów w Pythonie i `Program.cs`.

<a id="pl-decyzje"></a>

### 8. Decyzje projektowe

#### Architektura i orkiestracja

- **.NET Aspire jako jedyny punkt wejścia.** Jedno `aspire run` uruchamia bazę danych, dostawcę
  tożsamości, cache, API, panel, symulatory i aplikację mobilną, z service discovery, health
  checkami i OpenTelemetry podłączonymi przez `ServiceDefaults`.
- **Warstwowe API: kontrolery → serwisy → repozytoria.** Kontrolery tylko mapują wyniki na HTTP;
  logika biznesowa jest w serwisach; dostęp do danych w repozytoriach opartych na
  `RepositoryBase<T>`. Wspólne DTO są w `Zaliczenie.Contracts`, więc API, panel, aplikacja
  i stacje używają tych samych typów.
- **Serwisy zwracają enumy statusów, a nie komunikaty tekstowe.** Na przykład
  `AdminServiceResultStatus`, `ReportServiceResultStatus`, `IotServiceResultStatus`,
  `ReviewOutcome`, `ThreatOutcome`. Kontroler mapuje każdy status na dokładnie jeden kod HTTP,
  więc statusu nie da się pomylić z sukcesem.
- **Osobny projekt `MauiServiceDefaults`.** `ServiceDefaults` zależy od ASP.NET Core, którego nie
  da się zbudować na Androida ani iOS (NETSDK1082), więc aplikacja MAUI ma własną kopię ustawień.

#### Tożsamość i bezpieczeństwo

- **Keycloak symuluje dostawcę tożsamości *mObywatel*.** Realm (klienci, role, użytkownicy testowi)
  jest importowany z pliku przy pierwszym starcie Keycloaka, więc konfigurację da się odtworzyć.
- **Cztery role:** `resident`, `operator`, `officer`, `admin`, egzekwowane politykami autoryzacji
  (`Resident`, `Panel`, `Officer`, `Admin`).
- **Zablokowane konta są odrzucane przy każdym żądaniu.** `[RequireActiveUser]` sprawdza `IsActive`
  w bazie, więc blokada działa od razu, a nie dopiero po wygaśnięciu tokenu.
- **Zarządzanie użytkownikami idzie przez Keycloak Admin API.** Klient `zaliczenie-admin` używa
  zakresu `kc-admin-api` i roli `view-realm`. Najpierw aktualizowany jest Keycloak (źródło prawdy dla
  logowania), a lokalna baza dopiero po sukcesie; gdy Keycloak zawiedzie, API zwraca `502`,
  zamiast zostawić je w niespójnym stanie. Administrator nie może zablokować sam siebie ani odebrać
  sobie roli admina.
- **Panel sam odświeża tokeny.** `CookieTokenRefresher` używa refresh tokenu zapisanego w ciasteczku
  logowania; jeśli odświeżenie się nie uda, użytkownik jest wylogowywany, zamiast widzieć błędy
  `401`.
- **Nagłówek `X-Dev-User` tylko do developmentu i testów.** Pozwala aplikacji mobilnej i testom E2E
  działać jako wskazany użytkownik bez Keycloaka. Jest rejestrowany **i** wybierany tylko w
  środowisku `Development`, więc na produkcji jest ignorowany.
- **Swagger loguje przez Keycloaka** publicznym klientem (`swagger`) z PKCE i jest dostępny tylko
  w Development.
- **Utwardzenie po teście penetracyjnym:**
  - nagłówki bezpieczeństwa w każdej odpowiedzi (`X-Content-Type-Options`, `X-Frame-Options`,
    `Referrer-Policy`, CSP `frame-ancestors 'none'`);
  - HSTS poza Development i brak nagłówka `Server`;
  - limit żądań na IP dla anonimowego endpointu IoT (120 na minutę);
  - escapowanie znaków wieloznacznych LIKE (`%`, `_`) w wyszukiwaniu użytkowników;
  - awarie Keycloaka zwracane jako `502` zamiast `500`.

#### Dane i baza danych

- **EF Core z PostgreSQL**, nazwy w snake_case i strategia ponawiania. Przez tę strategię ręczne
  transakcje są opakowane w `CreateExecutionStrategy().ExecuteAsync(...)`.
- **Mapowanie w SQL, a nie w pamięci.** Odczyty wymagające powiązanych danych (np. `AlertDto`) to
  projekcje `Select`, więc EF generuje JOIN-y zamiast ładować encje bez nawigacji.
- **Ocena oficera jest chroniona przed podwójną weryfikacją.** Wiersz klasyfikacji AI jest
  blokowany (`SELECT ... FOR UPDATE`) w transakcji, więc dwóch oficerów nie oceni tej samej pozycji.
- **Idempotentne wysyłanie zgłoszeń.** Każde zgłoszenie ma `ClientReportId`. Ponowna próba zwraca
  istniejące zgłoszenie z kodem `200`; nowe zgłoszenie zwraca `201 Created` z nagłówkiem `Location`.
- **„Jeszcze nic nie ma” to `200` z pustą listą, nigdy `404`.** Panel i aplikacja traktują każdy
  status inny niż sukces jako błąd.
- **Pliki multimedialne** są przechowywane lokalnie z sumą kontrolną SHA-256 sprawdzaną przy
  wysyłaniu.
- **Azure:** PostgreSQL jest skonfigurowany jako Flexible Server z wysoką dostępnością między
  strefami; lokalnie ten sam zasób działa jako kontener.

#### Ocena zagrożeń i IoT

- **Heurystyczny klasyfikator AI** (`HeuristicThreatClassifier`) działa w procesie w tle zasilanym
  kolejką. Dla zgłoszeń bierze pod uwagę słowa kluczowe, porę dnia, świadków w pobliżu,
  potwierdzenie z radaru, film i flagę podrobionego GPS; dla tras: potwierdzenia z czujników,
  prędkość, wysokość i odległość od stacji bazowej.
- **Alerty:** klasyfikacja na poziomie 3 lub wyższym podnosi lub eskaluje alert; zamknąć go może
  tylko oficer (sugestia AI nigdy nie zamyka alertu).
- **Szyfrowane koperty IoT:** AES-GCM z kluczami dla poszczególnych urządzeń wyprowadzanymi przez
  HKDF z klucza głównego, ochrona przed powtórzeniem wiadomości i okno rozbieżności zegara ±2 minuty.
- **Łączenie wykryć w trasy:** wykrycie radarowe dołącza do najbliższej aktywnej trasy widzianej
  w ciągu ostatnich 10 sekund w promieniu 300 m; w przeciwnym razie zaczyna nową trasę. Trasa jest
  oceniana przy 5. punkcie, a potem co 15 punktów, i oznaczana jako utracona po 20 sekundach ciszy.

#### API

- **Wersjonowanie API** przez `Asp.Versioning`. Wersja jest odczytywana z nagłówka `X-Api-Version`
  lub parametru `api-version`, a gdy jej brak, przyjmowana jest v1, więc obecni klienci działają
  bez zmiany adresów.
- **Reguły analizatora `AV0029` i `AV0030` są wyłączone** (w `.globalconfig`). Proponowana przez nie
  poprawka wymaga `Asp.Versioning.OpenApi`, którego każda wydana wersja wymaga Microsoft.OpenApi
  2.x, a `Microsoft.AspNetCore.OpenApi` 11 wymaga 3.x. Należy je przywrócić, gdy Asp.Versioning
  zacznie wspierać Microsoft.OpenApi 3.
- **Dokładne `ProducesResponseType`.** Każdy endpoint dokumentuje tylko statusy, które faktycznie
  zwraca, z `ProblemDetails` dla błędów tworzonych przez `Problem(...)`.

#### Dashboard i cache

- **Dashboard jest podzielony na dwie części:**
  - `GET /panel/dashboard`: liczniki operacyjne (alerty, zgłoszenia czekające na decyzję, trasy,
    urządzenia). Zawsze czytane z bazy.
  - `GET /panel/dashboard/trends?hours=`: statystyki z okresu. Trzymane w **Redisie** przez
    60 sekund; odpowiedź zawiera `GeneratedAtUtc`, pokazywane w panelu.
- **Cache jest w serwisie (`IDistributedCache`), a nie w output cachingu.** Dzięki temu autoryzacja
  i sprawdzenie aktywności konta działają przy każdym żądaniu. Gdy Redis jest niedostępny, dane są
  liczone z bazy.
- **Panel aktualizuje się na żywo przez SignalR.** Zdarzenia od razu odświeżają liczniki;
  statystyki przychodzą z cache.

#### Jakość i testy

- **Testy bazodanowe używają bazy szablonowej.** Uruchamiany jest jeden kontener PostgreSQL
  (Testcontainers), migracje wykonują się raz do szablonu, a każdy test dostaje własną kopię
  (`CREATE DATABASE ... TEMPLATE`). Pula połączeń jest wyłączona dla baz testowych, bo osobna pula
  dla każdej bazy przekroczyłaby limit połączeń PostgreSQL.
- **Testy integracyjne** używają `WebApplicationFactory` z testowym handlerem uwierzytelniania
  i cache w pamięci zamiast Redisa.
- **Pokrycie obejmuje kod `async`.** Wykluczenie `CompilerGeneratedAttribute` usunęłoby każdą metodę
  `async` (maszyny stanów), więc nie jest używane.
- **Logowanie z argumentami jest chronione przez `logger.IsEnabled(...)`** (CA1873), więc argumenty
  są obliczane tylko wtedy, gdy dany poziom logów jest włączony.

<a id="pl-problemy"></a>

### 9. Rozwiązywanie problemów

| Problem | Przyczyna i rozwiązanie |
|---|---|
| Keycloak: „Client not found” albo brak nowego klienta/roli | Keycloak importuje realm tylko przy **pierwszym** starcie; późniejsze zmiany pliku realmu są ignorowane, bo dane są w wolumenie. Zatrzymaj AppHosta, usuń wolumen `zaliczenie.apphost-*-keycloak-data` (Docker Desktop → Volumes) i uruchom ponownie. Usuwa to wszystko, co zmieniono w konsoli Keycloaka. |
| Błąd `id_token_hint` po resecie Keycloaka | Przeglądarka ma ciasteczka ze starego Keycloaka. Wyczyść ciasteczka dla `localhost`. |
| `FileNotFoundException` dla biblioteki albo brak `*.deps.json` w `bin` | Uszkodzone wyniki kompilacji, zwykle po budowaniu w trakcie startu lub działania AppHosta. Zatrzymaj AppHosta i uruchom `dotnet build Zaliczenie.slnx --no-incremental`. |
| Kompilacja kończy się błędem „file is being used by another process” | Aplikacja nadal działa. Zatrzymaj AppHosta (albo jeden zasób: `aspire resource apiservice stop`) przed budowaniem. |
| Testy bazodanowe lub integracyjne nie startują | Docker nie działa. |
| `Brak Iot:MasterKey (min. 32 znaki)` | Brakuje parametru `iot-master-key` albo jest krótszy niż 32 znaki; zobacz krok 3. |
