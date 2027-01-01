# Contributing / Вклад в AXL Validator

Use a clean checkout, a small disposable fixture and only storage you own or
are explicitly authorized to inspect. Never send real inventory, ACLs, index
files, network locations, credentials, logs or diagnostic archives in issues.
For a bug report include version, Windows/.NET version, the smallest synthetic
fixture, steps to reproduce, expected/observed output, relevant safe diagnostics
and what tests actually ran. Describe permission, side-effect and compatibility
impact. Submit only code and material you may license under Apache-2.0 and
preserve applicable third-party notices. Security issues: follow [SECURITY.md](SECURITY.md).

Good first changes: improve safe error handling, report readability, fixtures
for compare modes, Unicode/path edge cases, accessibility and performance
measurement on deterministic synthetic data. Avoid implementing destructive
mirror or repair operations. Do not connect real SMB shares in CI.

Используйте чистую копию, небольшой одноразовый тест и только своё или явно
разрешённое хранилище. Не отправляйте реальные реестры, ACL, индексы, сетевые
адреса, секреты, логи и диагностические архивы в задачи. Для ошибки укажите
версию программы, Windows/.NET, минимальные синтетические данные, шаги,
ожидаемый/фактический результат, безопасную диагностику и реально проведённые
тесты. Опишите последствия для прав, побочных действий и совместимости.
Предоставляйте только материалы, которые вправе лицензировать Apache-2.0;
сохраняйте обязательные уведомления сторонних авторов. Вопросы безопасности:
[SECURITY.md](SECURITY.md).

Подходящие первые задачи: безопасная обработка ошибок, читаемость отчётов,
тесты режимов сравнения, Unicode и необычных путей, доступность интерфейса,
измерения производительности на воспроизводимых синтетических данных. Не
добавляйте разрушительное зеркалирование или исправление. CI не должен
подключаться к реальным SMB-ресурсам.
