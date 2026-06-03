# Windows Desktop Publishing

The Windows desktop app project is:

```text
src/ModelKitManager.Desktop/ModelKitManager.Desktop.csproj
```

Build before publishing:

```powershell
dotnet build ModelKitManager.slnx -c Release
```

Publish a self-contained single-file Windows x64 build:

```powershell
dotnet publish src/ModelKitManager.Desktop/ModelKitManager.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Publish a framework-dependent Windows x64 build:

```powershell
dotnet publish src/ModelKitManager.Desktop/ModelKitManager.Desktop.csproj -c Release -r win-x64 --self-contained false
```

The published executable is written under:

```text
src/ModelKitManager.Desktop/bin/Release/net10.0/win-x64/publish/
```

After publishing, start `ModelKitManager.Desktop.exe` from the publish folder and verify that the app opens as **Model Kit Manager**. On first startup it creates and migrates the SQLite database at:

```text
%LocalAppData%/ModelKitManager/model-kits.db
```

The app applies pending EF Core migrations at startup and seeds missing lookup rows without duplicating existing lookup names.
