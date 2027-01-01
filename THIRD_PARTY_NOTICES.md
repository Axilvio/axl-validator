# Third-party notices / Сторонние компоненты

The source distribution contains no bundled third-party executables or proprietary
SDK binaries. Building restores dependencies and may include Microsoft runtime
components in self-contained publish output. This list describes the declared
components, not an exhaustive binary redistribution review.

| Component | Source/reference | License / terms |
|---|---|---|
| .NET 8 / .NET SDK | [dotnet/runtime](https://github.com/dotnet/runtime), [dotnet/sdk](https://github.com/dotnet/sdk) | MIT source licenses; runtime distributions include additional component notices |
| Windows Forms | [dotnet/winforms](https://github.com/dotnet/winforms) | MIT; Windows desktop runtime dependencies |
| System.IO.FileSystem.AccessControl | Windows/.NET framework ACL APIs; the legacy direct 5.0.0 NuGet reference was removed | MIT .NET source; inspect the runtime distribution's notices |
| Robocopy, Windows Task Scheduler, registry APIs | Windows operating system, invoked through local OS facilities | Microsoft Windows terms; not bundled or relicensed by this source project |
| SignTool | Windows SDK, optional local signing tool | Microsoft SDK terms; tool and signing keys not included |

Apache-2.0 applies to AXL Validator's own code. It does not alter third-party
license terms. Before distributing self-contained executables inspect the
licenses/notices of every included runtime and restored dependency, including
transitive packages; preserve required notices.

Исходный архив не содержит сторонних EXE и закрытых SDK-бинарников. При сборке
восстанавливаются зависимости; автономная публикация может включить Microsoft
runtime. Таблица отражает заявленные компоненты, а не исчерпывающий аудит прав
на распространение бинарной сборки. Apache-2.0 относится к собственному коду
AXL Validator и не заменяет лицензии библиотек. Перед распространением EXE
проверьте лицензии/уведомления точных версий runtime и прямых/транзитивных
зависимостей, сохраните обязательные уведомления. Robocopy, Task Scheduler и
SignTool относятся к Windows/SDK и не поставляются в исходном архиве.
