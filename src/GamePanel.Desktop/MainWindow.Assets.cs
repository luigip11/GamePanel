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
    private readonly AssetProfileService _assets = new(ReShadeProfileService.DefaultStore);
    private readonly AssetPackageImporter _assetImporter = new(Path.Combine(GamePanelPaths.Root, "AssetPacks"));
    private readonly TextureRuntimeSource _assetSource = new();
    private AssetStatus? _assetState;
    private AssetPlan? _assetPlan;
    private PreparedAssetPack? _assetPackage;
    private string _assetMessage = UiLanguage.Text("AssetsSelectAGameIn");
    private string _assetArchivePath = "";
    private string _assetPlanConfirmation = UiLanguage.Text("AssetsApplyPack");
    private Button? _assetApplyButton;
    private Border? _assetPreviewPanel;
    private TextBlock? _assetStatusText;
    private int _assetsTab;

    private void ResetAssets()
    {
        _assetsTab = 0; _assetsAdvancedExpanded = false;
        _assetState = null; _assetPlan = null; _assetPackage = null; _assetArchivePath = "";
        _assetMessage = UiLanguage.Text("AssetsAnalyzeTheGameTo");
        _assetPlanConfirmation = UiLanguage.Text("AssetsApplyPack");
        _assetsTab = 0;
        ResetAutomaticAssets();
        ResetDirectXTextures();
        ResetRemixTrial();
        ResetRemixPackage();
    }

    private async Task RefreshAssetsAsync(string executablePath)
    {
        try
        {
            var state = await Task.Run(() => _assets.Status(executablePath));
            if (!_closing) { _assetState = state; _assetMessage = state.Message; }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { _assetState = null; _assetMessage = UiLanguage.Text("AssetsAssetStateCouldNot") + e.Message; }
        await RefreshDirectXTexturesAsync(executablePath);
    }

    private bool CanPrepareAssets => !_busy && _report is not null && _assetState?.Pending != true
        && _fxState?.Pending != true && _screenState?.Pending != true && _directXState?.Pending != true && !_directXReplacementPending;

    private void RenderAssets()
    {
        _assetApplyButton = null;
        _assetPreviewPanel = null;
        Heading(UiLanguage.Text("AssetsGameGraphics"), _report is null ? UiLanguage.Text("AssetsChooseAGameTo")
            : UiLanguage.Text("AssetsProfilesAndComponentsFor") + GameName() + ".");
        var statusMessage = _assetState?.Pending != true && (_assetState?.State?.Packs.Count ?? 0) == 0
            && _assetMessage == _assetState?.Message ? UiLanguage.Text("AssetsAvailableFeaturesDependOn") : _assetMessage;
        var state = Text(statusMessage, 13, Muted);
        _assetStatusText = state;
        System.Windows.Automation.AutomationProperties.SetAutomationId(state, "AssetStatus");
        if (_automaticTextureFeedback == AssetFeedback.Success && _assetMessage == _automaticTextureMessage)
            _content.Children.Add(AssetFeedbackCard(AssetFeedback.Success, _automaticTextureFeedbackTitle, state));
        else if (_smolFeedback == AssetFeedback.Success && _assetMessage == _smolMessage)
            _content.Children.Add(AssetFeedbackCard(AssetFeedback.Success, _smolFeedbackTitle, state));
        else _content.Children.Add(AssetPanel(state, 14));

        if (_assetState?.Pending == true)
        {
            Card(UiLanguage.Text("AssetsOperationNeedsRecovery"), UiLanguage.Text("AssetsTheRecoveryRecordContains"));
            var recovery = new WrapPanel();
            recovery.Children.Add(FxButton(UiLanguage.Text("AssetsResumeAssetOperation"), "ResumeAssets", async (_, _) => await RecoverAssetsAsync(false), !_busy && _report is not null));
            recovery.Children.Add(FxButton(UiLanguage.Text("AssetsCancelAndRecoverFiles"), "RollbackAssets", async (_, _) => await RecoverAssetsAsync(true), !_busy && _report is not null));
            _content.Children.Add(recovery);
            Details(UiLanguage.Text("AssetsVerifiedRecovery"), UiLanguage.Text("AssetsBeforeWritingGamepanelChecks"));
            return;
        }

        if (_report is null) Card(UiLanguage.Text("AssetsChooseAGame"), UiLanguage.Text("AssetsOpenLibraryAndSelect"));
        if (_fxState?.Pending == true || _screenState?.Pending == true)
            Card(UiLanguage.Text("AssetsCompleteRecoveryFirst"), UiLanguage.Text("AssetsAnOperationWasInterrupted"));

        if (_directXState?.Pending == true || _directXReplacementPending)
        {
            RenderDirectXTextures();
            return;
        }

        var available = CaptureAssetContent(RenderAvailableAssets);
        var installed = CaptureAssetContent(() =>
        {
            if (_assetsTab == 1) RenderAssetPreview();
            RenderGraphicsComponentSummary();
            RenderInstalledAssets();
            RenderAssetHelp();
        });
        _content.Children.Add(CreateAssetTabs(available, installed));
    }

    private void RenderAvailableAssets()
    {
        RenderGraphicsSetup();
        if (!SelectedIsUnderground2 || SelectedIsRemix) return;
        var advancedContent = CaptureAssetContent(RenderAdvancedAssets);
        var advanced = new Expander
        {
            Header = UiLanguage.Text("AssetsAdvancedTexturesModelsAnd"),
            Content = advancedContent, Foreground = Ink, BorderBrush = DesignSystem.Line,
            Margin = new Thickness(0, 4, 0, 16), Padding = new Thickness(12),
            IsExpanded = _assetsAdvancedExpanded || _directXPlan is not null || _assetPlan is not null || _smolPlan is not null
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(advanced, "AssetsAdvancedTools");
        advanced.Expanded += (_, _) => _assetsAdvancedExpanded = true;
        advanced.Collapsed += (_, _) => _assetsAdvancedExpanded = false;
        _content.Children.Add(advanced);
    }

    private bool _assetsAdvancedExpanded;

    private void RenderAdvancedAssets()
    {
        if (!SelectedIsUnderground2 || SelectedIsRemix) return;
        RenderAutomaticTextures();
        RenderSmolModels();
        RenderDirectXTextures();

        var builtin = new StackPanel();
        builtin.Children.Add(DesignSystem.Chip(UiLanguage.Text("AssetsTexwizardSpecificBuilds"), Accent));
        var title = Text(UiLanguage.Text("AssetsKAsphalt"), 22, Ink, FontWeights.SemiBold); title.Margin = new Thickness(0, 12, 0, 8); builtin.Children.Add(title);
        builtin.Children.Add(Text(UiLanguage.Text("AssetsThreeOriginalRoadTextures"), 13, Muted));
        var builtinReason = _report is null ? UiLanguage.Text("AssetsSelectAndAnalyzeUnderground")
            : TextureRuntimeCatalog.CheckGame(_report);
        if (_directXState?.Installed == true)
            builtinReason = UiLanguage.Text("AssetsRemoveTheInstalledDirectx");
        if (builtinReason is null && _screenState?.State?.Installed != true)
            builtinReason = UiLanguage.Text("AssetsApplyTheManagedWidescreen");
        var builtinInstalled = _assetState?.State?.Packs.Any(p => p.Manifest.Id == "asphalt-hd") == true;
        var download = FxButton(builtinInstalled ? UiLanguage.Text("AssetsKAsphaltInstalledManage") : UiLanguage.Text("AssetsDownloadKAsphaltAnd"), "DownloadAsphaltPack", async (_, _) => await PrepareBuiltinAssetAsync(), CanPrepareAssets && builtinReason is null && !builtinInstalled);
        download.Margin = new Thickness(0, 14, 0, 0); download.Background = Accent; download.Foreground = BackgroundBrush; download.BorderBrush = Accent;
        builtin.Children.Add(download);
        if (builtinReason is not null) { var hint = Text(builtinReason, 12, Muted); hint.Margin = new Thickness(0, 10, 0, 0); builtin.Children.Add(hint); }
        _content.Children.Add(AssetPanel(builtin, 20));

        RenderAssetImport();
        RenderModelSourceCards();
        if (_assetsTab == 0) RenderAssetPreview();
    }

    private void RenderAssetHelp()
    {
        Details(UiLanguage.Text("AssetsProfilesAndComponents"), UiLanguage.Text("AssetsProfilesContainRendererSettings"));
        Details(UiLanguage.Text("AssetsCompatibility"), UiLanguage.Text("AssetsADllAloneDoes"));
        Details(UiLanguage.Text("AssetsRecoveryAndPersonalData"), UiLanguage.Text("AssetsPreviewChangesAndClose"));
    }

    private void RenderModelSourceCards()
    {
        var body = new StackPanel(); body.Children.Add(DesignSystem.Chip(UiLanguage.Text("AssetsRtxRemixSourcesAnd"), Accent));
        var title = Text(UiLanguage.Text("AssetsRemixSourcesAndComponents"), 21, Ink, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(title);
        var city = Text(UiLanguage.Text("AssetsBrowseTheAuthorS"), 13, Muted);
        city.Margin = new Thickness(0, 12, 0, 6); body.Children.Add(city);
        var sources = new WrapPanel();
        sources.Children.Add(FxButton(UiLanguage.Text("AssetsAuthorSProjectUnderground"), "OpenCityRemixSource", (_, _) => OpenAssetSource("https://www.moddb.com/mods/need-for-speed-underground-2-remix"), !_busy));
        sources.Children.Add(FxButton(UiLanguage.Text("AssetsRtxRemixAssetRepository"), "OpenCityRemixRepository", (_, _) => OpenAssetSource("https://github.com/Ekozmaster/NFSU2-RTX-Remix"), !_busy));
        sources.Children.Add(FxButton(UiLanguage.Text("AssetsAnalyzeRemixArchive"), "AnalyzeRemixArchive", async (_, _) => await AnalyzeRemixArchiveAsync(), !_busy));
        sources.Children.Add(FxButton(UiLanguage.Text("AssetsExportComponentsForVerification"), "ExportRemixComponents", async (_, _) => await ExportRemixComponentsAsync(), !_busy));
        body.Children.Add(sources);
        body.Children.Add(Text(_remixAuditMessage, 12, Muted));
        var hint = Text(UiLanguage.Text("AssetsSourceLinksOpenIn"), 12, Muted);
        hint.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(hint); _content.Children.Add(AssetPanel(body, 20));
    }

    private void OpenAssetSource(string url)
    {
        if (_busy) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        { _assetMessage = UiLanguage.Text("AssetsCouldNotOpenSource") + e.Message; Render(); }
    }

    private void RenderAssetImport()
    {
        var body = new StackPanel();
        body.Children.Add(Text(UiLanguage.Text("AssetsYourAssetPack"), 18, Ink, FontWeights.SemiBold));
        var intro = Text(UiLanguage.Text("AssetsImportAZipOf"), 13, Muted);
        intro.Margin = new Thickness(0, 8, 0, 12); body.Children.Add(intro);
        var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var archive = new TextBox
        {
            Text = _assetArchivePath, Foreground = Ink, Background = DesignSystem.Panel, BorderBrush = DesignSystem.Line,
            Padding = new Thickness(11, 10, 11, 10), MinHeight = 42, IsReadOnly = _busy,
            VerticalContentAlignment = VerticalAlignment.Center, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            ToolTip = UiLanguage.Text("AssetsPathToTheZip")
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(archive, "AssetPackagePath");
        System.Windows.Automation.AutomationProperties.SetName(archive, UiLanguage.Text("AssetsZipPackagePath"));
        var analyze = FxButton(UiLanguage.Text("AssetsAnalyzePackage"), "ImportAssetPackage", async (_, _) => await ImportAssetAsync(), CanPrepareAssets && !string.IsNullOrWhiteSpace(_assetArchivePath));
        archive.TextChanged += (_, _) =>
        {
            _assetArchivePath = archive.Text;
            if (_assetPlan is not null)
            {
                _assetPlan = null; _assetPackage = null;
                if (_assetPreviewPanel is not null) _assetPreviewPanel.Visibility = Visibility.Collapsed;
                _assetMessage = UiLanguage.Text("AssetsPathChangedAnalyzeThe");
                if (_assetStatusText is not null) _assetStatusText.Text = _assetMessage;
            }
            analyze.IsEnabled = CanPrepareAssets && !string.IsNullOrWhiteSpace(_assetArchivePath);
        };
        row.Children.Add(archive);
        var select = FxButton(UiLanguage.Text("AssetsChooseZip"), "SelectAssetPackage", (_, _) => SelectAssetPackage(), !_busy);
        select.Margin = new Thickness(8, 0, 0, 0); select.MinHeight = 42; Grid.SetColumn(select, 1); row.Children.Add(select); body.Children.Add(row);
        analyze.Margin = new Thickness(0, 12, 0, 0); body.Children.Add(analyze);
        var note = Text(UiLanguage.Text("AssetsTexturesRequireCompatibleUnderground"), 12, Muted);
        note.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(note);
        _content.Children.Add(AssetPanel(body, 20));
    }

    private void RenderAssetPreview()
    {
        if (_assetPlan is null) return;
        var plan = _assetPlan;
        var body = new StackPanel();
        body.Children.Add(DesignSystem.Chip(UiLanguage.Text("AssetsPreviewGameFilesUnchanged"), Accent));
        var name = Text(plan.Action + " · " + plan.PackName, 21, Ink, FontWeights.SemiBold); name.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(name);
        if (_assetPackage is not null)
        {
            var manifest = _assetPackage.Manifest;
            body.Children.Add(Text((manifest.Kind == "Textures" ? UiLanguage.Text("AssetsTextures") : UiLanguage.Text("AssetsModels")) + " · " + manifest.Files.Count + UiLanguage.Text("AssetsDeclaredFiles"), 13, Muted));
            var origin = Text(UiLanguage.Text("AssetsDeclaredMetadataAuthorUnverified"), 10, Muted, FontWeights.SemiBold); origin.Margin = new Thickness(0, 12, 0, 5); body.Children.Add(origin);
            body.Children.Add(Text(UiLanguage.Text("AssetsAuthor") + manifest.Author + UiLanguage.Text("AssetsSource") + manifest.SourceUrl, 12, Muted));
            var hash = Text(UiLanguage.Text("AssetsArchiveSha") + _assetPackage.ArchiveSha256, 11, Muted); hash.Margin = new Thickness(0, 6, 0, 0); body.Children.Add(hash);
        }
        var additions = plan.Changes.Count(c => c.BeforeSha256 is null && c.AfterSha256 is not null);
        var replacements = plan.Changes.Count(c => c.BeforeSha256 is not null && c.AfterSha256 is not null);
        var removals = plan.Changes.Count(c => c.AfterSha256 is null);
        var summary = Text(UiLanguage.Format("AssetsAdditionsAddedReplacementsReplaced", additions, replacements, removals), 13, Ink, FontWeights.SemiBold);
        summary.Margin = new Thickness(0, 14, 0, 8); body.Children.Add(summary);
        var changes = Text(plan.Changes.Count == 0 ? UiLanguage.Text("AssetsTheFilesAlreadyMatch")
            : string.Join("\n", plan.Changes.Select(c => $"{(c.AfterSha256 is null ? UiLanguage.Text("AssetsRemoveOrRestore") : c.BeforeSha256 is null ? UiLanguage.Text("AssetsAddFile") : UiLanguage.Text("AssetsReplaceFile"))} · {c.Path}")), 12, Muted);
        changes.LineHeight = 20;
        var scroll = new ScrollViewer { Content = changes, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        System.Windows.Automation.AutomationProperties.SetAutomationId(scroll, "AssetPlanFiles"); body.Children.Add(scroll);
        var confirm = Text(UiLanguage.Text("AssetsConfirmTheListedChanges"), 12, Muted);
        confirm.Margin = new Thickness(0, 12, 0, 12); body.Children.Add(confirm);
        var actions = new WrapPanel();
        var apply = FxButton(_assetPlanConfirmation, "ApplyAssetPlan", async (_, _) => await ApplyAssetPlanAsync(), CanPrepareAssets);
        apply.Content = new TextBlock { Text = _assetPlanConfirmation, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 };
        apply.Background = Accent; apply.Foreground = BackgroundBrush; apply.BorderBrush = Accent; _assetApplyButton = apply; actions.Children.Add(apply);
        actions.Children.Add(FxButton(UiLanguage.Text("AssetsDiscardPreview"), "DiscardAssetPlan", (_, _) => { _assetPlan = null; _assetPackage = null; _assetMessage = UiLanguage.Text("AssetsPreviewDiscardedGameFiles"); Render(); }, !_busy));
        body.Children.Add(actions); _assetPreviewPanel = AssetPanel(body, 20); _content.Children.Add(_assetPreviewPanel);
    }

    private void RenderInstalledAssets()
    {
        var packs = _assetState?.State?.Packs;
        if (packs is null || packs.Count == 0)
        {
            if (!SelectedIsRemix) Card(UiLanguage.Text("AssetsAdditionalPacks"), UiLanguage.Text("AssetsNoSeparateManagedAsset"));
            return;
        }
        var heading = Text(UiLanguage.Text("AssetsAdditionalPacks"), 20, Ink, FontWeights.SemiBold); heading.Margin = new Thickness(0, 0, 0, 12); _content.Children.Add(heading);
        foreach (var pack in packs)
        {
            var body = new StackPanel();
            body.Children.Add(Text(pack.Manifest.Name, 17, Ink, FontWeights.SemiBold));
            var detail = Text((pack.Manifest.Kind == "Textures" ? UiLanguage.Text("AssetsTextures") : UiLanguage.Text("AssetsModels")) + " · " + (pack.Enabled ? UiLanguage.Text("AssetsEnabled") : UiLanguage.Text("AssetsDisabled")) + " · " + pack.Manifest.Files.Count + UiLanguage.Text("AssetsFiles"), 12, Muted);
            detail.Margin = new Thickness(0, 7, 0, 8); body.Children.Add(detail);
            body.Children.Add(Text(UiLanguage.Text("AssetsDeclaredAuthor") + pack.Manifest.Author + UiLanguage.Text("AssetsDeclaredSource") + pack.Manifest.SourceUrl, 12, Muted));
            var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            var id = pack.Manifest.Id; var enabled = pack.Enabled; var name = pack.Manifest.Name;
            actions.Children.Add(FxButton(enabled ? UiLanguage.Text("AssetsPreviewDisabling") : UiLanguage.Text("AssetsPreviewEnabling"), "ToggleAsset-" + id,
                async (_, _) => await PrepareAssetToggleAsync(id, name, !enabled), CanPrepareAssets));
            actions.Children.Add(FxButton(UiLanguage.Text("AssetsPreviewRemoval"), "RemoveAsset-" + id,
                async (_, _) => await PrepareAssetRemoveAsync(id, name), CanPrepareAssets));
            body.Children.Add(actions); _content.Children.Add(AssetPanel(body, 18));
        }
    }

    private static Border AssetPanel(UIElement child, double padding) => new()
    {
        Background = Surface, BorderBrush = DesignSystem.Line, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12), Padding = new Thickness(padding), Margin = new Thickness(0, 0, 0, 16), Child = child
    };

    private void SelectAssetPackage()
    {
        if (_busy) return;
        var picker = new OpenFileDialog { Title = UiLanguage.Text("AssetsSelectAGamepanelAsset"), Filter = UiLanguage.Text("AssetsZipPacksZipZip"), CheckFileExists = true, Multiselect = false };
        if (picker.ShowDialog(this) != true) return;
        _assetArchivePath = picker.FileName; _assetPlan = null; _assetPackage = null; Render();
    }

    private async Task ImportAssetAsync()
    {
        _directXPlan = null;
        var report = _report; var path = _assetArchivePath.Trim().Trim('"');
        if (!CanPrepareAssets || report is null || path.Length == 0) return;
        _assetPlan = null; _assetPackage = null;
        var widescreenInstalled = _screenState?.State?.Installed == true;
        await RunFxTaskAsync(async (token, progress) =>
        {
            var package = _assetImporter.Import(path, token, progress);
            var plan = await PrepareImportedAssetAsync(report, package, widescreenInstalled, token, progress);
            return (Package: package, Plan: plan);
        }, prepared =>
        {
            _assetPackage = prepared.Package; _assetPlan = prepared.Plan;
            _assetPlanConfirmation = UiLanguage.Text("AssetsConfirmApplying") + prepared.Plan.PackName + "»";
            _assetMessage = UiLanguage.Text("AssetsArchiveVerifiedCheckIts");
        }, UiLanguage.Text("AssetsAnalyzingPackGameFiles"));
    }

    private async Task PrepareBuiltinAssetAsync()
    {
        _directXPlan = null;
        var report = _report; if (!CanPrepareAssets || report is null) return;
        _assetPlan = null; _assetPackage = null;
        var widescreenInstalled = _screenState?.State?.Installed == true;
        await RunFxTaskAsync(async (token, progress) =>
        {
            var package = await _assetSource.PrepareBuiltinPackAsync(token, progress);
            var plan = await PrepareImportedAssetAsync(report, package, widescreenInstalled, token, progress);
            return (Package: package, Plan: plan);
        }, prepared =>
        {
            _assetPackage = prepared.Package; _assetPlan = prepared.Plan;
            _assetPlanConfirmation = UiLanguage.Text("AssetsConfirmApplying") + prepared.Plan.PackName + "»";
            _assetMessage = UiLanguage.Text("AssetsKAsphaltIsCached");
        }, UiLanguage.Text("AssetsPreparingKAsphaltGame"));
    }

    private async Task<AssetPlan> PrepareImportedAssetAsync(GameReport report, PreparedAssetPack package, bool widescreenInstalled,
        CancellationToken token, IProgress<BackupProgress> progress)
    {
        string? runtime = null;
        if (package.Manifest.Kind == "Textures")
        {
            if (_directXState?.Installed == true) throw new InvalidOperationException(UiLanguage.Text("AssetsRemoveTheInstalledDirectx86"));
            var reason = TextureRuntimeCatalog.CheckGame(report);
            if (reason is not null) throw new InvalidOperationException(reason);
            if (!widescreenInstalled) throw new InvalidOperationException(UiLanguage.Text("AssetsApplyTheManagedWidescreen87"));
            runtime = await _assetSource.PrepareAsync(token, progress);
        }
        return _assets.PrepareInstall(report, package, runtime, token);
    }

    private async Task PrepareAssetToggleAsync(string id, string name, bool enabled)
    {
        _directXPlan = null;
        var report = _report; if (!CanPrepareAssets || report is null) return;
        _assetPlan = null; _assetPackage = null;
        await RunFxTaskAsync((token, _) => Task.FromResult(_assets.PrepareToggle(report, id, enabled, token)), plan =>
        {
            _assetPlan = plan; _assetPlanConfirmation = UiLanguage.Text("AssetsConfirm") + (enabled ? "attivazione" : "disattivazione") + UiLanguage.Text("AssetsFor") + name + "»";
            _assetMessage = UiLanguage.Text("AssetsPreview") + (enabled ? "attivazione" : "disattivazione") + UiLanguage.Text("AssetsReadyReviewTheFiles");
        }, UiLanguage.Text("AssetsPreparingPackChangesGame"));
    }

    private async Task PrepareAssetRemoveAsync(string id, string name)
    {
        _directXPlan = null;
        var report = _report; if (!CanPrepareAssets || report is null) return;
        _assetPlan = null; _assetPackage = null;
        await RunFxTaskAsync((token, _) => Task.FromResult(_assets.PrepareRemove(report, id, token)), plan =>
        {
            _assetPlan = plan; _assetPlanConfirmation = UiLanguage.Text("AssetsConfirmRemovalOf") + name + "»";
            _assetMessage = UiLanguage.Text("AssetsRemovalPreviewReadyManaged");
        }, UiLanguage.Text("AssetsPreparingPackRemovalGame"));
    }

    private async Task ApplyAssetPlanAsync()
    {
        var plan = _assetPlan; var report = _report;
        if (!CanPrepareAssets || plan is null || report is null) return;
        await RunFxTaskAsync((token, progress) =>
        {
            if (plan.Changes.Count > 0) CreateProtectedBackup(report, token, progress);
            return Task.FromResult(_assets.Execute(plan, token, progress));
        }, state =>
        {
            _assetState = new(state, false, ""); _assetPlan = null; _assetPackage = null;
            _assetMessage = UiLanguage.Text("AssetsChangesAppliedAndVerified");
        }, UiLanguage.Text("AssetsApplyingConfirmedAssetChanges"), preserveUserData: true);
    }

    private async Task RecoverAssetsAsync(bool rollback)
    {
        var report = _report; if (_busy || report is null) return;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_assets.Recover(report.ExecutablePath, rollback, token, progress)), state =>
        {
            _assetState = new(state, false, ""); _assetPlan = null; _assetPackage = null;
            _assetMessage = rollback ? UiLanguage.Text("AssetsOperationCanceledAndPrevious") : UiLanguage.Text("AssetsAssetOperationCompletedAnd");
        }, rollback ? UiLanguage.Text("AssetsRecoveringPreviousAssets") : UiLanguage.Text("AssetsResumingAssetOperation"), preserveUserData: true);
    }
}
