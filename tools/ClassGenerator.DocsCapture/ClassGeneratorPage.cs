using System.Globalization;
using System.Text.RegularExpressions;
using ClassGenerator.Core.Generators;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Resources;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ClassGenerator.DocsCapture;

/// <summary>
/// Drives the tool in the DevToys window. The controls are found by the identifiers given in
/// ClassGeneratorGuiTool ("cg-…", rendered as is by DevToys), then by role or visible text.
/// </summary>
/// <param name="page">DevToys page.</param>
internal sealed class ClassGeneratorPage(IPage page)
{
    private ILocator Tool => page.Locator("main");

    private ILocator InputOptions
        => Tool.Locator(".expander-card[aria-expanded]").Filter(new() { HasText = Strings.InputOptions_Title });

    // Text inputs get a random suffix: "cg-output-f72cc97b1".
    private ILocator Output => Tool.Locator(".ui-text-input-wrapper[id^='cg-output']");

    /// <summary>
    /// Finds the tool with the DevToys search box and opens it.
    /// </summary>
    public async Task OpenAsync()
    {
        // DevToys draws on a transparent window: without a background, screenshots come out black.
        await page.AddStyleTagAsync(new() { Content = "html { background: #f3f3f3 !important; }" });

        await page.GetByRole(AriaRole.Searchbox).FillAsync(Strings.ShortDisplayTitle);
        await page.Locator(".auto-suggest-box-drop-down").GetByRole(AriaRole.Listitem)
            .Filter(new() { HasText = Strings.LongDisplayTitle })
            .First.ClickAsync();
        await Expect(Tool.GetByRole(AriaRole.Heading, new() { Name = Strings.LongDisplayTitle })).ToBeVisibleAsync();
        await Expect(Output.Locator(".monaco-editor").First).ToBeVisibleAsync();
    }

    /// <summary>
    /// Plays a use case and saves its screenshot.
    /// </summary>
    /// <param name="scenario">Use case.</param>
    /// <param name="path">PNG file to write.</param>
    public async Task CaptureAsync(Scenario scenario, string path)
    {
        await SetInputOptionsExpandedAsync(true);
        await SelectAsync("cg-delimiter", DelimiterName(scenario.Delimiter));
        await Tool.Locator("#cg-root input[type=text]").FillAsync(scenario.RootClassName);
        await SetInputOptionsExpandedAsync(scenario.ShowInputOptions);

        string language = CodeGeneratorFactory.Create(scenario.Language).DisplayName;
        await SelectAsync("cg-language", language);
        await SetParserAsync(scenario.IncludeParser);
        await PasteInputAsync(scenario.Input);

        if (scenario.ExpectedCode is null)
        {
            await Expect(Tool.GetByText(Strings.Error_Title)).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Output).ToContainTextAsync(TitlePattern(language));
            await Expect(Output.Locator(".view-lines")).ToContainTextAsync(scenario.ExpectedCode);

            // Monaco first shows plain text ("mtk1"): the other token classes come with the syntax highlighting.
            await Expect(Output.Locator(".view-lines span[class*='mtk']:not(.mtk1)").First).ToBeVisibleAsync();
        }

        await page.EvaluateAsync("() => document.activeElement?.blur()");
        if (scenario.ShowLanguages)
            await OpenListAsync("cg-language");

        await WaitForStableRenderingAsync();

        // Only the tool: the side bar would show the other extensions and the recent tools of the author.
        await Tool.ScreenshotAsync(new() { Path = path });

