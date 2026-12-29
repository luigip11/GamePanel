using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        UiLanguage.Initialize();
        var app = new Application();
        app.Run(new MainWindow());
    }
}

internal sealed partial class MainWindow : Window
{
    private static readonly Brush BackgroundBrush = DesignSystem.Background;
    private static readonly Brush Surface = DesignSystem.Panel;
    private static readonly Brush Ink = DesignSystem.Text;
    private static readonly Brush Muted = DesignSystem.Muted;
    private static readonly Brush Accent = DesignSystem.Lime;
    private readonly TextBox _path = new()
    {
        FontSize = 14, Foreground = Ink, Background = Surface, CaretBrush = Accent,
        BorderBrush = Brush("#52637B"), BorderThickness = new Thickness(1),
        Padding = new Thickness(12), AcceptsReturn = false, AcceptsTab = false,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalContentAlignment = VerticalAlignment.Center,
        ToolTip = UiLanguage.Text("PasteFullPath")
    };
    private readonly TextBlock _status = Text(UiLanguage.Text("Ready"), 13, Muted);
    private readonly StackPanel _content = new() { Margin = new Thickness(32) };
    private Button _select = null!;
    private Button _analyze = null!;
    private Button _export = null!;
    private Button _cancel = null!;
    private readonly Dictionary<int, Button> _navigation = [];
    private GameReport? _report;
    private CancellationTokenSource? _cancellation;
    private int _page = 5;
    private bool _busy;
    private bool _closing;
    private readonly BackupService _backups = new(BackupService.DefaultStore);
    private IReadOnlyList<BackupSummary> _snapshots = [];
    private string? _selectedBackup;
    private string? _backupForPath;
    private RestorePlan? _restorePlan;
    private string _backupMessage = UiLanguage.Text("ProgramCreateARestorePoint");

