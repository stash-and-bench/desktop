# EF Core Migrations

The desktop app uses SQLite at:

```text
%LocalAppData%/ModelKitManager/model-kits.db
```

Migrations live in the infrastructure project under `Persistence/Migrations`.

Create a migration:

```powershell
dotnet ef migrations add <MigrationName> `
  --project src/ModelKitManager.Infrastructure `
  --startup-project src/ModelKitManager.Infrastructure `
  --context ModelKitManagerDbContext `
  --output-dir Persistence/Migrations
```

Apply migrations manually:

```powershell
dotnet ef database update `
  --project src/ModelKitManager.Infrastructure `
  --startup-project src/ModelKitManager.Infrastructure `
  --context ModelKitManagerDbContext
```

The app also applies pending migrations automatically during startup and seeds missing lookup rows.
