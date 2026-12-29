using System.Windows;
using System.Windows.Controls;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private void RenderImageRoutes()
    {
        if (_report is null) return;
        var rows = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        rows.ColumnDefinitions.Add(new ColumnDefinition()); rows.ColumnDefinitions.Add(new ColumnDefinition());
        var sdr = new StackPanel(); var sdrIcon = DesignSystem.Icon("settings", Accent, 27); sdrIcon.HorizontalAlignment = HorizontalAlignment.Left; sdr.Children.Add(sdrIcon);
        var title = Text(UiLanguage.Text("HdrReshadeAndSdrFilters"), 18, Ink, FontWeights.SemiBold); title.Margin = new Thickness(0, 12, 0, 8); sdr.Children.Add(title);
        sdr.Children.Add(Text(SelectedIsRemix ? UiLanguage.Text("HdrSelectTheOriginalGame")
            : SelectedCapabilities.SupportsReShade ? UiLanguage.Text("HdrGeneralPresetsForSharpness")
            : UiLanguage.Text("HdrTheGeneralProfileRequires"), 12, Muted));
        var configure = FxButton(UiLanguage.Text("HdrConfigureReshade"), "GraphicsReShade", (_, _) => OpenGraphicsPage(2), !_busy && SelectedCapabilities.SupportsReShade && !SelectedIsRemix);
        SmallAction(configure, UiLanguage.Text("HdrConfigureReshade"), "settings"); sdr.Children.Add(configure);
        var sdrCard = AssetPanel(sdr, 20); sdrCard.Margin = new Thickness(0, 0, 7, 0); rows.Children.Add(sdrCard);
        var hdr = new StackPanel(); var hdrIcon = DesignSystem.Icon("sun", Accent, 27); hdrIcon.HorizontalAlignment = HorizontalAlignment.Left; hdr.Children.Add(hdrIcon);
        var hdrTitle = Text(UiLanguage.Text("HdrHdr"), 18, Ink, FontWeights.SemiBold); hdrTitle.Margin = new Thickness(0, 12, 0, 8); hdr.Children.Add(hdrTitle);
        hdr.Children.Add(Text(UiLanguage.Text("HdrReviewNativeHdrAuto"), 12, Muted));
        var open = FxButton(UiLanguage.Text("HdrCheckHdr"), "GraphicsHdr", (_, _) => OpenGraphicsPage(8), !_busy); SmallAction(open, UiLanguage.Text("HdrCheckHdr"), "sun"); hdr.Children.Add(open);
        var hdrCard = AssetPanel(hdr, 20); hdrCard.Margin = new Thickness(7, 0, 0, 0); Grid.SetColumn(hdrCard, 1); rows.Children.Add(hdrCard); _content.Children.Add(rows);
    }
    private void RenderHdrOptions()
    {
        Heading(UiLanguage.Text("HdrHdr"), UiLanguage.Text("HdrSdrPresetsAreSeparate"));
        RenderDisplaySelector();
        var display = SelectedDisplay();
        var state = display is null ? null : DisplayCatalog.AdvancedColor(display);
        var body = new StackPanel();
        body.Children.Add(DesignSystem.Chip(UiLanguage.Text("HdrWindowsDetectionReadOnly"), Accent));
        var title = Text(display?.Name ?? UiLanguage.Text("HdrNoDisplaySelected"), 22, Ink, FontWeights.SemiBold); title.Margin = new Thickness(0, 12, 0, 12); body.Children.Add(title);
        var status = Text(state is null ? UiLanguage.Text("HdrAdvancedColorStatusIs")
            : UiLanguage.Text("HdrAdvancedColor") + (state.Supported ? UiLanguage.Text("HdrSupported") : UiLanguage.Text("HdrUnreported")) + " · " + (state.Enabled ? UiLanguage.Text("HdrStatusOn") : UiLanguage.Text("HdrStatusOff"))
                + (state.BitsPerChannel > 0 ? $" · {state.BitsPerChannel} bit per canale" : ""), 13, Muted);
        System.Windows.Automation.AutomationProperties.SetAutomationId(status, "HdrDisplayStatus"); body.Children.Add(status);
        body.Children.Add(Text(UiLanguage.Text("HdrAdvancedColorStatusAlone"), 12, Muted));
        var windows = FxButton(UiLanguage.Text("HdrOpenWindowsHdrSettings"), "WindowsHdrSettings", (_, _) => OpenWindowsSettings("ms-settings:display-advancedcolor", UiLanguage.Text("HdrOpenSettingsSystemDisplay")), !_busy);
        SmallAction(windows, UiLanguage.Text("HdrOpenWindowsHdrSettings"), "sun"); body.Children.Add(windows); _content.Children.Add(AssetPanel(body, 20));
        Card(UiLanguage.Text("HdrNativeInGameHdr"), UiLanguage.Text("HdrIfTheGameSupports"));
        Card(UiLanguage.Text("HdrWindowsAutoHdr"), UiLanguage.Text("HdrAvailabilityDependsOnWindows"));
        Card(UiLanguage.Text("HdrReshadeAndSdrPresets"), UiLanguage.Text("HdrSharpnessSaturationAndContrast"));
        if (SelectedIsRemix) Card(UiLanguage.Text("HdrThisCopyUsesRtx"), UiLanguage.Text("HdrKeepTheModS"));
    }
}