    public MainWindow()
    {
        LoadLibrary();
        BuildShell();
        _path.TextChanged += (_, _) =>
        {
            _inputHint.Visibility = _path.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _analyze.IsEnabled = !_busy && !string.IsNullOrWhiteSpace(_path.Text);
            if (!_busy) ResetBackups();
            if (!_busy && _report is not null)
            {
                _report = null; _export.IsEnabled = false;
                _status.Text = UiLanguage.Text("ChangedPath");
                Render();
            }
            else if (!_busy && _page == 3) Render();
        };
        _path.PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter && _analyze.IsEnabled)
            { e.Handled = true; await InspectAsync(_path.Text); }
        };
        PreviewDragOver += (_, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Effects = !_busy && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 }
                ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        PreviewDrop += async (_, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true;
            if (!_busy && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths)
                await InspectAsync(paths[0]);
        };
        InitializeDataProtection();
        Loaded += (_, _) => { InitializeDisplays(); if (_page is 0 or 7) _path.Focus(); };
        Render();
    }

    private async Task SelectAsync()
    {
        var picker = new OpenFileDialog { Title = UiLanguage.Text("PickGameExe"), Filter = UiLanguage.Text("ExecutableFilter"), CheckFileExists = true, Multiselect = false };
        if (picker.ShowDialog(this) == true) await InspectAsync(picker.FileName);
    }

    private async Task InspectAsync(string path)
    {
        if (_busy) return;
        _busy = true; _select.IsEnabled = false; _analyze.IsEnabled = false;
        _path.IsReadOnly = true; _export.IsEnabled = false;
        _cancel.Visibility = Visibility.Visible;
        _report = null; _page = 0;
        ResetBackups();
        _path.Text = path;
        _status.Text = UiLanguage.Text("Analyzing");
        _cancellation = new CancellationTokenSource();
        Render();
        _pageScroll.ScrollToTop();
        try
        {
            var token = _cancellation.Token;
            var report = await Task.Run(() => new GameInspector().Inspect(path, token), token);
            if (_closing) return;
            _path.Text = report.ExecutablePath;
            _path.CaretIndex = _path.Text.Length;
            _report = report; _export.IsEnabled = true;
            RememberGame(report);
            await RefreshEffectsAsync(report.ExecutablePath);
            await RefreshScreenAsync(report.ExecutablePath);
            await RefreshAssetsAsync(report.ExecutablePath);
            await RefreshRemixManagedAsync(report.ExecutablePath);
            _status.Text = UiLanguage.Text("Analyzed");
        }
        catch (OperationCanceledException) { if (!_closing) _status.Text = UiLanguage.Text("AnalysisCanceled"); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or BadImageFormatException or ArgumentException or InvalidOperationException)
        {
            if (!_closing)
            {
                var title = e switch
                {
                    FileNotFoundException or DirectoryNotFoundException => UiLanguage.Text("FileNotFound"),
                    UnauthorizedAccessException => UiLanguage.Text("FileDenied"),
                    BadImageFormatException => UiLanguage.Text("UnknownExe"),
                    _ => UiLanguage.Text("AnalysisFailed")
                };
                var detail = e switch
                {
                    FileNotFoundException or DirectoryNotFoundException => UiLanguage.Text("CheckGamePath"),
                    UnauthorizedAccessException => UiLanguage.Text("CheckGamePermission"),
                    _ => e.Message
                };
                _status.Text = title;
                MessageBox.Show(this, detail + UiLanguage.Text("EnteredPath") + path, title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        finally
        {
            _cancellation.Dispose(); _cancellation = null; _busy = false;
            if (!_closing)
            {
                _select.IsEnabled = true; _path.IsReadOnly = false;
                _analyze.IsEnabled = !string.IsNullOrWhiteSpace(_path.Text);
                _cancel.Visibility = Visibility.Collapsed; Render();
            }
        }
    }

    private void Render()
    {
        _updatesButton.IsEnabled = !_busy && !_checkingUpdates;
        _sectionName.Text = PageTitles[_page].ToUpperInvariant();
        _gameContext.Text = GameName();
        _inputHint.Visibility = _path.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _content.Children.Clear();
        _gamePathExpander.Visibility = _page is 0 or 7 ? Visibility.Visible : Visibility.Collapsed;
        if (_page != _lastRenderedPage && IsAdvancedGraphicsPage(_page))
            _advancedNavigation.IsExpanded = true;
        _lastRenderedPage = _page;
        if (_hadAnalyzedGame != (_report is not null)) { _hadAnalyzedGame = _report is not null; _gamePathExpander.IsExpanded = !_hadAnalyzedGame; }
        foreach (var (i, navigation) in _navigation)
        {
            navigation.Background = i == _page ? DesignSystem.Color("#203127") : Brushes.Transparent;
            navigation.BorderBrush = i == _page ? DesignSystem.Color("#3C5536") : Brushes.Transparent;
            navigation.Content = NavigationContent(i, i == _page);
        }
        switch (_page)
        {
            case 0: RenderGame(); break;
            case 1: RenderDlss(); break;
            case 2: RenderHdr(); break;
            case 3: RenderBackups(); break;
            case 4: RenderDiagnostics(); break;
            case 5: RenderLibrary(); break;
            case 6: RenderScreen(); break;
            case 7: RenderAssets(); break;
            case 8: RenderHdrOptions(); break;
            case 9: RenderLanguageSettings(); break;
        }
        DesignSystem.SpaceActions(_content);
    }

    private void RenderGame() => RenderDashboard();

    private void RenderHdr() => RenderEffects();

    private void RenderDiagnostics()
    {
        Heading(UiLanguage.Text("ProgramDiagnostics"), UiLanguage.Text("ProgramLocalReportExportedOn"));
        if (_report is null) { Card(UiLanguage.Text("ProgramNoAnalysisAvailable"), UiLanguage.Text("ProgramSelectAnExecutableOn")); return; }
        Card(UiLanguage.Text("ProgramChecksAndLimitations"), string.Join("\n\n", _report.Notes));
        Card(UiLanguage.Text("ProgramExecutableSha"), _report.Sha256 + UiLanguage.Text("ProgramIdentifiesTheBytesThat"));
        Card(UiLanguage.Text("ProgramDetectedComponents"), string.Join("\n", _report.Components.Select(c => $"{c.RelativePath}\n{c.Kind} · {c.Version}").DefaultIfEmpty(UiLanguage.Text("ProgramNoneFoundInThe"))));
        Card("Privacy", UiLanguage.Text("ProgramTheExportedJsonContains"));
    }

    private void ResetBackups()
    {
        ResetEffects();
        ResetRemixManaged();
        ResetScreen();
        ResetAssets();
        _snapshots = []; _selectedBackup = null; _backupForPath = null; _restorePlan = null;
        _backupMessage = UiLanguage.Text("ProgramCreateARestorePoint");
    }

    private void RenderBackups()
    {
        Heading(UiLanguage.Text("ProgramBackupAndRestore"), UiLanguage.Text("ProgramVerifiedLocalCopiesAre"));
        RenderUserDataProtection();
        Card(UiLanguage.Text("ProgramYourRestorePoint"), _backupMessage);
        var scope = Text(UiLanguage.Text("ProgramBackUpTheExecutable"), 12, Muted);
        scope.Margin = new Thickness(0, 0, 0, 14); _content.Children.Add(scope);
        var create = Button(UiLanguage.Text("ProgramCreateBackup"), async (_, _) => await CreateBackupAsync());
        System.Windows.Automation.AutomationProperties.SetAutomationId(create, "CreateBackup");
        create.IsEnabled = !_busy && _report is not null;
        create.Background = Accent; create.Foreground = BackgroundBrush; create.BorderBrush = Accent;
        var load = Button(UiLanguage.Text("ProgramLoadBackupsForThis"), async (_, _) => await LoadBackupsAsync());
        load.IsEnabled = !_busy && !string.IsNullOrWhiteSpace(_path.Text);
        SmallAction(create, UiLanguage.Text("ProgramCreateBackup"), "plus", primary: true); SmallAction(load, UiLanguage.Text("ProgramLoadBackupsForThis"), "folder");
        System.Windows.Automation.AutomationProperties.SetAutomationId(load, "LoadBackups");
        var backupActions = EqualActions(create, load); backupActions.Margin = new Thickness(0, 0, 0, 26); _content.Children.Add(backupActions);
        RenderBackupPoints();
        if (_restorePlan is not null)
        {
            var conflicts = _restorePlan.Files.Where(f => f.Disposition == RestoreDisposition.Conflict).Select(f => f.RelativePath).ToArray();
            var missing = _restorePlan.Files.Where(f => f.Disposition == RestoreDisposition.Missing).Select(f => f.RelativePath).ToArray();
            if (conflicts.Length > 0)
                Card(UiLanguage.Text("ProgramRestoreBlocked"), UiLanguage.Text("ProgramTheseFilesDifferFrom") + string.Join("\n", conflicts));
            else if (missing.Length == 0)
            {
                Card(UiLanguage.Text("ProgramVerificationComplete"), UiLanguage.Text("ProgramTheBackupsMatchTheir"));
                if (_restorePlan.HasPendingRepair)
                {
                    var finish = Button(UiLanguage.Text("ProgramCompleteInterruptedRestore"), async (_, _) => await RestoreBackupAsync());
                    finish.IsEnabled = !_busy; _content.Children.Add(finish);
                }
            }
            else
            {
                Card(UiLanguage.Format("ProgramMissingFilesToRestore", missing.Length), string.Join("\n", missing));
                var restore = Button(UiLanguage.Format("ProgramRestoreOrResumeMissing", missing.Length), async (_, _) => await RestoreBackupAsync());
                System.Windows.Automation.AutomationProperties.SetAutomationId(restore, "RestoreMissing");
                restore.Background = Accent; restore.Foreground = BackgroundBrush; restore.BorderBrush = Accent;
                restore.IsEnabled = !_busy; _content.Children.Add(restore);
            }
        }
        Details(UiLanguage.Text("ProgramHowRecoveryWorks"), UiLanguage.Text("ProgramRecoveryRestoresMissingFiles"));
        Details(UiLanguage.Text("ProgramBackupLocationAndPermissions"), _backups.StorePath + UiLanguage.Text("ProgramKeepThisLocalBackup"));
    }

    private sealed record BackupChoice(string Id, string Label);

    private async Task CreateBackupAsync()
    {
        var report = _report;
        if (report is null || !EnsureRecoveryDestination()) return;
        await RunBackupTaskAsync((token, progress) =>
        {
            var snapshot = _backups.Create(report, token, progress);
            return (Snapshot: snapshot, List: _backups.List(report.ExecutablePath), Protection: PreserveData(token, progress));
        }, result =>
        {
            _snapshots = result.List; _selectedBackup = result.Snapshot.Id; _backupForPath = report.ExecutablePath;
            _restorePlan = null;
            _backupMessage = UiLanguage.Format("ProgramBackupCreatedAndVerified", result.Snapshot.Files.Count(f => f.Existed), result.Protection);
        }, UiLanguage.Text("ProgramCreatingBackup"));
    }

    private async Task LoadBackupsAsync()
    {
        var raw = _path.Text;
        await RunBackupTaskAsync((_, _) =>
        {
            var path = Path.GetFullPath(ExecutablePath.Normalize(raw));
            return (Path: path, List: _backups.List(path));
        }, result =>
        {
            _backupForPath = result.Path; _snapshots = result.List; _selectedBackup = _snapshots.FirstOrDefault()?.Id;
            _restorePlan = null; _backupMessage = UiLanguage.Format("ProgramBackupsForThisPath", _snapshots.Count);
        }, UiLanguage.Text("ProgramLoadingBackups"));
    }

    private async Task PreviewBackupAsync()
    {
        var path = _backupForPath; var id = _selectedBackup;
        if (path is null || id is null) return;
        await RunBackupTaskAsync((token, _) => _backups.Preview(path, id, token), plan =>
        {
            _restorePlan = plan;
            _backupMessage = plan.HasConflicts ? UiLanguage.Text("ProgramConflictsFoundNoFiles") : UiLanguage.Text("ProgramBackupsVerifiedReviewThe");
        }, UiLanguage.Text("ProgramVerifyingBackupsAndGame"));
    }

    private async Task RestoreBackupAsync()
    {
        var path = _backupForPath; var id = _selectedBackup;
        if (path is null || id is null || _restorePlan is null || _restorePlan.HasConflicts) return;
        await RunBackupTaskAsync((token, progress) =>
        {
            var result = _backups.Restore(path, id, token, progress);
            return (Result: result, Plan: _backups.Preview(path, id, token));
        }, result =>
        {
            _restorePlan = result.Plan; _report = null; _export.IsEnabled = false;
            _backupMessage = UiLanguage.Format("ProgramRestoreCompleteResultResult", result.Result.Restored, result.Result.Verified);
        }, UiLanguage.Text("ProgramRestoringMissingFiles"));
    }

    private async Task RunBackupTaskAsync<T>(Func<CancellationToken, IProgress<BackupProgress>, T> work,
        Action<T> completed, string message)
    {
        if (_busy) return;
        _externalCopyFailed = false;
        _busy = true; _path.IsReadOnly = true; _select.IsEnabled = false; _analyze.IsEnabled = false; _export.IsEnabled = false;
        _cancel.Content = UiLanguage.Text("ProgramStopOperation");
        _cancel.Visibility = Visibility.Visible; _status.Text = message; _restorePlan = null;
        _cancellation = new CancellationTokenSource(); Render();
        var operation = _cancellation;
        var progress = new Progress<BackupProgress>(p => { if (!_closing && _busy && ReferenceEquals(_cancellation, operation)) _status.Text = $"{p.Message} · {p.Completed}/{p.Total}"; });
        try
        {
            var token = _cancellation.Token;
            var result = await Task.Run(() => work(token, progress), token);
            if (!_closing) { completed(result); _status.Text = _externalCopyFailed ? UiLanguage.Text("ProgramInternalDataKeptExternal") : UiLanguage.Text("ProgramBackupOperationCompleted"); }
        }
        catch (OperationCanceledException)
        {
            if (!_closing) { _backupMessage = UiLanguage.Text("ProgramOperationInterruptedReloadAnd"); _status.Text = UiLanguage.Text("ProgramOperationInterrupted"); }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            if (!_closing) { _backupMessage = e.Message; _status.Text = UiLanguage.Text("ProgramBackupOperationCouldNot"); }
        }
        finally
        {
            _cancellation.Dispose(); _cancellation = null; _busy = false;
            if (!_closing)
            {
                _path.IsReadOnly = false; _select.IsEnabled = true;
                _analyze.IsEnabled = !string.IsNullOrWhiteSpace(_path.Text); _export.IsEnabled = _report is not null;
                _cancel.Content = UiLanguage.Text("CancelAnalysis"); _cancel.Visibility = Visibility.Collapsed; Render();
            }
        }
    }

    private void Export()
    {
        if (_report is null) return;
        var dialog = new SaveFileDialog { Title = UiLanguage.Text("ProgramExportLocalReport"), Filter = "Report JSON (*.json)|*.json", DefaultExt = ".json", AddExtension = true, FileName = "GamePanel-analysis.json", OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (!string.Equals(System.IO.Path.GetExtension(dialog.FileName), ".json", StringComparison.OrdinalIgnoreCase))
                throw new IOException(UiLanguage.Text("ProgramTheReportMustHave"));
            var gameFolder = System.IO.Path.GetDirectoryName(_report.ExecutablePath)! + System.IO.Path.DirectorySeparatorChar;
            if (System.IO.Path.GetFullPath(dialog.FileName).StartsWith(gameFolder, StringComparison.OrdinalIgnoreCase))
                throw new IOException(UiLanguage.Text("ProgramSaveTheReportOutside"));
            System.IO.File.WriteAllText(dialog.FileName, GameInspector.ToJson(_report));
            _status.Text = UiLanguage.Text("ProgramReportExportedContainsLocal");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        { MessageBox.Show(this, e.Message, UiLanguage.Text("ProgramExportCouldNotBe"), MessageBoxButton.OK, MessageBoxImage.Information); }
    }

    private void Launch(bool viaExplorer = false)
    {
        if (_busy || _report is null) return;
        try
        {
            if (_resolutionProfiles.HasPending(_report.ExecutablePath)) throw new InvalidOperationException(UiLanguage.Text("ProgramCompleteOrCancelThe"));
            if (_profiles.Status(_report.ExecutablePath).Pending || _widescreen.Status(_report.ExecutablePath).Pending
                || _remixManaged.HasPendingOperation(_report.ExecutablePath) || _assets.Status(_report.ExecutablePath).Pending)
                throw new InvalidOperationException(UiLanguage.Text("ProgramCompleteOrCancelThe56"));
            var resolutionArguments = _resolutionProfiles.LaunchArguments(_report);
            var explorer = viaExplorer || UseExplorerForSelectedGame;
            if (explorer && resolutionArguments.Count != 0) throw new InvalidOperationException(UiLanguage.Text("ProgramLaunchingThroughFileExplorer"));
            var route = explorer ? "ExplorerDesktop" : "GamePanel";
            RecordLaunch(route, resolutionArguments, "Prepared");
            if (explorer)
            {
                try { ExplorerGameLauncher.Launch(_report.ExecutablePath); RecordLaunch(route, resolutionArguments, "Requested"); }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
                { RecordLaunch(route, resolutionArguments, "Failed", error: e.Message); throw; }
                _status.Text = UiLanguage.Text("ProgramLaunchRequestedThroughFile");
            }
            else
            {
                var start = new ProcessStartInfo(_report.ExecutablePath)
                { WorkingDirectory = System.IO.Path.GetDirectoryName(_report.ExecutablePath), UseShellExecute = resolutionArguments.Count == 0 };
                foreach (var argument in resolutionArguments) start.ArgumentList.Add(argument);
                using var started = Process.Start(start);
                if (started is null) throw new InvalidOperationException(UiLanguage.Text("ProgramWindowsDidNotReturn"));
                RecordLaunch(route, resolutionArguments, "Started", started.Id);
            }
            try { _library = _libraryStore.MarkPlayed(_report.ExecutablePath); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { _libraryMessage = UiLanguage.Text("ProgramLaunchRequestedLastLaunch") + e.Message; }
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        { MessageBox.Show(this, e.Message, UiLanguage.Text("ProgramLaunchCouldNotBe"), MessageBoxButton.OK, MessageBoxImage.Information); }
    }

    private void Heading(string title, string description)
    { _content.Children.Add(Text(title, 25, Ink, FontWeights.SemiBold)); var t = Text(description, 14, Muted); t.Margin = new Thickness(0, 6, 0, 24); _content.Children.Add(t); }

    private void Card(string title, string description)
    {
        var stack = new StackPanel();
        stack.Children.Add(Text(title, 17, Ink, FontWeights.SemiBold));
        var body = Text(description, 14, Muted); body.Margin = new Thickness(0, 10, 0, 0); body.LineHeight = 23; stack.Children.Add(body);
        _content.Children.Add(new Border { Background = Surface, BorderBrush = DesignSystem.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(22), Margin = new Thickness(0, 0, 0, 16), Child = stack });
    }

    private static TextBlock Text(string value, double size, Brush color, FontWeight? weight = null) => new()
    { Text = value, FontSize = size, Foreground = color, FontWeight = weight ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
    private static Brush Brush(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    private static Button Button(string text, RoutedEventHandler handler)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(16, 12, 16, 12), Cursor = System.Windows.Input.Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Center };
        button.Click += handler; return button;
    }

}

internal static partial class Hardware
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }
    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice display, uint flags);

    public static string DisplayDevices()
    {
        var names = new HashSet<string>();
        for (uint i = 0; i < 32; i++)
        {
            var display = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>(), DeviceName = "", DeviceString = "", DeviceId = "", DeviceKey = "" };
            if (!EnumDisplayDevices(null, i, ref display, 0)) break;
            if (!string.IsNullOrWhiteSpace(display.DeviceString) && (display.StateFlags & 8) == 0) names.Add(display.DeviceString);
        }
        return names.Count > 0 ? string.Join("\n", names) : UiLanguage.Text("ProgramDisplayAdaptersCouldNot");
    }
}
