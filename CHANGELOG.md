# Changelog / История изменений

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
