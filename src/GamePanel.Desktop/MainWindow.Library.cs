using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GamePanel.Core;
using Microsoft.Win32;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private readonly GameLibrary _libraryStore = new(GameLibrary.DefaultFolder);
    private LibrarySnapshot _library = new(1, null, []);
    private string _libraryMessage = UiLanguage.Text("SavedGames");
    private string _libraryQuery = "";
    private string? _relinkId;
    private ResponsiveLibraryPanel? _libraryCards;
    private int _librarySort;
    private GameReport? _capabilityReport;
    private GameCapabilities _selectedCapabilities = GameCapabilities.From(null);
    private GameCapabilities SelectedCapabilities
    {
        get
        {
            if (!ReferenceEquals(_capabilityReport, _report)) { _capabilityReport = _report; _selectedCapabilities = GameCapabilities.From(_report); }
            return _selectedCapabilities;
        }
    }
    private IReadOnlyList<GameVariantGroup>? _libraryVariantGroups;
    private void LoadLibrary()
    {
        try { _library = _libraryStore.Load(); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { _libraryMessage = UiLanguage.Text("LibraryReadError") + e.Message; }
    }
    private void RememberGame(GameReport report)
    {
        try
        {
            _library = _libraryStore.Remember(report, _relinkId);
            _libraryMessage = UiLanguage.Text("GameSaved");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { _libraryMessage = UiLanguage.Text("LibraryWriteError") + e.Message; }
    }
    private void RenderLibrary()
    {
        if (_library.Games.Count == 0)
        {
            _libraryCards = null;
            RenderLibraryOnboarding();
            return;
        }

        _libraryVariantGroups = ReadLibraryVariantGroups();
        if (AppDistribution.HasPackageIdentity && ReadRecoveryDestination() is null)
        {
            Card(UiLanguage.Text("ProtectLibrary"), UiLanguage.Text("ProtectLibraryHint"));
            var protect = Button(UiLanguage.Text("OpenBackups"), (_, _) => { _page = 3; Render(); _pageScroll.ScrollToTop(); });
            SmallAction(protect, UiLanguage.Text("OpenBackups"), "backup"); protect.IsEnabled = !_busy;
            protect.Margin = new Thickness(0, 0, 0, 20); _content.Children.Add(protect);
        }
        var hero = new Grid { Margin = new Thickness(0, 0, 0, 22) };
        hero.ColumnDefinitions.Add(new ColumnDefinition()); hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var intro = new StackPanel(); intro.Children.Add(Text(UiLanguage.Text("YourLibrary"), 32, Ink, FontWeights.Bold));
        var subtitle = Text(UiLanguage.Format("GameCount", _libraryVariantGroups.Count), 13, Muted); subtitle.Margin = new Thickness(0, 6, 12, 0); intro.Children.Add(subtitle); hero.Children.Add(intro);
        var add = Button(UiLanguage.Text("ImportGameIcon"), async (_, _) => await SelectAsync()); add.IsEnabled = !_busy;
        add.Background = Accent; add.Foreground = BackgroundBrush; add.Margin = new Thickness(0); add.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetAutomationId(add, "ImportLibraryGame"); var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var deselect = Button(UiLanguage.Text("DeselectGame"), (_, _) => DeselectLibraryGame()); SmallAction(deselect, UiLanguage.Text("DeselectGame"), "unmount"); SmallAction(add, UiLanguage.Text("ImportGameLabel"), "plus", primary: true);
        deselect.IsEnabled = !_busy && (_report is not null || _library.SelectedId is not null);
        deselect.Margin = new Thickness(0, 0, 10, 0); deselect.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetAutomationId(deselect, "DeselectLibraryGame");
        tools.Children.Add(deselect); tools.Children.Add(add); Grid.SetColumn(tools, 1); hero.Children.Add(tools); _content.Children.Add(hero);
        var message = Text(_libraryMessage, 12, Muted); message.Margin = new Thickness(0, 0, 0, 18); _content.Children.Add(message);
        System.Windows.Automation.AutomationProperties.SetAutomationId(message, "LibraryStatus");
        var label = Text(UiLanguage.Text("SearchLibrary"), 10, Muted, FontWeights.SemiBold); label.Margin = new Thickness(0, 0, 0, 8); _content.Children.Add(label);
        var search = new TextBox { Text = _libraryQuery, FontSize = 14, Foreground = Ink, CaretBrush = Accent, Background = Surface,
            BorderBrush = DesignSystem.Line, Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 22), IsEnabled = !_busy };
        System.Windows.Automation.AutomationProperties.SetAutomationId(search, "LibrarySearch");
        System.Windows.Automation.AutomationProperties.SetName(search, UiLanguage.Text("SearchLibraryHint"));
        var searchBox = new Grid(); search.Padding = new Thickness(12, 12, 45, 12); search.Margin = new Thickness(0);
        searchBox.Children.Add(search);
        var searchIcon = DesignSystem.Icon("search", Accent, 19); searchIcon.HorizontalAlignment = HorizontalAlignment.Right; searchIcon.VerticalAlignment = VerticalAlignment.Center;
        searchIcon.Margin = new Thickness(0, 0, 15, 0); searchIcon.IsHitTestVisible = false; searchBox.Children.Add(searchIcon);
        searchBox.Margin = new Thickness(0, 0, 0, 18);
        search.TextChanged += (_, _) => { _libraryQuery = search.Text; RenderLibraryCards(); }; _content.Children.Add(searchBox);
        if (_libraryVariantGroups.Count > 5)
        {
            var sortRow = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            var sort = new ComboBox { MinWidth = 215, MinHeight = 38, FontSize = 11, Foreground = Accent, HorizontalAlignment = HorizontalAlignment.Right,
                ItemsSource = new[] { UiLanguage.Text("Newest"), UiLanguage.Text("Oldest"), UiLanguage.Text("Alphabetical") }, SelectedIndex = _librarySort };
            System.Windows.Automation.AutomationProperties.SetAutomationId(sort, "LibrarySort");
            System.Windows.Automation.AutomationProperties.SetName(sort, UiLanguage.Text("SortGames"));
            sort.SelectionChanged += (_, _) => { if (sort.SelectedIndex >= 0) { _librarySort = sort.SelectedIndex; RenderLibraryCards(); } };
            sortRow.Children.Add(sort); _content.Children.Add(sortRow);
        }
        _libraryCards = new ResponsiveLibraryPanel();
        _content.Children.Add(_libraryCards); RenderLibraryCards();
    }
    private void DeselectLibraryGame()
    {
        if (_busy) return;
        try
        {
            _library = _libraryStore.ClearSelection(); _report = null; _path.Text = "";
            ResetBackups(); _export.IsEnabled = false; _analyze.IsEnabled = false;
            _libraryMessage = UiLanguage.Text("LibraryGameDeselectedYourLibrary");
            _status.Text = UiLanguage.Text("NoGame"); _page = 5;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { _libraryMessage = e.Message; }
        Render();
    }
    private void RenderLibraryCards()
    {
        if (_libraryCards is null) return; _libraryCards.Children.Clear();
        var groups = (_libraryVariantGroups ??= ReadLibraryVariantGroups()).Where(group => string.IsNullOrWhiteSpace(_libraryQuery)
            || group.Variants.Any(g => g.Title.Contains(_libraryQuery.Trim(), StringComparison.OrdinalIgnoreCase)
                || g.ExecutablePath.Contains(_libraryQuery.Trim(), StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        groups = (_librarySort == 2 ? groups.OrderBy(g => g.Original.Title, StringComparer.CurrentCultureIgnoreCase)
            : _librarySort == 1 ? groups.OrderBy(g => g.Variants.Max(v => v.LastPlayedAt ?? v.LastInspectedAt))
            : groups.OrderByDescending(g => g.Variants.Max(v => v.LastPlayedAt ?? v.LastInspectedAt)))
            .ThenBy(g => g.Original.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        foreach (var group in groups)
        {
            var original = group.Original;
            var game = group.Preferred(_library.SelectedId);
            var available = File.Exists(game.ExecutablePath);
            var body = new StackPanel();
            var art = new Grid { Height = 180, ClipToBounds = true };
            art.Children.Add(DesignSystem.HeroArtwork());
            AddLibraryCover(art, original);
            var badge = DesignSystem.Chip(available ? UiLanguage.Text("ImportedBadge") : UiLanguage.Text("MissingBadge"), available ? Accent : DesignSystem.Amber);
            badge.Margin = new Thickness(16); badge.VerticalAlignment = VerticalAlignment.Top; art.Children.Add(badge); body.Children.Add(art);
            var details = new StackPanel { Margin = new Thickness(16) };
            var title = Text(original.Title, 20, Ink, FontWeights.SemiBold); title.MaxHeight = 58; title.TextTrimming = TextTrimming.CharacterEllipsis; title.ToolTip = original.Title; details.Children.Add(title);
            if (group.Variants.Count > 1)
            {
                var variantLabel = Text(UiLanguage.Text("SelectVersion"), 10, Muted, FontWeights.SemiBold); variantLabel.Margin = new Thickness(0, 10, 0, 6); details.Children.Add(variantLabel);
                var selector = new ComboBox { Foreground = Ink, Background = Surface, BorderBrush = DesignSystem.Line,
                    IsEnabled = !_busy, Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Stretch };
                foreach (var variant in group.Variants)
                {
                    var label = variant.Id == original.Id ? UiLanguage.Text("OriginalVariant") : group.Variants.Count == 2 ? "Remix" : "Remix · " + variant.Title;
                    selector.Items.Add(new ComboBoxItem { Content = label + (File.Exists(variant.ExecutablePath) ? "" : UiLanguage.Text("MissingPath")),
                        Tag = variant.Id, ToolTip = variant.ExecutablePath });
                }
                selector.SelectedIndex = group.Variants.ToList().FindIndex(g => g.Id == game.Id);
                System.Windows.Automation.AutomationProperties.SetAutomationId(selector, "LibraryVariant-" + original.Id);
                selector.SelectionChanged += async (_, _) =>
                {
                    if (_busy || selector.SelectedItem is not ComboBoxItem { Tag: string id } || id == game.Id) return;
                    var selected = _library.Games.Single(g => g.Id == id);
                    try { _library = _libraryStore.Select(id); }
                    catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                    { _libraryMessage = e.Message; Render(); return; }
                    await InspectAsync(selected.ExecutablePath);
                    if (_closing) return;
                    _libraryMessage = _report is not null && string.Equals(_report.ExecutablePath, selected.ExecutablePath, StringComparison.OrdinalIgnoreCase)
                        ? UiLanguage.Text("LibraryVersionSelectedAndAnalyzed")
                        : UiLanguage.Text("LibraryVersionSelectedButAnalysis");
                    _page = 5; Render();
                };
                details.Children.Add(selector);
            }
            var version = game.Version?.ProductVersion ?? game.Version?.FileVersion;
            var versionLabel = version is null ? UiLanguage.Text("VersionMissing") : UiLanguage.Text("VersionPrefix") + version;
            details.Children.Add(LibraryFact("version", versionLabel));
            details.Children.Add(LibraryFact("folder", game.ExecutablePath));
            details.Children.Add(LibraryFact("clock", game.LastPlayedAt is null ? UiLanguage.Text("NeverLaunched") : UiLanguage.Text("LastLaunched") + game.LastPlayedAt.Value.LocalDateTime.ToString("dd MMM · HH:mm")));
            var play = Button(UiLanguage.Text("LaunchGame"), async (_, _) => await OpenLibraryGameAsync(game, true)); play.IsEnabled = !_busy && available;
            play.Background = Accent; play.Foreground = BackgroundBrush; SmallAction(play, UiLanguage.Text("LaunchGame"), "play", primary: true);
            System.Windows.Automation.AutomationProperties.SetAutomationId(play, "LibraryPlay-" + original.Id);
            var open = Button(UiLanguage.Text("Analyze"), async (_, _) => await OpenLibraryGameAsync(game, false)); open.IsEnabled = !_busy;
            SmallAction(open, UiLanguage.Text("Analyze"), "search"); System.Windows.Automation.AutomationProperties.SetAutomationId(open, "LibraryOpen-" + original.Id);
            var actions = EqualActions(play, open); actions.Margin = new Thickness(0, 7, 0, 0); details.Children.Add(actions);
            details.Children.Add(new Border { Height = 1, Background = DesignSystem.Line, Margin = new Thickness(0, 16, 0, 12) });
            var edit = new StackPanel();
            var rename = Button(UiLanguage.Text("Rename"), (_, _) => RenameLibraryGame(original)); rename.IsEnabled = !_busy;
            var relink = Button(UiLanguage.Text("Relink"), async (_, _) => await RelinkLibraryGameAsync(game)); relink.IsEnabled = !_busy;
            var remove = Button(group.Variants.Count > 1 ? UiLanguage.Text("RemoveVersion") : UiLanguage.Text("RemoveGame"), (_, _) => EditLibrary(() => _libraryStore.Remove(game.Id), UiLanguage.Text("LibraryEntryRemovedGameFiles"))); remove.IsEnabled = !_busy;
            SmallAction(rename, UiLanguage.Text("Rename"), "edit"); SmallAction(relink, UiLanguage.Text("Relink"), "link");
            SmallAction(remove, group.Variants.Count > 1 ? UiLanguage.Text("RemoveVersion") : UiLanguage.Text("RemoveGame"), "trash");
            var editRow = EqualActions(rename, relink); editRow.Margin = new Thickness(0, 0, 0, 10); edit.Children.Add(editRow); edit.Children.Add(remove);
            if (_library.Variants?.Any(v => v.VariantId == game.Id) == true)
            {
                var unlink = Button(UiLanguage.Text("Unlink"), (_, _) => EditLibrary(() => _libraryStore.UnlinkRemixVariant(game.Id), UiLanguage.Text("LibraryVariantUnlinkedFilesAnd")));
                SmallAction(unlink, UiLanguage.Text("Unlink"), "unmount"); unlink.IsEnabled = !_busy; System.Windows.Automation.AutomationProperties.SetAutomationId(unlink, "LibraryUnlinkVariant-" + game.Id); edit.Children.Add(unlink);
            }
            else if (group.Variants.Count == 1 && _library.Games.Count > 1)
            {
                var link = Button(UiLanguage.Text("LinkRemix"), (_, _) => LinkLibraryVariant(game)); SmallAction(link, UiLanguage.Text("LinkRemix"), "link"); link.IsEnabled = !_busy;
                System.Windows.Automation.AutomationProperties.SetAutomationId(link, "LibraryLinkVariant-" + game.Id); edit.Children.Add(link);
            }
            foreach (var button in edit.Children.OfType<Button>()) { button.FontSize = 11; button.Padding = new Thickness(8, 7, 8, 7); button.Background = Brushes.Transparent; button.Margin = new Thickness(0, 0, 0, 10); }
            details.Children.Add(edit); body.Children.Add(details);
            var card = new Border { Background = Surface, BorderBrush = group.Variants.Any(g => g.Id == _library.SelectedId) ? DesignSystem.Color("#526B3B") : DesignSystem.Line,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 18, 18), Child = body, ClipToBounds = true };
            System.Windows.Automation.AutomationProperties.SetAutomationId(card, "LibraryCard-" + original.Id); _libraryCards.Children.Add(card);
        }
        if (groups.Length == 0 && _library.Games.Count > 0) _libraryCards.Children.Add(Text(UiLanguage.Text("NoSearchResults"), 14, Muted));
    }
    private IReadOnlyList<GameVariantGroup> ReadLibraryVariantGroups()
    {
        try
        {
            var registered = new RemixManagedService().ListVariants();
            return GameLibraryVariants.Group(_library, registered.Select(v => (v.OriginalExecutablePath, v.RemixExecutablePath)));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            // Corrupt/missing profile metadata must never hide library entries or prevent their normal use.
            return GameLibraryVariants.Group(_library, []);
        }
    }
    private async Task OpenLibraryGameAsync(LibraryGame game, bool launch)
    {
        if (_busy) return;
        await InspectAsync(game.ExecutablePath);
        if (launch && _report is not null && string.Equals(_report.ExecutablePath, game.ExecutablePath, StringComparison.OrdinalIgnoreCase)) Launch();
    }
    private async Task RelinkLibraryGameAsync(LibraryGame game)
    {
        var picker = new OpenFileDialog { Title = UiLanguage.Text("LibraryRelink") + game.Title + UiLanguage.Text("LibraryToItsExe"), Filter = UiLanguage.Text("ExecutableFilter"), CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        _relinkId = game.Id;
        try { await InspectAsync(picker.FileName); }
        finally { _relinkId = null; }
    }
    private void RenameLibraryGame(LibraryGame game)
    {
        var input = new TextBox { Text = game.Title, MaxLength = 160, Padding = new Thickness(10), Foreground = Ink, Background = Surface, BorderBrush = DesignSystem.Line, Margin = new Thickness(0, 12, 0, 18) };
        var body = new StackPanel { Margin = new Thickness(22) }; body.Children.Add(Text(UiLanguage.Text("LibraryNameInTheLibrary"), 20, Ink, FontWeights.SemiBold)); body.Children.Add(input);
        var window = new Window { Owner = this, Title = UiLanguage.Text("LibraryRenameGame"), Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            Background = BackgroundBrush, Foreground = Ink, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body };
        window.Resources.Add(typeof(Button), DesignSystem.ButtonStyle());
        var actions = new WrapPanel(); var save = Button(UiLanguage.Text("LibrarySave"), (_, _) =>
        {
            try { _library = _libraryStore.Rename(game.Id, input.Text); window.DialogResult = true; }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { MessageBox.Show(window, e.Message, UiLanguage.Text("LibraryNameCouldNotBe"), MessageBoxButton.OK, MessageBoxImage.Information); }
        }); save.IsDefault = true; actions.Children.Add(save);
        var cancel = Button(UiLanguage.Text("LibraryCancel"), (_, _) => window.DialogResult = false); cancel.IsCancel = true; actions.Children.Add(cancel); body.Children.Add(actions);
        window.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        if (window.ShowDialog() == true) { _libraryMessage = UiLanguage.Text("LibraryNameUpdated"); Render(); }
    }
    private void LinkLibraryVariant(LibraryGame copy)
    {
        if (_busy) return;
        var groups = ReadLibraryVariantGroups();
        var parents = groups.Where(g => g.Original.Id != copy.Id && g.Variants.All(v => v.Id != copy.Id)).Select(g => g.Original).ToArray();
        if (parents.Length == 0) { _libraryMessage = UiLanguage.Text("LibraryImportTheOriginalGame"); Render(); return; }
        var body = new StackPanel { Margin = new Thickness(22) };
        body.Children.Add(Text(UiLanguage.Text("LibraryLinkTheRemixCopy"), 22, Ink, FontWeights.SemiBold));
        body.Children.Add(Text(UiLanguage.Text("LibraryChooseTheOriginalGame"), 12, Muted));
        var source = Text(UiLanguage.Text("LibraryCopy") + copy.ExecutablePath, 12, Ink); source.Margin = new Thickness(0, 12, 0, 12); body.Children.Add(source);
        var label = Text(UiLanguage.Text("LibraryOriginalGame"), 10, Muted, FontWeights.SemiBold); label.Margin = new Thickness(0, 6, 0, 8); body.Children.Add(label);
        var picker = new ComboBox { Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 18), MinWidth = 400 };
        foreach (var parent in parents) picker.Items.Add(new ComboBoxItem { Content = parent.Title + " · " + parent.ExecutablePath, Tag = parent.Id });
        System.Windows.Automation.AutomationProperties.SetAutomationId(picker, "LibraryVariantParent");
        body.Children.Add(picker);
        var window = new Window { Owner = this, Title = UiLanguage.Text("LibraryLinkRemixCopy"), Width = 680, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            Background = BackgroundBrush, Foreground = Ink, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body };
        window.Resources.Add(typeof(Button), DesignSystem.ButtonStyle());
        window.Resources.Add(typeof(ComboBox), DesignSystem.ComboBoxStyle());
        var actions = new WrapPanel(); var save = Button(UiLanguage.Text("LibraryConfirmLink"), (_, _) =>
        {
            if (picker.SelectedItem is not ComboBoxItem { Tag: string originalId }) return;
            try { _library = _libraryStore.LinkRemixVariant(originalId, copy.Id); window.DialogResult = true; }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { MessageBox.Show(window, e.Message, UiLanguage.Text("LibraryLinkCouldNotBe"), MessageBoxButton.OK, MessageBoxImage.Information); }
        }); save.IsEnabled = false; save.IsDefault = true;
        System.Windows.Automation.AutomationProperties.SetAutomationId(save, "ConfirmLibraryVariantLink");
        picker.SelectionChanged += (_, _) => save.IsEnabled = picker.SelectedItem is ComboBoxItem;
        actions.Children.Add(save); var cancel = Button(UiLanguage.Text("LibraryCancel"), (_, _) => window.DialogResult = false); cancel.IsCancel = true; actions.Children.Add(cancel); body.Children.Add(actions);
        if (window.ShowDialog() == true) { _libraryMessage = UiLanguage.Text("LibraryCopyLinkedChooseOriginal"); Render(); }
    }
    private void EditLibrary(Func<LibrarySnapshot> change, string message)
    {
        if (_busy) return;
        try { _library = change(); _libraryMessage = message; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { _libraryMessage = e.Message; }
        Render();
    }
}
