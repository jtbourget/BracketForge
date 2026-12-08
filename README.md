# BracketForge — Automated Single-Elimination Tournament Engine

An end-to-end **.NET 10 ASP.NET Core** Web API & Razor Pages application for running 8-to-16-seed single-elimination tournaments, backed by **Azure Database for PostgreSQL Flexible Server** via **Entity Framework Core** migrations and **Azure Managed Identity**, structured **`ILogger<T>`** telemetry, **xUnit** unit & integration tests, and **GitHub Actions** OIDC CI/CD deployment to **Azure Container Apps**.

---

## Architecture & Rubric Alignment

| Pillar | Implementation |
| :--- | :--- |
| **CI/CD Pipeline** | [deploy.yml](.github/workflows/deploy.yml) triggers on `push` / `pull_request` to `main`, compiles in `Release`, gates on `dotnet test`, builds & pushes the Docker image to ACR (`acrwp1f26c6f36039`), and deploys via `scripts/deploy-app.py`. |
| **Azure Deployment** | Containerized deployment to Azure Container Apps (`wp1-s01-pilot` in `rg-wp1-f26-s01`) with `/health` DB probe and zero-secret Managed Identity auth (`id-wp1-f26-s01-runtime`). |
| **Data Tier & Persistence** | `Tournament`, `Participant`, and `BracketMatch` relational schema (`bf_tournaments`, `bf_participants`, `bf_matches`) in `TournamentDbContext` with unique composite indexes, self-referencing `NextMatchId`, optimistic concurrency (`Version`), and PostgreSQL EF Core migrations (`BracketForge.Web/Migrations`). |
| **Azure Ecosystem** | `Npgsql.EntityFrameworkCore.PostgreSQL` + `Azure.Identity` (`DefaultAzureCredential`) token provider against `wp1-s01-pg-centralus.postgres.database.azure.com` with `EnableRetryOnFailure()` transient fault resiliency. |
| **Automated Testing** | `BracketForge.Tests` xUnit suite covering seeding order, BYE promotion, score & state-machine rules, cascading round progression, and full HTTP API integration tests via `WebApplicationFactory<Program>`. |
| **Application Logging** | Parameterized structured logging (`ILogger<TournamentService>`, `ILogger<TournamentsController>`) across tournament creation, score validation, round advancement, champion crowning, and error handling, viewable in Azure Container Apps / Log Analytics (`law-wp1-f26-s01`). |

---

## Local Development & Testing

```powershell
dotnet restore
dotnet build --no-restore
dotnet test --no-build --verbosity normal
dotnet run --project BracketForge.Web/BracketForge.Web.csproj
```

In `Development`, [appsettings.Development.json](BracketForge.Web/appsettings.Development.json) defaults to local SQLite (`bracketforge_dev.db`) and automatically seeds a starter 8-seed tournament on first run.

---

## GitHub Actions OIDC Setup (Azure `rg-wp1-f26-s01`)

1. **Add a Federated Credential** to `id-wp1-f26-s01` for your new GitHub repository (`<owner>/<repo>`):
   ```powershell
   az identity federated-credential create `
     --name bracketforge-main `
     --identity-name id-wp1-f26-s01 `
     --resource-group rg-wp1-f26-s01 `
     --issuer https://token.actions.githubusercontent.com `
     --subject "repo:<owner>/<repo>:ref:refs/heads/main" `
     --audience api://AzureADTokenExchange
   ```
2. **Set GitHub Repository Variables** (`Settings -> Secrets and variables -> Actions -> Variables`):
   - `AZURE_CLIENT_ID`: client ID of `id-wp1-f26-s01`
   - `AZURE_TENANT_ID`: your Entra tenant ID
   - *(Optional overrides, defaulted in `deploy.yml`)*: `AZURE_SUBSCRIPTION_ID`, `RESOURCE_GROUP`, `CONTAINER_APP_NAME` (`wp1-s01-pilot`), `PGDATABASE` (`wp1_f26_s01`).
3. **Push to `main`** to run tests, build/push the image to ACR, and deploy to `https://wp1-s01-pilot.bluebeach-4ef0ca2e.eastus2.azurecontainerapps.io`.
