# Changelog / История изменений

## Unreleased — High-DPI desktop layout / Адаптивный интерфейс

- Measured, wrapping controls, pinned action toolbar and status, responsive settings columns, scrollable content, wide issue grid with complete selected-row details. No scanner, Robocopy execution, overwrite, deletion, or scheduler policy changes.
- Native Windows UI verification at 175% (168 DPI): 108/108 checks passed in both languages, including all pinned controls, 1440 × 900 and 1280 × 720, scrolling, and the explicit confirmation gate. Actual live synthetic comparison and preview capture: 14/14 checks passed.
- Real screenshot gallery in [docs/screenshots](docs/screenshots/README.md). Original v1.0.0-rc.1 release tag remains unchanged.

- Адаптивные строки и колонки, закреплённые действия и статус, прокрутка, удобная таблица и полные детали выбранной строки. Правила сканирования, безопасного копирования и планировщика не менялись.
- Нативные проверки Windows при 175%: 108/108 проверок RU/EN; 14/14 дополнительных шагов реального сравнения и предпросмотра на синтетических данных. Исходный тег v1.0.0-rc.1 сохранён.

## 1.0.0-rc.1 — First public release candidate / Первый кандидат для публичного релиза

Prepared from the supplied final-buildfix source archive, with the original
source archive preserved separately. The public source candidate is intended
for evaluation only and is not a production certification.

- English and Russian documentation, build/usage instructions, disposable
  fixture, CLI exit-code guide, reports and privacy guidance.
- Apache-2.0 source license, third-party notices, contribution/security policies.
- Removed inaccurate references to SQLite storage: local settings and history
  are JSON.
- Repair script export is preview-only; desktop copy-missing needs a successful fresh preview and separate approval. Overwrite, ACL copying, Mirror and deletion are unsupported. Manual opt-in for scheduler script registration.
- Release validation must report actual test scope, not imply live SMB,
  native GUI, ACL, signing or production acceptance from source-only checks.

Подготовлено из переданного архива final-buildfix, оригинал сохранён отдельно.
Кандидат предназначен для оценки, не является сертификацией эксплуатации.

- Русская/английская документация, сборка, использование, одноразовый пример,
  CLI и коды выхода, отчёты и защита данных.
- Лицензия Apache-2.0, сторонние уведомления, правила вклада и безопасности.
- Исправлено неверное упоминание SQLite: локальные настройки и история JSON.
- Скрипт исправления — только предпросмотр; для копирования отсутствующих файлов нужны свежий успешный предпросмотр и отдельное подтверждение. Перезапись, перенос ACL, зеркалирование и удаление отключены. Регистрация задачи планировщика — вручную по явному решению оператора.
- Результаты проверок должны отражать фактическую область; анализ исходников
  не подтверждает работу SMB, GUI, ACL, подписи или рабочей установки.
