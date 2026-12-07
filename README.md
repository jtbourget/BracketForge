# BracketForge — Automated Single-Elimination Tournament Engine

An end-to-end **.NET 10 ASP.NET Core** Web API & Razor Pages application for running 8-to-16-seed single-elimination tournaments, backed by **Azure SQL Database** via **Entity Framework Core** migrations, structured **`ILogger<T>`** telemetry, **xUnit** unit & integration tests, and **GitHub Actions** CI/CD deployment to **Azure App Service**.

---

## Architecture & Rubric Alignment

| Pillar | Implementation |
| :--- | :--- |
| **CI/CD Pipeline** | [deploy.yml](.github/workflows/deploy.yml) triggers on `push` and `pull_request` to `main`, compiles in `Release`, gates on `dotnet test`, publishes artifacts, and deploys via `azure/webapps-deploy@v3`. |
| **Azure Deployment** | Single-app deployment to Azure App Service with `/health` DB probe and configuration injected via Azure App Settings / Connection Strings (no hardcoded secrets). |
| **Data Tier & Persistence** | `Tournament`, `Participant`, and `BracketMatch` relational schema in `TournamentDbContext` with unique composite indexes, self-referencing `NextMatchId`, optimistic concurrency (`Version`), and SQL Server EF Core migrations (`BracketForge.Web/Migrations`). |
| **Azure Ecosystem** | Official `Microsoft.EntityFrameworkCore.SqlServer` with `EnableRetryOnFailure()` transient fault handling and scoped DI (`ITournamentService`, `IBracketSeedingService`). |
| **Automated Testing** | `BracketForge.Tests` xUnit suite covering seeding order, BYE promotion, score & state-machine rules, cascading round progression, and full HTTP API integration tests via `WebApplicationFactory<Program>`. |
| **Application Logging** | Parameterized structured logging (`ILogger<TournamentService>`, `ILogger<TournamentsController>`) across tournament creation, score validation, round advancement, champion crowning, and error handling. |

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

## Azure App Service + Azure SQL Setup

1. **Provision Azure SQL Database & Azure App Service (.NET 10 LTS)**.
2. **Configure Azure App Service Settings** (never commit credentials):
   - Connection String `DefaultConnection` (Type: `SQLAzure`): your Azure SQL connection string.
   - App Setting `Database__Provider` = `SqlServer`
   - App Setting `ASPNETCORE_ENVIRONMENT` = `Production`
3. **Optional EF Core Migration Bundle** (runs against Azure SQL directly):
   ```powershell
   dotnet ef migrations bundle --project BracketForge.Web/BracketForge.Web.csproj -o ./efbundle
   ```
   *(Startup also runs `Database.MigrateAsync()` automatically when connected to SQL Server.)*
4. **Configure GitHub Repository Secrets & Variables**:
   - Secret `AZURE_WEBAPP_PUBLISH_PROFILE`: downloaded publish profile XML from Azure App Service.
   - Variable `AZURE_WEBAPP_NAME`: your Azure App Service name (defaults to `app-bracketforge`).
5. **Enable App Service Log Stream** in Azure Portal (`App Service logs` -> `Application logging (Filesystem)` = `Information`) to view live structured `ILogger` events.
