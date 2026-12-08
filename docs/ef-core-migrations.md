# EF Core Migrations

The desktop app uses SQLite at:

```text
%LOCALAPPDATA%\StashAndBench\stash-and-bench.db
```

Migrations live in the infrastructure project under `Persistence/Migrations`.
Use the .NET 11 SDK and `dotnet-ef` 11.x for the commands below.

Create a migration:

```powershell
dotnet ef migrations add <MigrationName> `
  --project src/StashAndBench.Infrastructure `
  --startup-project src/StashAndBench.Infrastructure `
  --context StashAndBenchDbContext `
  --output-dir Persistence/Migrations
```

Apply migrations manually:

```powershell
dotnet ef database update `
  --project src/StashAndBench.Infrastructure `
  --startup-project src/StashAndBench.Infrastructure `
  --context StashAndBenchDbContext
```

The app also applies pending migrations automatically during startup and seeds missing lookup rows.
