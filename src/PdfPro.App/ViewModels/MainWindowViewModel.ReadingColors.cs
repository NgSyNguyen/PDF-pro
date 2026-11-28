using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using PdfPro.Core.Imaging;

namespace PdfPro.App.ViewModels;

/// <summary>"Đọc ban đêm": the pages shown dark, or as they are.</summary>
public sealed partial class MainWindowViewModel
{
    /// <summary>The pages are shown in other colours than the document's (night or ivory paper).</summary>
    public bool IsNightReading => _settings.Current.ReadingColors == ReadingColorMode.Night;

    /// <summary>
    /// "Đọc ban đêm": night colours on, or back to the document's colours (also from ivory paper, which Settings set). The
    /// viewers draw their pages again; nothing of the documents changes.
    /// </summary>
    [RelayCommand]
    private async Task NightReadingAsync()
    {
        var next = _settings.Current.ReadingColors == ReadingColorMode.Night ? ReadingColorMode.Normal : ReadingColorMode.Night;
        await _settings.UpdateAsync(s => s with { ReadingColors = next });
        _logger.LogInformation("Reading colours: {Mode}", next);
        OnPropertyChanged(nameof(IsNightReading));
    }
}
