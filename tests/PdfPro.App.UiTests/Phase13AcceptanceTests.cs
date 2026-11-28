using PdfPro.App.UiTests.TestSupport;
using static PdfPro.App.UiTests.TestSupport.UiTestEnvironment;

namespace PdfPro.App.UiTests;

/// <summary>
/// Phase 13 acceptance scenarios on the real application (SPEC P13: shortcut sheet, About, quick-start guide). Run by
/// hand like <see cref="AcceptanceTests"/>.
/// </summary>
public sealed class Phase13AcceptanceTests : IDisposable
{
    private const int VkF1 = 0x70;
    private const int VkF5 = 0x74;
    private const int VkRight = 0x27;
    private const int VkEscape = 0x1B;

    private readonly UiTestFolder _folder = new();

    public void Dispose()
    {
        var problems = _folder.LogProblems();
        _folder.Dispose();
        problems.ShouldBeEmpty("the application logged errors");
    }

    /// <summary>
    /// "Gộp bằng PDF_Pro" as Explorer runs it, once per selected file ("PdfPro.exe --merge file"): the first launch is the
    /// window, the second hands its file over and exits, and one merge dialog lists both, in natural order of name.
    /// </summary>
    [Fact]
    public void MergeFromExplorer_GathersTheFilesOfEachLaunch_IntoOneMergeDialog()
    {
        RequireEnabled();
        var second = _folder.Copy("basic-vi.pdf", "trang 2.pdf");
        var tenth = _folder.Copy("basic-vi.pdf", "trang 10.pdf");
        using var app = AppUnderTest.Start(_folder, "--merge", tenth);

        var start = new System.Diagnostics.ProcessStartInfo(Exe) { UseShellExecute = false, ArgumentList = { "--merge", second } };
        start.Environment["PDFPRO_DATA_DIR"] = _folder.DataDirectory;
        using (var other = System.Diagnostics.Process.Start(start)!)
        {
            other.WaitForExit(30_000).ShouldBeTrue("the second launch hands its file over and exits");
            other.ExitCode.ShouldBe(0);
        }

        var dialog = app.WaitForWindow(Text("Merge_Title"), TimeSpan.FromSeconds(30));
        AppUnderTest.WaitUntil(() => app.Name("MergeSummary", dialog).StartsWith(Format("Merge_Summary", 2, 12), StringComparison.Ordinal), TimeSpan.FromSeconds(30), "both files to be listed");
        app.Text("MergeOutput", dialog).ShouldStartWith(Path.GetDirectoryName(second)!, customMessage: "the result is proposed next to the files");
        app.DocumentTabs().ShouldNotContain(t => t.StartsWith("trang", StringComparison.Ordinal), "the files are merged, not opened");
        app.Invoke("MergeCancel", dialog);
    }

    /// <summary>
    /// F5 shows the document on the whole screen from the page being read; → turns the page, Esc ends, and the viewer
    /// shows the page the presentation ended on. With PDFPRO_SCREENSHOTS, the screen is kept in the test's output.
    /// </summary>
    [Fact]
    public void F5_PresentsTheDocument_PageByPage()
    {
        RequireEnabled();
        var path = _folder.Copy("vanban-vi.pdf");
        using var app = AppUnderTest.Start(_folder, path);
        app.WaitForTab("vanban-vi.pdf", TimeSpan.FromSeconds(30));

        app.PressKey(VkF5);
        var show = app.WaitForWindow(Text("Present_Title"));
        AppUnderTest.WaitUntil(() => app.Name("PresentationPage", show) == "1 / 14", TimeSpan.FromSeconds(10), "the first page");
        app.PressKey(VkRight, show);
        AppUnderTest.WaitUntil(() => app.Name("PresentationPage", show) == "2 / 14", TimeSpan.FromSeconds(10), "the second page");
        if (Environment.GetEnvironmentVariable("PDFPRO_SCREENSHOTS") == "1")
        {
            System.Threading.Thread.Sleep(2500);
            AppUnderTest.SaveScreenshot(show, Path.Combine(RepositoryRoot, "docs", "screenshots", "presentation.png"));
        }

        app.PressKey(VkEscape, show);
        AppUnderTest.WaitUntil(() => !app.HasWindow(Text("Present_Title")), TimeSpan.FromSeconds(10), "the presentation to end");
        app.Text("PageNumberBox").ShouldStartWith("2", customMessage: "the viewer is on the page the presentation ended on");
    }

    /// <summary>"Đọc ban đêm": the ribbon turns the white page dark on the real app, and back.</summary>
    [Fact]
    public void NightReading_DrawsThePageDark_AndBackAgain()
    {
        RequireEnabled();
        var path = _folder.Copy("basic-vi.pdf");
        using var app = AppUnderTest.Start(_folder, path);
        app.WaitForTab("basic-vi.pdf", TimeSpan.FromSeconds(30));
        System.Threading.Thread.Sleep(1500);
        var white = WhiteShare(app);

        app.Ribbon("file", "file.nightReading");
        System.Threading.Thread.Sleep(2000);
        var night = WhiteShare(app);
        app.Ribbon("file", "file.nightReading");
        System.Threading.Thread.Sleep(2000);
        var back = WhiteShare(app);

        TestContext.Current.TestOutputHelper?.WriteLine($"white share of the middle of the window: {white:P0} → {night:P0} → {back:P0}");
        white.ShouldBeGreaterThan(0.5, "a white page fills the middle");
        night.ShouldBeLessThan(0.1, "the page is dark");
        back.ShouldBeGreaterThan(0.5, "and white again");
    }

