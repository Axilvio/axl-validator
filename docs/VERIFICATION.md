# Verification scope / Область проверки

Source candidate: `1.0.0-rc.1` baseline, with the current unreleased high-DPI UI update below.

## Verified before native CI

- Official .NET 8 SDK 8.0.428, downloaded from Microsoft release metadata and checked against its SHA-512.
- Four Windows-targeted projects restored in locked mode and built on a Linux cloud computer: application, CoreSafety, CopySafety, UiSmoke. Each build: **0 errors, 0 warnings**.
- Application package advisory command (`dotnet list package --vulnerable --include-transitive`) reported no vulnerable packages from the tested NuGet source. There are no explicit third-party NuGet package references; this is not a vulnerability assessment of Windows or the .NET runtime.
- Source-only manifest; standard Apache-2.0 text; bilingual documentation and user-facing UI. A limited pattern-based review checks for common private-key, token, credential and personal host/path formats; a clean pattern scan is not an independent security audit.

The native Windows workflow is defined in [Windows CI](../.github/workflows/windows-ci.yml). It runs CoreSafety (28 required and five environment-dependent assertions), CopySafety (30 assertions), UiSmoke (38 assertions in the original rc.1; expanded to 108 for the current layout update), and the actual published x64 CLI entry point (two fixture scenarios). The workflow results are authoritative for actual runtime passes and any skips; these counts describe the tests, **not claims of runtime passes before CI**. Test data is created under unique temporary directories. No real shares, production registry changes, task registration, code signing, or remote systems are used.

Real SMB/NAS behavior, extended ACL/identity scenarios, concurrent writers, aliases, very large trees, native ARM64 and independent security review remain outside this coverage. Evaluate in a disposable lab, then use an authorized, quiesced dataset and independent backup/restore checks.

## Русский

До запуска нативного CI: официальный SDK .NET 8.0.428 проверен по SHA-512; четыре проекта собраны с locked restore (0 ошибок, 0 предупреждений). Проверка NuGet не выявила уязвимых пакетов в проверенном источнике. Проверка шаблонов секретов ограничена и не является независимым аудитом безопасности. Результаты реальных Windows-проверок и пропуски следует смотреть в журнале [CI](../.github/workflows/windows-ci.yml), а не выводить из факта кросс-компиляции.

CoreSafety содержит 28 обязательных и 5 условных проверок, CopySafety — 30, UiSmoke — 38 в исходном rc.1 (108 в текущей доработке интерфейса); отдельно две проверки собранного x64 EXE. Тестовые данные создаются в уникальных временных каталогах, реальные сетевые папки не используются. Реальные миграции SMB/NAS, конкурентная запись, псевдонимы путей, сложные ACL, ARM64, большие объёмы, подпись и независимый аудит требуют отдельной приёмки.

## Native high-DPI evaluation / Проверка высокого DPI

- Original rc.1 [Windows CI run](https://github.com/Axilvio/axl-validator/actions/runs/53213679016) succeeded: 33 core + 30 copy + 38 UI + 2 published CLI fixture scenarios = 103 checks, no skips. This is separate from tests of the current UI patch.
- Original rc.1 tested on a separate physical Windows workstation using a verified source archive and official isolated .NET SDK 8.0.428: CoreSafety 31 passed (two symbolic-link privilege checks skipped, no elevation requested); CopySafety 30 passed; UiSmoke 38 passed. Live comparison, reports, read-only preview, and direct CLI command fixture passed 14 additional checks. Actual visual examination identified clipped controls at 175% scaling.
- Current UI-only source patch on that workstation: **108/108 actual native UiSmoke checks passed, DeviceDpi=168 (175%) in both languages**, at requested 1440 × 900 and 1280 × 720. The additional actual app capture passed **14/14** checks using the same synthetic six-source-file/five-target-file fixture. Each language generated five real reports, detected seven issues and produced an actual read-only Robocopy preview. The destination file-byte fingerprint was unchanged. These are separate runs, not distinct cumulative production tests.
- See actual native [screenshot gallery](screenshots/README.md). The layout change did not alter the scanning or copy engine, scheduler or CLI. The CI workflow result for the current commit is the authority for automated Windows build and lower-scale fixture validation. No real shares, production registry/scheduler changes, elevated link privileges, Windows DPI setting changes, native ARM64 acceptance or independent audit.

Русский: исходный rc.1 прошёл 103 проверок в CI. На физическом ПК первоначальные наборы дали 99 успешных проверок и два пропуска по правам создания символических ссылок; дополнительно 14 проверок фактической работы. Визуальный просмотр обнаружил обрезанные элементы при 175%. Текущая доработка интерфейса: **108/108 нативных проверок PASS при фактическом DeviceDpi=168**, оба языка и размеры окна 1440 × 900/1280 × 720, затем **14/14** проверок реального сравнения и предпросмотра на тех же искусственных данных. Движок сравнения и копирования не изменён. [Скриншоты](screenshots/README.md) показывают реальные результаты работы. Системные параметры масштаба, реестр, задачи планировщика и данные пользователя не изменялись.
