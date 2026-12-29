using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private string _remixAuditMessage = UiLanguage.Text("RemixAuditAnalyzeALocalArchive");

    private async Task ExportRemixComponentsAsync()
    {
        if (_busy) return;
        var source = new OpenFileDialog
        {
            Title = UiLanguage.Text("RemixAuditSelectTheSameUnderground"),
            Filter = UiLanguage.Text("RemixAuditRemixArchiveZZ"), CheckFileExists = true, Multiselect = false
        };
        if (source.ShowDialog(this) != true) return;
        var destination = new SaveFileDialog
        {
            Title = UiLanguage.Text("RemixAuditSaveSelectedComponentsFor"),
            Filter = UiLanguage.Text("RemixAuditVerificationPackageZipZip"), FileName = "GamePanel-RemixComponents.zip",
            DefaultExt = ".zip", AddExtension = true, OverwritePrompt = true
        };
        if (destination.ShowDialog(this) != true) return;
        if (!Path.GetExtension(destination.FileName).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        { _remixAuditMessage = UiLanguage.Text("RemixAuditChooseANewZip"); Render(); return; }
        if (_report is not null)
        {
            var relative = Path.GetRelativePath(Path.GetDirectoryName(_report.ExecutablePath)!, destination.FileName);
            if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            { _remixAuditMessage = UiLanguage.Text("RemixAuditSaveThePackageOutside"); Render(); return; }
        }
        await RunFxTaskAsync((token, progress) => Task.FromResult(new RemixComponentBundle().Prepare(source.FileName, destination.FileName, token, progress)), result =>
        {
            _remixAuditMessage = UiLanguage.Format("RemixAuditVerificationPackageCreatedResult", result.FilesCount, result.Bytes / 1048576d)
                + UiLanguage.Text("RemixAuditYouCanShareThis");
            _assetMessage = _remixAuditMessage;
        }, UiLanguage.Text("RemixAuditPreparingRemixComponentsFor"));
    }

    private async Task AnalyzeRemixArchiveAsync()
    {
        if (_busy) return;
        var picker = new OpenFileDialog
        {
            Title = UiLanguage.Text("RemixAuditSelectUndergroundRemixZ"),
            Filter = UiLanguage.Text("RemixAuditRtxRemixArchiveZ"), CheckFileExists = true, Multiselect = false
        };
        if (picker.ShowDialog(this) != true) return;
        var source = picker.FileName;
        await RunFxTaskAsync((token, progress) => Task.FromResult(new RemixArchiveAudit().Analyze(source, token, progress)), report =>
        {
            _remixAuditMessage = UiLanguage.Format("RemixAuditArchiveReadReportFiles", report.Files.Count)
                + (report.MatchesPublishedSource ? UiLanguage.Text("RemixAuditSizeAndMdMatch") : UiLanguage.Text("RemixAuditArchiveDiffersFromThe"));
            var save = new SaveFileDialog
            {
                Title = UiLanguage.Text("RemixAuditExportRemixInventoryFor"), Filter = "Report JSON (*.json)|*.json",
                FileName = "GamePanel-RemixAudit.json", DefaultExt = ".json", AddExtension = true, OverwritePrompt = true
            };
            if (save.ShowDialog(this) != true) return;
            if (!Path.GetExtension(save.FileName).Equals(".json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(UiLanguage.Text("RemixAuditSelectAJsonFile"));
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            _remixAuditMessage += UiLanguage.Text("RemixAuditInventoryExportedShareThe");
        }, UiLanguage.Text("RemixAuditAnalyzingLocalRemixArchive"));
    }
}
