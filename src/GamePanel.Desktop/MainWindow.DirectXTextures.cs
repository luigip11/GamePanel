using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly DirectXTextureProfileService _directX = new(ReShadeProfileService.DefaultStore);
    private readonly DirectXTextureSource _directXSource = new();
    private readonly DirectXTextureReplacementService _directXReplacements = new(ReShadeProfileService.DefaultStore);
    private DirectXTextureStatus? _directXState;
    private DirectXTexturePlan? _directXPlan;
    private IReadOnlyList<DirectXTextureCapture> _directXCaptures = [];
    private IReadOnlyList<DirectXTextureReplacement> _directXInstalled = [];
    private string _directXMessage = UiLanguage.Text("DirectXTexturesPrepareTheComponentThen");
    private string _directXSelectedHash = "";
    private string _directXReplacementPath = "";
    private bool _directXReadFailed;
    private string _directXCaptureNote = "";
    private bool _directXReplacementPending;

    private bool CanPrepareDirectX => !_busy && _report is not null && !_directXReadFailed
        && !_directXReplacementPending && _directXState is not null && _directXState.Pending != true && _assetState?.Pending != true
        && _fxState?.Pending != true && _screenState?.Pending != true;

    private void ResetDirectXTextures()
    {
        _directXState = null; _directXPlan = null; _directXCaptures = []; _directXInstalled = [];
        _directXSelectedHash = ""; _directXReplacementPath = ""; _directXReadFailed = false; _directXCaptureNote = ""; _directXReplacementPending = false;
        _directXMessage = UiLanguage.Text("DirectXTexturesPrepareTheComponentThen");
    }

    private async Task RefreshDirectXTexturesAsync(string executablePath)
    {
        var report = _report;
        try
        {
            var snapshot = await Task.Run(() => ReadDirectXUiSnapshot(executablePath, report));
            if (_closing) return;
            ApplyDirectXUiSnapshot(snapshot);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            _directXReadFailed = true; _directXCaptures = []; _directXInstalled = [];
            _directXMessage = UiLanguage.Text("DirectXTexturesCheckDirectxStatus") + e.Message;
        }
    }

    private sealed record DirectXUiSnapshot(DirectXTextureStatus State, DirectXTextureCaptureScan Scan, IReadOnlyList<DirectXTextureReplacement> Installed, bool ReplacementPending);

    private DirectXUiSnapshot ReadDirectXUiSnapshot(string executablePath, GameReport? report, CancellationToken token = default)
    {
        var state = _directX.Status(executablePath);
        var scan = state.Installed && !state.Pending ? DirectXTextureData.InspectCaptures(state.ResourceRoot, token) : new([], [], false);
        var replacementPending = state.Installed && !state.Pending && report is not null
            && _directXReplacements.HasPending(report, state.ResourceRoot);
        IReadOnlyList<DirectXTextureReplacement> installed = state.Installed && !state.Pending && !replacementPending && report is not null
            && string.Equals(report.ExecutablePath, executablePath, StringComparison.OrdinalIgnoreCase)
            ? _directXReplacements.ListInstalled(report, state.ResourceRoot, token) : [];
        return new(state, scan, installed, replacementPending);
    }

    private void ApplyDirectXUiSnapshot(DirectXUiSnapshot snapshot)
    {
        _directXState = snapshot.State; _directXCaptures = snapshot.Scan.Captures; _directXInstalled = snapshot.Installed;
        _directXReadFailed = false; _directXMessage = snapshot.State.Message; _directXReplacementPending = snapshot.ReplacementPending;
        _directXCaptureNote = (snapshot.Scan.Warnings.Count > 0 ? UiLanguage.Format("DirectXTexturesSnapshotScanWarningsCount", snapshot.Scan.Warnings.Count) : "")
            + (snapshot.Scan.WasLimited ? UiLanguage.Text("DirectXTexturesThisManualListIs") : "");
        if (!_directXCaptures.Any(c => c.Hash == _directXSelectedHash)) _directXSelectedHash = "";
    }

    private void RenderDirectXTextures()
    {
        var body = new StackPanel();
        body.Children.Add(DesignSystem.Chip(UiLanguage.Text("DirectXTexturesDirectxExperimental"), Accent));
        var title = Text(UiLanguage.Text("DirectXTexturesDiagnosticsAndManualReplacements"), 24, Ink, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(title);
        body.Children.Add(Text(UiLanguage.Text("DirectXTexturesTextureToolkitInterceptsDirectx"), 13, Muted));
        var message = Text(_directXMessage, 13, Ink);
        message.Margin = new Thickness(0, 12, 0, 12);
        System.Windows.Automation.AutomationProperties.SetAutomationId(message, "DirectXTextureStatus");
        body.Children.Add(message);
        if (_directXReadFailed)
        {
            body.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesRefreshDirectxStatus"), "RereadDirectXTextures", async (_, _) => await RefreshDirectXCaptureListAsync(), !_busy && _report is not null));
            _content.Children.Add(AssetPanel(body, 20)); return;
        }


        if (_directXState?.Pending == true)
        {
            body.Children.Add(Text(UiLanguage.Text("DirectXTexturesOperationInterruptedCloseThe"), 13, Muted));
            var recovery = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            recovery.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesResumeDirectxOperation"), "ResumeDirectXTextures", async (_, _) => await RecoverDirectXTexturesAsync(false), !_busy && _report is not null));
            recovery.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesCancelAndRecoverFiles"), "RollbackDirectXTextures", async (_, _) => await RecoverDirectXTexturesAsync(true), !_busy && _report is not null));
            body.Children.Add(recovery); _content.Children.Add(AssetPanel(body, 20)); return;
        }

        if (_directXReplacementPending)
        {
            body.Children.Add(Text(UiLanguage.Text("DirectXTexturesADdsReplacementWas"), 13, Muted));
            var recovery = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            recovery.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesResumeDdsReplacement"), "ResumeDirectXReplacement", async (_, _) => await RecoverDirectXReplacementAsync(false), !_busy && _report is not null));
            recovery.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesCancelAndRecoverDds"), "RollbackDirectXReplacement", async (_, _) => await RecoverDirectXReplacementAsync(true), !_busy && _report is not null));
            body.Children.Add(recovery); _content.Children.Add(AssetPanel(body, 20)); return;
        }

        var reason = _report is null ? UiLanguage.Text("DirectXTexturesSelectAndAnalyzeUnderground") : DirectXTextureCatalog.CheckGame(_report);
        if (reason is null && _screenState?.State?.Installed != true)
            reason = UiLanguage.Text("DirectXTexturesApplyTheManagedWidescreen");
        if (reason is null && _assetState?.State?.Packs.Any(p => p.Manifest.Kind == "Textures") == true)
            reason = UiLanguage.Text("DirectXTexturesRemoveTexwizardTexturePacks");
        if (_directXState?.Installed != true)
        {
            var prepare = FxButton(UiLanguage.Text("DirectXTexturesPreviewDirectxTextures"), "PrepareDirectXTextures", async (_, _) => await PrepareDirectXTexturesAsync(), CanPrepareDirectX && reason is null);
            prepare.Background = Accent; prepare.Foreground = BackgroundBrush; prepare.BorderBrush = Accent;
            body.Children.Add(prepare);
            if (reason is not null) { var hint = Text(reason, 12, Muted); hint.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(hint); }
            body.Children.Add(Text(UiLanguage.Text("DirectXTexturesTheDownloadPreparesA"), 12, Muted));
        }
        else
        {
            body.Children.Add(DesignSystem.Chip(_directXState.InjectionEnabled == true ? UiLanguage.Text("DirectXTexturesActiveReplacements") : UiLanguage.Text("DirectXTexturesFirstTestCapture"), Accent));
            var steps = Text(UiLanguage.Text("DirectXTexturesAfterUsingDumpAll"), 13, Muted);
            steps.LineHeight = 22; steps.Margin = new Thickness(0, 12, 0, 12); body.Children.Add(steps);
            var actions = new WrapPanel();
            actions.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesRefreshCaptures"), "RefreshDirectXCaptures", async (_, _) => await RefreshDirectXCaptureListAsync(), CanPrepareDirectX));
            actions.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesOpenTextureFolder"), "OpenDirectXTextureFolder", (_, _) => OpenDirectXTextureFolder(), !_busy && !_directXReadFailed));
            actions.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesPreviewComponentRemoval"), "PrepareRemoveDirectXTextures", async (_, _) => await PrepareDirectXRemovalAsync(), CanPrepareDirectX));
            body.Children.Add(actions);
            if (_directXState.InjectionEnabled == true)
                body.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesPreviewDisablingReplacements"), "DisableDirectXInjection", async (_, _) => await PrepareDirectXSettingsAsync(false), CanPrepareDirectX));
            else
                body.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesPreviewEnablingReplacements"), "EnableDirectXInjection", async (_, _) => await PrepareDirectXSettingsAsync(true), CanPrepareDirectX && _directXInstalled.Count > 0));
            var counts = Text(UiLanguage.Format("DirectXTexturesDirectxcapturesCountVerifiedCaptures", _directXCaptures.Count, _directXInstalled.Count), 12, Muted);
            counts.Margin = new Thickness(0, 12, 0, 0); body.Children.Add(counts);
            if (_directXCaptureNote.Length > 0) { var note = Text(_directXCaptureNote, 12, Muted); note.Margin = new Thickness(0, 8, 0, 0); body.Children.Add(note); }

        }
        _content.Children.Add(AssetPanel(body, 20));
        RenderDirectXPlan();
        if (_directXState?.Installed == true && !_directXReadFailed) RenderDirectXCaptureSelection();
    }

    private void RenderDirectXPlan()
    {
        if (_directXPlan is not { } plan) return;
        var body = new StackPanel(); body.Children.Add(DesignSystem.Chip(UiLanguage.Text("DirectXTexturesDirectxPreview"), Accent));
        var title = Text(plan.Action, 19, Ink, FontWeights.SemiBold); title.Margin = new Thickness(0, 10, 0, 8); body.Children.Add(title);
        body.Children.Add(Text(plan.Changes.Count == 0 ? UiLanguage.Text("DirectXTexturesTheFilesAlreadyMatch") : string.Join("\n", plan.Changes.Select(c =>
            $"{(c.AfterSha256 is null ? UiLanguage.Text("DirectXTexturesRemove") : c.BeforeSha256 is null ? UiLanguage.Text("DirectXTexturesAdd") : "Aggiorna")} · {c.Path}")), 12, Muted));
        var hint = Text(UiLanguage.Text("DirectXTexturesCapturesAndPersonalTextures"), 12, Muted);
        hint.Margin = new Thickness(0, 12, 0, 12); body.Children.Add(hint);
        var actions = new WrapPanel();
        var apply = FxButton(UiLanguage.Text("DirectXTexturesConfirmDirectxChanges"), "ApplyDirectXTexturePlan", async (_, _) => await ApplyDirectXPlanAsync(), CanPrepareDirectX);
        apply.Background = Accent; apply.Foreground = BackgroundBrush; apply.BorderBrush = Accent; actions.Children.Add(apply);
        actions.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesDiscardPreview"), "DiscardDirectXTexturePlan", (_, _) => { _directXPlan = null; _directXMessage = UiLanguage.Text("DirectXTexturesDirectxPreviewDiscarded"); Render(); }, !_busy));
        body.Children.Add(actions); _content.Children.Add(AssetPanel(body, 20));
    }

    private void RenderDirectXCaptureSelection()
    {
        if (_directXCaptures.Count == 0)
        {
            Card(UiLanguage.Text("DirectXTexturesCapturesForManualDiagnostics"), UiLanguage.Text("DirectXTexturesNoVerifiedDdsCaptures"));
            return;
        }
        var body = new StackPanel(); body.Children.Add(Text(UiLanguage.Text("DirectXTexturesOneSurfaceAtA"), 20, Ink, FontWeights.SemiBold));
        var description = Text(UiLanguage.Text("DirectXTexturesChooseACaptureYou"), 13, Muted);
        description.Margin = new Thickness(0, 8, 0, 12); body.Children.Add(description);
        var picker = new ComboBox { Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(10), MinHeight = 40,
            Background = DesignSystem.Panel, Foreground = Ink, BorderBrush = DesignSystem.Line, IsEnabled = CanPrepareDirectX };
        System.Windows.Automation.AutomationProperties.SetAutomationId(picker, "DirectXCapturedTexture");
        System.Windows.Automation.AutomationProperties.SetName(picker, UiLanguage.Text("DirectXTexturesCapturedTextureToReplace"));
        foreach (var capture in _directXCaptures)
            picker.Items.Add(new ComboBoxItem { Tag = capture.Hash, Content = $"{capture.Hash} · {capture.Info.Width} × {capture.Info.Height} · {capture.Info.Format}", Foreground = Ink, Background = DesignSystem.Panel });
        picker.SelectedItem = picker.Items.OfType<ComboBoxItem>().FirstOrDefault(i => string.Equals(i.Tag as string, _directXSelectedHash, StringComparison.Ordinal));
        body.Children.Add(picker);
        var selected = Text(_directXSelectedHash.Length == 0 ? UiLanguage.Text("DirectXTexturesSelectACaptureBefore") : UiLanguage.Text("DirectXTexturesSelectedTexture") + _directXSelectedHash, 12, Muted);
        selected.Margin = new Thickness(0, 0, 0, 10); body.Children.Add(selected);
        var replacement = Text(_directXReplacementPath.Length == 0 ? UiLanguage.Text("DirectXTexturesNoReplacementDdsSelected") : UiLanguage.Text("DirectXTexturesSelectedDds") + Path.GetFileName(_directXReplacementPath), 12, Muted);
        body.Children.Add(replacement);
        var previews = CreateDirectXPreviewPair(out var originalPreview, out var replacementPreview);
        previews.Margin = new Thickness(0, 12, 0, 0); body.Children.Add(previews);
        _ = PopulateDirectXPreviewsAsync(originalPreview, replacementPreview, _directXSelectedHash, _directXReplacementPath);
        var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        var choose = FxButton(UiLanguage.Text("DirectXTexturesChooseReplacementDds"), "ChooseDirectXReplacement", (_, _) => SelectDirectXReplacement(), CanPrepareDirectX);
        var install = FxButton(UiLanguage.Text("DirectXTexturesLinkAndSaveReplacement"), "InstallDirectXReplacement", async (_, _) => await InstallDirectXReplacementAsync(), CanPrepareDirectX && _directXSelectedHash.Length > 0 && _directXReplacementPath.Length > 0);
        install.Background = Accent; install.Foreground = BackgroundBrush;
        var remove = FxButton(UiLanguage.Text("DirectXTexturesRemoveSelectedReplacement"), "RemoveDirectXReplacement", async (_, _) => await RemoveDirectXReplacementAsync(), CanPrepareDirectX && _directXInstalled.Any(r => r.Hash == _directXSelectedHash));
        picker.SelectionChanged += (_, _) =>
        {
            _directXSelectedHash = (picker.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
            selected.Text = _directXSelectedHash.Length == 0 ? UiLanguage.Text("DirectXTexturesSelectACaptureBefore") : UiLanguage.Text("DirectXTexturesSelectedTexture") + _directXSelectedHash;
            install.IsEnabled = CanPrepareDirectX && _directXSelectedHash.Length > 0 && _directXReplacementPath.Length > 0;
            remove.IsEnabled = CanPrepareDirectX && _directXInstalled.Any(r => r.Hash == _directXSelectedHash);
            _ = PopulateDirectXPreviewsAsync(originalPreview, replacementPreview, _directXSelectedHash, _directXReplacementPath);
        };
        actions.Children.Add(choose);
        actions.Children.Add(FxButton(UiLanguage.Text("DirectXTexturesUseGamepanelKAsphalt"), "ChooseDirectXAsphaltSample", async (_, _) => await SelectDirectXAsphaltSampleAsync(), CanPrepareDirectX));
        actions.Children.Add(install); actions.Children.Add(remove); body.Children.Add(actions);
        var hint = Text(UiLanguage.Text("DirectXTexturesSaveOneReplacementFor"), 12, Muted);
        hint.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(hint); _content.Children.Add(AssetPanel(body, 20));
    }

    private async Task PrepareDirectXTexturesAsync()
    {
        var report = _report; if (!CanPrepareDirectX || report is null) return;
        ClearAssetAndDirectXPlans();
        await RunFxTaskAsync(async (token, progress) =>
        {
            var component = await _directXSource.PrepareAsync(token, progress);
            return _directX.PrepareInstall(report, component, token);
        }, plan => { _directXPlan = plan; _directXMessage = UiLanguage.Text("DirectXTexturesVerifiedComponentCachedReview"); }, UiLanguage.Text("DirectXTexturesPreparingDirectxTexturesGame"));
    }

    private async Task PrepareDirectXRemovalAsync()
    {
        var report = _report; if (!CanPrepareDirectX || report is null) return;
        ClearAssetAndDirectXPlans();
        await RunFxTaskAsync((token, _) => Task.FromResult(_directX.PrepareRemove(report, token)), plan =>
        { _directXPlan = plan; _directXMessage = UiLanguage.Text("DirectXTexturesRemovalReadyCapturesAnd"); }, UiLanguage.Text("DirectXTexturesPreparingDirectxComponentRemoval"));
    }

    private async Task PrepareDirectXSettingsAsync(bool enabled)
    {
        var report = _report; if (!CanPrepareDirectX || report is null) return;
        if (enabled && _directXInstalled.Count == 0) return;
        ClearAssetAndDirectXPlans();
        await RunFxTaskAsync((token, _) => Task.FromResult(_directX.PrepareSettings(report, enabled, token)), plan =>
        { _directXPlan = plan; _directXMessage = enabled ? UiLanguage.Text("DirectXTexturesReplacementActivationReadyConfirm") : UiLanguage.Text("DirectXTexturesDisablingIsReadyConfirm"); }, UiLanguage.Text("DirectXTexturesPreparingDirectxSettings"));
    }

    private async Task ApplyDirectXPlanAsync()
    {
        var plan = _directXPlan; var report = _report; if (!CanPrepareDirectX || plan is null || report is null) return;
        _directXPlan = null;
        await RunFxTaskAsync((token, progress) =>
        {
            if (plan.Changes.Count > 0) CreateProtectedBackup(report, token, progress);
            _directX.Execute(plan, token, progress);
            return Task.FromResult(_directX.Status(report.ExecutablePath));
        }, state => { _directXState = state; _directXMessage = state.Installed ? UiLanguage.Text("DirectXTexturesDirectxComponentReadyLaunch") : UiLanguage.Text("DirectXTexturesDirectxComponentRemovedCaptures"); }, UiLanguage.Text("DirectXTexturesApplyingApprovedDirectxChanges"), preserveUserData: true);
    }

    private async Task RecoverDirectXTexturesAsync(bool rollback)
    {
        var report = _report; if (_busy || report is null) return;
        _directXPlan = null;
        await RunFxTaskAsync((token, progress) =>
        {
            _directX.Recover(report.ExecutablePath, rollback, token, progress);
            return Task.FromResult(_directX.Status(report.ExecutablePath));
        }, state => { _directXState = state; _directXReadFailed = false; _directXMessage = rollback ? UiLanguage.Text("DirectXTexturesPreviousDirectxStateRestored") : UiLanguage.Text("DirectXTexturesDirectxOperationCompleted"); }, UiLanguage.Text("DirectXTexturesRecoveringDirectxOperation"), preserveUserData: true);
    }

    private async Task RefreshDirectXCaptureListAsync()
    {
        var report = _report;
        if (_busy || report is null || _assetState?.Pending == true || _fxState?.Pending == true || _screenState?.Pending == true) return;
        _directXPlan = null;
        await RunFxTaskAsync((token, _) => Task.FromResult(ReadDirectXUiSnapshot(report.ExecutablePath, report, token)), snapshot =>
        {
            ApplyDirectXUiSnapshot(snapshot);
            if (snapshot.State.Installed)
                _directXMessage = snapshot.Scan.Captures.Count == 0 ? UiLanguage.Text("DirectXTexturesNoVerifiedCapturesSave") : UiLanguage.Format("DirectXTexturesSnapshotScanCapturesCount", snapshot.Scan.Captures.Count);
        }, UiLanguage.Text("DirectXTexturesReadingDirectxCapturesGame"));
    }

    private void OpenDirectXTextureFolder()
    {
        if (_busy || _directXReadFailed || _directXState?.Installed != true) return;
        try
        {
            var root = _directXState.ResourceRoot;
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException(UiLanguage.Text("DirectXTexturesTheTextureFolderDoes"));
            Process.Start(new ProcessStartInfo(root) { UseShellExecute = true });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        { _directXMessage = e.Message; Render(); }
    }

    private void SelectDirectXReplacement()
    {
        if (!CanPrepareDirectX) return;
        var picker = new OpenFileDialog { Title = UiLanguage.Text("DirectXTexturesSelectAReplacementDds"), Filter = UiLanguage.Text("DirectXTexturesDdsTextureDdsDds"), CheckFileExists = true, Multiselect = false };
        if (picker.ShowDialog(this) != true) return;
        _directXReplacementPath = picker.FileName; _directXPlan = null; Render();
    }

    private async Task SelectDirectXAsphaltSampleAsync()
    {
        if (!CanPrepareDirectX) return;
        await RunFxTaskAsync((_, _) => Task.FromResult(DirectXAsphaltSample.GetVerifiedPath()), path =>
        { _directXReplacementPath = path; _directXPlan = null; _directXMessage = UiLanguage.Text("DirectXTexturesGamepanelKAsphaltSelected"); }, UiLanguage.Text("DirectXTexturesVerifyingGamepanelKAsphalt"));
    }

    private async Task RecoverDirectXReplacementAsync(bool rollback)
    {
        var report = _report; var state = _directXState;
        if (_busy || report is null || state?.Installed != true) return;
        _directXPlan = null;
        await RunFxTaskAsync((token, _) =>
        {
            _directXReplacements.Recover(report, state.ResourceRoot, rollback, token);
            return Task.FromResult(ReadDirectXUiSnapshot(report.ExecutablePath, report, token));
        }, snapshot => { ApplyDirectXUiSnapshot(snapshot); _directXMessage = rollback ? UiLanguage.Text("DirectXTexturesDdsReplacementCanceledAnd") : UiLanguage.Text("DirectXTexturesDdsReplacementCompleted"); }, UiLanguage.Text("DirectXTexturesRecoveringDdsReplacement"), preserveUserData: true);
    }

    private async Task InstallDirectXReplacementAsync()
    {
        var report = _report; var state = _directXState; var hash = _directXSelectedHash; var path = _directXReplacementPath;
        if (!CanPrepareDirectX || report is null || state?.Installed != true || hash.Length == 0 || path.Length == 0) return;
        var prompt = UiLanguage.Text("DirectXTexturesLink") + Path.GetFileName(path) + UiLanguage.Text("DirectXTexturesToTexture") + hash + UiLanguage.Text("DirectXTexturesTheCopyWillBe");
        if (MessageBox.Show(this, prompt, UiLanguage.Text("DirectXTexturesConfirmTextureLink"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        ClearAssetAndDirectXPlans();
        await RunFxTaskAsync((token, _) =>
        {
            _directXReplacements.Install(report, state.ResourceRoot, hash, path, token);
            return Task.FromResult(_directXReplacements.ListInstalled(report, state.ResourceRoot, token));
        }, installed => { _directXInstalled = installed; _directXReplacementPath = ""; _directXMessage = UiLanguage.Text("DirectXTexturesReplacementSavedPrepareActivation"); }, UiLanguage.Text("DirectXTexturesSavingDdsReplacementIn"), preserveUserData: true);
    }

    private async Task RemoveDirectXReplacementAsync()
    {
        var report = _report; var state = _directXState; var hash = _directXSelectedHash;
        if (!CanPrepareDirectX || report is null || state?.Installed != true || hash.Length == 0) return;
        if (MessageBox.Show(this, UiLanguage.Text("DirectXTexturesRemoveTheManagedReplacement") + hash + UiLanguage.Text("DirectXTexturesTheOriginalCaptureWill"), UiLanguage.Text("DirectXTexturesConfirmTextureRemoval"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        ClearAssetAndDirectXPlans();
        await RunFxTaskAsync((token, _) =>
        {
            _directXReplacements.Remove(report, state.ResourceRoot, hash, token);
            return Task.FromResult(_directXReplacements.ListInstalled(report, state.ResourceRoot, token));
        }, installed => { _directXInstalled = installed; _directXMessage = UiLanguage.Text("DirectXTexturesReplacementRemovedTheOriginal"); }, UiLanguage.Text("DirectXTexturesRemovingManagedDdsReplacement"), preserveUserData: true);
    }

    private void ClearAssetAndDirectXPlans()
    { _directXPlan = null; _assetPlan = null; _assetPackage = null; }
}
