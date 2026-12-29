using System.IO;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private string _dataTransferMessage = UiLanguage.Text("ArchiveScope");
    private bool _dataProtectionReadFailed;
    private bool _externalCopyFailed;
    private string? ReadRecoveryDestination()
    {
        try { var destination = UserDataProtection.Destination; _dataProtectionReadFailed = false; return destination; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        { _dataProtectionReadFailed = true; _dataTransferMessage = UiLanguage.Text("DataProtectionCheckTheExternalCopy") + e.Message; return null; }
    }

    private void RenderUserDataProtection()
    {
        var destination = ReadRecoveryDestination();
        Card(UiLanguage.Text("KeepData"),
            (AppDistribution.HasPackageIdentity
                ? UiLanguage.Text("KeepDataStore")
                : UiLanguage.Text("KeepDataPortable"))
            + UiLanguage.Text("PickExternalZip")
            + UiLanguage.Text("VerifyZipFirst"));
        var state = Text(destination is null ? UiLanguage.Text("CopyNotConfigured") : UiLanguage.Text("CopyLocation") + destination, 12, Accent);
        state.TextWrapping = TextWrapping.Wrap; state.Margin = new Thickness(0, 0, 0, 12);
        System.Windows.Automation.AutomationProperties.SetAutomationId(state, "DataProtectionStatus"); _content.Children.Add(state);
        var export = Button(UiLanguage.Text("ExportData"), async (_, _) => await ExportUserDataAsync());
        SmallAction(export, UiLanguage.Text("ExportData"), "backup", primary: true); export.IsEnabled = !_busy;
        System.Windows.Automation.AutomationProperties.SetAutomationId(export, "ExportUserData");
        var import = Button(UiLanguage.Text("ImportData"), async (_, _) => await ImportUserDataAsync());
        SmallAction(import, UiLanguage.Text("ImportData"), "folder"); import.IsEnabled = !_busy;
        System.Windows.Automation.AutomationProperties.SetAutomationId(import, "ImportUserData");
        var actions = EqualActions(export, import); actions.Margin = new Thickness(0, 0, 0, 12); _content.Children.Add(actions);
        var migrate = Button(UiLanguage.Text("MigrateData"), async (_, _) => await MigratePortableDataAsync());
        SmallAction(migrate, UiLanguage.Text("MigrateData"), "folder"); migrate.IsEnabled = !_busy;
        System.Windows.Automation.AutomationProperties.SetAutomationId(migrate, "MigratePortableData");
        var configure = Button(UiLanguage.Text("ChooseCopy"), async (_, _) => await ConfigureRecoveryAsync());
        SmallAction(configure, UiLanguage.Text("ChooseCopy"), "backup"); configure.IsEnabled = !_busy;
        System.Windows.Automation.AutomationProperties.SetAutomationId(configure, "ConfigureExternalRecovery");
        var second = EqualActions(migrate, configure); second.Margin = new Thickness(0, 0, 0, 16); _content.Children.Add(second);
        var note = Text(_dataTransferMessage + UiLanguage.Text("DataProtectionImportKeepsIdenticalData"), 12, Muted);
        note.TextWrapping = TextWrapping.Wrap; note.Margin = new Thickness(0, 0, 0, 28); _content.Children.Add(note);
    }

    private bool ChooseRecoveryDestination()
    {
        var dialog = new SaveFileDialog { Title = UiLanguage.Text("DataProtectionChooseTheExternalZip"),
            Filter = UiLanguage.Text("ArchiveZipFilter"), DefaultExt = ".zip", AddExtension = true,
            FileName = "GamePanel-recupero-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return false;
        try
        {
            // Keep a previously selected archive until a fresh verified export atomically replaces it.
            UserDataProtection.Configure(dialog.FileName);
            _dataTransferMessage = UiLanguage.Text("DataProtectionExternalLocationSavedGamepanel");
            return true;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        { MessageBox.Show(this, e.Message, UiLanguage.Text("DataProtectionGamepanelExternalCopy")); return false; }
    }

    private bool EnsureRecoveryDestination()
    {
        if (ReadRecoveryDestination() is not null) return true;
        if (!AppDistribution.HasPackageIdentity) return true;
        MessageBox.Show(this, UiLanguage.Text("DataProtectionBeforeCreatingYourFirst"), UiLanguage.Text("DataProtectionGamepanelProtectBackups"));
        return ChooseRecoveryDestination();
    }

    private string PreserveData(CancellationToken token, IProgress<BackupProgress> progress)
    {
        _externalCopyFailed = false;
        if (ReadRecoveryDestination() is null)
        {
            _externalCopyFailed = AppDistribution.HasPackageIdentity;
            return _externalCopyFailed ? UiLanguage.Text("DataProtectionWarningExternalCopyNot") : "";
        }
        try
        {
            var result = UserDataProtection.Preserve(token, progress);
            return $"Copia esterna aggiornata e verificata: {result.Files} file.";
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or OperationCanceledException)
        { _externalCopyFailed = true; return UiLanguage.Text("DataProtectionWarningInternalDataWas") + e.Message; }
    }


    private BackupManifest CreateProtectedBackup(GameReport report, CancellationToken token, IProgress<BackupProgress> progress)
    {
        var snapshot = _backups.Create(report, token, progress);
        _dataTransferMessage = PreserveData(token, progress);
        if (_externalCopyFailed)
            throw new InvalidOperationException(UiLanguage.Text("DataProtectionTheInternalBackupWas") + _dataTransferMessage);
        return snapshot;
    }

    private async Task ConfigureRecoveryAsync()
    {
        if (_busy || !ChooseRecoveryDestination()) return;
        await RunBackupTaskAsync((token, progress) => PreserveData(token, progress),
            message => _dataTransferMessage = message, UiLanguage.Text("DataProtectionVerifyingTheExternalCopy"));
    }

    private async Task ExportUserDataAsync()
    {
        if (_busy) return;
        var dialog = new SaveFileDialog { Title = UiLanguage.Text("DataProtectionExportYourLibraryPreferences"),
            Filter = UiLanguage.Text("ArchiveZipFilter"), DefaultExt = ".zip", AddExtension = true,
            FileName = "GamePanel-dati-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip", OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return;
        try { UserDataArchive.ValidateExternalPath(GamePanelPaths.Root, dialog.FileName, durable: true); }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { MessageBox.Show(this, e.Message, UiLanguage.Text("DataProtectionGamepanelExport")); return; }
        await RunBackupTaskAsync((token, progress) => UserDataArchive.Export(GamePanelPaths.Root, dialog.FileName, true, token, progress),
            result => _dataTransferMessage = $"Archivio esterno verificato: {result.Files} file · {result.Bytes / (1024d * 1024):F1} MiB. Puoi conservarlo per una reinstallazione.\n" + dialog.FileName,
            UiLanguage.Text("DataProtectionExportingGamepanelData"));
    }

    private async Task ImportUserDataAsync()
    {
        if (_busy) return;
        var dialog = new OpenFileDialog { Title = UiLanguage.Text("PickImportZip"), Filter = UiLanguage.Text("ArchiveZipFilter"), CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        if (MessageBox.Show(this, UiLanguage.Text("ConfirmImportZip"), UiLanguage.Text("ImportDataTitle"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        await RunBackupTaskAsync((token, progress) =>
        {
            var result = UserDataArchive.Import(dialog.FileName, GamePanelPaths.Root, token, progress);
            return (Result: result, Protection: PreserveData(token, progress));
        }, result => FinishUserDataImport(result.Result, result.Protection), UiLanguage.Text("ImportDataProgress"));
    }

    private async Task MigratePortableDataAsync()
    {
        if (_busy) return;
        var dialog = new OpenFolderDialog { Title = UiLanguage.Text("PickPortableData"),
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GamePanel"), Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        if (MessageBox.Show(this, UiLanguage.Text("ConfirmPortableImport"), UiLanguage.Text("PortableDataTitle"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        await RunBackupTaskAsync((token, progress) =>
        {
            var result = UserDataArchive.ImportDirectory(dialog.FolderName, GamePanelPaths.Root, token, progress);
            return (Result: result, Protection: PreserveData(token, progress));
        }, result => FinishUserDataImport(result.Result, result.Protection), UiLanguage.Text("PortableImportProgress"));
    }

    private void FinishUserDataImport(UserDataTransferResult result, string protection)
    {
        _report = null; _path.Text = ""; _snapshots = []; _backupForPath = null; _selectedBackup = null;
        LoadLibrary(); _dataTransferMessage = $"Importazione verificata: {result.Files} file. I percorsi dei giochi sono quelli originali: ricollegali dalla libreria se sono cambiati. " + protection;
    }

    private void InitializeDataProtection()
    {
        Closing += async (_, e) =>
        {
            _checkUpdatesCancellation?.Cancel();
            if (_exitAfterProtection)
            {
                _closing = true; _cancellation?.Cancel(); _checkUpdatesCancellation?.Cancel(); return;
            }
            if (_busy)
            {
                e.Cancel = true;
                MessageBox.Show(this, UiLanguage.Text("DataProtectionWaitForTheOperation"), UiLanguage.Text("DataProtectionGamepanelOperationInProgress"));
                return;
            }
            if (ReadRecoveryDestination() is null)
            {
                if (_dataProtectionReadFailed && MessageBox.Show(this, _dataTransferMessage + UiLanguage.Text("DataProtectionTheExternalCopyCould"), UiLanguage.Text("DataProtectionGamepanelExternalCopy"), MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                { e.Cancel = true; return; }
                _closing = true; _checkUpdatesCancellation?.Cancel(); return;
            }
            e.Cancel = true;
            await RunBackupTaskAsync((token, progress) => PreserveData(token, progress), message =>
            {
                _dataTransferMessage = message;
                if (_externalCopyFailed)
                {
                    if (MessageBox.Show(this, message + UiLanguage.Text("DataProtectionCloseAnywayInternalData"), UiLanguage.Text("DataProtectionGamepanelExternalCopy"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                }
                _exitAfterProtection = true;
            }, UiLanguage.Text("DataProtectionUpdatingTheExternalCopy"));
            if (_exitAfterProtection) _ = Dispatcher.BeginInvoke(new Action(Close));
        };
    }
    private bool _exitAfterProtection;
}
