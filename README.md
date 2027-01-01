<div align="center">

# AXL Validator

**Verify SMB, NAS and Windows folder migrations before retiring the original storage.**

Windows · .NET 8 · SHA-256 · CSV / HTML / JSON

`v1.0.0-rc.1` · **Release candidate; source evaluation**

[Русская версия](README.ru.md) · [Documentation](docs/README.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md) · [Apache-2.0](LICENSE)

</div>

AXL Validator is a local Windows desktop tool for IT administrators validating file-server, network-share and NAS migrations. It compares an authorized source with its destination, produces an actionable difference list, and helps explain why a migration may be incomplete. It is not a storage replication service, backup product, data-recovery utility or certification that two live filesystems are identical.

## What it does

- Compare folder structure and file sizes; optionally compare modification times and SHA-256 file contents.
- Inspect Windows ACL information when the current identity has access; optionally compare file attributes and probe for locked files. An ACL comparison is not a simulation of effective permissions.
- List missing, extra, mismatched and unreadable objects; flag potentially problematic Windows names and long paths.
- Surface possible duplicate files and rename/move candidates. Without hashes, these are metadata heuristics rather than proof of identical contents.
- Create a local JSON index for later comparison. Compare indices only if their scan options and scope match.
- Generate detailed, management and inventory reports, and save local history.
- Export a Robocopy **preview-only** script and an opt-in Windows Task Scheduler script. The desktop can separately copy missing files after a fresh preview and explicit approval; no overwrite, ACL copying, Mirror or deletion modes are supported.

The desktop and report localization supports Russian and English, with a matching CLI `--lang en|ru` option. Command names, flags and file data are not translated. See [verification scope](docs/VERIFICATION.md) for the planned and measured coverage. See [release notes](CHANGELOG.md) for scope and known limitations.

## Screenshots

Actual native Windows comparison and read-only preview using disposable synthetic folders. The screenshots show the current high-DPI source update, not the original v1.0.0-rc.1 tag. Captured at 175% Windows scaling (168 DPI).

![AXL Validator — English comparison results](docs/screenshots/comparison-en.png)

![AXL Validator — read-only Robocopy preview](docs/screenshots/preview-en.png)

[English and Russian screenshot gallery](docs/screenshots/README.md) · [Verification scope](docs/VERIFICATION.md)

## Build and run

Use an authorized Windows x64 machine with the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and access to the configured NuGet registry. Windows Forms is Windows-only; cross-compiling on another OS does not establish that the GUI runs there.

In PowerShell from the repository root:

```powershell
dotnet restore .\axl_validator.csproj
dotnet build .\axl_validator.csproj -c Release
.\bin\Release\net8.0-windows\axl_validator.exe
```

For a self-contained executable made from your checkout:

```powershell
.\build-win-x64.ps1
```

The expected output is `bin\Release\net8.0-windows\win-x64\publish\axl_validator.exe`. The repository also contains an ARM64 publish script; native ARM64 acceptance is not implied. The source build is unsigned by default. For authorized code signing, provision a certificate in the Windows certificate store and use `sign-release.ps1 -ExePath <exe> -CertificateThumbprint <40-hex-thumbprint>` with SignTool installed. No certificates or private signing material are included. Only use trusted binaries and check provenance.

### Desktop workflow

1. Choose an authorized source, destination and a separate writable report folder. For initial evaluation, use the disposable local fixture below; never a live share.
2. Select **Standard**, **Structure only**, or **Deep SHA-256**. Review exclusions, scope and optional ACL, timestamp or locked-file checks.
3. Run **Преддиагностика** (preflight without hash/ACL) or **Сравнить** (compare). Review diagnostics, including inaccessible files and paths. Missing coverage prevents a reliable conclusion.
4. Open **Отчеты** (reports); choose report columns and inspect the detailed differences, inventory and management summary. Cancel a long scan if necessary.
5. If repair planning is needed, use the read-only preview, inspect its full local log and preserve the original source. The desktop's copy-missing operation requires a successful preview for the exact same paths within 10 minutes and separate confirmation; it never intentionally overwrites an existing file or copies ACLs. The source and destination metadata fingerprints must remain unchanged from preview to launch. The exported CMD is always a preview, not repair. Use only a disposable local destination for evaluation and recompare after any copy.

The percentages shown are heuristic readiness indicators; they cannot establish completeness or justify decommissioning the source. Lock or snapshot the data at the storage layer and verify application-specific consistency independently.

## Try it safely (local fixture)

Create two small, disposable folders under the current Windows user's temporary directory, not on a mounted share. These commands create new data only:

```powershell
$fixture = Join-Path $env:TEMP ("AXL-fixture-" + [guid]::NewGuid().ToString("N"))
$source = Join-Path $fixture "source"
$target = Join-Path $fixture "target"
$report = Join-Path $fixture "reports"
New-Item -ItemType Directory -Path $source,$target,$report | Out-Null
Set-Content -LiteralPath (Join-Path $source "same.txt") -Value "identical"
Copy-Item -LiteralPath (Join-Path $source "same.txt") -Destination $target
Set-Content -LiteralPath (Join-Path $source "missing.txt") -Value "source only"
Set-Content -LiteralPath (Join-Path $source "changed.txt") -Value "alpha"
Set-Content -LiteralPath (Join-Path $target "changed.txt") -Value "omega"
Set-Content -LiteralPath (Join-Path $target "extra.txt") -Value "destination only"
$exe = Join-Path (Get-Location) "bin\Release\net8.0-windows\axl_validator.exe"
$p = Start-Process -FilePath $exe -ArgumentList ('compare --source "{0}" --target "{1}" --report "{2}" --mode deep --hash --lang en --exit-code' -f $source,$target,$report) -Wait -PassThru
$p.ExitCode
Get-ChildItem -LiteralPath $report
```

