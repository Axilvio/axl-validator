using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace axl_validator;

public static class SchedulerTools
{
    // Exports a reviewable, compare-only script. It does not register a task.
    // The exported script defaults to preview and requires a separate register request.
    public static string ExportScheduledTaskScript(string path, string exePath, string source, string target, string reportFolder, string taskName, string timeHHmm)
    {
        var roots = RobocopyTools.ValidateCopyRoots(source, target);
        var exe = RobocopyTools.NormalizeAbsoluteWindowsPath(exePath);
        var report = RobocopyTools.NormalizeAbsoluteWindowsPath(reportFolder);
        if (!Path.GetFileName(exe).Equals("axl_validator.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exe))
            throw new ArgumentException("Select the installed axl_validator.exe.");
        if (RobocopyTools.Within(report, roots.Source) || RobocopyTools.Within(report, roots.Target))
            throw new ArgumentException("The report directory must be outside source and destination.");
        RobocopyTools.EnsureNoReparseAncestors(report);
        RobocopyTools.EnsureOutsideRoots(path, roots.Source, roots.Target);
        if (!Regex.IsMatch(taskName, @"\A[A-Za-z0-9 _.-]{1,80}\z"))
            throw new ArgumentException("Task name may contain letters, numbers, spaces, dots, underscores and hyphens.");
        if (!TimeOnly.TryParseExact(timeHHmm, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ArgumentException("Time must use HH:mm (24-hour).");

        static string PS(string s) => "'" + s.Replace("'", "''") + "'";
        // The CLI receives a fixed command. Backslash is ordinary in PowerShell
        // literals, but a closing native Windows quote must not consume a trailing slash.
        static string Arg(string s) => "\"" + s + new string('\\', s.Length - s.TrimEnd('\\').Length) + "\"";
        var args = "compare --source " + Arg(roots.Source) + " --target " + Arg(roots.Target) +
                   " --report " + Arg(report) + " --mode standard --exit-code";

        var script = $$"""
[CmdletBinding(SupportsShouldProcess=$true, ConfirmImpact='High')]
param([switch]$Register)
$ErrorActionPreference = 'Stop'
# Compare-only task. No copy, mirror or repair commands; never runs elevated.
$exe = {{PS(exe)}}
$arguments = {{PS(args)}}
$name = {{PS(taskName)}}
$time = {{PS(timeHHmm)}}
Write-Host "Executable: $exe"
Write-Host "Arguments: $arguments"
Write-Host "Daily at: $time"
if (-not $Register) {
    Write-Host 'Preview only. Review these paths and run with -Register if you want to create the daily comparison task.'
    return
}
if (Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue) {
    throw 'Task already exists. Review it in Task Scheduler; this script never overwrites an existing task.'
}
if ($PSCmdlet.ShouldProcess($name, 'Register daily read-only comparison for the current user')) {
    $Action = New-ScheduledTaskAction -Execute $exe -Argument $arguments
    $Trigger = New-ScheduledTaskTrigger -Daily -At ([datetime]::Today.Add([timespan]::ParseExact($time,'hh\:mm',[cultureinfo]::InvariantCulture)))
    $Principal = New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
    $Settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Hours 12) -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName $name -Action $Action -Trigger $Trigger -Settings $Settings -Principal $Principal
}
""";
        using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None), new UTF8Encoding(true));
        writer.Write(script); // compatible with Windows PowerShell 5.1
        return path;
    }
}