    /// <summary>
    /// Opened at night, the page is dark but its thumbnail keeps the document's white paper (thumbnails are kept on disk and
    /// stand in for pages being drawn: drawn dark, they stayed dark after night reading was turned off).
    /// </summary>
    [Fact]
    public void AtNight_TheThumbnailsKeepTheDocumentsColours()
    {
        RequireEnabled();
        Directory.CreateDirectory(_folder.DataDirectory);
        File.WriteAllText(Path.Combine(_folder.DataDirectory, "settings.json"), """{ "schemaVersion": 1, "readingColors": "night" }""");
        var path = _folder.Copy("basic-vi.pdf");
        using var app = AppUnderTest.Start(_folder, path);
        app.WaitForTab("basic-vi.pdf", TimeSpan.FromSeconds(30));
        System.Threading.Thread.Sleep(2500);

        var page = WhiteShare(app, 45, 45);
        var thumbnails = WhiteShare(app, 6, 30, wide: 8);

        TestContext.Current.TestOutputHelper?.WriteLine($"white share: page {page:P0}, thumbnails {thumbnails:P0}");
        page.ShouldBeLessThan(0.1, "the page is drawn dark");
        thumbnails.ShouldBeGreaterThan(0.3, "the thumbnail's paper stays white");
    }

    /// <summary>The share of near-white pixels in the middle of the window (where the page is), from a PrintWindow capture.</summary>
    private static double WhiteShare(AppUnderTest app, int left = 45, int top = 45, int wide = 10)
    {
        var file = Path.Combine(Path.GetTempPath(), $"pdfpro-night-{Guid.NewGuid():N}.png");
        try
        {
            AppUnderTest.SaveScreenshot(app.Main, file);
            using var stream = File.OpenRead(file);
            var frame = new System.Windows.Media.Imaging.PngBitmapDecoder(stream, System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
            var bitmap = new System.Windows.Media.Imaging.FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            var (x, y) = (bitmap.PixelWidth * left / 100, bitmap.PixelHeight * top / 100);
            var (width, height) = (bitmap.PixelWidth * wide / 100, bitmap.PixelHeight / 10);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(new System.Windows.Int32Rect(x, y, width, height), pixels, width * 4, 0);
            var white = 0;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i] > 235 && pixels[i + 1] > 235 && pixels[i + 2] > 235)
                {
                    white++;
                }
            }

            return white / (double)(width * height);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>"Đo": the ribbon shows the tool's bar on the real app; its tools and unit change; "Xong" puts it away.</summary>
    [Fact]
    public void TheMeasuringTool_ShowsItsBar_AndGoesAwayWhenDone()
    {
        RequireEnabled();
        var path = _folder.Copy("basic-vi.pdf");
        using var app = AppUnderTest.Start(_folder, path);
        app.WaitForTab("basic-vi.pdf", TimeSpan.FromSeconds(30));

        app.Ribbon("annotate", "annotate.measure");
        app.Find("MeasureDone").ShouldNotBeNull("the bar shows (a Border has no automation peer: its button is looked for)");
        app.Select("MeasureTool_Area");
        app.Find("MeasureTool_Area").Patterns.SelectionItem.Pattern.IsSelected.Value.ShouldBeTrue();
        app.IsEnabled("MeasureSave").ShouldBeFalse("nothing measured yet");
        if (Environment.GetEnvironmentVariable("PDFPRO_SCREENSHOTS") == "1")
        {
            System.Threading.Thread.Sleep(1500);
            AppUnderTest.SaveScreenshot(app.Main, Path.Combine(Path.GetTempPath(), "pdfpro-measure-bar.png"));
        }

        app.Invoke("MeasureDone");
        AppUnderTest.WaitUntil(() => app.TryFind("MeasureDone") is null, TimeSpan.FromSeconds(10), "the bar to go");
    }

    /// <summary>F1 shows every shortcut; "Giới thiệu" shows the version and the licenses shipped next to the app.</summary>
    [Fact]
    public void F1_ShowsTheShortcuts_AndAboutShowsTheVersionAndTheLicenses()
    {
        RequireEnabled();
        using var app = AppUnderTest.Start(_folder);

        app.PressKey(VkF1);
        var sheet = app.WaitForWindow(Text("Shortcuts_Title"));
        app.Find("ShortcutsList", sheet).ShouldNotBeNull();
        app.Invoke("ShortcutsClose", sheet);

        app.Ribbon("file", "help.about");
        var about = app.WaitForWindow(Text("About_Title"));
        app.Name("AboutVersion", about).ShouldNotBeNullOrWhiteSpace();
        app.Text("AboutNotices", about).ShouldContain("PDFsharp");
        about.Close();
    }

    /// <summary>The start page shows the four-step guide until it is put away; the ribbon brings it back.</summary>
    [Fact]
    public void TheQuickStartGuide_CanBePutAway_AndBroughtBack()
    {
        RequireEnabled();
        using var app = AppUnderTest.Start(_folder);
        app.Find("QuickStartGuide").ShouldNotBeNull();

        app.Invoke("HideGuide");
        AppUnderTest.WaitUntil(() => app.TryFind("QuickStartGuide") is null || app.Find("QuickStartGuide").IsOffscreen, TimeSpan.FromSeconds(10), "the guide to go");

        app.Ribbon("file", "help.guide");
        AppUnderTest.WaitUntil(() => app.TryFind("QuickStartGuide") is { IsOffscreen: false }, TimeSpan.FromSeconds(10), "the guide to come back");
    }
}
