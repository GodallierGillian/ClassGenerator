using System.Globalization;
using ClassGenerator.DocsCapture;
using Microsoft.Playwright;

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: ClassGenerator.DocsCapture <CDP address> <output folder> <culture>");
    return 1;
}

(string address, string outputFolder, string culture) = (args[0], args[1], args[2]);
CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
Directory.CreateDirectory(outputFolder);

using IPlaywright playwright = await Playwright.CreateAsync();
await using IBrowser browser = await playwright.Chromium.ConnectOverCDPAsync(address);
IPage page = browser.Contexts[0].Pages[0];
page.SetDefaultTimeout(15_000);
Assertions.SetDefaultExpectTimeout(15_000);

// The window must be maximized: a narrow one switches DevToys to its compact layout.
await page.WaitForFunctionAsync("() => innerWidth >= screen.availWidth * 0.95");

try
{
    var tool = new ClassGeneratorPage(page);
    await tool.OpenAsync();

    foreach (Scenario scenario in Scenario.All)
    {
        await tool.CaptureAsync(scenario, Path.Combine(outputFolder, scenario.FileName));
        Console.WriteLine($"  {scenario.FileName}");
    }
}
catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
{
    string failure = Path.Combine(Path.GetTempPath(), "class-generator-docs-failure.png");
    await page.ScreenshotAsync(new() { Path = failure });
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine($"DevToys at the time of the error: {failure}");
    return 1;
}

return 0;
