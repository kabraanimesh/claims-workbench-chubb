# Getting started: run the Claims Workbench locally

This guide takes you from nothing to a running workbench, signed in as an adjuster, in about 10 minutes
(most of it downloads). It assumes no previous knowledge of the project.

## What you will run

| Piece | Runs in | Address |
|---|---|---|
| PostgreSQL 17 (database) | Docker | `localhost:5432` |
| MinIO (document storage) | Docker | `localhost:9000`, console on `localhost:9001` |
| Claims.Api (backend) | your machine, `dotnet run` | http://localhost:5080 |
| Claims.Worker (delivers messages to repairers) | your machine, `dotnet run` | no port |
| Frontend (React) | your machine, `npm run dev` | http://localhost:5173 |

You'll use **three terminals**: API, worker and frontend. Docker runs in the background.

## 1. Install the prerequisites

| Tool | Version | Check it with |
|---|---|---|
| Git | any recent | `git --version` |
| .NET SDK | 10.0.100 or later | `dotnet --version` |
| Node.js (includes npm) | 20 or later (developed on 24) | `node --version` |
| Docker Desktop (or Docker Engine with Compose) | any recent, **running** | `docker compose version` |

Download links: [.NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) ·
[Node.js LTS](https://nodejs.org/) · [Docker Desktop](https://www.docker.com/products/docker-desktop/)

The ports in the table above must be free. A Postgres already installed on your machine usually holds 5432;
see [Troubleshooting](#troubleshooting) if so.

## 2. Get the code

```bash
git clone https://github.com/kabraanimesh/claims-workbench-chubb.git
cd claims-workbench-chubb
```

All commands below run from this folder (the repository root) unless a step says otherwise.

## 3. Start the database and document storage

```bash
docker compose up -d
```

The first run downloads the images (a few hundred MB). Check that it worked:

```bash
docker compose ps -a
```

`postgres` and `minio` should be **running (healthy)**. `minio-init` should have **exited (0)**: it is a
one-off job that creates the private `claim-documents` bucket. `docker compose logs minio-init` should end with
`bucket ready`.

## 4. Start the API (terminal 1)

```bash
dotnet run --project backend/src/Claims.Api
```

The first start restores NuGet packages and builds (a minute or two). It then creates the database tables and
loads the demo data. Wait for:

```
Now listening on: http://localhost:5080
```

Check it: http://localhost:5080/health/ready should answer `Healthy`. The API docs are at
http://localhost:5080/swagger.

Leave this terminal running.

## 5. Start the worker (terminal 2)

```bash
dotnet run --project backend/src/Claims.Worker
```

Wait for `Outbox dispatcher … started`. The worker delivers messages to repairers in the background. Without it
the app still works, but messages stay **Queued**.

The repairer "provider" is a stub: nothing is really e-mailed, and each send is logged in this terminal.

Leave this terminal running.

## 6. Start the frontend (terminal 3)

```bash
cd frontend
npm ci
npm run dev
```

`npm ci` installs the exact package versions in `package-lock.json` (first time only, about a minute). Then open
**http://localhost:5173**.

The dev server forwards `/api` calls to the API on port 5080, so no further setup is needed.

## 7. Sign in

All demo users share the password **`Workbench!2026`**. These are local demo accounts only.

| Username | Role | Markets |
|---|---|---|
| `gb.adjuster1` | Adjuster, reserve authority £25,000 | GB |
| `gb.adjuster2` | Adjuster, reserve authority £10,000 | GB |
| `ie.adjuster1`, `fr.adjuster1`, `de.adjuster1`, `au.adjuster1`, `sg.adjuster1` (and `…adjuster2`) | Adjuster | the prefix's market |
| `sup.uki` / `sup.continental` / `sup.apac` | Supervisor: approves reserves through the API only | GB+IE / FR+DE / AU+SG |

Start with **`gb.adjuster1`**.

## 8. Things to try

The demo data has 300 claims in 6 markets, in every status, with reserves, payments, repairer messages and a
full history. Dates are relative to today, so SLA badges always look current.

1. **Caseload:** switch between *My actions*, *Waiting on others* and *All*. Filter, sort and search, then copy the
   URL into a new tab: the filters come with it.
2. **A claim:** open one and look at Overview, Financials, Documents, Repairer & messages and Activity.
3. **Change status:** use *Change status* in the header. Every change appears on the Activity tab.
4. **Reserve over authority:** on one of your claims, choose *Adjust reserve* and raise a category so the claim's
   total reserve goes past your authority (£25,000 for `gb.adjuster1`). The dialog warns you first; the change is
   sent for approval and the claim shows *Waiting on supervisor approval*. To approve it:
   1. In Swagger, call `POST /api/v1/auth/login` as `sup.uki`.
   2. Click **Authorize** and paste the token.
   3. Find the pending entry's `id` with `GET /api/v1/claims/{id}/reserves`.
   4. Call `POST /api/v1/reserves/{id}/approve`.
5. **Documents:** drag a photo or PDF onto the *Documents* tab, then preview it and download it.
6. **Repairer messages:** on *Repairer & messages*, assign or change the repairer and send a message. It goes
   **Queued → Delivered** within a few seconds while the worker runs.
7. **Failed deliveries:** stop the worker (Ctrl+C in terminal 2) and restart it with every send failing:

   ```bash
   dotnet run --project backend/src/Claims.Worker -- --Notifications:Stub:FailureRate=1
   ```

   Send a message and watch it retry 5 times (after about 2 s, 6 s, 24 s and 2 min in Development), then show
   **Failed** with a *Retry* button. Restart the worker without the option and click *Retry*: it is delivered.

## 9. Stop, restart and reset

- **Stop:** Ctrl+C in each terminal, then `docker compose stop`. Your data is kept.
- **Start again:** `docker compose up -d`, then steps 4–6 (`npm ci` isn't needed again).
- **Reset all data** (claims, changes and uploaded documents):

  ```bash
  docker compose down -v
  docker compose up -d
  ```

  The next API start loads the demo data again.

## 10. Run the tests (optional)

Docker must be running: the backend integration tests start their own throwaway PostgreSQL and MinIO
containers, so they never touch your demo data.

```bash
dotnet test backend/ClaimsWorkbench.slnx
cd frontend
npm test
npm run lint
npm run build
```

## Troubleshooting

| What you see | Cause and fix |
|---|---|
| `docker compose up` fails with "cannot connect to the Docker daemon" or "error during connect" | Docker Desktop isn't running. Start it, wait until it says *running*, and try again. |
| "port is already allocated" for 5432 | Another Postgres is running. Stop it, or change the mapping in `docker-compose.yml` to `"5433:5432"` and add `-- --ConnectionStrings:Claims="Host=localhost;Port=5433;Database=claims;Username=claims_owner;Password=claims_dev_password"` to the end of the API's and the worker's `dotnet run` commands. |
| "port is already allocated" for 9000 or 9001 | Another MinIO or similar is running. Stop it. |
| `dotnet run` says the SDK isn't found or doesn't support net10.0 | Install the .NET 10 SDK; `dotnet --version` must show 10.0.100 or later. |
| The API stops at start-up with a connection error | Postgres isn't up yet or isn't healthy: check `docker compose ps`, then run the API again. |
| Port 5080 or 5173 is in use | Another copy is already running, perhaps in another terminal. Stop it first. Vite says "Found another Vite dev process" in this case. |
| The frontend says "Cannot reach the server" | The API isn't running, or isn't on 5080. Start it (step 4). |
| Sign-in says too many attempts | Sign-in is limited to 10 tries a minute. Wait a minute. |
| Messages stay **Queued** | The worker isn't running. Start it (step 5). |
| Uploading a document fails | MinIO isn't running or the bucket is missing. Run `docker compose up -d` again (`minio-init` re-creates the bucket), and check `docker compose logs minio-init` ends with `bucket ready`. |
| Windows: a rebuild fails with "file is locked by Claims.Api" | The API is still running from that build. Stop it (Ctrl+C) before `dotnet run` or `dotnet build` again. |
| Data looks odd after pulling a newer version | Reset the data (step 9). |

## Where to go next

- [README](../README.md): stack, layout and the commands developers need.
- [DESIGN.md](DESIGN.md) and [the ADRs](adr/README.md): how the system is built and why.
- [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md): what was built in each phase, and the deviations.
