using axl_validator;

if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows native fixtures required.");
var root = Path.Combine(Path.GetTempPath(), "axl-copy-safety-" + Guid.NewGuid().ToString("N"));
var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
var target = Directory.CreateDirectory(Path.Combine(root, "target")).FullName;
var reports = Directory.CreateDirectory(Path.Combine(root, "reports")).FullName;
int passed = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception("FAIL: " + description);
    passed++;
    Console.WriteLine("PASS: " + description);
}
void Reject(Action work, string description)
{
    try { work(); } catch (Exception ex) when (ex is ArgumentException or IOException or InvalidOperationException)
    { Check(true, description); return; }
    Check(false, description);
}
async Task RejectAsync(Func<Task> work, string description)
{
    try { await work(); } catch (Exception ex) when (ex is ArgumentException or IOException or InvalidOperationException)
    { Check(true, description); return; }
    Check(false, description);
}
string Log(string name) => Path.Combine(reports, name + ".log");
async Task Preview(string name) => _ = await RobocopyTools.RunRobocopyAsync(source, target, Log(name), RobocopyMode.DryRun, false, CancellationToken.None);
async Task Copy(string name) => _ = await RobocopyTools.RunRobocopyAsync(source, target, Log(name), RobocopyMode.CopyMissing, false, CancellationToken.None);
try
{
    File.WriteAllText(Path.Combine(source, "missing.txt"), "new");
    File.WriteAllText(Path.Combine(source, "different.txt"), "source data");
    File.WriteAllText(Path.Combine(target, "different.txt"), "keep original target");
    File.WriteAllText(Path.Combine(target, "extra.txt"), "keep extra");
    Directory.CreateDirectory(Path.Combine(source, "new-empty"));
    var previewPlan = RobocopyTools.BuildArguments(source, target, RobocopyMode.DryRun);
    var copyPlan = RobocopyTools.BuildArguments(source, target, RobocopyMode.CopyMissing);
    Check(previewPlan.Where(a => a != "/L").SequenceEqual(copyPlan), "preview plan exactly matches copy plus /L");
    Check(new[] { "/XC", "/XN", "/XO", "/XJ", "/NODCOPY" }.All(copyPlan.Contains), "copy-only fixed safety switches");
    Check(!copyPlan.Any(a => new[] {"/MIR","/PURGE","/MOV","/MOVE","/IS","/IT","/B","/ZB","/SEC","/COPYALL"}.Contains(a)), "no deleting, overwrite, privilege or ACL switches");
    Reject(() => RobocopyTools.BuildArguments(source, target, RobocopyMode.Mirror), "Mirror rejected");
    Reject(() => RobocopyTools.BuildArguments(source, target, RobocopyMode.CopyDifferent), "Overwrite rejected");
    Reject(() => RobocopyTools.BuildArguments(source, target, RobocopyMode.CopyMissing, true), "ACL copying rejected");
    Reject(() => RobocopyTools.BuildArguments(source, source, RobocopyMode.DryRun), "same root rejected");
    Reject(() => RobocopyTools.BuildArguments(source, Path.Combine(source,"new-empty"), RobocopyMode.DryRun), "nested destination rejected");
    Reject(() => RobocopyTools.BuildArguments("relative", target, RobocopyMode.DryRun), "relative source rejected");
    Reject(() => RobocopyTools.BuildArguments("//./C:/", target, RobocopyMode.DryRun), "mixed-slash device alias rejected before IO");
    Reject(() => RobocopyTools.BuildArguments(source, target + "\\NUL.txt", RobocopyMode.DryRun), "reserved DOS destination component rejected");
    Reject(() => PathSafety.FullPath("//?/GLOBALROOT/Device"), "generic path safety rejects unsupported extended device namespace");
    Reject(() => RobocopyTools.BuildArguments(source + "\\..", target, RobocopyMode.DryRun), "ambiguous path rejected");
    await RejectAsync(() => Copy("unapproved"), "copy without preview rejected");
    await RejectAsync(() => RobocopyTools.RunRobocopyAsync(source, target, Path.Combine(source,"bad.log"), RobocopyMode.DryRun, false, CancellationToken.None), "log inside roots rejected");
    await Preview("first-preview");
    Check(!File.Exists(Path.Combine(target,"missing.txt")) && !Directory.Exists(Path.Combine(target,"new-empty")), "actual /L did not copy file or directory");
    Check(File.ReadAllText(Path.Combine(target,"different.txt")) == "keep original target", "actual /L preserved mismatched existing file");
    File.WriteAllText(Path.Combine(target,"changed-after-preview.txt"), "external change");
    await RejectAsync(() => Copy("stale-copy"), "target modification invalidates preview");
    await Preview("fresh-preview");
    await Copy("approved-copy");
    Check(File.ReadAllText(Path.Combine(target,"missing.txt")) == "new", "actual approved copy created missing file");
    Check(File.ReadAllText(Path.Combine(target,"different.txt")) == "keep original target", "actual approved copy did not overwrite differing file");
    Check(File.ReadAllText(Path.Combine(target,"extra.txt")) == "keep extra", "actual approved copy did not delete extra file");
    Check(File.ReadAllText(Path.Combine(target,"changed-after-preview.txt")) == "external change", "actual approved copy preserved added target file");
    Check(Directory.Exists(Path.Combine(target,"new-empty")), "actual approved copy created missing empty directory");
    await RejectAsync(() => Copy("replay"), "preview cannot be reused");
    var script = Path.Combine(reports,"preview.cmd");
    RobocopyTools.ExportRepairScript(script, source, target, Array.Empty<CompareRow>(), RobocopyMode.DryRun, false);
    var cmd = File.ReadAllText(script);
    Check(cmd.Contains("/L") && !cmd.Contains("/MIR") && !cmd.Contains("mkdir",StringComparison.OrdinalIgnoreCase), "repair script contains only a read-only preview");
    Reject(() => RobocopyTools.ExportRepairScript(script, source, target, Array.Empty<CompareRow>(), RobocopyMode.CopyMissing, false), "executable repair export rejected");
    // A fake reserved-name fixture executable is never run. It is just the path
    // validation input for the exported Task Scheduler script.
    var exe = Path.Combine(reports,"axl_validator.exe");
    File.WriteAllText(exe,"fixture only");
    var scheduled = Path.Combine(reports,"schedule.ps1");
    SchedulerTools.ExportScheduledTaskScript(scheduled, exe, source, target, reports, "AXL Validator fixture", "23:00");
    var ps = File.ReadAllText(scheduled);
    Check(ps.Contains("if (-not $Register)") && ps.Contains("ShouldProcess") && ps.Contains("-RunLevel Limited"), "scheduler requires manual registration and limited principal");
    Check(ps.Contains("compare --source") && !ps.Contains("-Force") && !ps.Contains("robocopy",StringComparison.OrdinalIgnoreCase), "scheduled command is compare only and no replacement");
    Reject(() => SchedulerTools.ExportScheduledTaskScript(scheduled, exe, source, target, reports, "bad; task", "23:00"), "scheduler rejects command characters");
    Reject(() => SchedulerTools.ExportScheduledTaskScript(scheduled, exe, source, target, source, "Valid name", "23:00"), "scheduler rejects report path inside source");
    Console.WriteLine($"COPY_SAFETY_PASS {passed}");
}
finally
{
    // Deletes only the uniquely created disposable fixture under the current temp directory.
    Directory.Delete(root, recursive:true);
}