Inspect the HTML/JSON report. Expected differences include `missing.txt`, `changed.txt` (same-length but unequal content), and `extra.txt`. Duplicate/rename hints and timestamp differences may also appear. Exit code 2 is expected because the fixture deliberately includes critical differences. This is a walkthrough, not a claim that the example has run on every Windows configuration. Keep its artifacts private and clean up the fixture manually when no longer needed.

## CLI reference

```powershell
axl_validator.exe compare --source "<authorized-source>" --target "<authorized-destination>" --report "<separate-local-report-folder>" --mode standard --exit-code
axl_validator.exe compare --source "<authorized-source>" --target "<authorized-destination>" --report "<separate-local-report-folder>" --mode deep --hash --date --acl --exit-code
axl_validator.exe index --path "<authorized-folder>" --out "<separate-local-folder>\source.smbcmpindex.json" --name "source" --hash
```

| Command / flag | Meaning |
|---|---|
| `compare` | Compare an authorized source and destination; specify `--source`, `--target`, `--report` explicitly |
| `--mode structure` | Directory structure only; not file content verification |
| `--mode standard` | File sizes and structure with default options |
| `--mode deep` | Hash and timestamp checks in addition to the standard mode |
| `--hash`, `--date`, `--acl`, `--locked` | Optional checks (hashes require reading file content; lock checks attempt to open files); incompatible with structure-only mode |
| `--exit-code` | Return an exit status reflecting detected discrepancies |
| `--lang en\|ru` | Select English or Russian UI/report text for this CLI run |
| `index --path ... --out ...` | Save a serialized index; `--name`, `--hash`, `--acl` are optional |
| `--help` | Command help |

Exit status with `--exit-code`: 0 = no reported problems, 1 = noncritical differences, 2 = critical differences, 3 = execution/usage error or incomplete scan. Without this flag the comparison may return 0 despite detected differences; errors or an incomplete scan still return 3. An incomplete index may be written for diagnosis but must not be used to approve a migration. Because this is a Windows desktop executable, use `Start-Process -Wait -PassThru` to capture its exit code reliably in PowerShell instead of relying exclusively on console output.

## Reports and local storage

- `smb_compare_<timestamp>.csv`: semicolon-separated difference table, configurable columns.
- `smb_compare_<timestamp>.html`: report for browser viewing with filtering and sorting.
- `smb_compare_<timestamp>.json`: complete serialized comparison, including indexes, metadata, diagnostics and rows.
- `management_report_<timestamp>.html`: summary and recommendations.
- `inventory_<timestamp>.html`: extension counts, largest entries, old files and empty directories.
- `*.smbcmpindex.json`: portable point-in-time index, not a backup.
- Local settings/history are **JSON**, not SQLite, in `%LOCALAPPDATA%\axl_validator`; logs reside in its `logs` subfolder.

Reports, indices, logs and diagnostic bundles may contain sensitive filenames, paths, account/ACL identifiers, metadata and hashes. The local scan is not an anonymization tool. Never attach these files to a public issue without reviewing and redacting them. Open spreadsheets as data, especially if storage includes untrusted file names. Use a fresh separate reports directory for each final verification. Report/index outputs cannot overlap the compared roots; new index output may not replace an existing index.

## Troubleshooting

| Symptom | Action |
|---|---|
| File or directory unavailable | Check that the selected folder is reachable and the current Windows identity has explicit read access. Do not disconnect unrelated SMB sessions or change ACLs as a shortcut. |
| Hash check slow | It reads full file contents on each side; use a small fixture first, consider network load, and choose a maintenance window. |
| ACL cannot be read | Review the current identity's permissions and server support. Do not take ownership or elevate privileges just to suppress the diagnostic. |
| Long-path warning | Inspect the path and compatible tools. System-wide registry changes need separate administrator review; the check itself is not a mandate to change Windows. |
| Incomplete/cancelled scan | Use a fresh report folder and run again against unchanged or snapshotted data. Don't use partial results to approve a migration. |
| Unexpected rename/duplicate suggestion | Check the actual content, mapping and semantics; a matching name or size is not proof. |

## Development and security

See [developer and operator guide](docs/README.md), [security policy](SECURITY.md), [contribution guide](CONTRIBUTING.md), and [third-party notices](THIRD_PARTY_NOTICES.md). Use only your own isolated fixture or a network explicitly authorized by its owner. No production deployment count, independent security certification or live storage migration acceptance is claimed. The pinned [Windows CI](.github/workflows/windows-ci.yml) builds the app and runs isolated scanner/ACL/report/CLI, copy-safety and bilingual desktop fixtures, including the published x64 CLI entry point. User shares, real migrations, native ARM64, performance and signing acceptance remain separate from synthetic tests.

## License

AXL Validator source is licensed under [Apache License 2.0](LICENSE). Third-party libraries and runtimes retain their own licenses; see [notices](THIRD_PARTY_NOTICES.md).
