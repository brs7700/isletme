using System.Diagnostics;
using System.Reflection;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class BundledScraperRuntimeTests
{
    [Fact]
    public void Packaged_driver_launches_packaged_chromium()
    {
        if (Environment.GetEnvironmentVariable("RUN_BUNDLED_BROWSER_SMOKE") != "1") return;
        Assert.True(OperatingSystem.IsWindows());
        var method = typeof(GoogleMapsScraperImportService).GetMethod("ResolveRuntimeDirectory",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        var runtime = (string)method.Invoke(null, null)!;
        var driver = Path.Combine(runtime, "driver");
        var start = new ProcessStartInfo(Path.Combine(driver, "node.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.Environment["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(runtime, "browsers");
        start.Environment["PLAYWRIGHT_DRIVER_PACKAGE"] = Path.Combine(driver, "package");
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add("const {chromium}=require(process.env.PLAYWRIGHT_DRIVER_PACKAGE); (async()=>{const b=await chromium.launch({headless:true}); const p=await b.newPage(); await p.goto('data:text/html,<title>ready</title>'); if(await p.title()!=='ready') throw Error('page failed'); await b.close()})().catch(e=>{console.error(e);process.exit(1)})");
        using var process = Process.Start(start)!;
        if (!process.WaitForExit(60000)) { process.Kill(entireProcessTree: true); throw new TimeoutException("Paketlenmiş Chromium açılış zaman aşımı."); }
        var stderr = process.StandardError.ReadToEnd();
        Assert.True(process.ExitCode == 0, stderr);
    }
}
