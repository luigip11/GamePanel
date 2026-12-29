using System.Globalization;
using System.IO;
using System.Resources;
using GamePanel.Core;

namespace GamePanel.Desktop;

internal static class UiLanguage
{
    internal const string SystemChoice = "system";
    internal const string ItalianChoice = "it-IT";
    internal const string EnglishChoice = "en";
    internal const string PreferenceFileName = "UiLanguage.txt";

    private static readonly ResourceManager Strings = new("GamePanel.Desktop.UiStrings", typeof(UiLanguage).Assembly);
    private static CultureInfo _culture = CultureInfo.GetCultureInfo(ItalianChoice);

    internal static string Choice { get; private set; } = SystemChoice;

    private static string PreferencePath => Path.Combine(GamePanelPaths.Root, PreferenceFileName);

    internal static void Initialize()
    {
        try
        {
            var saved = File.ReadAllText(PreferencePath).Trim();
            if (saved is SystemChoice or ItalianChoice or EnglishChoice) Choice = saved;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Unavailable preferences leave system language detection active.
        }

        var language = Choice == SystemChoice
            ? (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "it" ? ItalianChoice : EnglishChoice)
            : Choice;
        _culture = CultureInfo.GetCultureInfo(language);
    }

    internal static string Text(string key) =>
        Strings.GetString(key, _culture) ?? throw new InvalidOperationException($"Missing UI string: {key}");

    internal static string Format(string key, params object[] values) =>
        string.Format(_culture, Text(key), values);

    internal static void Save(string choice)
    {
        if (choice is not (SystemChoice or ItalianChoice or EnglishChoice))
            throw new ArgumentOutOfRangeException(nameof(choice));

        Directory.CreateDirectory(GamePanelPaths.Root);
        var temporary = Path.Combine(GamePanelPaths.Root, $"{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, choice);
            File.Move(temporary, PreferencePath, overwrite: true);
            Choice = choice;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
