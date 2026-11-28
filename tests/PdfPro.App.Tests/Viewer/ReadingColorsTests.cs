using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfPro.App.Services.Rendering;
using PdfPro.App.Tests.TestSupport;
using PdfPro.App.ViewModels.Viewer;
using PdfPro.Core.Geometry;
using PdfPro.Core.Imaging;
using PdfPro.Infrastructure.Settings;
using PdfPro.Pdfium;

namespace PdfPro.App.Tests.Viewer;

/// <summary>"Đọc ban đêm": pages drawn in the reading colours on screen, never when printing, and drawn again when they change.</summary>
public sealed class ReadingColorsTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AtNight_ThePaperIsDrawnDark_ButNeverWhenPrinting()
    {
        var settings = new FakeSettingsService(AppSettings.Default with { ReadingColors = ReadingColorMode.Night });
        var renderer = new PageImageRenderer(settings);
        await using var document = await new PdfDocumentLoader(TestOperations.PdfiumGate).LoadAsync(Samples.Basic, null, Token);

        var night = await renderer.RenderAsync(document, 0, new PageRenderOptions { Scale = 0.25, Flags = PdfRenderFlags.Annotations }, PdfiumPriority.Normal, Token);
        var printed = await renderer.RenderAsync(document, 0, new PageRenderOptions { Scale = 0.25, Flags = PdfRenderFlags.Printing }, PdfiumPriority.Normal, Token);
        await settings.UpdateAsync(s => s with { ReadingColors = ReadingColorMode.Sepia }, Token);
        var ivory = await renderer.RenderAsync(document, 0, new PageRenderOptions { Scale = 0.25, Flags = PdfRenderFlags.Annotations }, PdfiumPriority.Normal, Token);

        Corner(night.Image).ShouldBe((ReadingColors.NightPaper, ReadingColors.NightPaper, ReadingColors.NightPaper), "the white margin, dark");
        Corner(printed.Image).ShouldBe(((byte)255, (byte)255, (byte)255), "paper stays white on the printer");
        Corner(ivory.Image).ShouldBe(((byte)0xF4, (byte)0xEC, (byte)0xD8));
    }

    [Fact]
    public async Task ChangingTheReadingColours_DropsTheImagesKept_AndTheViewerDrawsItsPagesAgain()
    {
        var settings = new FakeSettingsService(AppSettings.Default);
        using var cache = new RenderCache(settings);
        var renderer = new FakePageImageRenderer { AutoComplete = true };
        using var viewer = new DocumentViewerViewModel(VirtualDocuments.Of(FakePdfDocument.WithPages(3)), renderer, cache, new ImmediateUiDispatcher(), new ManualDebouncerFactory(), NullLogger<DocumentViewerViewModel>.Instance);
        viewer.ViewportSize = new ViewSize(1000, 700);
        var first = viewer.Pages[0].Image.ShouldNotBeNull();
        var renders = renderer.Calls.Count;
        var changed = 0;
        cache.ReadingColorsChanged += (_, _) => changed++;

        await settings.UpdateAsync(s => s with { RenderCacheMegabytes = 300 }, Token);
        changed.ShouldBe(0, "other settings keep the images");
        await settings.UpdateAsync(s => s with { ReadingColors = ReadingColorMode.Night }, Token);

        changed.ShouldBe(1);
        renderer.Calls.Count.ShouldBeGreaterThan(renders, "the pages in view are drawn again");
        viewer.Pages[0].Image.ShouldNotBeNull().ShouldNotBeSameAs(first);
    }

    [Fact]
    public async Task Thumbnails_KeepTheDocumentsColours_TheyAreKeptOnDiskAndStandInForPages()
    {
        using var temp = new TempDirectory();
        var settings = new FakeSettingsService(AppSettings.Default with { ReadingColors = ReadingColorMode.Night });
        using var cache = new RenderCache(settings);
        var disk = new PdfPro.Infrastructure.Caching.ThumbnailDiskCache(new PdfPro.Infrastructure.AppPaths(temp.Combine("data"), temp.Combine("tools")), NullLogger<PdfPro.Infrastructure.Caching.ThumbnailDiskCache>.Instance);
        var provider = ThumbnailProvider.InDocumentColours(cache, disk, NullLogger<ThumbnailProvider>.Instance);
        await using var document = await new PdfDocumentLoader(TestOperations.PdfiumGate).LoadAsync(Samples.Basic, null, Token);

        var thumbnail = await provider.GetAsync(new ThumbnailRequest(VirtualDocuments.Of(document).Pages[0], Samples.Basic, 1), Token);

        Corner(thumbnail).ShouldBe(((byte)255, (byte)255, (byte)255), "white paper, though the pages are shown at night");
    }

    private static (byte R, byte G, byte B) Corner(System.Windows.Media.ImageSource image)
    {
        var bitmap = (BitmapSource)image;
        var pixel = new byte[4];
        bitmap.CopyPixels(new System.Windows.Int32Rect(1, 1, 1, 1), pixel, 4, 0);
        return (pixel[2], pixel[1], pixel[0]);
    }
}
