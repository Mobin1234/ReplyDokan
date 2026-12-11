# ReplyDokan

Facebook seller-der jonno AI comment + inbox reply, order capture, Steadfast booking.
.NET 10 modular monolith (Blazor Server + Minimal API + EF Core + SQL Server).

## Structure

```
src/
  ReplyDokan.Web/             Blazor dashboard + Minimal API + webhook (+ Hangfire, Phase 4)
  ReplyDokan.Core/            Entity, enum, interface (kono package na)
  ReplyDokan.Infrastructure/  EF Core DbContext, Identity, email, Meta/AI/Steadfast client
tests/
  ReplyDokan.Tests/           xUnit (InMemory unit test + Testcontainers integration test)
docker-compose.dev.yml        (Pore) SQL Server + Seq container
.github/workflows/ci.yml      Build + test
```

## Database siddhanto

- **Local dev: `localhost` SQL Server (2022 Developer, default instance)** â€” connection string `user-secrets`-e (repo-te password na):
  ```
  dotnet user-secrets --project src/ReplyDokan.Web set "ConnectionStrings:Default" "Server=localhost;Database=ReplyDokan;User Id=<login>;Password=<password>;TrustServerCertificate=True;MultipleActiveResultSets=true"
  ```
  `dotnet ef` command-o ei user-secret porà§‡ (DesignTimeDbContextFactory), tai migration ekoi DB-te jay.
  user-secret na thakle fallback: LocalDB `(localdb)\MSSQLLocalDB` (`appsettings.Development.json`).
- Shob SQL **SQL Server 2016+ compatible** rakha hoy, jate LocalDB 2019, Express, Docker 2025, Azure SQL â€” shob jaygay chole.
- JSON column: `nvarchar(max)` + `ISJSON(...) = 1` check constraint (native `json` type na, karon sheta shudhu 2025-e).

## Ekbar-er setup (machine-e)

1. **.NET 10 SDK** (user folder-e installed: `C:\Users\Hp\.dotnet`). Terminal-e `dotnet` na pele PATH-e jog korun:
   `[Environment]::SetEnvironmentVariable("PATH", "$env:USERPROFILE\.dotnet;" + [Environment]::GetEnvironmentVariable("PATH","User"), "User")`
2. EF tool: repo root-e `dotnet tool restore`
3. DB toiri: `dotnet ef database update -p src/ReplyDokan.Infrastructure -s src/ReplyDokan.Infrastructure`
4. Run: `dotnet run --project src/ReplyDokan.Web --launch-profile http` â†’ http://localhost:5080

Docker (Seq log UI, Testcontainers test) pore lagbe â€” deploy-er age.

### Shomosya: "An error occurred using the connection to database 'ReplyDokan'"

LocalDB instance restart/recreate hole database-er attach hariye jete pare (file `C:\Users\<user>\ReplyDokan.mdf` thake).
Thekate, ei machine-e connection string-e file path dao (user-secrets, repo-te jay na):

```
dotnet user-secrets --project src/ReplyDokan.Web set "ConnectionStrings:Default" "Server=(localdb)\MSSQLLocalDB;Database=ReplyDokan;AttachDbFileName=C:\Users\<user>\ReplyDokan.mdf;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
```

Tahole database attach na thakle app nijei file theke attach kore.

## Notun migration

```
dotnet ef migrations add <Naam> -p src/ReplyDokan.Infrastructure -s src/ReplyDokan.Infrastructure -o Persistence/Migrations
dotnet ef database update -p src/ReplyDokan.Infrastructure -s src/ReplyDokan.Infrastructure
```

## Test

- Docker chara (unit, InMemory): `dotnet test --filter "Category!=Integration"`
- Shob (Docker lage, Testcontainers): `dotnet test`

## Status

### Phase 0 â€” Project setup

| Task | Status |
|---|---|
| 0.1 Solution + projects | âœ… build pass |
| 0.2 docker-compose (SQL + Seq) | â¸ Docker pore; local-e LocalDB |
| 0.3 Serilog + `/health` | âœ… `/health` 200 (LocalDB) ; Seq pore |
| 0.4 DbContext + migration | âœ… LocalDB-te apply |
| 0.5 Testcontainers DB test | âœ… GitHub Actions-e pass (local-e Docker lage) |
| 0.6 GitHub Actions CI | âœ… push-e green |

### Phase 1 â€” Auth o tenant

| Task | Ki ache | Status |
|---|---|---|
| 1.1 | Identity (cookie): `/Account/Login`, `/Account/Register`, logout, lockout (5 bhul â†’ 15 min) | âœ… browser-e signup â†’ logout â†’ login |
| 1.2 | `Tenant` (14 din trial); signup-e shop + user ek SaveChanges-e | âœ… `TenantRegistrationTests` + browser |
| 1.3 | `ITenantContext` (claim `rd_tenant_id`) + `ITenantOwned` global query filter | âœ… `TenantIsolationTests` |
| 1.4 | MudBlazor layout: Home, Inbox, Orders, Products, Settings, Billing | âœ… login chara â†’ `/Account/Login` redirect |
| 1.5 | MailKit SMTP + forgot/reset/change password | âœ… reset link (dev log) â†’ notun password â†’ login |

Notun tenant-er data entity: `ITenantOwned` implement korlei query filter + `TenantId` auto-stamp hobe.

### Phase 2 â€” Product o shop settings

| Task | Ki ache | Status |
|---|---|---|
| 2.1 | `Product` + `/products` list (search naam/alias, active toggle, delete) + `/products/new`, `/products/{id}` | âœ… browser + `ProductServiceTests` |
| 2.2 | Variants (`M \| L \| XL:950`, JSON column) + Banglish/Bangla alias | âœ… browser + `ProductTextTests` |
| 2.3 | `ShopSettings` (`/settings`): delivery charge, payment info, FAQ, comment template `{name}` | âœ… save â†’ reload |
| 2.4 | `/products/import` CSV (preview â†’ all-or-nothing import, naam diye update) | âœ… sample 20 product import |

Sample CSV: `src/ReplyDokan.Web/wwwroot/samples/products-sample.csv` (app-e "Sample CSV download").
DB access Blazor page theke `IAppDbContextFactory` diye (prottek operation-e notun DbContext).

## Email (SMTP)

Dev-e SMTP na thakle email pathay na; link console log-e `[DEV EMAIL]` hishebe ashe.
Production-e SMTP chara app start hobe na. user-secrets diye set korun:

```
dotnet user-secrets --project src/ReplyDokan.Web set "Email:Smtp:Host" "smtp-relay.brevo.com"
dotnet user-secrets --project src/ReplyDokan.Web set "Email:Smtp:UserName" "<login>"
dotnet user-secrets --project src/ReplyDokan.Web set "Email:Smtp:Password" "<smtp key>"
dotnet user-secrets --project src/ReplyDokan.Web set "Email:Smtp:FromEmail" "no-reply@<domain>"
```

## Local dev test account

Shudhu local LocalDB-er jonno (asol kono service-er na):

- Email: `seller1@replydokan.test` â€” Password: `devreset2026` â€” Shop: "Test Dokan"

## Commit convention

Prottek task shesh hole: `git commit -m "task-1.1: identity login/register"`
