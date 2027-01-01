# Security policy / Политика безопасности

AXL Validator is a local folder migration **verification** tool. Use it only
on systems and data you own or are explicitly authorized to inspect. Run with
the least privileges required. The verification workload reads metadata and,
when hashing, complete file contents; it can load a file server and cannot
provide transactional storage snapshots. Do not treat a readiness percentage
as a safety guarantee.

## Scope and trust boundaries

- Treat paths, file names, imported indices, checkpoints and reports as
  untrusted data. Review scope, use separate output folders, and protect local
  files from modification by others. An index is neither a backup nor trusted
  proof of authenticity.
- Do not use any generated command/script with untrusted or inappropriate
  paths. Exported repair scripts are preview-only. A separately approved desktop copy-missing operation requires a successful preview of the same paths no more than ten minutes old. Existing files are excluded, reparse points are rejected, and ACL copy, overwrite, Mirror and deletion are not supported. Concurrent filesystem changes can invalidate assumptions; copy only to a controlled destination.
- Scheduler script export is manual opt-in. Review the exact command, task
  name, selected identity, schedule and storage permissions before running the
  script. Do not register production tasks just to test the tool.
- Reports, local settings, history, indexes and diagnostics may contain
  internal names, file paths, hashes, sizes, account/ACL identifiers and logs.
  Protect them at rest, do not upload them to public issues, and do not assume
  a diagnostic masking option provides complete anonymization.
- CSV is untrusted data, not spreadsheet formulas; review it in a safe text
  viewer or import cells as text. Never execute commands extracted from
  diagnostics. Stay on supported security patches of Windows and .NET 8.
- No native Windows/SMB certification, independent security audit or response
  SLA is promised. Real network, permission and large-directory scenarios
  need controlled lab validation.

## Reporting vulnerabilities

Use private GitHub vulnerability reporting if enabled. Otherwise contact the
maintainer through a verified private channel. Include affected version,
impact, minimum synthetic reproduction and suggested fix; remove confidential
data. Do not post exploit details publicly before coordinated resolution.

## По-русски

AXL Validator проверяет миграцию **локально**. Используйте программу только
на собственных или явно разрешённых системах и данных с минимальными правами.
Читаются метаданные и, при хешировании, содержимое файлов целиком; возможна
нагрузка на сервер. Программа не создаёт транзакционный снимок хранилища.
Процент готовности не гарантирует безопасность.

- Пути, имена, импортированные индексы, контрольные точки и отчёты являются
  недоверенными данными. Проверяйте область, используйте отдельное место
  вывода, защищайте файлы от изменения другими людьми. Индекс не резервная
  копия и не доказательство подлинности.
- Не используйте экспортированные команды/скрипты с недоверенными путями.
  Экспортируемые скрипты исправления — только предпросмотр. Отдельно одобренное копирование отсутствующих файлов требует успешного предпросмотра тех же путей не старше десяти минут. Существующие файлы исключены, reparse points запрещены; копирование ACL, перезапись, зеркалирование и удаление не поддерживаются. Параллельное изменение файловой системы может нарушить предположения; копируйте только в контролируемую папку.
- Экспорт скрипта планировщика выполняется вручную. Перед запуском изучите
  команду, имя задачи, учётную запись, расписание и разрешения хранилища.
  Не создавайте рабочую задачу ради проверки программы.
- Отчёты, настройки, история, индексы и диагностика могут включать внутренние
  имена, пути, хеши, размеры, ACL/идентификаторы учётных записей и логи.
  Защищайте их, не публикуйте, не считайте маскирование полной анонимизацией.
- CSV — недоверенные данные, а не формулы. Используйте текстовый просмотр
  или импорт ячеек как текста. Не исполняйте команды из диагностики.
  Поддерживайте актуальные исправления Windows и .NET 8.
- Нативная Windows/SMB-сертификация, независимый аудит и SLA реагирования
  не обещаются; реальные сети, права и большие каталоги проверяйте отдельно.

Об уязвимости сообщайте приватно через GitHub (если функция включена) либо
по проверенному приватному каналу сопровождающего. Укажите версию, влияние,
минимальное синтетическое воспроизведение и возможное исправление. Удалите
конфиденциальные данные; не раскрывайте детали эксплуатации публично до
согласованного исправления.
