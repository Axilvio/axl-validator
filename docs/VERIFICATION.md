# Verification scope / Область проверки

Source candidate: `1.0.0-rc.1`.

## Verified before native CI

- Official .NET 8 SDK 8.0.428, downloaded from Microsoft release metadata and checked against its SHA-512.
- Four Windows-targeted projects restored in locked mode and built on a Linux cloud computer: application, CoreSafety, CopySafety, UiSmoke. Each build: **0 errors, 0 warnings**.
- Application package advisory command (`dotnet list package --vulnerable --include-transitive`) reported no vulnerable packages from the tested NuGet source. There are no explicit third-party NuGet package references; this is not a vulnerability assessment of Windows or the .NET runtime.
- Source-only manifest; standard Apache-2.0 text; bilingual documentation and user-facing UI. A limited pattern-based review checks for common private-key, token, credential and personal host/path formats; a clean pattern scan is not an independent security audit.

The native Windows workflow is defined in [Windows CI](../.github/workflows/windows-ci.yml). It runs CoreSafety (28 required and five environment-dependent assertions), CopySafety (30 assertions), UiSmoke (38 assertions), and the actual published x64 CLI entry point (two fixture scenarios). The workflow results are authoritative for actual runtime passes and any skips; these counts describe the tests, **not claims of runtime passes before CI**. Test data is created under unique temporary directories. No real shares, production registry changes, task registration, code signing, or remote systems are used.

Real SMB/NAS behavior, extended ACL/identity scenarios, concurrent writers, aliases, very large trees, native ARM64 and independent security review remain outside this coverage. Evaluate in a disposable lab, then use an authorized, quiesced dataset and independent backup/restore checks.

## Русский

До запуска нативного CI: официальный SDK .NET 8.0.428 проверен по SHA-512; четыре проекта собраны с locked restore (0 ошибок, 0 предупреждений). Проверка NuGet не выявила уязвимых пакетов в проверенном источнике. Проверка шаблонов секретов ограничена и не является независимым аудитом безопасности. Результаты реальных Windows-проверок и пропуски следует смотреть в журнале [CI](../.github/workflows/windows-ci.yml), а не выводить из факта кросс-компиляции.

CoreSafety содержит 28 обязательных и 5 условных проверок, CopySafety — 30, UiSmoke — 38; отдельно две проверки собранного x64 EXE. Тестовые данные создаются в уникальных временных каталогах, реальные сетевые папки не используются. Реальные миграции SMB/NAS, конкурентная запись, псевдонимы путей, сложные ACL, ARM64, большие объёмы, подпись и независимый аудит требуют отдельной приёмки.
