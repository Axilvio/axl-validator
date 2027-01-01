using System.IO.Compression;
using axl_validator;

if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("SKIP: Windows fixture test suite; no filesystem tests on other platforms.");
    return 77;
}
int passed = 0, skipped = 0;
var root = Path.Combine(Path.GetTempPath(), "axl-core-fixtures-" + Guid.NewGuid().ToString("N"));
var source = Path.Combine(root, "src");
var target = Path.Combine(root, "dst");
var output = Path.Combine(root, "reports");
var external = Path.Combine(root, "external");
Directory.CreateDirectory(source); Directory.CreateDirectory(target);
Directory.CreateDirectory(output); Directory.CreateDirectory(external);
try
{
    void Check(bool success, string name)
    {
        if (!success) throw new Exception("FAIL: " + name);
        passed++;
        Console.WriteLine("PASS: " + name);
    }
    void Reject(Action action, string name)
    {
        bool denied = false;
        try { action(); } catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { denied = true; }
        Check(denied, name);
    }
    FolderIndex Scan(string p, EndpointRole role, CompareOptions options) =>
        FolderScanner.Scan(new Endpoint { Name = role.ToString(), Path = p, Role = role }, options, null, CancellationToken.None);

    var options = Defaults.Options();
    options.DetectDuplicates = false;
    options.DetectRenamedOrMoved = false;
    options.CheckHash = true;
    File.WriteAllText(Path.Combine(source, "same.txt"), "ABC");
    File.WriteAllText(Path.Combine(target, "same.txt"), "ABC");
    var a = Scan(source, EndpointRole.Source, options);
    var b = Scan(target, EndpointRole.Target, options);
    var result = FolderComparer.CompareOneToOne(a, b, options);
    Check(a.IsComplete && b.IsComplete && !result.Summary.Incomplete && result.Summary.TotalProblems == 0, "matching files complete");
    Check(a.Items.Single().Sha256.Length == 64, "SHA-256 recorded");
    Check(a.Items.Single().Size == 3 && b.Items.Single().Size == 3, "file sizes recorded natively");
    File.WriteAllText(Path.Combine(target, "same.txt"), "ABCD");
    var longer = Scan(target, EndpointRole.Target, options);
    var sizeResult = FolderComparer.CompareOneToOne(a, longer, options);
    Check(longer.Items.Single().Size == 4 && sizeResult.Summary.SizeMismatch == 1 && sizeResult.Summary.DifferentBytes == 1,
        "different-size file and exact byte difference");
    File.WriteAllText(Path.Combine(target, "same.txt"), "ABC");

    var targetFile = Path.Combine(target, "same.txt");
    var originalAttributes = File.GetAttributes(targetFile);
    try
    {
        File.SetAttributes(targetFile, originalAttributes | FileAttributes.Hidden);
        var attributeOptions = Defaults.Options();
        attributeOptions.DetectDuplicates=false;
        attributeOptions.DetectRenamedOrMoved=false;
        attributeOptions.CompareAttributes=true;
        var sourceAttributes = Scan(source, EndpointRole.Source, attributeOptions);
        var targetAttributes = Scan(target, EndpointRole.Target, attributeOptions);
        Check(targetAttributes.Items.Single().Attributes.Contains("Hidden", StringComparison.Ordinal), "native hidden attribute recorded");
        Check(FolderComparer.CompareOneToOne(sourceAttributes,targetAttributes,attributeOptions).Summary.AttributeMismatch==1,
            "attribute mismatch detected");
    }
    finally { File.SetAttributes(targetFile, originalAttributes); }

    // Read inherited ACLs only; no ACL writes, elevation or machine configuration.
    // Probe the same synthetic current-user files through the native API first;
    // a supported native read followed by a failed scanner read is a test failure.
    string? nativeSourceAcl = null, nativeTargetAcl = null;
    string aclSkip = "";
    try
    {
        var drive = new DriveInfo(Path.GetPathRoot(root)!);
        if (!string.Equals(drive.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
            aclSkip = "fixture filesystem is not NTFS";
        else
        {
            var sections = System.Security.AccessControl.AccessControlSections.Access |
                System.Security.AccessControl.AccessControlSections.Owner |
                System.Security.AccessControl.AccessControlSections.Group;
            nativeSourceAcl = System.IO.FileSystemAclExtensions.GetAccessControl(
                new FileInfo(Path.Combine(source,"same.txt")), sections).GetSecurityDescriptorSddlForm(sections);
            nativeTargetAcl = System.IO.FileSystemAclExtensions.GetAccessControl(
                new FileInfo(targetFile), sections).GetSecurityDescriptorSddlForm(sections);
            if (string.IsNullOrWhiteSpace(nativeSourceAcl) || string.IsNullOrWhiteSpace(nativeTargetAcl))
                aclSkip = "native ACL evidence unavailable";
        }
    }
    catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException or System.Security.SecurityException)
    {
        aclSkip = "native ACL read unavailable: " + ex.GetType().Name;
    }
    if (aclSkip.Length > 0) { skipped += 3; Console.WriteLine("SKIP: ACL (" + aclSkip + "; 3 checks)"); }
    else
    {
        var aclOptions = Defaults.Options();
        aclOptions.DetectDuplicates=false;
        aclOptions.DetectRenamedOrMoved=false;
        aclOptions.CheckAcl=true;
        var aclSource=Scan(source,EndpointRole.Source,aclOptions);
        var aclTarget=Scan(target,EndpointRole.Target,aclOptions);
        Check(aclSource.IsComplete && aclTarget.IsComplete &&
            !string.IsNullOrWhiteSpace(aclSource.Items.Single().AclSddl) &&
            !string.IsNullOrWhiteSpace(aclTarget.Items.Single().AclSddl),"native ACL evidence gathered");
        Check(aclSource.Items.Single().AclSddl == nativeSourceAcl &&
            aclTarget.Items.Single().AclSddl == nativeTargetAcl,"scanner SDDL matches native ACL evidence");
        var aclCompare=FolderComparer.CompareOneToOne(aclSource,aclTarget,aclOptions);
        var expectedMismatch = string.Equals(nativeSourceAcl,nativeTargetAcl,StringComparison.OrdinalIgnoreCase) ? 0 : 1;
        Check(!aclCompare.Summary.Incomplete && aclCompare.Summary.AclMismatch==expectedMismatch,
            "ACL comparison matches native source/target SDDL");
    }
    File.WriteAllText(Path.Combine(target, "same.txt"), "XYZ");
    b = Scan(target, EndpointRole.Target, options);
    Check(FolderComparer.CompareOneToOne(a,b,options).Summary.HashMismatch == 1, "same-size content mismatch");
    File.Delete(Path.Combine(target, "same.txt"));
    b = Scan(target, EndpointRole.Target, options);
    Check(FolderComparer.CompareOneToOne(a,b,options).Summary.MissingInTarget == 1, "missing file detected");

    var missing = Scan(Path.Combine(root, "absent"), EndpointRole.Source, options);
    Check(!missing.IsComplete && missing.Diagnostics.Any(x => x.Code=="SCAN_ERROR"), "unreadable/missing root not complete");
    Check(FolderComparer.CompareOneToOne(missing,b,options).Summary.Incomplete, "incomplete comparison propagates");
    var include = Defaults.Options(); include.IncludeOnlyRelativeRoots.Add("does-not-exist");
    var scoped = Scan(source, EndpointRole.Source, include);
    Check(!scoped.IsComplete && scoped.Items.Count == 0, "missing include root never scans entire tree");
    include.IncludeOnlyRelativeRoots.Clear(); include.IncludeOnlyRelativeRoots.Add("../external");
    Reject(()=>Scan(source,EndpointRole.Source,include),"relative traversal rejected");
    Reject(()=>PathSafety.EnsureOutputOutsideRoots(Path.Combine(source,"report.html"),source,target),"output inside source rejected");
    Reject(()=>Reports.WriteAll(source,result),"report generation inside source rejected");

    var indexPath = Path.Combine(output,"index.json");
    IndexStore.Save(indexPath,a);
    Check(IndexStore.Load(indexPath).IsComplete,"index round-trip retains completeness");
    Reject(()=>IndexStore.Save(indexPath,a),"index overwrite denied");
    var incompleteIndex = IndexStore.Load(indexPath); incompleteIndex.Items[0].Sha256 = "";
    File.WriteAllText(Path.Combine(target,"same.txt"),"ABC");
    b=Scan(target,EndpointRole.Target,options);
    Check(FolderComparer.CompareOneToOne(incompleteIndex,b,options).Summary.Incomplete,"missing hash evidence rejected");
    incompleteIndex.Items[0].RelativePath="../outside.txt";
    Reject(()=>IndexStore.Save(Path.Combine(output,"bad-index.json"),incompleteIndex),"unsafe index path denied");

    var injected = new CompareResult { SourceIndexes = new(){a},TargetIndexes = new(){b} };
    injected.Rows.Add(new CompareRow { RelativePath = "=1+1", Details="<script>alert(1)</script>", Problem="НЕПОЛНАЯ ПРОВЕРКА" });
    Localization.SetLanguage("en");
    var reports = Reports.WriteAll(output,injected);
    Check(File.ReadAllText(reports.CsvPath).Contains("'=1+1"),"CSV formula neutralized");
    var html = File.ReadAllText(reports.HtmlPath);
    Check(html.Contains("lang='en'") && html.Contains("technical report"), "English report labels");
    Check(html.Contains("&lt;script&gt;alert(1)&lt;/script&gt;") && !html.Contains("<script>alert(1)</script>"),"HTML dynamic text escaped");
    Localization.SetLanguage("ru");
    var ruReport=Reports.WriteAll(output,injected);
    Check(File.ReadAllText(ruReport.HtmlPath).Contains("lang='ru'"), "Russian report language");
    var package=Reports.CreateDiagnosticPackage(output,injected,reports,"private path",true);
    using (var zip=ZipFile.OpenRead(package))
        Check(zip.Entries.Select(e=>e.Name).OrderBy(n=>n).SequenceEqual(new[]{"environment.txt","privacy.txt","summary.json"}),"privacy package only aggregate diagnostic metadata");
    Check(CliRunner.Run(new[]{"compare","--source"})==3,"missing CLI argument rejected");
    Check(CliRunner.Run(new[]{"compare","--mystery"})==3,"unknown CLI flag rejected");
    Check(CliRunner.Run(new[]{"compare","--source",source,"--target",target,"--report",output,"--mode","bogus"})==3,"unknown scan mode rejected");
    Check(CliRunner.Run(new[]{"compare","--source",source,"--target",target,"--report",source,"--mode","deep"})==3,"CLI output overlap rejected");
    File.SetLastWriteTimeUtc(Path.Combine(target,"same.txt"),File.GetLastWriteTimeUtc(Path.Combine(source,"same.txt")));
    Check(CliRunner.Run(new[]{"compare","--source",source,"--target",target,"--report",output,"--mode","deep","--exit-code","--lang","en"})==0,"CLI identical fixture exit 0");

    var link = Path.Combine(source,"link");
    File.WriteAllText(Path.Combine(external,"outside.txt"),"never scan");
    try
    {
        Directory.CreateSymbolicLink(link,external);
        var linked=Scan(source,EndpointRole.Source,options);
        Check(!linked.IsComplete && linked.Diagnostics.Any(x=>x.Code=="REPARSE_POINT_SKIPPED"),"reparse point is reported incomplete");
        Check(!linked.Items.Any(x=>x.RelativePath.Contains("outside.txt",StringComparison.Ordinal)), "junction/symlink target never scanned");
    }
    catch (UnauthorizedAccessException) { skipped+=2; Console.WriteLine("SKIP: symbolic-link privilege unavailable (2 checks)"); }
    catch (IOException) when (!Directory.Exists(link)) { skipped+=2; Console.WriteLine("SKIP: symbolic-link privilege unavailable (2 checks)"); }
    finally { if (Directory.Exists(link)) Directory.Delete(link); }
    Console.WriteLine($"PASS {passed}; SKIP {skipped}");
    return 0;
}
finally
{
    // Only the uniquely created synthetic fixture directory; never user paths or a real SMB share.
    if (Directory.Exists(root)) Directory.Delete(root, true);
}
