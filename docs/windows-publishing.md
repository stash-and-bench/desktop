# Windows Desktop Publishing

The Windows desktop app project is:

```text
src/StashAndBench.Desktop/StashAndBench.Desktop.csproj
```

Build before publishing:

```powershell
dotnet build StashAndBench.slnx -c Release
```

Publish a self-contained single-file Windows x64 build:

```powershell
dotnet publish src/StashAndBench.Desktop/StashAndBench.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Publish a framework-dependent Windows x64 build for machines with the .NET 11 runtime installed:

```powershell
dotnet publish src/StashAndBench.Desktop/StashAndBench.Desktop.csproj -c Release -r win-x64 --self-contained false
```

The published executable is written under:

```text
src/StashAndBench.Desktop/bin/Release/net11.0/win-x64/publish/
```

The published **StashAndBench.exe** carries the **Stash & Bench** product and
file-description metadata and the Stash Finder icon with the Spitfire kit box.
The publish step writes the editable `appsettings.json` as a separate file.
Keep it beside the executable.

Inspect the published x64 PE metadata and all seven embedded icon frames without
launching it or opening a user catalog:

```powershell
./tools/Test-PublishedApp.ps1
```

The check compares every embedded frame byte-for-byte with the source ICO and
writes light/dark previews to `artifacts/branding`. Rebuild the ICO with
`./tools/Build-Icon.ps1` before publishing if the PNG master changed. See
[branding and compatibility](BRANDING.md).

For safe startup/navigation/XAML verification, run the full solution tests and
the [isolated manual screenshot workflow](UserManual/ManualCoverage.md#regenerate-safely).
These use synthetic temporary catalogs and settings, including the production
startup service and actual Avalonia windows. Do not launch the published app as
a throwaway smoke test: normal startup uses, migrates, and seeds the real
catalog at:

```text
%LOCALAPPDATA%\StashAndBench\stash-and-bench.db
```

The app applies pending EF Core migrations at startup and seeds missing lookup rows without duplicating existing lookup names.

To bring data forward from an earlier installation, follow the
[manual migration steps](UserManual/BackupAndRestore.md#move-data-from-the-old-storage-folder).
