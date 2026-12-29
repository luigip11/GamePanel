using System.IO;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly GameResolutionProfiles _resolutionProfiles = new(Path.Combine(GamePanelPaths.Root, "Settings", "GameResolutions"));
    private GameResolutionState? _resolutionState;
    private GameResolutionPlan? _resolutionPlan;
    private GameResolutionOptions? _resolutionDraft;
    private ResolutionMethod? _resolutionMethod;
    private string? _resolutionGame, _resolutionDisplay, _resolutionReadError;
    private bool _resolutionPending;
    private Border? _resolutionPreview;
    private Button? _resolutionApply;
    private string _resolutionMessage = UiLanguage.Text("ResolutionChooseADisplayResolution");
    private sealed record ResolutionChoice(ResolutionMethod? Method, string Label)
    {
        public override string ToString() => Label;
    }

    private void ResetResolution()
    {
        _resolutionState = null; _resolutionPlan = null; _resolutionDraft = null; _resolutionMethod = null;
        _resolutionGame = null; _resolutionDisplay = null; _resolutionReadError = null; _resolutionPending = false;
        _resolutionPreview = null; _resolutionApply = null;
        _resolutionMessage = UiLanguage.Text("ResolutionChooseADisplayResolution");
    }
    private async Task RefreshResolutionAsync(string executable)
    {
        try
        {
            var data = await Task.Run(() => (State: _resolutionProfiles.Load(executable), Pending: _resolutionProfiles.HasPending(executable)));
            if (_closing || _report?.ExecutablePath != executable) return; _resolutionState = data.State; _resolutionPending = data.Pending; _resolutionReadError = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        { _resolutionReadError = e.Message; }
    }
    private void InvalidateResolution()
    {
        _resolutionPlan = null;
        if (_resolutionApply is not null) _resolutionApply.IsEnabled = false;
        if (_resolutionPreview is not null) _resolutionPreview.Visibility = Visibility.Collapsed;
    }
    private void RenderResolutionProfile(DetectedDisplay? display)
    {
        _resolutionPreview = null; _resolutionApply = null;
        if (_report is null) { Card(UiLanguage.Text("ResolutionPerGameResolution"), UiLanguage.Text("ResolutionAnalyzeAGameTo")); return; }
        if (_resolutionReadError is not null) { Card(UiLanguage.Text("ResolutionCheckResolutionProfile"), _resolutionReadError); return; }
        if (_resolutionPending)
        {
            Card(UiLanguage.Text("ResolutionResolutionOperationInterrupted"), UiLanguage.Text("ResolutionCloseTheGameThen"));
            _content.Children.Add(FxButton(UiLanguage.Text("ResolutionCompleteResolutionChange"), "ResumeResolution", async (_, _) => await RecoverResolutionAsync(false), !_busy));
            _content.Children.Add(FxButton(UiLanguage.Text("ResolutionCancelAndRestore"), "RollbackResolution", async (_, _) => await RecoverResolutionAsync(true), !_busy));
            return;
        }
        var body = new StackPanel();
        body.Children.Add(Text(UiLanguage.Text("ResolutionApplicationMethod"), 22, Ink, FontWeights.SemiBold));
        body.Children.Add(Text(UiLanguage.Text("ResolutionTheSelectedDisplaySupplies"), 12, Muted));
        if (display is null) { body.Children.Add(Text(UiLanguage.Text("ResolutionDetectAnActiveDisplay"), 13, Muted)); _content.Children.Add(AssetPanel(body, 20)); return; }
        var modes = DisplayCatalog.Modes(display);
        if (_resolutionGame != _report.ExecutablePath)
        {
            _resolutionGame = _report.ExecutablePath; _resolutionDisplay = display.Id;
            _resolutionDraft = _resolutionState?.Options ?? new(ResolutionMethod.Ini, display.TargetWidth, display.TargetHeight, display.Id);
            if (_resolutionDraft.DisplayId != display.Id) _resolutionDraft = _resolutionDraft with { Width = display.TargetWidth, Height = display.TargetHeight, DisplayId = display.Id };
            _resolutionMethod = _resolutionState?.Options.Method;
            if (_resolutionState is null && _report.Sha256 == Underground1DisplayFix.ExecutableSha256)
            {
                if (SelectedIsRemix)
                {
                    _resolutionMethod = ResolutionMethod.Ini;
                    _resolutionDraft = _resolutionDraft with { Method = ResolutionMethod.Ini, ConfigPath = Path.Combine(Path.GetDirectoryName(_report.ExecutablePath)!, "scripts", "NFSUnderground.WidescreenFix.ini"), Section = "MAIN", WidthKey = "ResX", HeightKey = "ResY" };
                }
                else _resolutionMethod = ResolutionMethod.Underground1;
            }
            var root = Path.GetDirectoryName(_report.ExecutablePath)!;
            if (_resolutionState is null && _resolutionMethod is null && File.Exists(Path.Combine(root, "UnityPlayer.dll"))
                && Directory.Exists(Path.Combine(root, Path.GetFileNameWithoutExtension(_report.ExecutablePath) + "_Data"))) _resolutionMethod = ResolutionMethod.Unity;
        }
        if (_resolutionDisplay != display.Id)
        {
            _resolutionDisplay = display.Id;
            _resolutionDraft = _resolutionDraft! with { Width = display.TargetWidth, Height = display.TargetHeight, DisplayId = display.Id };
            InvalidateResolution();
        }
        var selected = modes.FirstOrDefault(m => m.Width == _resolutionDraft!.Width && m.Height == _resolutionDraft.Height)
            ?? modes.FirstOrDefault(m => m.Width == display.TargetWidth && m.Height == display.TargetHeight) ?? modes[0];
        _resolutionDraft = _resolutionDraft! with { Width = selected.Width, Height = selected.Height, DisplayId = display.Id };
        _screenResolutionHost!.Children.Clear();
        _screenResolutionHost.Children.Add(Text(UiLanguage.Text("ResolutionGameResolution"), 10, Muted, FontWeights.SemiBold));
        var mode = new ComboBox { ItemsSource = modes, SelectedItem = selected, IsEnabled = !_busy, Margin = new Thickness(0, 8, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetAutomationId(mode, "GameResolutionSize");
        UpdateMonitorResolution(selected.Width, selected.Height);
        mode.SelectionChanged += (_, _) => { if (mode.SelectedItem is DisplayCatalog.ResolutionSize value) { _resolutionDraft = _resolutionDraft! with { Width = value.Width, Height = value.Height }; UpdateMonitorResolution(value.Width, value.Height); InvalidateResolution(); } };
        _screenResolutionHost.Children.Add(mode);
        var choices = new List<ResolutionChoice> { new(null, UiLanguage.Text("ResolutionChooseACompatibleMethod")) };
        if (_report.Sha256 == Underground1DisplayFix.ExecutableSha256 && !SelectedIsRemix) choices.Add(new(ResolutionMethod.Underground1, UiLanguage.Text("ResolutionUndergroundVerifiedFix")));
        choices.AddRange([new(ResolutionMethod.Unity, UiLanguage.Text("ResolutionUnityLaunchArguments")), new(ResolutionMethod.Unreal, UiLanguage.Text("ResolutionUnrealLaunchArguments")), new(ResolutionMethod.Ini, UiLanguage.Text("ResolutionCustomIniCfgConfiguration"))]);
        var methodHost = new StackPanel(); methodHost.Children.Add(Text(UiLanguage.Text("ResolutionApplicationMethod18"), 10, Muted, FontWeights.SemiBold));
        var methodRow = new Grid { Margin = new Thickness(0, 16, 0, 0) }; methodRow.ColumnDefinitions.Add(new ColumnDefinition());
        methodRow.Children.Add(methodHost); body.Children.Add(methodRow);
        var method = new ComboBox { ItemsSource = choices, DisplayMemberPath = nameof(ResolutionChoice.Label), SelectedIndex = Math.Max(0, choices.FindIndex(c => c.Method == _resolutionMethod)), IsEnabled = !_busy, Margin = new Thickness(0, 8, 0, 14) };
        System.Windows.Automation.AutomationProperties.SetAutomationId(method, "GameResolutionMethod");
        method.SelectionChanged += (_, _) => { if (method.SelectedItem is ResolutionChoice value) { _resolutionMethod = value.Method; InvalidateResolution(); Render(); } };
        methodHost.Children.Add(method);
        if (SelectedIsUnderground1 && SelectedIsRemix) body.Children.Add(Text(UiLanguage.Text("ResolutionUgRemixUsesIts"), 12, Muted));
        if (_resolutionMethod == ResolutionMethod.Underground1)
            body.Children.Add(Text(UiLanguage.Text("ResolutionInstallsTheVerifiedUg"), 12, Muted));
        else if (_resolutionMethod is ResolutionMethod.Unity or ResolutionMethod.Unreal)
            body.Children.Add(Text(UiLanguage.Text("ResolutionTheGameEngineMust"), 12, Muted));
        else if (_resolutionMethod == ResolutionMethod.Ini)
        {
            var advanced = body;
            methodRow.ColumnDefinitions.Add(new ColumnDefinition()); methodHost.Margin = new Thickness(0, 0, 8, 0);
            var configHost = new StackPanel { Margin = new Thickness(8, 0, 0, 0) }; Grid.SetColumn(configHost, 1); methodRow.Children.Add(configHost);
            configHost.Children.Add(Text(UiLanguage.Text("ResolutionConfigurationFile"), 10, Muted, FontWeights.SemiBold));
            var chooseConfig = FxButton(UiLanguage.Text("ResolutionSelectAConfigurationFile"), "ChooseResolutionIni", (_, _) =>
            {
                var picker = new OpenFileDialog { Title = UiLanguage.Text("ResolutionGameResolutionConfiguration"), Filter = UiLanguage.Text("ResolutionConfigurationFilesIniCfg"), CheckFileExists = true };
                if (picker.ShowDialog(this) == true) { _resolutionDraft = _resolutionDraft with { ConfigPath = picker.FileName }; InvalidateResolution(); Render(); }
            }, !_busy);
            SmallAction(chooseConfig, _resolutionDraft.ConfigPath is null ? UiLanguage.Text("ResolutionSelectAConfigurationFile") : Path.GetFileName(_resolutionDraft.ConfigPath), "folder");
            chooseConfig.ToolTip = _resolutionDraft.ConfigPath ?? UiLanguage.Text("ResolutionChooseAnExistingIni"); chooseConfig.Margin = new Thickness(0, 8, 0, 14); configHost.Children.Add(chooseConfig);
            advanced.Children.Add(Text(UiLanguage.Text("ResolutionChooseAFileThat"), 12, Muted));
            var fields = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(-6, 8, -6, 0) }; advanced.Children.Add(fields);
            void Field(string caption, string value, string id, Action<string> change)
            {
                var field = new StackPanel { Margin = new Thickness(6, 0, 6, 0) }; fields.Children.Add(field);
                var text = Text(caption, 11, Muted); text.Margin = new Thickness(0, 10, 0, 6); field.Children.Add(text);
                var input = new TextBox { Text = value, Foreground = Ink, CaretBrush = Accent, Background = DesignSystem.Raised, BorderBrush = DesignSystem.Line, IsEnabled = !_busy, Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 6) };
                System.Windows.Automation.AutomationProperties.SetAutomationId(input, id);
                input.TextChanged += (_, _) => { change(input.Text.Trim()); InvalidateResolution(); }; field.Children.Add(input);
            }
            Field(UiLanguage.Text("ResolutionSection"), _resolutionDraft.Section, "ResolutionIniSection", v => _resolutionDraft = _resolutionDraft with { Section = v });
            Field(UiLanguage.Text("ResolutionWidthKey"), _resolutionDraft.WidthKey, "ResolutionIniWidth", v => _resolutionDraft = _resolutionDraft with { WidthKey = v });
            Field(UiLanguage.Text("ResolutionHeightKey"), _resolutionDraft.HeightKey, "ResolutionIniHeight", v => _resolutionDraft = _resolutionDraft with { HeightKey = v });
        }
        var status = Text(_resolutionMessage, 12, Muted); status.Margin = new Thickness(0, 12, 0, 12); body.Children.Add(status);
        System.Windows.Automation.AutomationProperties.SetAutomationId(status, "GameResolutionStatus");
        if (_resolutionState is not null)
            body.Children.Add(Text(UiLanguage.Format("ResolutionSavedProfileResolutionstateOptions", _resolutionState.Options.Width, _resolutionState.Options.Height), 12, Ink));
        var peerPending = _fxState?.Pending == true || _screenState?.Pending == true || _assetState?.Pending == true;
        if (peerPending) body.Children.Add(Text(UiLanguage.Text("ResolutionCompleteOrCancelThe"), 12, Muted));
        var actions = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        var prepareLabel = _resolutionMethod == ResolutionMethod.Underground1 ? UiLanguage.Text("ResolutionPreviewResolutionAndUg") : UiLanguage.Text("ResolutionPreviewConfiguration");
        var prepare = FxButton(prepareLabel, "PrepareGameResolution", async (_, _) => await PrepareResolutionAsync(false), !_busy && !peerPending && _resolutionMethod is not null);
        SmallAction(prepare, prepareLabel, "settings"); prepare.HorizontalAlignment = HorizontalAlignment.Stretch; prepare.Margin = new Thickness(0);
        actions.Children.Add(prepare);
        if (_resolutionMethod == ResolutionMethod.Underground1)
            actions.Children.Add(FxButton(UiLanguage.Text("ResolutionChooseUgFixZip"), "ChooseUg1DisplayZip", async (_, _) => await PrepareResolutionAsync(false, true), !_busy && !peerPending));
        if (_resolutionState is not null) actions.Children.Add(FxButton(UiLanguage.Text("ResolutionPreviewProfileRemoval"), "RemoveGameResolution", async (_, _) => await PrepareResolutionAsync(true), !_busy && !peerPending));
        body.Children.Add(actions);
        var advancedPanel = AssetPanel(body, 22); advancedPanel.Margin = new Thickness(0);
        var advancedSettings = new Expander { Header = UiLanguage.Text("ResolutionAdvancedGameConfiguration"), Content = advancedPanel, IsExpanded = true, Foreground = Ink, Margin = new Thickness(0, 0, 0, 22) };
        System.Windows.Automation.AutomationProperties.SetAutomationId(advancedSettings, "ScreenAdvancedSettings"); StyleAdvanced(advancedSettings, roomy: true); _content.Children.Add(advancedSettings);
        if (_resolutionPlan is { } plan)
        {
            var preview = new StackPanel(); preview.Children.Add(Text(plan.Removing ? UiLanguage.Text("ResolutionResolutionRecovery") : UiLanguage.Format("ResolutionPreviewPlanOptionsWidth", plan.Options.Width, plan.Options.Height), 20, Ink, FontWeights.SemiBold));
            preview.Children.Add(Text(plan.Changes.Count == 0 ? UiLanguage.Text("ResolutionOnlyTheLaunchProfile")
                : string.Join("\n", plan.Changes.Select(c => (c.After is null ? UiLanguage.Text("ResolutionRemoveOrRestore") : UiLanguage.Text("ResolutionConfigure")) + c.Path)), 12, Muted));
            if (plan.PreservedFiles.Count > 0) preview.Children.Add(Text(UiLanguage.Text("ResolutionFilesModifiedOutsideGamepanel") + string.Join("\n", plan.PreservedFiles), 12, Muted));
            _resolutionApply = FxButton(plan.Removing ? UiLanguage.Text("ResolutionConfirmRemovalAndRestore") : UiLanguage.Text("ResolutionApplyToGame"), "ApplyGameResolution", async (_, _) => await ApplyResolutionAsync(), !_busy);
            preview.Children.Add(_resolutionApply); _resolutionPreview = AssetPanel(preview, 20); _content.Children.Add(_resolutionPreview);
        }
    }
    private async Task PrepareResolutionAsync(bool remove, bool local = false)
    {
        if (_report is null || _resolutionDraft is null || _resolutionMethod is null) return;
        var report = _report; var options = _resolutionDraft with { Method = _resolutionMethod.Value }; string? archive = null;
        if (local)
        {
            var picker = new OpenFileDialog { Title = UiLanguage.Text("ResolutionOfficialNfsundergroundWidescreenfixZip"), Filter = UiLanguage.Text("ResolutionZipArchiveZipZip"), CheckFileExists = true };
            if (picker.ShowDialog(this) != true) return; archive = picker.FileName;
        }
        InvalidateResolution(); _screenPlan = null;
        await RunFxTaskAsync(async (token, _) =>
        {
            if (remove) return _resolutionProfiles.PrepareRemove(report);
            Underground1DisplayFix? package = null;
            if (options.Method == ResolutionMethod.Underground1) package = archive is null
                ? await Underground1DisplayFix.DownloadAsync(ReShadePackageSource.DefaultCache, token) : Underground1DisplayFix.Read(archive);
            token.ThrowIfCancellationRequested(); return _resolutionProfiles.Prepare(report, options, package);
        }, plan => { _resolutionPlan = plan; _resolutionMessage = UiLanguage.Text("ResolutionPreviewReadyReviewChanges"); }, UiLanguage.Text("ResolutionPreparingGameResolution"));
    }
    private async Task ApplyResolutionAsync()
    {
        var plan = _resolutionPlan; var report = _report; if (plan is null || report is null) return;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_resolutionProfiles.Execute(plan, token, progress)), state =>
        {
            _resolutionState = state; _resolutionPlan = null;
            _resolutionMessage = state is null ? UiLanguage.Text("ResolutionProfileRemovedFilesModified")
                : UiLanguage.Text("ResolutionProfileAppliedLaunchThe");
        }, UiLanguage.Text("ResolutionApplyingResolution"), preserveUserData: true);
        await RefreshResolutionAsync(report.ExecutablePath); if (!_closing) Render();
    }
    private async Task RecoverResolutionAsync(bool rollback)
    {
        var report = _report; if (report is null) return;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_resolutionProfiles.Recover(report, rollback, token, progress)), state =>
        { _resolutionState = state; _resolutionPlan = null; _resolutionMessage = rollback ? UiLanguage.Text("ResolutionPreviousSettingsRestored") : UiLanguage.Text("ResolutionResolutionProfileCompleted"); }, UiLanguage.Text("ResolutionRecoveringResolution"), preserveUserData: true);
        await RefreshResolutionAsync(report.ExecutablePath); if (!_closing) Render();
    }
}
