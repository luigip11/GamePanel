using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly DirectXTextureBatchService _automaticTextures = new(ReShadeProfileService.DefaultStore);
    private readonly SmolModelSource _smolSource = new();
    private readonly SmolModelPackBuilder _smolBuilder = new();
    private PreparedSmolModels? _preparedSmol;
    private AssetPlan? _smolPlan;
    private string _smolMessage = UiLanguage.Text("AutomaticAssetsPartialSmolFixesFor");
    private AssetFeedback _smolFeedback;
    private string _smolFeedbackTitle = "";
    private AssetFeedback _automaticTextureFeedback;
    private string _automaticTextureFeedbackTitle = "";
    private PreparedDirectXBatch? _preparedTextures;
    private bool _acceptLimitedTextures;
    private string _automaticTextureMessage = UiLanguage.Text("AutomaticAssetsPrepareSavedCapturesTogether");

    private void ClearAutomaticAssetFeedback()
    {
        _automaticTextureFeedback = AssetFeedback.None;
        _smolFeedback = AssetFeedback.None;
    }

    private void ResetAutomaticAssets()
    {
        _preparedTextures = null; _acceptLimitedTextures = false;
        _automaticTextureFeedback = AssetFeedback.None;
        _automaticTextureMessage = UiLanguage.Text("AutomaticAssetsPrepareSavedCapturesTogether");
        ResetSmolModels();
    }

    private void RenderAutomaticTextures()
    {
        var body = new StackPanel();
        body.Children.Add(DesignSystem.Chip(UiLanguage.Text("AutomaticAssetsPrepareReviewInstall"), Accent));
        var title = Text(UiLanguage.Text("AutomaticAssetsAutomaticTexturesFromCaptures"), 24, Ink, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(title);
        body.Children.Add(Text(UiLanguage.Text("AutomaticAssetsUpscalesCapturedDdsFiles"), 13, Muted));
        var status = Text(_automaticTextureMessage, 13, Ink); status.Margin = new Thickness(0, 12, 0, 12);
        System.Windows.Automation.AutomationProperties.SetAutomationId(status, "AutomaticTextureStatus");
        body.Children.Add(_automaticTextureFeedback == AssetFeedback.None ? status
            : AssetFeedbackCard(_automaticTextureFeedback, _automaticTextureFeedbackTitle, status));
        var installed = _directXState?.Installed == true;
        if (!installed) body.Children.Add(Text(UiLanguage.Text("AutomaticAssetsInstallTheComponentWith"), 12, Muted));
        if (_preparedTextures is { } prepared)
        {
            var summary = Text(UiLanguage.Format("AutomaticAssetsPreparedFilescountTexturesReady", prepared.FilesCount, prepared.OutputBytes / (1024d * 1024d), prepared.SkippedCount) + (prepared.WasLimited ? UiLanguage.Text("AutomaticAssetsPartialPreparation") : ""), 14, Ink, FontWeights.SemiBold);
            summary.Margin = new Thickness(0, 8, 0, 8); body.Children.Add(summary);
            System.Windows.Automation.AutomationProperties.SetAutomationId(summary, "AutomaticTextureSummary");
            if (prepared.Warnings.Count > 0)
            {
                var warnings = Text(string.Join("\n", prepared.Warnings), 12, Muted);
                body.Children.Add(new ScrollViewer { Content = warnings, MaxHeight = 130, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            }
            if (prepared.WasLimited)
            {
                var accept = new CheckBox { Content = UiLanguage.Text("AutomaticAssetsAcceptThePartialBatch"), IsChecked = _acceptLimitedTextures, Foreground = Ink, Margin = new Thickness(0, 10, 0, 10), IsEnabled = !_busy };
                System.Windows.Automation.AutomationProperties.SetAutomationId(accept, "AcceptLimitedAutomaticTextures");
                accept.Checked += (_, _) => { _acceptLimitedTextures = true; Render(); };
                accept.Unchecked += (_, _) => { _acceptLimitedTextures = false; Render(); };
                body.Children.Add(accept);
            }
        }
        var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        actions.Children.Add(FxButton(UiLanguage.Text("AutomaticAssetsPrepareAllTextures"), "PrepareAllDirectXTextures", async (_, _) => await PrepareAllDirectXTexturesAsync(), CanPrepareDirectX && installed));
        var install = FxButton(UiLanguage.Text("AutomaticAssetsInstallPreparedTextures"), "InstallAllDirectXTextures", async (_, _) => await InstallAllDirectXTexturesAsync(), CanPrepareDirectX && installed && _preparedTextures is { FilesCount: > 0 } && (!_preparedTextures.WasLimited || _acceptLimitedTextures));
        install.Background = Accent; install.Foreground = BackgroundBrush; install.BorderBrush = Accent; actions.Children.Add(install); body.Children.Add(actions);
        var hint = Text(UiLanguage.Text("AutomaticAssetsPreparationUsesGamepanelS"), 12, Muted);
        hint.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(hint);
        _content.Children.Add(AssetPanel(body, 20));
    }

    private async Task PrepareAllDirectXTexturesAsync()
    {
        var report = _report; var state = _directXState;
        if (!CanPrepareDirectX || report is null || state?.Installed != true) return;
        ClearAssetAndDirectXPlans(); _preparedTextures = null; _acceptLimitedTextures = false;
        _automaticTextureFeedback = AssetFeedback.None;
        _automaticTextureMessage = UiLanguage.Text("AutomaticAssetsPreparingCaptures");
        await RunFxTaskAsync((token, progress) => Task.FromResult(_automaticTextures.Prepare(report, state.ResourceRoot, token, progress)), prepared =>
        {
            _preparedTextures = prepared;
            _automaticTextureMessage = prepared.FilesCount == 0 ? UiLanguage.Text("AutomaticAssetsNoCompatibleCapturesTo")
                : UiLanguage.Text("AutomaticAssetsTexturesCachedReviewThe");
        }, UiLanguage.Text("AutomaticAssetsPreparingCapturedTexturesGame"));
    }

    private async Task InstallAllDirectXTexturesAsync()
    {
        var report = _report; var state = _directXState; var prepared = _preparedTextures;
        if (!CanPrepareDirectX || report is null || state?.Installed != true || prepared is null || prepared.FilesCount == 0 || (prepared.WasLimited && !_acceptLimitedTextures)) return;
        ClearAssetAndDirectXPlans();
        _automaticTextureFeedback = AssetFeedback.None;
        _automaticTextureMessage = UiLanguage.Text("AutomaticAssetsInstallingTextures");
        var succeeded = false;
        await RunFxTaskAsync((token, progress) =>
        {
            var result = _automaticTextures.Install(report, state.ResourceRoot, prepared, token, progress);
            var activated = false;
            if (!result.Cancelled && !token.IsCancellationRequested && !prepared.WasLimited && result.InstalledCount + result.AlreadyInstalledCount == result.TotalCount)
            {
                var plan = _directX.PrepareSettings(report, true, token);
                if (plan.Changes.Count > 0) CreateProtectedBackup(report, token, progress);
                _directX.Execute(plan, token, progress); activated = true;
            }
            return Task.FromResult((Result: result, Activated: activated, Snapshot: ReadDirectXUiSnapshot(report.ExecutablePath, report)));
        }, completed =>
        {
            succeeded = true;
            ApplyDirectXUiSnapshot(completed.Snapshot);
            _automaticTextureFeedback = completed.Activated ? AssetFeedback.Success : AssetFeedback.Attention;
            _automaticTextureFeedbackTitle = completed.Activated ? UiLanguage.Text("AutomaticAssetsTexturesInstalledAndEnabled")
                : completed.Result.Cancelled ? UiLanguage.Text("AutomaticAssetsInstallationInterrupted") : UiLanguage.Text("AutomaticAssetsPartialOrIncompleteInstallation");
            _automaticTextureMessage = completed.Result.Cancelled
                ? UiLanguage.Format("AutomaticAssetsInterruptedCompletedResultInstalledcount", completed.Result.InstalledCount, completed.Result.AlreadyInstalledCount)
                : UiLanguage.Format("AutomaticAssetsCompletedResultInstalledcountTextures", completed.Result.InstalledCount, completed.Result.AlreadyInstalledCount) + (completed.Activated ? UiLanguage.Text("AutomaticAssetsReplacementsEnabledLaunchThe") : prepared.WasLimited ? UiLanguage.Text("AutomaticAssetsPartialBatchSavedActivate") : UiLanguage.Text("AutomaticAssetsActivationIncompleteCheckDirectx"));
            _assetMessage = _automaticTextureMessage;
        }, UiLanguage.Text("AutomaticAssetsInstallingPreparedTexturesClose"), preserveUserData: true);
        if (!succeeded && !_closing)
        {
            _automaticTextureFeedback = AssetFeedback.Attention;
            _automaticTextureFeedbackTitle = UiLanguage.Text("AutomaticAssetsInstallationCouldNotBe");
            _automaticTextureMessage = _assetMessage;
            Render();
        }
    }

    private void ResetSmolModels()
    {
        _preparedSmol = null; _smolPlan = null;
        _smolFeedback = AssetFeedback.None;
        _smolMessage = UiLanguage.Text("AutomaticAssetsPartialSmolFixesFor");
    }

    private void RenderSmolModels()
    {
        var body = new StackPanel(); body.Children.Add(DesignSystem.Chip(UiLanguage.Text("AutomaticAssetsPartialSmolThreeCars"), Accent));
        var title = Text(UiLanguage.Text("AutomaticAssetsCarModelFixes"), 23, Ink, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(title);
        body.Children.Add(Text(UiLanguage.Text("AutomaticAssetsGolfLexusIsNissan"), 13, Muted));
        var status = Text(_smolMessage, 13, Ink); status.Margin = new Thickness(0, 12, 0, 12);
        System.Windows.Automation.AutomationProperties.SetAutomationId(status, "SmolModelStatus");
        body.Children.Add(_smolFeedback == AssetFeedback.None ? status
            : AssetFeedbackCard(_smolFeedback, _smolFeedbackTitle, status));
        if (_smolPlan is { } plan)
        {
            var summary = Text(UiLanguage.Format("AutomaticAssetsPreviewPlanChangesCount", plan.Changes.Count(c => c.BeforeSha256 != c.AfterSha256)), 14, Ink, FontWeights.SemiBold);
            summary.Margin = new Thickness(0, 0, 0, 8); body.Children.Add(summary);
            var files = Text(string.Join("\n", plan.Changes.Select(c => c.Path)), 12, Muted);
            body.Children.Add(new ScrollViewer { Content = files, MaxHeight = 130, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        }
        var actions = new WrapPanel();
        actions.Children.Add(FxButton(UiLanguage.Text("AutomaticAssetsDownloadAndPreviewCar"), "PrepareSmolModels", async (_, _) => await PrepareSmolModelsAsync(null), CanPrepareAssets));
        actions.Children.Add(FxButton(UiLanguage.Text("AutomaticAssetsChooseSmolArchive"), "SelectSmolArchive", async (_, _) => await SelectSmolArchiveAsync(), CanPrepareAssets));
        var install = FxButton(UiLanguage.Text("AutomaticAssetsInstallCarFixes"), "InstallSmolModels", async (_, _) => await InstallSmolModelsAsync(), CanPrepareAssets && _preparedSmol is not null && _smolPlan is not null);
        install.Background = Accent; install.Foreground = BackgroundBrush; install.BorderBrush = Accent; actions.Children.Add(install); body.Children.Add(actions);
        body.Children.Add(FxButton(UiLanguage.Text("AutomaticAssetsAuthorSSourceSmol"), "OpenSmolModelSource", (_, _) => OpenAssetSource(SmolModelSource.SourceUrl), !_busy));
        var hint = Text(UiLanguage.Text("AutomaticAssetsIfTheDownloadIs"), 12, Muted);
        hint.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(hint); _content.Children.Add(AssetPanel(body, 20));
    }

    private async Task SelectSmolArchiveAsync()
    {
        if (!CanPrepareAssets) return;
        var picker = new OpenFileDialog { Title = UiLanguage.Text("AutomaticAssetsSelectTheOriginalSmol"), Filter = UiLanguage.Text("AutomaticAssetsSmolArchiveRarRar"), CheckFileExists = true, Multiselect = false };
        if (picker.ShowDialog(this) == true) await PrepareSmolModelsAsync(picker.FileName);
    }

    private async Task PrepareSmolModelsAsync(string? archivePath)
    {
        var report = _report; if (!CanPrepareAssets || report is null) return;
        ClearAssetAndDirectXPlans(); _preparedSmol = null; _smolPlan = null;
        _smolFeedback = AssetFeedback.None;
        _smolMessage = UiLanguage.Text("AutomaticAssetsPreparingCarFixes");
        await RunFxTaskAsync(async (token, progress) =>
        {
            var archive = archivePath ?? await _smolSource.PrepareAsync(token, progress);
            var prepared = _smolBuilder.Prepare(report, archive, token, progress);
            SmolModelPackBuilder.VerifyForInstall(report, prepared, token);
            var plan = _assets.PrepareInstall(report, prepared.Package, token: token);
            return (Prepared: prepared, Plan: plan);
        }, result =>
        {
            _preparedSmol = result.Prepared; _smolPlan = result.Plan;
            _smolMessage = UiLanguage.Text("AutomaticAssetsArchiveAndOriginalsVerified");
        }, UiLanguage.Text("AutomaticAssetsPreparingSmolFixesGame"));
    }

    private async Task InstallSmolModelsAsync()
    {
        var report = _report; var prepared = _preparedSmol; var plan = _smolPlan;
        if (!CanPrepareAssets || report is null || prepared is null || plan is null) return;
        ClearAssetAndDirectXPlans();
        _smolFeedback = AssetFeedback.None;
        _smolMessage = UiLanguage.Text("AutomaticAssetsInstallingCarFixes");
        var succeeded = false;
        await RunFxTaskAsync((token, progress) =>
        {
            SmolModelPackBuilder.VerifyForInstall(report, prepared, token);
            if (plan.Changes.Count > 0) CreateProtectedBackup(report, token, progress);
            SmolModelPackBuilder.VerifyForInstall(report, prepared, token);
            return Task.FromResult(_assets.Execute(plan, token, progress));
        }, state =>
        {
            succeeded = true;
            _smolFeedback = AssetFeedback.Success;
            _smolFeedbackTitle = UiLanguage.Text("AutomaticAssetsCarFixesInstalled");
            _assetState = new(state, false, ""); _preparedSmol = null; _smolPlan = null;
            _smolMessage = UiLanguage.Text("AutomaticAssetsSmolFixesVerifiedFor");
            _assetMessage = _smolMessage;
        }, UiLanguage.Text("AutomaticAssetsInstallingThreeCarFixes"), preserveUserData: true);
        if (!succeeded && !_closing)
        {
            _smolFeedback = AssetFeedback.Attention;
            _smolFeedbackTitle = UiLanguage.Text("AutomaticAssetsInstallationCouldNotBe");
            _smolMessage = _assetMessage;
            Render();
        }
    }
}
