# Actual Windows screenshots / Реальные скриншоты Windows

These are unmodified, window-only PNG captures of the native AXL Validator UI using **synthetic test folders**, not mockups, generated images or production data. The high-DPI layout shown is the current source update after the original v1.0.0-rc.1 tag; the original tag remains unchanged. Captured on Windows at **175% scaling (DeviceDpi=168)**; comparison window 1440 × 900 physical pixels, preview 1470 × 1002. Windows' own Robocopy output uses the OS language.

The fixture contains six source files and five destination files; the completed comparison detected seven issues: three missing objects (including a directory), one extra object, two SHA-256 mismatches, and one size mismatch. Both language runs generated five reports. The destination byte fingerprints were unchanged after comparison and the actual read-only Robocopy preview.

На скриншотах — настоящий интерфейс AXL Validator с синтетическими тестовыми папками, не макеты. Это доработка текущего исходного кода после тега v1.0.0-rc.1; исходный тег не изменён. Масштаб Windows 175%, окно сравнения 1440 × 900, предпросмотр 1470 × 1002. Шесть файлов в источнике, пять в копии. Найдено семь проблем: три отсутствующих объекта, один лишний, два несовпадения SHA-256 и одно несовпадение размера. В обоих языках созданы пять отчётов; контрольные суммы файлов копии не изменились после сравнения и реального пробного Robocopy.

## English

![English comparison — native Windows result at 175%](comparison-en.png)

![English read-only Robocopy preview](preview-en.png)

## Русский

![Русский интерфейс — результаты сравнения при масштабе 175%](comparison-ru.png)

![Русский интерфейс — пробный Robocopy без записи](preview-ru.png)

[Verification scope / Область проверки](../VERIFICATION.md)
