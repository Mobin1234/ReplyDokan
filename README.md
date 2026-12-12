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

**Fully customizable product structure (`ProductNode` tree):**

Seller nije thik kore koto level, prottek level-er naam, ar kon level-e dam/attribute — kono fixed niyom nai:

```
Cotton Saree ৳500 (Type: Silk saree, Color: Red)              ← ekhanei thama, ekta item
Saree › Fabric: Silk › Style: Party › Color: Red ৳5,000        ← jotodur khushi
             › Katan ৳800                                     ← branch alada level-e thamte pare
```

- Product nije root; niche `ProductNode` (naam, dam?, stock on/off, **stock qty?**, **SKU?**, attribute, `ChildLevel`, `Children`), max 5 level / 500 item.
- **DB (relational):** `Products` = shudhu product-level tottho (naam, alias, description, active, `Version` rowversion).
  Puro tree (root shoho) `ProductNodes` table-e — ek row = ek node:
  `ParentId` (adjacency list), `Depth`, `LevelName` ("Fabric"), `Path` (`/80/81/` — subtree `LIKE`), `SortOrder`,
  `Price?`, `StockQty?`, `IsAvailable`, `Sku`, ar save-e hishab kora `IsLeaf`, `EffectivePrice`, `EffectiveAvailable`
  (inherit kora dam/stock — AI/search join chara pay). Attribute `NodeAttributes` (`NodeId`, `Name`) → `Value`.
  Index: (ProductId, ParentId, SortOrder), UNIQUE (ParentId, Name), (TenantId, Path), (TenantId, IsLeaf, EffectivePrice), (TenantId, Name, Value).
- Save (`ProductTreeStore`/`ProductTreeWriter`): ek transaction-e 3 dhap — muche-fela row delete → update/insert (temp naam, jate
  "Silk ↔ Katan" swap-e unique index na bhange) → asol naam + Path. Node id thake (edit-e row bodlay, notun banay na).
- Editor khola obosthay onno keu save korle `Version` mile na → "Someone else changed this product…" (data harabe na).
- Purono JSON column (`Children`, `Details`, `Price`, `ChildLevel`, `Options`, `Variants`) DB-te ache (`Legacy*` property);
  app start-e `ProductTreeBackfill` ekbar row-e niye ase ar column khali kore.
- Dam o attribute **upore theke niche inherit** hoy; niche dile override. Out of stock niche-r shob-e jay.
- Bikri-joggo item = shesh level (child nai). Dam ar attribute **je kono level-e, kintu kothao mandatory na** — dam na thakle AI bole "price not listed". CSV-eo shudhu `name` lagbe.
- Editor (`/products/new`): **step column** builder — ① Product → ② Fabric → ③ Style → ④ Color (bam theke dane, step number + level naam).
  Item click korle pashe tar niche-r level; na thakle "Add a level under …". Niche selected item-er dam/stock/attribute,
  "Copy to all …" (ek list shob sibling-e). Shesh-e "How the AI sees it" (`ProductDescriber`, Phase 6-e AI prompt).
- CSV: `colors` / `sizes` column → Color / Size level (duitai thakle Color › Size). Gobhir structure builder-e.
- Purono Category feature UI theke bad (confusing chilo); `Categories` table/data DB-te ache, use hoy na.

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
