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

- **Local dev: `localhost` SQL Server (2022 Developer, default instance), Windows login** — `appsettings.Development.json`-e,
  password lage na. App ar `dotnet ef` (DesignTimeDbContextFactory) duitai ekoi DB use kore.
  App start-e log-e dekhay: `Database: localhost / ReplyDokan` — onno DB dekhale niche-r override check korun.
- Onno DB/login dorkar hole (shudhu ei machine-e, repo-te na) — eta upore-r default-ke override kore:
  ```
  dotnet user-secrets --project src/ReplyDokan.Web set "ConnectionStrings:Default" "Server=...;Database=ReplyDokan;..."
  ```
  Terminal-e `ConnectionStrings__Default` environment variable thakle seta shobar upore jete; check: `echo $env:ConnectionStrings__Default`
- Shob SQL **SQL Server 2016+ compatible** rakha hoy, jate LocalDB 2019, Express, Docker 2025, Azure SQL — shob jaygay chole.
- JSON column: `nvarchar(max)` + `ISJSON(...) = 1` check constraint (native `json` type na, karon sheta shudhu 2025-e).

## Ekbar-er setup (machine-e)

1. **.NET 10 SDK** (user folder-e installed: `C:\Users\Hp\.dotnet`). Terminal-e `dotnet` na pele PATH-e jog korun:
   `[Environment]::SetEnvironmentVariable("PATH", "$env:USERPROFILE\.dotnet;" + [Environment]::GetEnvironmentVariable("PATH","User"), "User")`
2. EF tool: repo root-e `dotnet tool restore`
3. DB toiri: `dotnet ef database update -p src/ReplyDokan.Infrastructure -s src/ReplyDokan.Infrastructure`
4. Run: `dotnet run --project src/ReplyDokan.Web --launch-profile http` → http://localhost:5080

Docker (Seq log UI, Testcontainers test) pore lagbe — deploy-er age.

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

### Phase 0 — Project setup

| Task | Status |
|---|---|
| 0.1 Solution + projects | ✅ build pass |
| 0.2 docker-compose (SQL + Seq) | ⏸ Docker pore; local-e LocalDB |
| 0.3 Serilog + `/health` | ✅ `/health` 200 (LocalDB) ; Seq pore |
| 0.4 DbContext + migration | ✅ LocalDB-te apply |
| 0.5 Testcontainers DB test | ✅ GitHub Actions-e pass (local-e Docker lage) |
| 0.6 GitHub Actions CI | ✅ push-e green |

### Phase 1 — Auth o tenant

| Task | Ki ache | Status |
|---|---|---|
| 1.1 | Identity (cookie): `/Account/Login`, `/Account/Register`, logout, lockout (5 bhul → 15 min) | ✅ browser-e signup → logout → login |
| 1.2 | `Tenant` (14 din trial); signup-e shop + user ek SaveChanges-e | ✅ `TenantRegistrationTests` + browser |
| 1.3 | `ITenantContext` (claim `rd_tenant_id`) + `ITenantOwned` global query filter | ✅ `TenantIsolationTests` |
| 1.4 | MudBlazor layout: Home, Inbox, Orders, Products, Settings, Billing | ✅ login chara → `/Account/Login` redirect |
| 1.5 | MailKit SMTP + forgot/reset/change password | ✅ reset link (dev log) → notun password → login |

Notun tenant-er data entity: `ITenantOwned` implement korlei query filter + `TenantId` auto-stamp hobe.

### Phase 2 — Product o shop settings

| Task | Ki ache | Status |
|---|---|---|
| 2.1 | `Product` + `/products` list (search naam/alias, active toggle, delete) + `/products/new`, `/products/{id}` | ✅ browser + `ProductServiceTests` |
| 2.2 | Variants (`M \| L \| XL:950`, JSON column) + Banglish/Bangla alias | ✅ browser + `ProductTextTests` |
| 2.3 | `ShopSettings` (`/settings`): delivery charge, payment info, FAQ, comment template `{name}` | ✅ save → reload |
| 2.4 | `/products/import` CSV (preview → all-or-nothing import, naam diye update) | ✅ sample 20 product import |

**Catalog page (`/products`)** — Shopify Polaris / Adobe Commerce tree pattern style:

- Bam-e **category tree** (expand/collapse, product count, hover-e `+` diye sub-category).
- Majhe breadcrumb + **sub-category tile** (Saree › Silk, Katan, Chiffon …), click kore niche nama.
- Niche oi node-er **product list**; row khulle variant (Color: Red ৳5,000 / Blue ৳5,200) — dam o stock sheikhanei edit + "Save prices".
- **Quick add**: category-te dariye naam (path theke: "Party Silk Saree"), dam, color → variant shoho product.
- URL-e `?category=ID`, tai reload/share korle eki jaygay.

**Flexible attribute (Phase 2 improvement):**

- **Category tree** (`/products/categories`): Saree › Jamdani … (max 4 level). Prottek category-te attribute template
  (Option ba Detail + suggested value). Sub-category parent-er attribute inherit kore, nijer value jog korte pare.
- **Product** (`/products/new`): category bachhle attribute pre-fill hoy.
  - **Options** (customer bachhe: Color, Size — max 3) → shob combination = **variant** (alada dam, stock, SKU; max 100).
  - **Details** (fixed: Fabric, Length).
  - Dan pashe "How the AI sees this product" preview (`ProductDescriber`, Phase 6-e AI prompt-eo eta jabe).
- Purono size-only data load-er shomoy nijei `Size` option-e upgrade hoy (`Product.UpgradeLegacyVariants`).
- CSV-e notun column: `category` (`Saree > Jamdani`), `colors`, `details` (`Fabric: Silk | Length: 6 yards`).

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

- Email: `seller1@replydokan.test` — Password: `devreset2026` — Shop: "Test Dokan"

## Commit convention

Prottek task shesh hole: `git commit -m "task-1.1: identity login/register"`
