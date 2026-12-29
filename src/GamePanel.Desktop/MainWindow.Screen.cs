using System.IO;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly ReShadeProfileService _widescreen = ReShadeProfileService.ForWidescreen(ReShadeProfileService.DefaultStore);
    private readonly WidescreenPackageSource _wideSource = new(ReShadePackageSource.DefaultCache);
    private ProfileStatus? _screenState;
    private ProfilePlan? _screenPlan;
    private string _screenMessage = UiLanguage.Text("ScreenAnalyzeUndergroundToPrepare");
    private RuntimeEvidence? _runtimeEvidence;
    private Button? _screenApplyButton;
    private void ResetScreen()
    { _screenState = null; _screenPlan = null; _runtimeEvidence = null; _screenMessage = UiLanguage.Text("ScreenAnalyzeUndergroundToPrepare"); ResetResolution(); }
    private async Task RefreshScreenAsync(string path)
    {
        try { var state = await Task.Run(() => _widescreen.Status(path)); if (!_closing) { _screenState = state; _screenMessage = state.Message; } }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { _screenState = null; _screenMessage = e.Message; }
        await RefreshResolutionAsync(path);
    }
    private void RenderScreen()
    {
        _screenApplyButton = null;
        Heading(UiLanguage.Text("ScreenDisplay"), UiLanguage.Text("ScreenMonitorResolutionAndApplication"));
        var detected = SelectedDisplay(); RenderScreenMonitor(detected);
        RenderResolutionProfile(detected);
        if (!SelectedIsUnderground2 || SelectedIsRemix)
        {
            Card(SelectedIsRemix ? UiLanguage.Text("ScreenResolutionForTheRemix") : UiLanguage.Text("ScreenGameResolution"), SelectedIsRemix
                ? UiLanguage.Text("ScreenThisCopyRetainsThe")
                : UiLanguage.Text("ScreenTheProfileMethodDetermines"));
            return;
        }
        var status = Text(_screenMessage, 13, Muted); status.Margin = new Thickness(0, 0, 0, 18);
        System.Windows.Automation.AutomationProperties.SetAutomationId(status, "ScreenStatus"); _content.Children.Add(status);
        if (_screenState?.Pending == true)
        {
            _content.Children.Add(FxButton(UiLanguage.Text("ScreenResumeDisplayOperation"), "ResumeScreen", async (_, _) => await RecoverScreenAsync(false), !_busy));
            _content.Children.Add(FxButton(UiLanguage.Text("ScreenCancelDisplayOperation"), "RollbackScreen", async (_, _) => await RecoverScreenAsync(true), !_busy));
        }
        else
        {
            var reason = _report is null ? UiLanguage.Text("ScreenSelectAGameFrom") : ReShadeProfileService.Eligibility(_report, widescreen: true);
            if (reason is not null) Card(UiLanguage.Text("ScreenAvailability"), reason);
            var pendingPeer = _fxState?.Pending == true || _assetState?.Pending == true;
            var textureDependency = _screenState?.State?.Installed == true && _assetState?.State?.Packs.Any(p => p.Manifest.Kind == "Textures") == true;
            var prepare = FxButton(_screenState?.State?.Installed == true ? UiLanguage.Text("ScreenPreviewWidescreenFixRemoval") : UiLanguage.Text("ScreenDownloadFixAndPreview"), "PrepareScreen",
                async (_, _) => await PrepareScreenAsync(_screenState?.State?.Installed == true), !_busy && reason is null && !pendingPeer && !textureDependency);
            prepare.Background = Accent; prepare.Foreground = BackgroundBrush; _content.Children.Add(prepare);
            if (pendingPeer) Card(UiLanguage.Text("ScreenRecoverTheProfileFirst"), UiLanguage.Text("ScreenAnImageOrAsset"));
            if (textureDependency) Card(UiLanguage.Text("ScreenSharedTextureLoader"), UiLanguage.Text("ScreenRemoveTheTexturePacks"));
            if (_screenPlan is not null)
            {
                Card(_screenPlan.Removing ? UiLanguage.Text("ScreenRemovalReady") : UiLanguage.Text("ScreenInstallationReady"), string.Join("\n", _screenPlan.Changes.Select(c => $"{(c.AfterSha256 is null ? UiLanguage.Text("ScreenRemove") : "Aggiungi")} · {c.Path}"))
                    + (_screenPlan.PreservedFiles.Count == 0 ? "" : UiLanguage.Text("ScreenModifiedFilesKept") + string.Join(", ", _screenPlan.PreservedFiles)));
                var apply = FxButton(_screenPlan.Removing ? UiLanguage.Text("ScreenConfirmFixRemoval") : UiLanguage.Text("ScreenApplyWidescreenFix"), "ApplyScreen", async (_, _) => await ApplyScreenAsync(), !_busy);
                _screenApplyButton = apply;
                apply.Background = Accent; apply.Foreground = BackgroundBrush; _content.Children.Add(apply);
            }
        }
        Card(UiLanguage.Text("ScreenAfterApplyingTheFix"), UiLanguage.Text("ScreenLaunchTheGameOn")
            + (detected is null ? UiLanguage.Text("ScreenTheRecommendedResolution") : $"{detected.TargetWidth} × {detected.TargetHeight}")
            + UiLanguage.Text("ScreenAndConfirmDisplayDetection"));
        var read = FxButton(UiLanguage.Text("ScreenReadResolutionFromLast"), "ReadRuntimeEvidence", (_, _) => ReadRuntimeEvidence(), !_busy && _report is not null); _content.Children.Add(read);
        if (_runtimeEvidence is not null)
        {
            var e = _runtimeEvidence;
            Card(UiLanguage.Text("ScreenLatestReshadeLog") + e.LogWrittenAt.LocalDateTime.ToString("dd MMM · HH:mm"),
                (e.Width is int w && e.Height is int h ? $"Risoluzione dichiarata: {w} × {h}." : UiLanguage.Text("ScreenResolutionCouldNotBe"))
                + (detected is not null && e.Width == detected.TargetWidth && e.Height == detected.TargetHeight ? UiLanguage.Text("ScreenMatchesTheSelectedDisplay") : UiLanguage.Text("ScreenCompareTheVideoMenu"))
                + (e.ShaderCompiled ? UiLanguage.Text("ScreenGamepanelShaderCompiled") : UiLanguage.Text("ScreenTheLogDoesNot")));
        }
        Details(UiLanguage.Text("ScreenCompatibilityAndExistingFiles"), "Il pacchetto originale proviene dal repository ufficiale ThirteenAG, con dimensione e SHA-256 fissati. Il fix usa un ASI loader separato da ReShade. DLL dinput8/version/winmm/dsound preesistenti, cartelle scripts con mod o wrapper sconosciuti bloccano l'installazione. La build reale di speed2.exe va collaudata: il fix modifica il gioco in memoria e non riscrive l'EXE. La combinazione ReShade + fix non è ancora collaudata sul tuo PC.");
        Details(UiLanguage.Text("ScreenFilesAffectedByThe"), "Si installano quattro file: dinput8.dll, scripts/NFSUnderground2.WidescreenFix.asi, il relativo .dat e .ini. La configurazione abilita correzioni HUD/FOV e nasconde il bordo di 1 pixel legato a MSAA. Le opzioni per lettore ottico, salvataggi/registro, camera e controller sono disabilitate. Non sono inclusi texture pack, modelli nuovi, ray tracing, DLSS o HDR. La firma di GamePanel e la fiducia Windows dei componenti rimangono da risolvere.");
    }
    private async Task PrepareScreenAsync(bool remove)
    {
        if (_report is null) return; var report = _report; _screenPlan = null; InvalidateResolution();
        await RunFxTaskAsync(async (token, progress) =>
        {
            if (remove) return _widescreen.PrepareRemove(report, token);
            var package = await _wideSource.PrepareAsync(token, progress); return _widescreen.PrepareWidescreen(report, package, token);
        }, plan => { _screenPlan = plan; _screenMessage = UiLanguage.Text("ScreenPreviewReadyTheGame"); }, UiLanguage.Text("ScreenPreparingWidescreenFix"));
    }
    private async Task ApplyScreenAsync()
    {
        var plan = _screenPlan; var report = _report; if (plan is null || report is null) return;
        await RunFxTaskAsync((token, progress) =>
        {
            if (!plan.Removing) CreateProtectedBackup(report, token, progress);
            return Task.FromResult(_widescreen.Execute(plan, token, progress));
        }, state =>
        {
            _screenPlan = null; _screenState = new(state, false, "");
            _screenMessage = state.Installed ? UiLanguage.Text("ScreenFixInstalledSelectThe")
                : UiLanguage.Text("ScreenWidescreenFixRemoved") + (state.PreservedFiles.Count > 0 ? UiLanguage.Text("ScreenModifiedIniKept") : "");
        }, UiLanguage.Text("ScreenApplyingWidescreenFix"), preserveUserData: true);
    }
    private async Task RecoverScreenAsync(bool rollback)
    {
        if (_report is null) return; var path = _report.ExecutablePath;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_widescreen.Recover(path, rollback, token, progress)), state =>
        { _screenState = new(state, false, ""); _screenPlan = null; _screenMessage = rollback ? UiLanguage.Text("ScreenDisplayOperationCanceled") : UiLanguage.Text("ScreenDisplayOperationCompleted"); }, UiLanguage.Text("ScreenRecoveringDisplayProfile"), preserveUserData: true);
    }
    private void ReadRuntimeEvidence()
    {
        if (_report is null) return;
        try { _runtimeEvidence = RuntimeEvidence.Read(_report.ExecutablePath); _screenMessage = UiLanguage.Text("ScreenReadTheLocalLog"); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { _runtimeEvidence = null; _screenMessage = UiLanguage.Text("ScreenLogCouldNotBe") + e.Message; }
        Render();
    }
}
