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
        { _dataProtectionReadFailed = true; _dataTransferMessage = "Controlla la posizione della copia esterna: " + e.Message; return null; }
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
        var note = Text(_dataTransferMessage + "\n\nImportazione senza sovrascrittura: dati identici vengono mantenuti, dati diversi bloccano l'operazione. Le copie originali non vengono eliminate. Gli archivi possono contenere percorsi personali e copie di EXE: conservarli privatamente.", 12, Muted);
        note.TextWrapping = TextWrapping.Wrap; note.Margin = new Thickness(0, 0, 0, 28); _content.Children.Add(note);
    }

    private bool ChooseRecoveryDestination()
    {
        var dialog = new SaveFileDialog { Title = "Scegli la copia ZIP esterna, conservata anche dopo la disinstallazione",
            Filter = UiLanguage.Text("ArchiveZipFilter"), DefaultExt = ".zip", AddExtension = true,
            FileName = "GamePanel-recupero-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return false;
        try
        {
            // Keep a previously selected archive until a fresh verified export atomically replaces it.
            UserDataProtection.Configure(dialog.FileName);
            _dataTransferMessage = "Posizione esterna impostata. Lo ZIP viene sostituito solo dopo aver verificato la nuova copia.";
            return true;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        { MessageBox.Show(this, e.Message, "GamePanel · copia esterna"); return false; }
    }

    private bool EnsureRecoveryDestination()
    {
        if (ReadRecoveryDestination() is not null) return true;
        if (!AppDistribution.HasPackageIdentity) return true;
        MessageBox.Show(this, "Prima del primo backup Store scegli uno ZIP esterno, per esempio in Documenti. Verrà aggiornato dopo ogni backup e potrà essere importato dopo una reinstallazione. Se annulli, il nuovo backup non viene creato.", "GamePanel · proteggi i backup");
        return ChooseRecoveryDestination();
    }

    private string PreserveData(CancellationToken token, IProgress<BackupProgress> progress)
    {
        _externalCopyFailed = false;
        if (ReadRecoveryDestination() is null)
        {
            _externalCopyFailed = AppDistribution.HasPackageIdentity;
            return _externalCopyFailed ? "ATTENZIONE: copia esterna non configurata." : "";
        }
        try
        {
            var result = UserDataProtection.Preserve(token, progress);
            return $"Copia esterna aggiornata e verificata: {result.Files} file.";
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or OperationCanceledException)
        { _externalCopyFailed = true; return "ATTENZIONE: dati conservati internamente, ma copia esterna NON aggiornata. Prima di disinstallare esporta i dati. " + e.Message; }
    }


    private BackupManifest CreateProtectedBackup(GameReport report, CancellationToken token, IProgress<BackupProgress> progress)
    {
        var snapshot = _backups.Create(report, token, progress);
        _dataTransferMessage = PreserveData(token, progress);
        if (_externalCopyFailed)
            throw new InvalidOperationException("Il backup interno è conservato, ma la copia esterna non è aggiornata. L'operazione è stata interrotta: controlla la destinazione prima di proseguire. " + _dataTransferMessage);
        return snapshot;
    }

    private async Task ConfigureRecoveryAsync()
    {
        if (_busy || !ChooseRecoveryDestination()) return;
        await RunBackupTaskAsync((token, progress) => PreserveData(token, progress),
            message => _dataTransferMessage = message, "Verifica della copia esterna");
    }

    private async Task ExportUserDataAsync()
    {
        if (_busy) return;
        var dialog = new SaveFileDialog { Title = "Esporta libreria, preferenze e backup fuori dall'app",
            Filter = UiLanguage.Text("ArchiveZipFilter"), DefaultExt = ".zip", AddExtension = true,
            FileName = "GamePanel-dati-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip", OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return;
        try { UserDataArchive.ValidateExternalPath(GamePanelPaths.Root, dialog.FileName, durable: true); }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { MessageBox.Show(this, e.Message, "GamePanel · esportazione"); return; }
        await RunBackupTaskAsync((token, progress) => UserDataArchive.Export(GamePanelPaths.Root, dialog.FileName, true, token, progress),
            result => _dataTransferMessage = $"Archivio esterno verificato: {result.Files} file · {result.Bytes / (1024d * 1024):F1} MiB. Puoi conservarlo per una reinstallazione.\n" + dialog.FileName,
            "Esportazione dei dati di GamePanel");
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
                MessageBox.Show(this, "Attendi il termine dell'operazione oppure interrompila prima di chiudere.", "GamePanel · operazione in corso");
                return;
            }
            if (ReadRecoveryDestination() is null)
            {
                if (_dataProtectionReadFailed && MessageBox.Show(this, _dataTransferMessage + "\n\nLa copia esterna non può essere aggiornata. Chiudere comunque? Non disinstallare prima di un'esportazione valida.", "GamePanel · copia esterna", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                { e.Cancel = true; return; }
                _closing = true; _checkUpdatesCancellation?.Cancel(); return;
            }
            e.Cancel = true;
            await RunBackupTaskAsync((token, progress) => PreserveData(token, progress), message =>
            {
                _dataTransferMessage = message;
                if (message.StartsWith("ATTENZIONE", StringComparison.Ordinal))
                {
                    if (MessageBox.Show(this, message + "\n\nChiudere comunque? I dati interni restano conservati finché non disinstalli o reimposti l'app.", "GamePanel · copia esterna", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                }
                _exitAfterProtection = true;
            }, "Aggiornamento della copia esterna prima di chiudere");
            if (_exitAfterProtection) _ = Dispatcher.BeginInvoke(new Action(Close));
        };
    }
    private bool _exitAfterProtection;
}
