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

## Website updates after a release

Use stable tags of the form `v1.0.0`. Build from the reviewed tag commit, including the
manual and reviewed screenshots. Validate the self-contained ZIP and test in an
isolated Windows environment. For version 1.0.0 attach
`StashAndBench-1.0.0-win-x64.zip` and its matching
`StashAndBench-1.0.0-win-x64.zip.sha256` file. Use the same naming pattern
for later releases. Include the executable, the matching configuration,
`LICENSE` and `THIRD-PARTY-NOTICES.txt` at ZIP root. Use the reviewed release
notes as the GitHub release body. Finish uploading the assets before publishing.

For the one-time setup, install the reviewed `pages.yml` workflow on the website's
`main` branch and configure GitHub Pages as described in the website README.
Create an expiring fine-grained personal access token owned by an authorized
maintainer, with resource owner `stash-and-bench`, limited to the
`stash-and-bench.github.io` repository and **Actions: Read and write**.
Keep the automatic metadata permission and grant no other repository access.
Obtain organization approval if required. Save it only as the desktop Actions
secret `SITE_ACTIONS_TOKEN`. Never put its value in a file, input or log.
Rotate it before expiry and revoke it when retired.

Publishing a stable release in the GitHub interface triggers
`.github/workflows/website.yml`. The desktop workflow dispatches only the tag.
The website independently resolves the public release, its exact commit and its
assets. Drafts and prereleases stay off the site.

A release created using the repository's `GITHUB_TOKEN` does not trigger the
usual release workflow. In an automated workflow on `main`, use the following
job after a job named `release` that publishes a stable release and returns
its exact tag as an output. Only the publishing job needs contents write access.

```yaml
  update-website:
    needs: release
    if: needs.release.outputs.stable == 'true'
    permissions: {}
    uses: ./.github/workflows/website.yml
    with:
      tag: ${{ needs.release.outputs.tag }}
    secrets:
      SITE_ACTIONS_TOKEN: ${{ secrets.SITE_ACTIONS_TOKEN }}
```

Set the `stable` output to `true` only after the public stable release
and its assets are available. Use one notification path per release.
[GitHub documents the token event rules](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow)
and [workflow dispatch permission](https://docs.github.com/en/rest/actions/workflows#create-a-workflow-dispatch-event).

For recovery, inspect the website Actions run first. A successful dispatch only
means that GitHub accepted the request. After fixing the issue, use **Run workflow**
on the website's `pages.yml` or the desktop's `website.yml`, on `main` with the
existing stable tag. Do not republish a release or move its tag to retry.
