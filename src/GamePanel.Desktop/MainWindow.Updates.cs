using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using GamePanel.Core;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly SoftwareUpdates _softwareUpdates = new();
    private Button _updatesButton = null!;
    private bool _checkingUpdates;
    private CancellationTokenSource? _checkUpdatesCancellation;
    private static string UpdatesLabel => AppDistribution.HasPackageIdentity ? UiLanguage.Text("StoreUpdates") : UiLanguage.Text("CheckUpdates");
    private async Task CheckSoftwareUpdatesAsync()
    {
        if (_checkingUpdates || _busy) return;
        if (AppDistribution.HasPackageIdentity)
        {
            try { Process.Start(new ProcessStartInfo("ms-windows-store://downloadsandupdates") { UseShellExecute = true }); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
            { MessageBox.Show(this, UiLanguage.Text("UpdatesOpenTheMicrosoftStore") + e.Message, UiLanguage.Text("UpdatesGamepanelUpdates")); }
            return;
        }
        _checkingUpdates = true; _updatesButton.IsEnabled = false; _updatesButton.Content = UiLanguage.Text("UpdatesChecking");
        _checkUpdatesCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var result = await _softwareUpdates.CheckAsync(AppVersion.Current, _checkUpdatesCancellation.Token);
            if (_closing) return;
            if (result.Update is null)
            {
                MessageBox.Show(this, result.PublishedReleasesExist ? UiLanguage.Text("UpdatesYourAppIsUp") : UiLanguage.Text("UpdatesThereAreNoEligible"), UiLanguage.Text("UpdatesGamepanelUpdates"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (MessageBox.Show(this, UiLanguage.Format("UpdatesGamepanelResultUpdateVersion", result.Update.Version),
                UiLanguage.Text("UpdatesGamepanelUpdateAvailable"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (_busy) { MessageBox.Show(this, UiLanguage.Text("UpdatesFinishTheCurrentOperation")); return; }
            await InstallSoftwareUpdateAsync(result.Update);
        }
        catch (OperationCanceledException) { if (!_closing) MessageBox.Show(this, UiLanguage.Text("UpdatesTheCheckWasCanceled"), UiLanguage.Text("UpdatesGamepanelUpdates")); }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or HttpRequestException or JsonException or ArgumentException or UnauthorizedAccessException or KeyNotFoundException)
        { if (!_closing) MessageBox.Show(this, UiLanguage.Text("UpdatesCouldNotCheckFor") + e.Message, UiLanguage.Text("UpdatesGamepanelUpdates"), MessageBoxButton.OK, MessageBoxImage.Information); }
        finally
        {
            _checkUpdatesCancellation?.Dispose(); _checkUpdatesCancellation = null; _checkingUpdates = false;
            if (!_closing) { _updatesButton.Content = UpdatesLabel; _updatesButton.IsEnabled = !_busy; }
        }
    }
    private async Task InstallSoftwareUpdateAsync(SoftwareRelease release)
    {
        // A package's installation directory belongs to the deployment service, never our portable updater.
        if (AppDistribution.HasPackageIdentity)
            throw new InvalidOperationException(UiLanguage.Text("UpdatesThisCopyReceivesUpdates"));
        _busy = true; _path.IsReadOnly = true; _select.IsEnabled = false; _analyze.IsEnabled = false; _export.IsEnabled = false;
        _cancel.Content = UiLanguage.Text("UpdatesCancelDownload"); _cancel.Visibility = Visibility.Visible; _status.Text = UiLanguage.Text("UpdatesPreparingUpdate") + release.Version;
        var operation = new CancellationTokenSource(); _cancellation = operation; Render(); var handedOff = false;
        var progress = new Progress<BackupProgress>(p => { if (!_closing && ReferenceEquals(_cancellation, operation)) _status.Text = $"{p.Message} · {p.Completed}/{p.Total} KiB"; });
        try
        {
            var prepared = await _softwareUpdates.PrepareAsync(release, Path.Combine(GamePanelPaths.Root, "Updates"), operation.Token, progress);
            if (_closing) return;
            var directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
            var install = new UpdateInstallation(directory, prepared.ReadyDirectory, GamePanelPaths.Root);
            await Task.Run(() => { install.Preview(operation.Token); install.ProbeWriteAccess(); }, operation.Token);
            var helper = Path.Combine(prepared.ReadyDirectory, "GamePanel.Updater.exe");
            using var self = Process.GetCurrentProcess();
            var request = new UpdateRequest(1, directory, prepared.ReadyDirectory, GamePanelPaths.Root, self.Id, self.StartTime.ToUniversalTime().Ticks, release.Version, true);
            var requestPath = Path.Combine(prepared.Folder, "request.json");
            await File.WriteAllTextAsync(requestPath, JsonSerializer.Serialize(request), operation.Token);
            var start = new ProcessStartInfo(helper) { WorkingDirectory = prepared.ReadyDirectory, UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add("--request"); start.ArgumentList.Add(requestPath);
            using var process = Process.Start(start) ?? throw new InvalidOperationException(UiLanguage.Text("UpdatesTheUpdaterCouldNot"));
            handedOff = true;
        }
        catch (OperationCanceledException) { if (!_closing) _status.Text = UiLanguage.Text("UpdatesDownloadCanceledAppUnchanged"); }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or HttpRequestException or JsonException or ArgumentException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            if (!_closing)
            {
                _status.Text = UiLanguage.Text("UpdatesUpdateCouldNotBe");
                MessageBox.Show(this, e.Message + (e is UnauthorizedAccessException ? UiLanguage.Text("UpdatesIfTheGamepanelFolder") : "")
                    + UiLanguage.Text("UpdatesTheAppAndUser"), UiLanguage.Text("UpdatesGamepanelUpdate"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        finally
        {
            operation.Dispose(); _cancellation = null; _busy = false;
            if (handedOff) Application.Current.Shutdown();
            else if (!_closing)
            {
                _path.IsReadOnly = false; _select.IsEnabled = true; _analyze.IsEnabled = !string.IsNullOrWhiteSpace(_path.Text); _export.IsEnabled = _report is not null;
                _cancel.Content = UiLanguage.Text("UpdatesCancelAnalysis"); _cancel.Visibility = Visibility.Collapsed; Render();
            }
        }
    }
}
