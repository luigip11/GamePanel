using System.IO;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly RemixTrialService _remixTrial = new();
    private RemixTrialPlan? _remixTrialPlan;
    private RemixTrialResult? _remixTrialResult;
    private string _remixTrialOriginalExe = "";
    private string _remixTrialOriginalHash = "";
    private string _remixTrialMessage = UiLanguage.Text("RemixTrialChooseTheLocalArchive");

    private void ResetRemixTrial()
    {
        _remixTrialPlan = null; _remixTrialResult = null;
        _remixTrialOriginalExe = ""; _remixTrialOriginalHash = "";
        _remixTrialMessage = UiLanguage.Text("RemixTrialChooseTheLocalArchive");
    }

    private void RenderRemixTrial()
    {
        var body = new StackPanel();
        body.Children.Add(DesignSystem.Chip(UiLanguage.Text("RemixTrialAvailableWorkflowUnderground"), Accent));
        var title = Text(UiLanguage.Text("RemixTrialPrepareAnRtxRemix"), 22, Ink, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 12, 0, 8); body.Children.Add(title);
        body.Children.Add(Text(UiLanguage.Text("RemixTrialImportedGameArchiveAnd"), 13, Ink, FontWeights.SemiBold));
        var intro = Text(UiLanguage.Text("RemixTrialChooseYourRemixArchive"), 13, Muted);
        intro.Margin = new Thickness(0, 10, 0, 8); body.Children.Add(intro);
        var ready = _screenState?.State?.Installed == true && _screenState.Pending != true;
        var supportedExe = string.Equals(_report?.Sha256, RemixTrialService.WorkingExecutableSha256, StringComparison.OrdinalIgnoreCase);
        if (!supportedExe) body.Children.Add(Text(UiLanguage.Text("RemixTrialThisWorkflowSupportsThe"), 12, Muted));
        if (!ready)
        {
            body.Children.Add(Text(UiLanguage.Text("RemixTrialPrepareTheManagedWidescreen"), 12, Muted));
            body.Children.Add(FxButton(UiLanguage.Text("RemixTrialOpenDisplay"), "RemixOpenScreen", (_, _) => OpenGraphicsPage(6), !_busy));
        }
        var status = Text(_remixTrialMessage, 12, Muted); status.Margin = new Thickness(0, 12, 0, 8);
        System.Windows.Automation.AutomationProperties.SetAutomationId(status, "RemixTrialStatus"); body.Children.Add(status);
        body.Children.Add(FxButton(UiLanguage.Text("RemixTrialPrepareComponentsAndCopy"), "PrepareRemixTrial", async (_, _) => await PrepareRemixTrialAsync(), CanPrepareAssets && ready && supportedExe));
        var notes = new TextBlock
        {
            Text = UiLanguage.Text("RemixTrialAnticullAsiIsExcluded"),
            Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap
        };
        body.Children.Add(new Expander { Header = UiLanguage.Text("RemixTrialCompatibilityAndGameData"), Content = notes, Foreground = Muted, Margin = new Thickness(0, 12, 0, 0) });

        if (_remixTrialPlan is { } plan)
        {
            var preview = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetAutomationId(preview, "RemixTrialPreview");
            preview.Children.Add(Text(UiLanguage.Text("RemixTrialPreviewNoFilesCopied"), 17, Ink, FontWeights.SemiBold));
            preview.Children.Add(Text(UiLanguage.Text("RemixTrialOriginalExe") + _remixTrialOriginalExe + "\nSHA-256: " + _remixTrialOriginalHash
                + UiLanguage.Text("RemixTrialArchive") + plan.ArchivePath + UiLanguage.Text("RemixTrialDestination") + plan.Destination, 12, Muted));
            preview.Children.Add(Text(UiLanguage.Format("RemixTrialPlanFilecountNPlanned", plan.FileCount, RemixSize(plan.OriginalBytes), RemixSize(plan.ArchiveBytes), RemixSize(plan.RequiredBytes), RemixSize(plan.AvailableBytes)), 12, Muted));
            if (plan.Warnings.Count > 0) preview.Children.Add(new Expander { Header = UiLanguage.Text("RemixTrialPreparationDetails"), Content = Text(string.Join("\n", plan.Warnings), 12, Muted), Foreground = Muted, Margin = new Thickness(0, 8, 0, 0) });
            var create = FxButton(UiLanguage.Text("RemixTrialCreateCopyAndApply"), "CreateRemixTrial", async (_, _) => await CreateRemixTrialAsync(), CanPrepareAssets);
            create.Margin = new Thickness(0, 12, 0, 0); create.Background = Accent; create.Foreground = BackgroundBrush;
            preview.Children.Add(create); body.Children.Add(preview);
        }
        if (_remixTrialResult is { } result)
        {
            var complete = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            complete.Children.Add(Text(UiLanguage.Text("RemixTrialCopyCreatedConfigureThe"), 17, Ink, FontWeights.SemiBold));
            complete.Children.Add(Text(UiLanguage.Format("RemixTrialResultFolderResultFilecount", result.Folder, result.FileCount, RemixSize(result.Bytes), result.ExecutablePath), 12, Muted));
            if (result.Warnings.Count > 0) complete.Children.Add(new Expander { Header = UiLanguage.Text("RemixTrialCopyDetails"), Content = Text(string.Join("\n", result.Warnings), 12, Muted), Foreground = Muted, Margin = new Thickness(0, 8, 0, 0) });
            complete.Children.Add(Text(UiLanguage.Text("RemixTrialSelectTheCopyTo"), 12, Muted));
            complete.Children.Add(FxButton(UiLanguage.Text("RemixTrialContinueWithTheCopy"), "SelectRemixTrialExe", async (_, _) =>
            {
                _path.Text = result.ExecutablePath;
                await InspectAsync(result.ExecutablePath);
                if (_report is not null && string.Equals(_report.ExecutablePath, result.ExecutablePath, StringComparison.OrdinalIgnoreCase)) OpenGraphicsPage(1);
            }, !_busy));
            body.Children.Add(complete);
        }
        _content.Children.Add(AssetPanel(body, 20));
    }

    private static string RemixSize(long bytes) => $"{bytes / 1073741824d:0.00} GiB";

    private async Task PrepareRemixTrialAsync()
    {
        var report = _report; if (!CanPrepareAssets || report is null) return;
        var archive = new OpenFileDialog
        {
            Title = UiLanguage.Text("RemixTrialSelectLocalUndergroundRemix"),
            Filter = UiLanguage.Text("RemixTrialRemixArchiveZZ"), CheckFileExists = true, Multiselect = false
        };
        if (archive.ShowDialog(this) != true) return;
        var destination = new OpenFolderDialog
        {
            Title = UiLanguage.Text("RemixTrialChooseOrCreateAn"),
            Multiselect = false
        };
        if (destination.ShowDialog(this) != true) return;
        _remixTrialPlan = null; _remixTrialResult = null;
        var relative = Path.GetRelativePath(Path.GetDirectoryName(report.ExecutablePath)!, destination.FolderName);
        if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            _remixTrialMessage = UiLanguage.Text("RemixTrialChooseAnEmptyFolder");
            Render(); return;
        }
        await RunFxTaskAsync((token, progress) => Task.FromResult(_remixTrial.Prepare(report, archive.FileName, destination.FolderName, token, progress)), plan =>
        {
            _remixTrialPlan = plan; _remixTrialOriginalExe = report.ExecutablePath; _remixTrialOriginalHash = report.Sha256;
            _remixTrialMessage = UiLanguage.Text("RemixTrialPreviewReadyCheckThe");
        }, UiLanguage.Text("RemixTrialPreparingRemixCopyReading"));
    }

    private async Task CreateRemixTrialAsync()
    {
        var plan = _remixTrialPlan; if (!CanPrepareAssets || plan is null) return;
        _remixTrialPlan = null;
        await RunFxTaskAsync((token, progress) => Task.FromResult(_remixTrial.Create(plan, token, progress)), result =>
        {
            _remixTrialResult = result;
            _remixTrialMessage = UiLanguage.Text("RemixTrialCopyCreatedAnticullWas");
        }, UiLanguage.Text("RemixTrialCreatingTheCopyAnd"));
    }
}
