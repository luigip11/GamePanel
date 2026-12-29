using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private void OpenGraphicsPage(int page)
    {
        if (_busy) return;
        _page = page; Render(); _pageScroll.ScrollToTop();
    }

    private void RenderGraphicsSetup()
    {
        var body = new StackPanel();
        if (_report is null)
        {
            body.Children.Add(DesignSystem.Chip(UiLanguage.Text("GraphicsPerGameConfiguration"), Accent));
            var title = Text(UiLanguage.Text("GraphicsGraphicsForYourGame"), 25, Ink, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(title);
            body.Children.Add(Text(UiLanguage.Text("GraphicsImportAGameFrom"), 13, Muted));
            body.Children.Add(FxButton(UiLanguage.Text("GraphicsOpenLibrary"), "GraphicsOpenLibrary", (_, _) => OpenGraphicsPage(5), !_busy));
            _content.Children.Add(AssetPanel(body, 20)); return;
        }
        body.Children.Add(DesignSystem.Chip(SelectedIsRemix ? UiLanguage.Text("GraphicsRtxRemix") : UiLanguage.Text("GraphicsPerGameConfiguration"), Accent));
        var heading = Text(SelectedIsRemix ? UiLanguage.Text("GraphicsManageYourRemixProfile") : UiLanguage.Text("GraphicsConfigureAGameProfile"), 25, Ink, FontWeights.SemiBold);
        heading.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(heading);
        body.Children.Add(Text(SelectedIsRemix
            ? UiLanguage.Text("GraphicsRtxRemixIsAlready")
            : UiLanguage.Text("GraphicsAvailableToolsDependOn"), 13, Muted));
        var profileLabel = SelectedIsRemix ? UiLanguage.Text("GraphicsProfileAndDlss") : UiLanguage.Text("GraphicsCheckDlss");
        var profile = FxButton(profileLabel, "GraphicsOpenDlss", (_, _) => OpenGraphicsPage(1), !_busy);
        if (SelectedIsRemix) { profile.Background = Accent; profile.Foreground = BackgroundBrush; profile.BorderBrush = Accent; }
        SmallAction(profile, profileLabel, "settings", primary: SelectedIsRemix);
        var screen = FxButton(UiLanguage.Text("GraphicsDisplayAndResolution"), "GraphicsOpenScreen", (_, _) => OpenGraphicsPage(6), !_busy);
        SmallAction(screen, UiLanguage.Text("GraphicsDisplayAndResolution"), "screen");
        var actions = EqualActions(profile, screen); actions.Margin = new Thickness(0, 18, 0, 0);
        body.Children.Add(actions);
        _content.Children.Add(AssetPanel(body, 20));
        if (!SelectedIsRemix) RenderRemixPackage();
        RenderImageRoutes();
        if (SelectedIsRemix)
        {
            Details(UiLanguage.Text("GraphicsGraphicsSetupForThis"), UiLanguage.Text("GraphicsThisCopyUsesRtx"));
            return;
        }
        if (SelectedIsUnderground2)
        {
            var legacyBody = CaptureAssetContent(RenderRemixTrial);
            var legacy = new Expander { Header = UiLanguage.Text("GraphicsAdvancedOriginalModArchive"), Content = legacyBody, Foreground = Muted, Margin = new Thickness(0, 8, 0, 16) };
            System.Windows.Automation.AutomationProperties.SetAutomationId(legacy, "LegacyRemixTrial"); StyleAdvanced(legacy); _content.Children.Add(legacy);
        }
        else if (!SelectedIsUnderground1) Card(UiLanguage.Text("GraphicsToolsForThisGame"), UiLanguage.Text("GraphicsGamepanelShowsFeaturesCompatible"));
    }

    private void RenderGraphicsComponentSummary()
    {
        var lines = new List<string>();
        if (SelectedIsRemix) lines.Add(UiLanguage.Text("GraphicsRtxRemixDetectedOpen"));
        if (_fxState?.State?.Installed == true) lines.Add(UiLanguage.Text("GraphicsImageAndFiltersManaged"));
        if (_screenState?.State?.Installed == true) lines.Add(UiLanguage.Text("GraphicsDisplayManagedWidescreenFix"));
        if (_resolutionState is not null) lines.Add($"Risoluzione · {_resolutionState.Options.Width} × {_resolutionState.Options.Height} · profilo del gioco salvato nella pagina Schermo.");
        if (_resolutionPending) lines.Add(UiLanguage.Text("GraphicsResolutionResumeTheOperation"));
        if (_resolutionReadError is not null) lines.Add(UiLanguage.Text("GraphicsResolutionCheckTheStatus"));
        if (_directXState?.Installed == true) lines.Add(UiLanguage.Text("GraphicsTexturesManagedDirectxComponent"));
        Card(UiLanguage.Text("GraphicsProfilesAndComponents"), lines.Count > 0 ? string.Join("\n", lines)
            : _report is null ? UiLanguage.Text("GraphicsSelectAGameIn")
            : UiLanguage.Text("GraphicsThisFolderHasNo"));
    }
}
