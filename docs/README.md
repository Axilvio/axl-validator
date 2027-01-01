[Русская версия](README.ru.md) · [Project overview](../README.md)

# Operator and developer guide

## Before using on a migration

1. Obtain permission for the exact source and destination and use a least-privilege
   Windows identity with read access. Avoid untrusted SMB hosts; Windows may
   negotiate authentication with a remote endpoint when accessing a UNC path.
2. Keep the source, destination, reports and exported indices separate. Avoid
   overlapping directories, ambiguous paths, links/junctions and uncontrolled
   mutable trees. Never treat a file path supplied by another party as instruction
   to scan it.
3. Start with the [local synthetic example](../README.md#try-it-safely-local-fixture).
   No real file server or production data is necessary.
4. Choose comparable scan modes and exclusions. SHA-256 reads the entire file;
   the scanner does not provide a VSS snapshot. If files change during checks,
   stop and repeat against a stable or storage-snapshotted dataset.
5. Review every diagnostic and unknown readiness status. Count differences,
   missing bytes, related metadata and heuristic hints are informational:
   duplicate and rename hypotheses are not proof, and multiple rows may describe
   a single object.
6. Reconcile business/database application state, permissions and backup/restore
   readiness independently; then conduct a separately approved migration
   acceptance. Never retire storage on this tool's score alone.

## Compare options and artifacts

Standard compares layout and size; structure mode does not check files; deep
mode adds timestamp and content-hash checks. ACL, file-lock and attribute
checks can be enabled when appropriate. Raw ACL text and account identifiers
can be sensitive; equivalence does not establish effective access. Review
default exclusions in `Defaults.cs` and change scope deliberately. Prefer a new
report folder for a final check, not a stale checkpoint or index.

Detailed HTML/CSV and management/inventory HTML reports are useful for
review, while full JSON includes all serialized data, not merely selected
columns. The index JSON captures a point-in-time scan. Never use an imported
index unless the source, scope, scan options and data provenance are known.
Settings/history/profiles/snapshots JSON and startup logs are stored by the
local program rather than in SQLite. Protect all local artifacts and inspect
any diagnostic ZIP before sharing.

## Robocopy

Exported repair scripts perform a **read-only preview** (Robocopy `/L`).
They describe the full source/destination pair, not a claim that selected
difference rows form a safe repair plan. Review the exact roots and output.
The desktop's separately confirmed copy-missing mode uses a fixed argument
plan and requires a successful in-app preview of the identical paths within
ten minutes. The preview is single-use; on cancellation/failure, rerun it.
It excludes existing files, refuses ACL copies/overwrite/Mirror/delete,
and rechecks paths/reparse points plus metadata fingerprints before process launch. Fixed arguments are `/E /XC /XN /XO /XJ /XJD /XJF /COPY:DAT /NODCOPY /R:2 /W:2 /NP` with `/L` for preview. Paths containing ambiguous shell metacharacters are rejected for CMD export. It may create
missing directories and files. Control the destination and preserve backups:
lexical overlap checks cannot detect every mapped-drive/UNC alias or concurrent filesystem/SMB change. Use static or quiesced trees and confirm the two roots do not resolve to the same storage. Cancellation stops the Robocopy process but is not a rollback. Real
Robocopy execution is a native Windows behavior requiring independent lab
validation before use on an authorized working share. Never test with
production data.

## Task Scheduler

The Tools tab exports a compare-only PowerShell script. Export alone does
not register a task. On a disposable Windows evaluation machine, inspect the
script as text; invoke without arguments to preview its exact executable,
arguments and daily schedule. Only after approving these settings and the
current user's authorized storage access, pass the explicit `-Register` switch
and respond to PowerShell confirmation. It refuses to overwrite an existing
task and registers a limited, interactive current-user task with a time
limit and no overlapping instances. Task execution is comparison only, not a
repair. Use Task Scheduler to inspect/change/disable the task later.

## Development

Build with a supported .NET 8 SDK on Windows; [README](../README.md#build-and-run)
contains exact commands and worked CLI fixture. Unit/integration checks should
use ordinary temporary filesystem trees, synthetic malformed paths/metadata
and controlled fake inputs; they must never execute commands against production
storage. See [Contributing](../CONTRIBUTING.md) and [Security](../SECURITY.md).
A cross-build verifies compilation but does not validate Windows GUI, ACL,
SMB, signed executable or native Robocopy behavior. No benchmark or production
certification is implied.
