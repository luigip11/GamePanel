using System.IO;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly RemixManagedService _remixManaged = new();
    private RemixManagedStatus? _remixManagedStatus;
    private RemixManagedPlan? _remixManagedPlan;
    private RemixDlssSettings _dlssSettings = new();
    private RemixDlssSettings _dlssEdits = new();
    private string _remixManagedMessage = UiLanguage.Text("DlssSelectAGameTo");
    private string? _graphicsAdapters;
    private bool SelectedIsUnderground2 => SelectedCapabilities.IsUnderground2;
    private bool SelectedIsUnderground1 => SelectedCapabilities.IsUnderground1;
    private bool SelectedIsRemix => SelectedCapabilities.HasRemixRenderer;
    private bool HasDlssHardware => (_graphicsAdapters ??= Hardware.DisplayDevices()).Contains("RTX", StringComparison.OrdinalIgnoreCase);
    private bool HasFrameHardware => HasMultiFrameHardware || (_graphicsAdapters ??= Hardware.DisplayDevices()).Contains("RTX 40", StringComparison.OrdinalIgnoreCase);
    private bool HasMultiFrameHardware => (_graphicsAdapters ??= Hardware.DisplayDevices()).Contains("RTX 50", StringComparison.OrdinalIgnoreCase);
    private bool MatchesRecommendedMachine
    {
        get
        {
            var gpu = _graphicsAdapters ??= Hardware.DisplayDevices(); var display = SelectedDisplay();
            return gpu.Contains("RTX 5080", StringComparison.OrdinalIgnoreCase) && gpu.Contains("Laptop", StringComparison.OrdinalIgnoreCase)
                && display?.TargetWidth == 3440 && display.TargetHeight == 1440;
        }
    }
    private void ResetRemixManaged()
    { _remixManagedStatus = null; _remixManagedPlan = null; _dlssSettings = new(); _dlssEdits = new(); _remixManagedMessage = UiLanguage.Text("DlssSelectAGameTo"); }
    private async Task RefreshRemixManagedAsync(string executable)
    {
        var status = await Task.Run(() => _remixManaged.Status(executable));
        if (_closing) return;
        _remixManagedStatus = status; _dlssSettings = status.Settings; _dlssEdits = new(); _remixManagedMessage = status.Message;
    }
    private void RenderDlss()
    {
        Heading(UiLanguage.Text("DlssDlssAndGameProfile"), UiLanguage.Text("DlssAvailableFeaturesDependOn"));
        var status = _remixManagedStatus;
        var displayMessage = _report is not null && status?.Supported != true && !SelectedIsRemix
            ? UiLanguage.Text("DlssDlssAnalysisIsAvailable") : _remixManagedMessage;
        var message = Text(displayMessage, 13, Muted);
        System.Windows.Automation.AutomationProperties.SetAutomationId(message, "DlssStatus");
        _content.Children.Add(AssetPanel(message, 14));
        if (SelectedIsRemix && _report?.Sha256.Equals(RemixExecutableCatalog.NoCdSha256, StringComparison.OrdinalIgnoreCase) == true)
            Card(UiLanguage.Text("DlssNoCdExecutableIdentified"), UiLanguage.Text("DlssGamepanelCanManageIts"));
        if (_report is null) { Card(UiLanguage.Text("DlssChooseAGame"), UiLanguage.Text("DlssOpenTheLibraryAnd")); return; }
        RenderDlssHardware();
        if (status?.Supported != true)
        {
            Card(UiLanguage.Text("DlssAvailabilityForThisGame"), SelectedIsRemix
                ? UiLanguage.Text("DlssTheRemixRendererIs")
                : UiLanguage.Text("DlssDlssAnalysisIsAvailable14"));
            var components = _report.Components.Where(c => c.Kind.StartsWith("DLSS", StringComparison.Ordinal)).ToArray();
            Card(UiLanguage.Text("DlssDetectedComponents"), components.Length == 0
                ? UiLanguage.Text("DlssNoDlssLibraryWas")
                : string.Join("\n", components.Select(c => $"{c.Kind} · {c.Version}\n{c.RelativePath}")));
            Details(UiLanguage.Text("DlssWhatTheAnalysisShows"), UiLanguage.Text("DlssThePresenceOfA"));
            return;
        }
        if (status.Pending)
        {
            Card(UiLanguage.Text("DlssOperationNeedsRecovery"), UiLanguage.Text("DlssTheConfigurationWasPartially"));
            _content.Children.Add(FxButton(UiLanguage.Text("DlssResumeConfiguration"), "ResumeRemixProfile", async (_, _) => await RecoverRemixManagedAsync(false), !_busy));
            _content.Children.Add(FxButton(UiLanguage.Text("DlssCancelAndRestore"), "RollbackRemixProfile", async (_, _) => await RecoverRemixManagedAsync(true), !_busy));
            return;
        }
        if (status.LocalInstallation)
        {
            Card(UiLanguage.Text("DlssUndergroundBasicConfiguration"), UiLanguage.Text("DlssManageTheInstalledMod"));
            if (!HasDlssHardware) Card(UiLanguage.Text("DlssCheckDlssHardware"), UiLanguage.Text("DlssNoRtxCardWas"));
        }
        if (!status.Adopted)
        {
            Card(UiLanguage.Text("DlssTheExistingCopyIs"), status.LocalInstallation ? UiLanguage.Text("DlssRegisterThisFolderS")
                : UiLanguage.Text("DlssRegisterThisCopyTo"));
            _content.Children.Add(FxButton(UiLanguage.Text("DlssPreviewRegistration"), "AdoptRemixProfile", async (_, _) => await PrepareRemixManagedAsync("Adopt"), !_busy));
        }
        else
        {
            var profile = new StackPanel(); profile.Children.Add(DesignSystem.Chip(UiLanguage.Text("DlssManagedConfiguration"), Accent));
            profile.Children.Add(Text(UiLanguage.Text("DlssSavedConfiguration"), 22, Ink, FontWeights.SemiBold));
            profile.Children.Add(Text(UiLanguage.Text("DlssSaveSettingsChangedIn"), 13, Muted));
            var capture = FxButton(UiLanguage.Text("DlssSaveCurrentConfiguration"), "CaptureRemixProfile", async (_, _) => await PrepareRemixManagedAsync("Capture"), !_busy);
            var restore = FxButton(UiLanguage.Text("DlssRestoreSavedConfiguration"), "RestoreRemixProfile", async (_, _) => await PrepareRemixManagedAsync("Restore"), !_busy && !status.Changed);
            SmallAction(capture, UiLanguage.Text("DlssSaveCurrentConfiguration"), "save"); SmallAction(restore, UiLanguage.Text("DlssRestoreSavedConfiguration"), "refresh");
            profile.Children.Add(EqualActions(capture, restore));
            SpaceDlssPanel(profile);
            _content.Children.Add(AssetPanel(profile, 20));
            if (status.Changed) Card(UiLanguage.Text("DlssChangesToRegister"), UiLanguage.Text("DlssSaveTheCurrentConfiguration"));
            if (!status.LocalInstallation)
            {
                var recommended = new StackPanel(); recommended.Children.Add(Text(RemixRecommendedProfile.Name, 17, Ink, FontWeights.SemiBold));
                recommended.Children.Add(Text(UiLanguage.Text("DlssProfileBasedOnLocal"), 12, Muted));
                recommended.Children.Add(FxButton(UiLanguage.Text("DlssPreviewRecommendedProfile"), "RecommendedRemixProfile", async (_, _) => await PrepareRemixManagedAsync("Recommended"), !_busy && !status.Changed && MatchesRecommendedMachine));
                if (!MatchesRecommendedMachine) recommended.Children.Add(Text(UiLanguage.Text("DlssThisProfileRequiresAn"), 12, Muted));
                SpaceDlssPanel(recommended);
                _content.Children.Add(AssetPanel(recommended, 18));
            }
            var controls = new StackPanel();
            controls.Children.Add(Text(UiLanguage.Text("DlssDlssSettings"), 20, Ink, FontWeights.SemiBold));
            controls.Children.Add(Text(UiLanguage.Text("DlssValuesComeFromLocal"), 12, Muted));
            var settingsGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-6, 16, -6, 14) };
            controls.Children.Add(settingsGrid);
            settingsGrid.Children.Add(DlssChoice("Super Resolution", "DlssQuality", _dlssSettings.DlssMode,
                [(null, UiLanguage.Text("DlssKeepUnchanged")), (4, "Auto"), (3, UiLanguage.Text("DlssQuality")), (2, UiLanguage.Text("DlssBalanced")), (1, "Performance"), (0, "Ultra Performance"), (5, "DLAA")], value => _dlssSettings = _dlssSettings with { DlssMode = value, Upscaler = value is null ? null : 1 }));
            settingsGrid.Children.Add(DlssChoice("Ray Reconstruction", "DlssRayReconstruction", _dlssSettings.RayReconstruction is bool rr ? rr ? 1 : 0 : null,
                [(null, UiLanguage.Text("DlssKeepUnchanged")), (1, UiLanguage.Text("DlssOn")), (0, UiLanguage.Text("DlssOff"))], value => _dlssSettings = _dlssSettings with { RayReconstruction = value is null ? null : value == 1 }));
            settingsGrid.Children.Add(DlssChoice(UiLanguage.Text("DlssReconstructionModel"), "DlssReconstructionModel", _dlssSettings.Transformer is bool transformer ? transformer ? 1 : 0 : null,
                [(null, UiLanguage.Text("DlssKeepUnchanged")), (1, "Transformer"), (0, "CNN")], value => _dlssSettings = _dlssSettings with { Transformer = value is null ? null : value == 1 }));
            if (status.LocalInstallation)
            {
                settingsGrid.Children[0].IsEnabled = HasDlssHardware && status.HasSuperResolution;
                settingsGrid.Children[1].IsEnabled = HasDlssHardware && status.HasRayReconstruction;
                settingsGrid.Children[2].IsEnabled = HasDlssHardware && status.HasRayReconstruction && status.HasTransformer;
                controls.Children.Add(Text(UiLanguage.Text("DlssControlsRequireTheRelevant"), 12, Muted));
            }
            var frameChoices = status.LocalInstallation
                ? (HasFrameHardware && status.HasFrameGeneration ? new (int?, string)[] { (null, UiLanguage.Text("DlssKeepUnchanged")), (0, UiLanguage.Text("DlssOff61")), (1, "2×") } : new (int?, string)[] { (null, UiLanguage.Text("DlssKeepUnchanged")), (0, UiLanguage.Text("DlssOff61")) })
                : HasMultiFrameHardware ? new (int?, string)[] { (null, UiLanguage.Text("DlssKeepUnchanged")), (0, UiLanguage.Text("DlssOff61")), (1, "2×"), (2, "3×"), (3, "4×") }
                : [(null, UiLanguage.Text("DlssKeepUnchanged")), (0, UiLanguage.Text("DlssOff61"))];
            var fg = _dlssSettings.FrameGeneration == false ? 0 : _dlssSettings.FrameGeneration == true ? _dlssSettings.GeneratedFrames : null;
            settingsGrid.Children.Add(DlssChoice("Frame Generation", "DlssFrameGeneration", fg, frameChoices,
                value => _dlssSettings = _dlssSettings with { FrameGeneration = value is null ? null : value > 0, GeneratedFrames = value is > 0 ? value : null }));
            if (status.LocalInstallation) controls.Children.Add(Text(UiLanguage.Text("DlssThisInstallationRequiresChecking"), 12, Muted));
            else if (!HasMultiFrameHardware) controls.Children.Add(Text(UiLanguage.Text("DlssMultiFrameGenerationRequires"), 12, Muted));
            settingsGrid.Children.Add(DlssChoice("Reflex", "DlssReflex", _dlssSettings.Reflex,
                [(null, UiLanguage.Text("DlssKeepUnchanged")), (0, UiLanguage.Text("DlssOff")), (1, UiLanguage.Text("DlssOn")), (2, UiLanguage.Text("DlssOnBoost"))], value => _dlssSettings = _dlssSettings with { Reflex = value }));
            controls.Children.Add(FxButton(UiLanguage.Text("DlssPreviewDlssChanges"), "PrepareRemixDlss", async (_, _) => await PrepareRemixManagedAsync("Apply"), !_busy && !status.Changed));
            var advanced = new Expander { Header = UiLanguage.Text("DlssAdvancedDlssSettings"), Content = controls, Foreground = Ink, Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 16) };
            advanced.Header = UiLanguage.Text("DlssAdvancedDlssAndSmoothness");
            advanced.IsExpanded = true; StyleAdvanced(advanced);
            System.Windows.Automation.AutomationProperties.SetAutomationId(advanced, "DlssAdvancedSettings");
            _content.Children.Add(advanced);

        }
        if (_remixManagedPlan is { } plan)
        {
            var preview = new StackPanel(); preview.Children.Add(Text(UiLanguage.Text("DlssPreview") + RemixActionTitle(plan.Action), 20, Ink, FontWeights.SemiBold));
            preview.Children.Add(Text(plan.ExecutablePath, 12, Muted));
            if (plan.Action == "Capture") preview.Children.Add(Text(UiLanguage.Text("DlssUpdatesTheRestorePoint"), 12, Muted));
            if (plan.PreviousExecutableSha256 is not null && plan.PreviousExecutableSha256 != plan.ExecutableSha256)
                preview.Children.Add(Text(UiLanguage.Text("DlssExecutableChangeToRegister") + plan.PreviousExecutableSha256 + UiLanguage.Text("DlssNow") + plan.ExecutableSha256
                    + UiLanguage.Text("DlssUpdatesOnlyTheProfile"), 12, Muted));
            preview.Children.Add(Text(plan.Changes.Count == 0 ? UiLanguage.Text("DlssRegistersTheCurrentConfiguration")
                : string.Join("\n", plan.Changes.Select(c => c.Path + UiLanguage.Text("DlssBeforeAndAfterConfigurations"))), 12, Muted));
            preview.Children.Add(Text(string.Join("\n", plan.Warnings), 12, Muted));
            if (plan.SettingChanges.Count > 0)
            {
                var changes = string.Join("\n", plan.SettingChanges.Select(c => $"{c.Path} · {c.Key}\n{c.Before ?? UiLanguage.Text("Dlssmissing")} → {c.After ?? UiLanguage.Text("Dlssmissing")}"));
                preview.Children.Add(new Expander { Header = $"Parametri modificati · {plan.SettingChanges.Count}", Foreground = Ink,
                    Content = Text(changes, 12, Muted), Margin = new Thickness(0, 12, 0, 12) });
            }
            SpaceDlssPanel(preview);
            preview.Children.Add(FxButton(UiLanguage.Text("DlssConfirm") + RemixActionTitle(plan.Action).ToLowerInvariant(), "ApplyRemixProfile", async (_, _) => await ApplyRemixManagedAsync(), !_busy));
            _content.Children.Add(AssetPanel(preview, 20));
        }
        var play = FxButton(UiLanguage.Text("DlssPlay"), "RemixProfilePlay", (_, _) => Launch(), !_busy);
        DecorateAction(play, UiLanguage.Text("DlssPlay"), "play", primary: true); _content.Children.Add(play);
        if (status.Adopted) Details(UiLanguage.Text("DlssSmoothnessAndPerformance"), UiLanguage.Text("DlssFrameGenerationAddsGenerated"));
    }
    private static string RemixActionTitle(string action) => action switch { "Adopt" => UiLanguage.Text("DlssRegistration"), "Capture" => UiLanguage.Text("DlssSave"), "Restore" => UiLanguage.Text("DlssRestore"), _ => UiLanguage.Text("DlssApply") };
    private FrameworkElement DlssChoice(string label, string id, int? value, (int? Value, string Label)[] choices, Action<int?> change)
    {
        var body = new StackPanel { Margin = new Thickness(0, 10, 0, 6) }; body.Children.Add(Text(label, 12, Muted));
        var combo = new ComboBox { IsEnabled = !_busy, Margin = new Thickness(0, 5, 0, 0), MinWidth = 130, HorizontalAlignment = HorizontalAlignment.Stretch };
        System.Windows.Automation.AutomationProperties.SetAutomationId(combo, id);
        foreach (var choice in choices) combo.Items.Add(choice.Label);
        combo.SelectedIndex = Array.FindIndex(choices, item => item.Value == value);
        if (combo.SelectedIndex < 0) { combo.SelectedIndex = 0; body.Children.Add(Text(UiLanguage.Text("DlssValueInFile") + value + UiLanguage.Text("DlssKeptUnchanged"), 11, Muted)); }
        var illustration = new Canvas { Width = 76, Height = 52, Margin = new Thickness(12, 0, 0, 0), IsHitTestVisible = false };
        DrawDlssSketch(illustration, id, value);
        combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex < 0) return; var selected = choices[combo.SelectedIndex].Value; change(selected); TrackDlssEdit(id, selected); DrawDlssSketch(illustration, id, selected); _remixManagedPlan = null; };
        var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(combo); Grid.SetColumn(illustration, 1); row.Children.Add(illustration);
        body.Children.Add(row); return new Border { Child = body, Background = Surface, BorderBrush = DesignSystem.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(16), Margin = new Thickness(6) };
    }
    private void TrackDlssEdit(string id, int? value)
    {
        _dlssEdits = id switch
        {
            "DlssQuality" => _dlssEdits with { DlssMode = value, Upscaler = value is null ? null : 1 },
            "DlssRayReconstruction" => _dlssEdits with { RayReconstruction = value is null ? null : value == 1 },
            "DlssReconstructionModel" => _dlssEdits with { Transformer = value is null ? null : value == 1 },
            "DlssFrameGeneration" => _dlssEdits with { FrameGeneration = value is null ? null : value > 0, GeneratedFrames = value is > 0 ? value : null },
            "DlssReflex" => _dlssEdits with { Reflex = value },
            _ => _dlssEdits
        };
    }
    private async Task PrepareRemixManagedAsync(string action)
    {
        var report = _report; if (report is null) return;
        if (action == "Recommended" && !MatchesRecommendedMachine) return;
        var settings = _dlssEdits;
        await RunFxTaskAsync((token, _) =>
        {
            token.ThrowIfCancellationRequested(); var prepared = action switch
            {
            "Adopt" => _remixManaged.PrepareAdopt(report), "Capture" => _remixManaged.PrepareCapture(report),
            "Restore" => _remixManaged.PrepareRestore(report), "Recommended" => _remixManaged.PrepareApply(report, recommended: true),
                _ => _remixManaged.PrepareApply(report, settings)
            }; token.ThrowIfCancellationRequested(); return Task.FromResult(prepared);
        }, plan => { _remixManagedPlan = plan; _remixManagedMessage = UiLanguage.Text("DlssPreviewReadyReviewThe"); }, UiLanguage.Text("DlssPreparingGameProfile"));
    }
    private async Task ApplyRemixManagedAsync()
    {
        var plan = _remixManagedPlan; if (plan is null) return;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_remixManaged.Execute(plan, token, progress)), status =>
        {
            _remixManagedStatus = status; _dlssSettings = status.Settings; _dlssEdits = new(); _remixManagedPlan = null;
            _remixManagedMessage = plan.Changes.Count == 0 ? UiLanguage.Text("DlssConfigurationRegisteredTheCopy") : UiLanguage.Text("DlssConfigurationAppliedAndVerified");
        }, UiLanguage.Text("DlssSavingConfigurationAndRestore"), preserveUserData: true);
    }
    private async Task RecoverRemixManagedAsync(bool rollback)
    {
        if (_report is null) return; var executable = _report.ExecutablePath;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_remixManaged.Recover(executable, rollback, token, progress)), status =>
        { _remixManagedStatus = status; _dlssSettings = status.Settings; _dlssEdits = new(); _remixManagedPlan = null; _remixManagedMessage = status.Message; }, UiLanguage.Text("DlssRecoveringRemixConfiguration"), preserveUserData: true);
    }
}
