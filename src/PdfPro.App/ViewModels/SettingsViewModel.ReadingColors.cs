using CommunityToolkit.Mvvm.ComponentModel;
using PdfPro.App.Resources;
using PdfPro.Core.Imaging;
using PdfPro.Infrastructure.Settings;

namespace PdfPro.App.ViewModels;

/// <summary>"Màu trang khi đọc": the document's colours, night or ivory paper (on screen only).</summary>
public sealed partial class SettingsViewModel
{
    public IReadOnlyList<SettingOption<ReadingColorMode>> ReadingColorOptions { get; } =
    [
        new(ReadingColorMode.Normal, Strings.Settings_ReadingColors_Normal),
        new(ReadingColorMode.Night, Strings.Settings_ReadingColors_Night),
        new(ReadingColorMode.Sepia, Strings.Settings_ReadingColors_Sepia),
    ];

    [ObservableProperty]
    public partial ReadingColorMode SelectedReadingColors { get; set; }

    private void InitializeReadingColors(AppSettings current) => SelectedReadingColors = current.ReadingColors;

    partial void OnSelectedReadingColorsChanged(ReadingColorMode value)
    {
        if (_isInitialized && value != _settings.Current.ReadingColors)
        {
            PendingSave = SaveAsync(s => s with { ReadingColors = value });
        }
    }
}
