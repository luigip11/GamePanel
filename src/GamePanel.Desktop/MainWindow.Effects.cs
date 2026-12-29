using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly ReShadeProfileService _profiles = new(ReShadeProfileService.DefaultStore);
    private readonly ReShadePackageSource _components = new(ReShadePackageSource.DefaultCache);
    private ProfileStatus? _fxState;
    private ProfilePlan? _fxPlan;
    private SdrSettings _fxSettings = SdrSettings.Balanced;
    private string _fxMessage = UiLanguage.Text("EffectsSelectABitDirect");
    private Button? _fxApplyButton;
    private void ResetEffects()
    { _fxState = null; _fxPlan = null; _fxSettings = SdrSettings.Balanced; _fxMessage = UiLanguage.Text("EffectsAnalyzeABitDirect"); }

    private async Task RefreshEffectsAsync(string path)
    {
        try
        {
            var state = await Task.Run(() => _profiles.Status(path));
            if (_closing) return;
            _fxState = state; _fxSettings = state.State?.Installed == true ? state.State.Settings : SdrSettings.Balanced;
            _fxMessage = state.Message;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { _fxState = null; _fxMessage = UiLanguage.Text("EffectsProfileStatusCouldNot") + e.Message; }
    }

    private void RenderEffects()
    {
        _fxApplyButton = null;
        if (SelectedIsRemix) { Heading(UiLanguage.Text("EffectsImage"), UiLanguage.Text("EffectsSettingsForTheSelected")); Card(UiLanguage.Text("EffectsImageManagedByRemix"), UiLanguage.Text("EffectsUseTheProfileOn")); return; }
        if (_report is not null && !SelectedCapabilities.SupportsReShade) { Heading(UiLanguage.Text("EffectsImage"), UiLanguage.Text("EffectsAvailabilityForTheSelected")); Card(UiLanguage.Text("EffectsImageProfileUnavailable"), UiLanguage.Text("EffectsGamepanelDoesNotYet")); return; }
        Heading(UiLanguage.Text("EffectsImageAndFilters"), UiLanguage.Text("EffectsReshadeSdrGeneralProfiles"));
        var state = _fxState;
        var stateLabel = Text(_fxMessage, 13, Muted);
        _content.Children.Add(new Border { Background = Surface, BorderBrush = DesignSystem.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 16), Child = stateLabel });
        System.Windows.Automation.AutomationProperties.SetAutomationId(stateLabel, "EffectsStatus");
        var reason = _report is null ? UiLanguage.Text("EffectsSelectAndAnalyzeThe") : ReShadeProfileService.Eligibility(_report);
        if (reason is not null) Card(UiLanguage.Text("EffectsAvailability"), reason);
        if (_screenState?.Pending == true) Card(UiLanguage.Text("EffectsRecoverDisplaySettingsFirst"), UiLanguage.Text("EffectsAWidescreenFixOperation"));
        if (state?.Pending == true)
        {
            var recovery = new WrapPanel();
            recovery.Children.Add(FxButton(UiLanguage.Text("EffectsResumeOperation"), "ResumeProfile", async (_, _) => await RecoverProfileAsync(false), !_busy));
            recovery.Children.Add(FxButton(UiLanguage.Text("EffectsCancelAndRestorePrevious"), "RollbackProfile", async (_, _) => await RecoverProfileAsync(true), !_busy));
            _content.Children.Add(recovery);
            Details(UiLanguage.Text("EffectsBeforeResuming"), UiLanguage.Text("EffectsCloseTheGameRecovery")); return;
        }
        var choices = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        var original = FxButton(UiLanguage.Text("EffectsOriginal"), "OriginalProfile", (_, _) => SelectSettings(SdrSettings.Original), !_busy);
        var cinema = FxButton("Cinema", "CinemaProfile", (_, _) => SelectSettings(SdrSettings.Cinema), !_busy);
        var balanced = FxButton(UiLanguage.Text("EffectsBalanced"), "BalancedProfile", (_, _) => SelectSettings(SdrSettings.Balanced), !_busy);
        if (_fxSettings == SdrSettings.Original) original.BorderBrush = Accent;
        if (_fxSettings == SdrSettings.Balanced) balanced.BorderBrush = Accent;
        if (_fxSettings == SdrSettings.Cinema) cinema.BorderBrush = Accent;
        var sharp = FxButton(UiLanguage.Text("EffectsSharp"), "SharpProfile", (_, _) => SelectSettings(SdrSettings.Sharp), !_busy);
        if (_fxSettings == SdrSettings.Sharp) sharp.BorderBrush = Accent;
        choices.Children.Add(original); choices.Children.Add(sharp); choices.Children.Add(balanced); choices.Children.Add(cinema);
        var enabled = new CheckBox { Content = UiLanguage.Text("EffectsEffectsEnabled"), IsChecked = _fxSettings.Enabled, Foreground = Ink, Margin = new Thickness(12, 12, 0, 10), IsEnabled = !_busy };
        enabled.Checked += (_, _) => { _fxSettings = _fxSettings with { Enabled = true }; InvalidateFxPlan(); };
        enabled.Unchecked += (_, _) => { _fxSettings = _fxSettings with { Enabled = false }; InvalidateFxPlan(); };
        choices.Children.Add(enabled); _content.Children.Add(choices);
        var controls = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        var cards = new[] {
            FxSlider(UiLanguage.Text("EffectsSharpness"), UiLanguage.Text("EffectsReduceIfYouSee"), "Sharpness", _fxSettings.Sharpness, value => _fxSettings = _fxSettings with { Sharpness = value }),
            FxSlider(UiLanguage.Text("EffectsColor"), UiLanguage.Text("EffectsPreservesTheOriginalSaturation"), "Color", _fxSettings.Color, value => _fxSettings = _fxSettings with { Color = value }),
            FxSlider(UiLanguage.Text("EffectsIntensity"), UiLanguage.Text("EffectsControlHowMuchOf"), "Intensity", _fxSettings.Intensity, value => _fxSettings = _fxSettings with { Intensity = value }) };
        for (var i = 0; i < cards.Length; i++) { controls.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(cards[i], i); controls.Children.Add(cards[i]); }
        _content.Children.Add(controls);
        var look = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        var lookCards = new[] {
            FxSlider(UiLanguage.Text("EffectsContrast"), UiLanguage.Text("EffectsIncreaseTheDifferenceBetween"), "Contrast", _fxSettings.Contrast, value => _fxSettings = _fxSettings with { Contrast = value }),
            FxSlider(UiLanguage.Text("EffectsBloom"), UiLanguage.Text("EffectsAddsAGlowTo"), "Bloom", _fxSettings.Bloom, value => _fxSettings = _fxSettings with { Bloom = value }),
            FxSlider(UiLanguage.Text("EffectsVignette"), UiLanguage.Text("EffectsSlightlyDarkensTheEdges"), "Vignette", _fxSettings.Vignette, value => _fxSettings = _fxSettings with { Vignette = value }) };
        for (var i = 0; i < lookCards.Length; i++) { look.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(lookCards[i], i); look.Children.Add(lookCards[i]); }
        _content.Children.Add(look);

        var prepare = FxButton(state?.State?.Installed == true ? UiLanguage.Text("EffectsPreviewUpdate") : UiLanguage.Text("EffectsDownloadReshadeAndPreview"), "PrepareProfile", async (_, _) => await PrepareProfileAsync(false), !_busy && reason is null && _screenState?.Pending != true);
        prepare.Background = Accent; prepare.Foreground = BackgroundBrush; prepare.BorderBrush = Accent;
        _content.Children.Add(prepare);
        if (state?.State?.Installed == true)
            _content.Children.Add(FxButton(UiLanguage.Text("EffectsPreviewReshadeRemoval"), "PrepareRemoveProfile", async (_, _) => await PrepareProfileAsync(true), !_busy));
        var preview = new StackPanel();
        System.Windows.Automation.AutomationProperties.SetAutomationId(preview, "ProfilePreview"); _content.Children.Add(preview);
        if (_fxPlan is not null)
        {
            var title = _fxPlan.Removing ? UiLanguage.Text("EffectsRemovalReady") : UiLanguage.Text("EffectsChangesReady");
            preview.Children.Add(Text(title, 18, Ink, FontWeights.SemiBold));
            preview.Children.Add(Text(_fxPlan.Changes.Count == 0 ? UiLanguage.Text("EffectsTheFilesAlreadyMatch")
                : string.Join("\n", _fxPlan.Changes.Select(c => $"{(c.AfterSha256 is null ? UiLanguage.Text("EffectsRemove") : c.BeforeSha256 is null ? UiLanguage.Text("EffectsAdd") : "Aggiorna")} · {c.Path}")), 13, Muted));
            if (_fxPlan.PreservedFiles.Count > 0) preview.Children.Add(Text(UiLanguage.Text("EffectsModifiedFilesKept") + string.Join(", ", _fxPlan.PreservedFiles), 13, Muted));
            var apply = FxButton(_fxPlan.Removing ? UiLanguage.Text("EffectsConfirmRemoval") : UiLanguage.Text("EffectsApplyProfile"), "ApplyProfile", async (_, _) => await ApplyProfileAsync(), !_busy);
            _fxApplyButton = apply;
            apply.Margin = new Thickness(0, 14, 0, 18); apply.Background = Accent; apply.Foreground = BackgroundBrush; preview.Children.Add(apply);
        }
        Details(UiLanguage.Text("EffectsFilesDownloadedAndChanged"), UiLanguage.Text("EffectsGamepanelDownloadsReshadeFrom"));
        Details(UiLanguage.Text("EffectsUsingTheProfileAnd"), UiLanguage.Text("EffectsCloseTheGameBefore"));
        Details(UiLanguage.Text("EffectsHdrAndWindows"), UiLanguage.Text("EffectsThisProfileAdjustsSdr"));
    }
    private Button FxButton(string label, string id, RoutedEventHandler handler, bool enabled)
    {
        var button = Button(label, handler); button.IsEnabled = enabled;
        System.Windows.Automation.AutomationProperties.SetAutomationId(button, id); return button;
    }
    private void SelectSettings(SdrSettings settings) { _fxSettings = settings; _fxPlan = null; Render(); }
    private void InvalidateFxPlan()
    {
        _fxPlan = null;
        foreach (var choice in _content.Children.OfType<WrapPanel>().SelectMany(p => p.Children.OfType<Button>()))
        {
            var id = System.Windows.Automation.AutomationProperties.GetAutomationId(choice);
            if (id == "OriginalProfile") choice.BorderBrush = _fxSettings == SdrSettings.Original ? Accent : DesignSystem.Line;
            if (id == "CinemaProfile") choice.BorderBrush = _fxSettings == SdrSettings.Cinema ? Accent : DesignSystem.Line;
            if (id == "BalancedProfile") choice.BorderBrush = _fxSettings == SdrSettings.Balanced ? Accent : DesignSystem.Line;
        }
        var container = _content.Children.OfType<StackPanel>().FirstOrDefault(p => System.Windows.Automation.AutomationProperties.GetAutomationId(p) == "ProfilePreview");
        container?.Children.Clear();
    }
    private Border FxSlider(string name, string description, string id, int value, Action<int> update)
    {
        var stack = new StackPanel();
        var row = new DockPanel(); var number = Text(value.ToString(), 14, Accent, FontWeights.SemiBold);
        DockPanel.SetDock(number, Dock.Right); row.Children.Add(number); row.Children.Add(Text(name, 14, Ink, FontWeights.SemiBold)); stack.Children.Add(row);
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = value, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 10,
            Margin = new Thickness(0, 7, 0, 4), IsEnabled = !_busy, Foreground = Accent };
        System.Windows.Automation.AutomationProperties.SetName(slider, name);
        System.Windows.Automation.AutomationProperties.SetAutomationId(slider, id);
        slider.ValueChanged += (_, _) => { var v = (int)Math.Round(slider.Value); update(v); number.Text = v.ToString(); InvalidateFxPlan(); };
        stack.Children.Add(slider); var hint = Text(description, 12, Muted); hint.LineHeight = 19; stack.Children.Add(hint);
        return new Border { Background = Surface, BorderBrush = DesignSystem.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Margin = new Thickness(0, 0, 10, 0), Child = stack };
    }
    private async Task PrepareProfileAsync(bool remove)
    {
        var report = _report; if (report is null) return;
        var settings = _fxSettings; _fxPlan = null;
        await RunFxTaskAsync(async (token, progress) =>
        {
            if (remove) return _profiles.PrepareRemove(report, token);
            var component = await _components.PrepareAsync(token, progress);
            return _profiles.PrepareApply(report, component, settings, token);
        }, plan => { _fxPlan = plan; _fxMessage = UiLanguage.Text("EffectsPreviewReadyReviewThe"); }, UiLanguage.Text("EffectsPreparingProfileGameFiles"));
    }
    private async Task ApplyProfileAsync()
    {
        var plan = _fxPlan; if (plan is null || _report is null) return;
        await RunFxTaskAsync((token, progress) =>
        {
            if (!plan.Removing && _fxState?.State?.Installed != true) CreateProtectedBackup(_report, token, progress);
            var state = _profiles.Execute(plan, token, progress);
            return Task.FromResult(state);
        }, state =>
        {
            _fxState = new(state, false, ""); _fxPlan = null;
            _fxMessage = state.Installed ? UiLanguage.Text("EffectsProfileAppliedLaunchOr")
                : UiLanguage.Text("EffectsReshadeRemoved") + (state.PreservedFiles.Count == 0 ? "" : UiLanguage.Text("EffectsModifiedFilesKept66") + string.Join(", ", state.PreservedFiles));
        }, UiLanguage.Text("EffectsApplyingApprovedChanges"), preserveUserData: true);
    }
    private async Task RecoverProfileAsync(bool rollback)
    {
        if (_report is null) return; var path = _report.ExecutablePath;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_profiles.Recover(path, rollback, token, progress)), state =>
        {
            _fxState = new(state, false, ""); _fxSettings = state?.Settings ?? SdrSettings.Balanced; _fxPlan = null;
            _fxMessage = rollback ? UiLanguage.Text("EffectsOperationCanceledAndPrevious") : UiLanguage.Text("EffectsOperationCompletedAndVerified");
        }, rollback ? UiLanguage.Text("EffectsRecoveringPreviousState") : UiLanguage.Text("EffectsResumingInterruptedOperation"), preserveUserData: true);
    }
    private async Task RunFxTaskAsync<T>(Func<CancellationToken, IProgress<BackupProgress>, Task<T>> work, Action<T> completed, string message, bool preserveUserData = false)
    {
        if (_busy) return;
        if (preserveUserData && !EnsureRecoveryDestination()) return;
        _externalCopyFailed = false;
        ClearAutomaticAssetFeedback();
        _busy = true; _path.IsReadOnly = true; _select.IsEnabled = false; _analyze.IsEnabled = false; _export.IsEnabled = false;
        _cancel.Content = UiLanguage.Text("EffectsStopOperation"); _cancel.Visibility = Visibility.Visible; _status.Text = message;
        _cancellation = new CancellationTokenSource(); var operation = _cancellation; Render();
        var progress = new Progress<BackupProgress>(p => { if (!_closing && _busy && ReferenceEquals(_cancellation, operation)) _status.Text = $"{p.Message} · {p.Completed}/{p.Total}"; });
        try
        {
            var result = await Task.Run(() => work(operation.Token, progress), operation.Token);
            if (!_closing)
            {
                completed(result);
                if (preserveUserData)
                    _dataTransferMessage = await Task.Run(() => PreserveData(operation.Token, progress));
                _status.Text = _externalCopyFailed ? UiLanguage.Text("EffectsInternalDataKeptExternal") : UiLanguage.Text("EffectsProfileOperationCompleted");
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or HttpRequestException or BadImageFormatException)
        {
            if (!_closing)
            {
                _fxPlan = null; _packPlan = null; _packMessage = e.Message;
                if (_report is not null) { await RefreshEffectsAsync(_report.ExecutablePath); await RefreshScreenAsync(_report.ExecutablePath); await RefreshAssetsAsync(_report.ExecutablePath); }
                _screenPlan = null; _assetPlan = null; _assetPackage = null; _directXPlan = null;
                ClearAutomaticAssetFeedback();
                ResetRemixTrial();
                _remixManagedPlan = null;
                if (_report is not null) await RefreshRemixManagedAsync(_report.ExecutablePath);
                _fxMessage = e is OperationCanceledException ? UiLanguage.Text("EffectsOperationInterruptedIfA") : e.Message;
                if (_page == 1) _remixManagedMessage = _fxMessage;
                if (_page == 6) { _screenMessage = _fxMessage; _resolutionMessage = _fxMessage; _resolutionPlan = null; }
                if (_page == 7) { _assetMessage = _fxMessage; _directXMessage = _fxMessage; }
                _status.Text = UiLanguage.Text("EffectsProfileOperationCouldNot");
            }
        }
        finally
        {
            operation.Dispose(); _cancellation = null; _busy = false;
            if (!_closing)
            {
                _path.IsReadOnly = false; _select.IsEnabled = true; _analyze.IsEnabled = !string.IsNullOrWhiteSpace(_path.Text); _export.IsEnabled = _report is not null;
                _cancel.Content = UiLanguage.Text("EffectsCancelAnalysis"); _cancel.Visibility = Visibility.Collapsed; Render();
                if (_page == 2) _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
                { if (_closing || _page != 2) return; if (_fxPlan is not null) _fxApplyButton?.BringIntoView(); else _pageScroll.ScrollToTop(); }));
                if (_page == 6) _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
                { if (_closing || _page != 6) return; if (_resolutionPlan is not null) _resolutionApply?.BringIntoView(); else if (_screenPlan is not null) _screenApplyButton?.BringIntoView(); else _pageScroll.ScrollToTop(); }));
                if (_page == 7) _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
                { if (_closing || _page != 7) return; if (_assetPlan is not null) _assetApplyButton?.BringIntoView(); else _pageScroll.ScrollToTop(); }));
            }
        }
    }
}
