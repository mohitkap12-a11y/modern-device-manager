using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModernDeviceManager.Core;

namespace ModernDeviceManager.UI;

/// <summary>The list of drivers to pick from, for a device or for a whole class.</summary>
public sealed partial class DriverPicker : UserControl
{
    readonly BaseWindow _window;
    readonly Func<bool, string?, List<DriverChoice>> _load;
    List<DriverChoice> _all = [];
    string? _inf;

    /// <param name="load">Reads the choices: compatible only or all, and from one INF if given.</param>
    public DriverPicker(BaseWindow window, bool offerCompatible, Func<bool, string?, List<DriverChoice>> load)
    {
        InitializeComponent(); _window = window; _load = load; CompatibleBox.Visibility = Show.Vis(offerCompatible); CompatibleBox.IsChecked = offerCompatible; Loaded += (_, _) => _ = ReadAsync();
    }

    public DriverChoice? Choice => List.SelectedItem as DriverChoice;
    public bool CompatibleOnly => CompatibleBox.IsChecked == true;
    public event Action? Changed;

    public static string Sub(DriverChoice c) => $"{c.Manufacturer}  ·  Version {c.Version}  ·  {c.Date?.ToShortDateString() ?? "no date"}  ·  {(c.Signed ? "Digitally signed" : "Not digitally signed")}{(c.Installed ? "  ·  In use now" : "")}";

    async Task ReadAsync()
    {
        List.ItemsSource = null; Empty.Visibility = Visibility.Collapsed; Ring.IsActive = true; var compatible = CompatibleOnly; var inf = _inf;
        try { _all = await Task.Run(() => _load(compatible, inf).OrderBy(c => c.Manufacturer, StringComparer.CurrentCultureIgnoreCase).ThenBy(c => c.Description, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(c => c.Date).ToList()); Empty.Text = "No drivers found."; }
        catch (DeviceException e) { _all = []; Empty.Text = e.Message; }
        Ring.IsActive = false; Apply();
    }
    void Apply()
    {
        var q = Filter.Text.Trim(); var l = q.Length == 0 ? _all : _all.Where(c => (c.Manufacturer + " " + c.Description).Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        List.ItemsSource = l; Empty.Visibility = Show.Vis(l.Count == 0); if (CompatibleOnly && l.Count > 0) List.SelectedItem = l.FirstOrDefault(c => c.Installed) ?? l[0]; Changed?.Invoke();
    }
    void OnFilter(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => Apply();
    void OnSelection(object sender, SelectionChangedEventArgs e) => Changed?.Invoke();
    void OnCompatible(object sender, RoutedEventArgs e) => _ = ReadAsync();
    async void OnDisk(object sender, RoutedEventArgs e) { if (await _window.PickInfAsync() is { } p) { _inf = p; await ReadAsync(); } }
}