        if (scenario.ShowLanguages)
            await SelectOpenItemAsync(language);
    }

    private static string DelimiterName(CsvDelimiter delimiter) => delimiter switch
    {
        CsvDelimiter.Comma => Strings.Delimiter_Comma,
        CsvDelimiter.Semicolon => Strings.Delimiter_Semicolon,
        CsvDelimiter.Tab => Strings.Delimiter_Tab,
        CsvDelimiter.Pipe => Strings.Delimiter_Pipe,
        _ => Strings.Delimiter_Auto,
    };

    /// <summary>
    /// Matches the output title, e.g. "Generated code — C#, 2 class(es) from JSON", for any number of classes.
    /// </summary>
    private static Regex TitlePattern(string language)
    {
        string title = string.Format(CultureInfo.InvariantCulture, Strings.Output_TitleWithDetails, language, "\u0001", "\u0002");
        return new Regex(Regex.Escape(title).Replace("\u0001", @"\d+").Replace("\u0002", @"\w+"));
    }

    private async Task SetInputOptionsExpandedAsync(bool expanded)
    {
        // DevToys writes "True" / "False", hence the case-insensitive comparison.
        string? current = await InputOptions.GetAttributeAsync("aria-expanded");
        if (string.Equals(current, "true", StringComparison.OrdinalIgnoreCase) != expanded)
            await InputOptions.ClickAsync();

        ILocator option = Tool.Locator("#cg-root");
        if (expanded)
            await Expect(option).ToBeInViewportAsync();
        else
            await Expect(option).Not.ToBeInViewportAsync();
    }

    private async Task SetParserAsync(bool enabled)
    {
        ILocator toggle = Tool.Locator("#cg-parser").GetByRole(AriaRole.Checkbox);
        if (await toggle.IsCheckedAsync() != enabled)
            await toggle.ClickAsync();
        await Expect(toggle).ToBeCheckedAsync(new() { Checked = enabled });
    }

    private async Task SelectAsync(string settingId, string item)
    {
        ILocator button = Tool.Locator($"#{settingId}").GetByRole(AriaRole.Button);
        if ((await button.InnerTextAsync()).Trim() == item)
            return;

        await OpenListAsync(settingId);
        await SelectOpenItemAsync(item);
        await Expect(button).ToContainTextAsync(item);
    }

    private async Task OpenListAsync(string settingId)
    {
        await Tool.Locator($"#{settingId}").GetByRole(AriaRole.Button).ClickAsync();
        await Expect(page.Locator(".popover-open")).ToBeVisibleAsync();
    }

    private async Task SelectOpenItemAsync(string item)
    {
        await page.Locator(".popover-open").GetByText(item, new() { Exact = true }).ClickAsync();
        await Expect(page.Locator(".popover-open")).ToHaveCountAsync(0);
    }

    /// <summary>
    /// Replaces the source document with a synthetic paste event. Typing would trigger the auto-indentation and
    /// the auto-closing brackets of the editor, and a real paste would overwrite the clipboard of the user.
    /// </summary>
    private async Task PasteInputAsync(string text)
    {
        ILocator editor = Tool.Locator(".ui-text-input-wrapper[id^='cg-input']");
        ILocator textArea = editor.GetByRole(AriaRole.Textbox);
        string firstLine = text.ReplaceLineEndings("\n").Split('\n')[0].Trim();
        for (int attempt = 1; ; attempt++)
        {
            await textArea.FocusAsync();
            await page.Keyboard.PressAsync("Control+A");
            await textArea.EvaluateAsync(
                """
                (element, text) => {
                    const clipboardData = new DataTransfer();
                    clipboardData.setData('text/plain', text);
                    element.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }));
                }
                """,
                text.ReplaceLineEndings("\n"));
            await page.Keyboard.PressAsync("Control+Home");

            // The editor sometimes ignores the event while DevToys is still updating it.
            try
            {
                await Expect(editor.Locator(".view-lines")).ToContainTextAsync(firstLine, new() { Timeout = 2000 });
                return;
            }
            catch (PlaywrightException) when (attempt < 3)
            {
            }
        }
    }

    /// <summary>
    /// Waits for the fonts and the transitions, then for the last repaint, which has no observable end.
    /// </summary>
    private async Task WaitForStableRenderingAsync()
    {
        await page.Mouse.MoveAsync(0, 0);
        await page.EvaluateAsync(
            """
            async () => {
                await document.fonts.ready;
                const finite = document.getAnimations().filter(a => a.effect?.getComputedTiming().endTime !== Infinity);
                await Promise.allSettled(finite.map(a => a.finished));
            }
            """);
        await page.WaitForTimeoutAsync(500);
    }
}
