using System.Windows;
using System.Windows.Controls;

namespace CasualNoMore;

/// <summary>Seletor de idioma com bandeiras, como no app mobile. Vale na hora.</summary>
public partial class LanguageSelector : UserControl
{
    readonly bool _ready;

    /// <summary>Onde salvar a escolha.</summary>
    public Settings? Settings { get; set; }

    public LanguageSelector()
    {
        InitializeComponent();
        (Lang.Current == "pt" ? Pt : En).IsChecked = true;
        _ready = true;
    }

    void Pt_Checked(object sender, RoutedEventArgs e) => Pick("pt");
    void En_Checked(object sender, RoutedEventArgs e) => Pick("en");

    void Pick(string language)
    {
        if (!_ready || language == Lang.Current) return;
        if (Settings != null)
        {
            Settings.Data.Language = language;
            Settings.Save();
        }
        Lang.Use(language);
    }
}
