using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace GamePanel.Desktop;

internal sealed partial class MainWindow
{
    private void RenderLibraryOnboarding()
    {
        var heading = Text(UiLanguage.Text("YourLibrary"), 32, Ink, FontWeights.Bold);
        heading.Margin = new Thickness(0, 0, 0, 22);
        _content.Children.Add(heading);

        var body = new StackPanel();
        var icon = DesignSystem.Icon("game", Accent, 46);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        body.Children.Add(icon);

        var title = Text(UiLanguage.Text("OnboardingTitle"), 24, Ink, FontWeights.SemiBold);
        title.TextAlignment = TextAlignment.Center;
        title.Margin = new Thickness(0, 14, 0, 8);
        body.Children.Add(title);
        var detail = Text(UiLanguage.Text("OnboardingDetail"), 14, Muted);
        detail.TextAlignment = TextAlignment.Center;
        detail.Margin = new Thickness(0, 0, 0, 22);
        body.Children.Add(detail);

        var import = Button(UiLanguage.Text("ImportGameLabel"), async (_, _) => await SelectAsync());
        SmallAction(import, UiLanguage.Text("ImportGameLabel"), "plus", primary: true);
        import.Background = Accent;
        import.BorderBrush = Accent;
        import.Foreground = BackgroundBrush;
        import.IsEnabled = !_busy;
        import.HorizontalAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetAutomationId(import, "ImportLibraryGame");
        body.Children.Add(import);

        var restore = Button(UiLanguage.Text("RestoreLibrary"), (_, _) =>
        {
            _page = 3;
            Render();
            _pageScroll.ScrollToTop();
        });
        SmallAction(restore, UiLanguage.Text("RestoreLibrary"), "backup");
        restore.IsEnabled = !_busy;
        restore.HorizontalAlignment = HorizontalAlignment.Stretch;
        restore.Margin = new Thickness(0, 10, 0, 0);
        AutomationProperties.SetAutomationId(restore, "RestoreExistingLibrary");
        body.Children.Add(restore);

        var hint = Text(UiLanguage.Text("OnboardingRecoveryHint"), 12, Muted);
        hint.TextAlignment = TextAlignment.Center;
        hint.Margin = new Thickness(0, 12, 0, 0);
        body.Children.Add(hint);

        _content.Children.Add(new Border
        {
            Background = Surface, BorderBrush = DesignSystem.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(28), MaxWidth = 640,
            HorizontalAlignment = HorizontalAlignment.Stretch, Child = body
        });

        var status = Text(_libraryMessage, 12, Muted);
        status.Margin = new Thickness(0, 16, 0, 0);
        AutomationProperties.SetAutomationId(status, "LibraryStatus");
        _content.Children.Add(status);
    }

    private void RenderLanguageSettings()
    {
        var heading = Text(UiLanguage.Text("PageSettings"), 32, Ink, FontWeights.Bold);
        heading.Margin = new Thickness(0, 0, 0, 22);
        _content.Children.Add(heading);
        Card(UiLanguage.Text("InterfaceLanguage"), UiLanguage.Text("SettingsHint"));

        var selector = new ComboBox
        {
            MinWidth = 260, MinHeight = 38, IsEnabled = !_busy,
            HorizontalAlignment = HorizontalAlignment.Left, SelectedValuePath = "Tag"
        };
        selector.Items.Add(new ComboBoxItem { Content = UiLanguage.Text("SystemLanguage"), Tag = UiLanguage.SystemChoice });
        selector.Items.Add(new ComboBoxItem { Content = "Italiano", Tag = UiLanguage.ItalianChoice });
        selector.Items.Add(new ComboBoxItem { Content = "English", Tag = UiLanguage.EnglishChoice });
        selector.SelectedValue = UiLanguage.Choice;
        AutomationProperties.SetAutomationId(selector, "InterfaceLanguage");

        var label = new Label
        {
            Content = UiLanguage.Text("LanguageLabel"), Target = selector, Foreground = Ink,
            Padding = new Thickness(0), Margin = new Thickness(0, 0, 0, 8)
        };
        _content.Children.Add(label);
        _content.Children.Add(selector);

        var hint = Text(UiLanguage.Text("LanguageRestart"), 12, Muted);
        hint.Margin = new Thickness(0, 12, 0, 0);
        _content.Children.Add(hint);

        selector.SelectionChanged += (_, _) =>
        {
            if (_busy || selector.SelectedValue is not string choice || choice == UiLanguage.Choice) return;
            try
            {
                UiLanguage.Save(choice);
                hint.Text = UiLanguage.Text("LanguageRestart");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                selector.SelectedValue = UiLanguage.Choice;
                hint.Text = UiLanguage.Text("LanguageSaveError");
            }
        };
    }
}
