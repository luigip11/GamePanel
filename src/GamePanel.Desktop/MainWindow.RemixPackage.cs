using System.IO;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private RemixPackService? _packService;
    private RemixPackPlan? _packPlan;
    private RemixPackResult? _packResult;
    private RemixPackExportResult? _packExport;
    private string _packGame = "", _packSource = "", _packDestination = "";
    private bool _packModels = true;
    private string _packMessage = UiLanguage.Text("RemixPackageChooseALocalZip");
    private void ResetRemixPackage()
    { _packExport = null; _packService = null; _packPlan = null; _packResult = null; _packGame = ""; _packSource = ""; _packDestination = ""; _packModels = true; }
    private void RenderRemixPackage()
    {
        var report = _report; if (report is null || SelectedIsRemix || !(SelectedIsUnderground1 || SelectedIsUnderground2)) return;
        var id = SelectedIsUnderground1 ? "UG1" : "UG2";
        if (_packGame != id) { ResetRemixPackage(); _packGame = id; _packService = new(id); }
        var catalog = RemixPackDefinition.ForGame(id);
        var supported = catalog.ExecutableHashes.Contains(report.Sha256, StringComparer.OrdinalIgnoreCase);
        var body = new StackPanel(); body.Children.Add(DesignSystem.Chip(id + UiLanguage.Text("RemixPackageRtxRemixConfiguration"), Accent));
        var title = Text(UiLanguage.Text("RemixPackagePrepareYourRemixCopy"), 24, Ink, FontWeights.SemiBold); title.Margin = new Thickness(0, 12, 0, 10); body.Children.Add(title);
        body.Children.Add(Text(UiLanguage.Text("RemixPackageVerifyGamePackageAnd"), 12, Ink, FontWeights.SemiBold));
        body.Children.Add(Text(UiLanguage.Text("RemixPackageSettingsAreBasedOn"), 12, Muted));
        var distribution = Text(id == "UG1"
            ? UiLanguage.Text("RemixPackageAGamepanelDownloadIs")
            : UiLanguage.Text("RemixPackageAGamepanelDownloadHas"), 12, Muted);
        distribution.Margin = new Thickness(0, 12, 0, 10); body.Children.Add(distribution);
        var download = FxButton(UiLanguage.Text("RemixPackageDownloadUnavailable"), "RemixPackageDownload", (_, _) => { }, false); SmallAction(download, UiLanguage.Text("RemixPackageDownloadUnavailable"), "download");
        var author = FxButton(UiLanguage.Text("RemixPackageOpenTheAuthorS"), "RemixPackageAuthor", (_, _) => OpenAuthorPage(id), !_busy); SmallAction(author, UiLanguage.Text("RemixPackageOpenTheAuthorS"), "link");
        body.Children.Add(EqualActions(download, author));
        if (!supported) body.Children.Add(Text(UiLanguage.Text("RemixPackageTheAnalyzedCopyDoes"), 12, DesignSystem.Amber));
        body.Children.Add(Text(UiLanguage.Text("RemixPackageLocalPackage"), 10, Muted, FontWeights.SemiBold));
        body.Children.Add(Text(_packSource.Length == 0 ? UiLanguage.Text("RemixPackageNoPackageSelected") : _packSource, 12, Muted));
        var folder = FxButton(UiLanguage.Text("RemixPackageSelectRemixFolder"), "RemixChooseFolder", (_, _) =>
        {
            var picker = new OpenFolderDialog { Title = UiLanguage.Text("RemixPackageFolderWithTrexRtx"), Multiselect = false };
            if (picker.ShowDialog(this) == true) { _packSource = picker.FolderName; _packPlan = null; _packResult = null; Render(); }
        }, !_busy && supported);
        var archive = FxButton(UiLanguage.Text("RemixPackageSelectZipPackage"), "RemixChooseZip", (_, _) =>
        {
            var picker = new OpenFileDialog { Title = UiLanguage.Text("RemixPackageLocalGamepanelRemixPackage"), Filter = UiLanguage.Text("RemixPackageZipPackageZipZip"), CheckFileExists = true };
            if (picker.ShowDialog(this) == true) { _packSource = picker.FileName; _packPlan = null; _packResult = null; Render(); }
        }, !_busy && supported);
        SmallAction(folder, UiLanguage.Text("RemixPackageSelectRemixFolder"), "folder"); SmallAction(archive, UiLanguage.Text("RemixPackageSelectZipPackage"), "layers"); body.Children.Add(EqualActions(folder, archive));
        body.Children.Add(FxButton(UiLanguage.Text("RemixPackageRebuildZipFromDownloaded"), "RemixJoinParts", async (_, _) =>
        {
            var manifest = new OpenFileDialog { Filter = UiLanguage.Text("RemixPackageRemixManifestManifestJson"), CheckFileExists = true };
            if (manifest.ShowDialog(this) != true) return;
            var save = new SaveFileDialog { Filter = UiLanguage.Text("RemixPackageZipPackageZipZip"), FileName = id + "-GamePanel-local.zip", AddExtension = true };
            if (save.ShowDialog(this) != true) return; var service = _packService!;
            await RunFxTaskAsync((token, progress) => Task.FromResult(service.JoinReleaseParts(manifest.FileName, save.FileName, token, progress)), joined =>
            { _packSource = joined.Path; _packPlan = null; _packResult = null; _packMessage = UiLanguage.Text("RemixPackageZipRebuiltAndHashes"); }, UiLanguage.Text("RemixPackageVerifyingAndCombiningLocal"));
        }, !_busy && supported));
        body.Children.Add(Text(UiLanguage.Text("RemixPackageSeparateCopy"), 10, Muted, FontWeights.SemiBold)); body.Children.Add(Text(_packDestination.Length == 0 ? UiLanguage.Text("RemixPackageNoDestinationSelected") : _packDestination, 12, Muted));
        body.Children.Add(FxButton(UiLanguage.Text("RemixPackageChooseAnEmptyFolder"), "RemixChooseDestination", (_, _) =>
        {
            var picker = new OpenFolderDialog { Title = UiLanguage.Text("RemixPackageChooseOrCreateAn") };
            if (picker.ShowDialog(this) == true) { _packDestination = picker.FolderName; _packPlan = null; _packResult = null; Render(); }
        }, !_busy && supported));
        if (id == "UG2")
        {
            var models = new CheckBox { Content = UiLanguage.Text("RemixPackageAddVerifiedSmolFixes"), IsChecked = _packModels, IsEnabled = !_busy, Foreground = Ink, Margin = new Thickness(0, 14, 0, 10) };
            System.Windows.Automation.AutomationProperties.SetAutomationId(models, "RemixIncludeSmol");
            models.Checked += (_, _) => { _packModels = true; _packPlan = null; Render(); }; models.Unchecked += (_, _) => { _packModels = false; _packPlan = null; Render(); };
            body.Children.Add(models); body.Children.Add(Text(UiLanguage.Text("RemixPackageThisSeparateComponentIs"), 11, Muted));
        }
        var message = Text(_packMessage, 12, Muted); message.Margin = new Thickness(0, 12, 0, 12); body.Children.Add(message);
        System.Windows.Automation.AutomationProperties.SetAutomationId(message, "RemixPackageStatus");
        var prepare = FxButton(UiLanguage.Text("RemixPackageVerifyPackageAndPreview"), "RemixPackagePrepare", async (_, _) =>
        {
            var service = _packService!; var source = _packSource; var destination = _packDestination; var models = id == "UG2" && _packModels;
            _packPlan = null;
            await RunFxTaskAsync((token, progress) => Task.FromResult(service.Prepare(report, source, destination, models, token, progress)), plan =>
            { _packPlan = plan; _packMessage = UiLanguage.Text("RemixPackagePreviewReadyTheGame"); }, UiLanguage.Text("RemixPackageVerifyingRemixPackageAnd"));
        }, CanPrepareAssets && supported && _packSource.Length > 0 && _packDestination.Length > 0);
        SmallAction(prepare, UiLanguage.Text("RemixPackageVerifyPackageAndPreview"), "search"); body.Children.Add(prepare);
        if (_packPlan is { } plan)
        {
            var preview = new StackPanel { Margin = new Thickness(0, 18, 0, 0) };
            preview.Children.Add(Text(UiLanguage.Text("RemixPackageCopyPreview"), 19, Ink, FontWeights.SemiBold));
            preview.Children.Add(Text(UiLanguage.Format("RemixPackagePlanFilecountNFiles", plan.FileCount, RemixSize(plan.Bytes), RemixSize(plan.RequiredBytes), RemixSize(plan.AvailableBytes), plan.Destination), 12, Muted));
            preview.Children.Add(Text(UiLanguage.Text("RemixPackageThePackageSettingsAre")
                + (id == "UG2" ? UiLanguage.Text("RemixPackageFrontbLzcIsKept") : UiLanguage.Text("RemixPackageTheIdentifiedGlobalAnd"))
                + UiLanguage.Format("RemixPackageConfigurationsDifferingFromThe", plan.PersonalizedConfigurations), 12, Muted));
            preview.Children.Add(Text(UiLanguage.Text("RemixPackageTheNewCopyMay"), 11, Muted));
            var apply = FxButton(UiLanguage.Text("RemixPackageCreateRemixCopy"), "RemixPackageCreate", async (_, _) =>
            {
                var service = _packService!; _packPlan = null;
                await RunFxTaskAsync((token, progress) => Task.FromResult(service.Create(plan, token, progress)), result =>
                { _packResult = result; _packMessage = UiLanguage.Text("RemixPackageCopyCreatedContinueTo"); }, UiLanguage.Text("RemixPackageCreatingRemixCopyOriginal"));
            }, CanPrepareAssets); DecorateAction(apply, UiLanguage.Text("RemixPackageCreateRemixCopy"), "layers", true); preview.Children.Add(apply); body.Children.Add(preview);
        }
        if (_packResult is { } result)
        {
            body.Children.Add(Text(UiLanguage.Text("RemixPackageCopyReadyToConfigure") + result.Folder, 16, Ink, FontWeights.SemiBold));
            body.Children.Add(FxButton(UiLanguage.Text("RemixPackageContinueWithTheRemix"), "RemixPackageContinue", async (_, _) => await ContinueRemixPackageAsync(result), !_busy));
        }
        var export = new Expander { Header = UiLanguage.Text("RemixPackageAdvancedExportLocalPackage"), Foreground = Muted, Margin = new Thickness(0, 16, 0, 0) };
        var exportBody = new StackPanel(); exportBody.Children.Add(Text(UiLanguage.Text("RemixPackageCreateAZipFrom"), 11, Muted));
        exportBody.Children.Add(FxButton(UiLanguage.Text("RemixPackageExportVerifiedLocalZip"), "RemixPackageExport", async (_, _) =>
        {
            var save = new SaveFileDialog { Title = UiLanguage.Text("RemixPackageNewPrivateLocalPackage"), Filter = UiLanguage.Text("RemixPackageZipPackageZipZip"), FileName = id + "-GamePanel-local.zip", AddExtension = true };
            if (save.ShowDialog(this) != true) return; var service = _packService!; var source = _packSource; var models = id == "UG2" && _packModels;
            await RunFxTaskAsync((token, progress) => Task.FromResult(service.Export(source, save.FileName, models, token, progress)), result =>
            { _packExport = result; _packMessage = UiLanguage.Text("RemixPackageLocalZipCreated") + result.Path + "\nSHA-256: " + result.Sha256; }, UiLanguage.Text("RemixPackageExportingSelectedRemixComponents"));
        }, !_busy && _packSource.Length > 0));
        exportBody.Children.Add(Text(UiLanguage.Text("RemixPackageForGithubReleasesYou"), 11, Muted));
        exportBody.Children.Add(FxButton(UiLanguage.Text("RemixPackagePrepareFilesForGithub"), "RemixExportRelease", async (_, _) =>
        {
            var exported = _packExport!; var service = _packService!;
            var destination = Path.Combine(Path.GetDirectoryName(exported.Path)!, Path.GetFileNameWithoutExtension(exported.Path) + "-GitHub-" + Guid.NewGuid().ToString("N")[..8]);
            await RunFxTaskAsync((token, progress) => Task.FromResult(service.ExportReleaseParts(exported, destination, token, progress)), release =>
            { _packMessage = UiLanguage.Format("RemixPackagePreparedReleasePartsParts", release.Parts, release.Folder); }, UiLanguage.Text("RemixPackagePreparingGithubReleasesAssets"));
        }, !_busy && _packExport is not null)); export.Content = exportBody; StyleAdvanced(export); body.Children.Add(export);
        DesignSystem.SpaceActions(body); _content.Children.Add(AssetPanel(body, 22));
    }
    private static void OpenAuthorPage(string game)
    {
        var url = game == "UG1" ? "https://www.moddb.com/mods/need-for-speed-underground-rtx-remix/downloads/nfs-underground-rtx-v05" : RemixArchiveAudit.SourceUrl;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { MessageBox.Show(e.Message, UiLanguage.Text("RemixPackageModSource")); }
    }
    private async Task ContinueRemixPackageAsync(RemixPackResult result)
    {
        var original = _library.Games.FirstOrDefault(g => string.Equals(g.ExecutablePath, result.OriginalExecutablePath, StringComparison.OrdinalIgnoreCase));
        _path.Text = result.ExecutablePath; await InspectAsync(result.ExecutablePath);
        if (_report is null || !string.Equals(_report.ExecutablePath, result.ExecutablePath, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var variant = _library.Games.Single(g => string.Equals(g.ExecutablePath, result.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            if (original is not null) _library = _libraryStore.LinkRemixVariant(original.Id, variant.Id);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { _assetMessage = UiLanguage.Text("RemixPackageCopyAnalyzedLibraryAssociation") + e.Message; }
        OpenGraphicsPage(1);
        await PrepareRemixManagedAsync("Adopt");
    }
}
