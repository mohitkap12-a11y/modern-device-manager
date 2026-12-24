using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ModernDeviceManager.UI;

public sealed partial class FolderBox : UserControl
{
    readonly BaseWindow _window;
    public FolderBox(BaseWindow w) { InitializeComponent(); _window = w; }
    public string Path { get => PathBox.Text.Trim().Trim('"'); set => PathBox.Text = value; }
    public bool IncludeSubfolders => Deep.IsChecked == true;
    public bool Exists => Directory.Exists(Path);
    public event Action? Changed;
    void OnText(object sender, TextChangedEventArgs e) => Changed?.Invoke();
    async void OnBrowse(object sender, RoutedEventArgs e) { if (await _window.PickFolderAsync() is { } p) Path = p; }
}
