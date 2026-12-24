using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using ModernDeviceManager.Core;
using Windows.ApplicationModel.DataTransfer;

namespace ModernDeviceManager.UI;

/// <summary>Everything the properties window of a device shows, used beside the tree and in windows of its own.</summary>
public sealed partial class DeviceView : UserControl
{
    BaseWindow? _window;
    Device? _device;
    List<Device> _all = [];
    List<Row> _properties = [];
    PowerSettings _power = new();
    int _turn; // answers that arrive after another device was picked are dropped
    bool _settingPower;

    public DeviceView() { InitializeComponent(); Tabs.SelectedItem = GeneralTab; }

    /// <summary>The main window that owns the list and refreshes it after a change.</summary>
    public MainWindow? Main { get; set; }

    public static string When(DateTime t) => t.ToString("g");

    public void Attach(BaseWindow w) { _window = w; Main ??= w as MainWindow; }
    public void Clear() { _device = null; _turn++; }

    public void Load(Device d, List<Device> all)
    {
        var same = _device?.Id == d.Id; _all = all;
        // A refresh with nothing new must not make the page jump.
        if (same && _device!.Problem == d.Problem && _device.Status == d.Status && _device.Inf == d.Inf && _device.Present == d.Present) { _device = d; return; }
        _device = d; _turn++;
        DeviceIcon.Source = Icons.ForDevice(d); NameText.Text = d.Name; SubText.Text = d.Present ? d.ClassName : $"{d.ClassName}, not connected";
        var admin = Devices.IsAdmin;
        StatusBar.Severity = d.Problem == 0 ? InfoBarSeverity.Success : d.Disabled || !d.Present ? InfoBarSeverity.Informational : InfoBarSeverity.Warning;
        StatusBar.Title = d.Problem == 0 ? "" : d.Disabled ? "Disabled" : !d.Present ? "Not connected" : "This device has a problem"; StatusBar.Message = Devices.StatusText(d);
        FixButton.Visibility = Show.Vis(d.Present && d.Problem != 0 && d.Problem is not (21 or 29 or 45 or 46 or 47)); FixButton.Content = d.Problem == 22 ? "Enable device" : d.Problem == 14 ? "Restart computer" : "Update driver"; FixButton.IsEnabled = admin;
        var parent = d.ParentId == null ? null : all.FirstOrDefault(x => x.Id.Equals(d.ParentId, StringComparison.OrdinalIgnoreCase));
        var place = Props.Str(d.DevInst, Keys.LocationInfo); var on = parent == null ? null : "on " + parent.Name;
        GeneralRows.ItemsSource = new List<Row> { new("Device type", d.ClassName), new("Manufacturer", Props.Str(d.DevInst, Keys.Manufacturer) ?? "Unknown"), new("Location", string.Join("\n", new[] { place, on }.Where(x => x != null)) is { Length: > 0 } l ? l : "Unknown"), new("Device instance path", d.Id) };
        UpdateButton.IsEnabled = admin && d.Present; RollbackButton.IsEnabled = admin && d.Present && d.Inf != null; UninstallButton.IsEnabled = admin;
        ToggleRow.Visibility = Show.Vis(d.CanDisable || d.Problem == 22); ToggleButton.IsEnabled = admin; var off = d.Problem == 22;
        ToggleTitle.Text = off ? "Enable device" : "Disable device"; ToggleSub.Text = off ? "Turn the device back on." : "Turn the device off without removing it."; ToggleButton.Content = off ? "Enable" : "Disable"; AutomationProperties.SetName(ToggleButton, ToggleTitle.Text);
        if (!same) { ResourcesTab.Visibility = PowerTab.Visibility = Visibility.Collapsed; }
        _ = LoadOptionalTabsAsync(d, _turn); ShowTab(Tabs.SelectedItem);
    }

    /// <summary>Resources and Power appear only for devices that have them, as in Device Manager.</summary>
    async Task LoadOptionalTabsAsync(Device d, int turn)
    {
        var (res, power) = await Task.Run(() => (ResourceReader.Of(d).List.Any(r => r.Kind != ResKind.Bus), d.Present ? PowerSettings.Read(d.Id) : new PowerSettings()));
        if (turn != _turn) return;
        ResourcesTab.Visibility = Show.Vis(res); PowerTab.Visibility = Show.Vis(power.Any); SetPower(power);
        if (Tabs.SelectedItem is { Visibility: Visibility.Collapsed }) Tabs.SelectedItem = GeneralTab;
    }

    void OnTab(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) => ShowTab(sender.SelectedItem);

    void ShowTab(SelectorBarItem? tab)
    {
        foreach (var (t, p) in new (SelectorBarItem, UIElement)[] { (GeneralTab, GeneralPage), (DriverTab, DriverPage), (DetailsTab, DetailsPage), (EventsTab, EventsPage), (ResourcesTab, ResourcesPage), (PowerTab, PowerPage), (MoreTab, MorePage) }) p.Visibility = Show.Vis(t == tab);
        if (_device is not { } d) return;
        if (tab == DriverTab) _ = LoadDriverAsync(d, _turn); else if (tab == DetailsTab) _ = LoadDetailsAsync(d, _turn); else if (tab == EventsTab) _ = LoadEventsAsync(d, _turn); else if (tab == ResourcesTab) _ = LoadResourcesAsync(d, _turn);
    }

    async Task LoadDriverAsync(Device d, int turn)
    {
        string? P(Native.DEVPROPKEY k) => Props.Str(d.DevInst, k);
        List<Row> Rows(string signer) => [new("Provider", P(Keys.DriverProvider) ?? "Unknown"), new("Date", Props.Get(d.DevInst, Keys.DriverDate)?.Date?.ToShortDateString() ?? "Not available"), new("Version", P(Keys.DriverVersion) ?? "Not available"), new("Digital signer", signer), new("INF file", d.Inf ?? "None")];
        DriverRows.ItemsSource = Rows("Checking…"); FileList.ItemsSource = null; NoFiles.Visibility = Visibility.Collapsed; DriverRing.IsActive = true; DriverRing.Visibility = Visibility.Visible;
        var (files, signer) = await Task.Run(() => (Drivers.Files(d), Drivers.Signer(d.Inf)));
        if (turn != _turn) return;
        DriverRing.IsActive = false; DriverRing.Visibility = Visibility.Collapsed; DriverRows.ItemsSource = Rows(signer); FileList.ItemsSource = files; NoFiles.Visibility = Show.Vis(files.Count == 0);
    }

    async Task LoadDetailsAsync(Device d, int turn)
    {
        var rows = await Task.Run(() => Props.All(d.DevInst).Select(p => new Row(p.Name, string.Join("\n", p.Value.Lines(p.Key)))).Where(r => r.Value.Length > 0).ToList());
        if (turn != _turn) return;
        _properties = rows; FilterProperties();
    }

    void OnFilter(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => FilterProperties();
    void FilterProperties()
    {
        var q = PropertyFilter.Text.Trim(); PropertyList.ItemsSource = q.Length == 0 ? _properties : _properties.Where(r => r.Label.Contains(q, StringComparison.CurrentCultureIgnoreCase) || r.Value.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
    }
    void OnPropertySelection(object sender, SelectionChangedEventArgs e) => CopyButton.Content = PropertyList.SelectedItems.Count == 0 ? "Copy all" : "Copy selected";
    void OnCopy(object sender, RoutedEventArgs e)
    {
        var rows = PropertyList.SelectedItems.Count > 0 ? PropertyList.SelectedItems.OfType<Row>() : (PropertyList.ItemsSource as IEnumerable<Row> ?? []);
        var data = new DataPackage(); data.SetText(string.Join("\r\n", rows.Select(r => $"{r.Label}\t{r.Value.Replace("\n", "; ")}"))); Clipboard.SetContent(data);
    }

    async Task LoadEventsAsync(Device d, int turn)
    {
        EventList.ItemsSource = null; NoEvents.Visibility = Visibility.Collapsed; EventsRing.IsActive = true; List<DeviceEvent> list = []; var note = "Windows has no events recorded for this device.";
        try { list = await Task.Run(() => Events.Of(d)); } catch (Exception e) { note = "The event log could not be read. " + e.Message; }
        if (turn != _turn) return;
        EventsRing.IsActive = false; EventList.ItemsSource = list; NoEvents.Text = note; NoEvents.Visibility = Show.Vis(list.Count == 0);
    }
    void OnAllEvents(object sender, RoutedEventArgs e) { if (_device is { } d) Events.OpenViewer(d.Id); }

    async Task LoadResourcesAsync(Device d, int turn)
    {
        var all = _all;
        var (list, allocated, conflicts) = await Task.Run(() => { var (l, a) = ResourceReader.Of(d); l = [.. l.Where(r => r.Kind != ResKind.Bus)]; return (l, a, ResourceReader.Conflicts(d, l, all)); });
        if (turn != _turn) return;
        ResourceNote.Text = allocated ? "Windows chose these settings automatically." : "This device is not using any resources now. These are the settings it would get."; ResourceRows.ItemsSource = list.Select(r => new Row(Resource.KindName(r.Kind), r.Setting)).ToList(); ResourceButton.IsEnabled = Devices.IsAdmin && d.Present;
        ConflictBar.Severity = conflicts.Count == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning; ConflictBar.Title = conflicts.Count == 0 ? "No conflicts" : Show.Plural(conflicts.Count, "conflict");
        ConflictBar.Message = string.Join("\n", conflicts.Select(c => $"{Resource.KindName(c.Mine.Kind)} {c.Mine.Setting} is also used by {c.Other.Name}"));
    }

    // ---------- power ----------

    void SetPower(PowerSettings p)
    {
        _settingPower = true; _power = p;
        foreach (var (s, v) in new[] { (OffSwitch, p.AllowOff), (WakeSwitch, p.Wake), (MagicSwitch, p.MagicOnly) }) { s.Visibility = Show.Vis(v != null); s.IsOn = v == true; s.IsEnabled = Devices.IsAdmin; }
        MagicSwitch.IsEnabled = Devices.IsAdmin && p.Wake != false; _settingPower = false;
    }

    async void OnPower(object sender, RoutedEventArgs e)
    {
        if (_settingPower || _device is not { } d || _window == null) return;
        var was = _power; var now = new PowerSettings { AllowOff = was.AllowOff == null ? null : OffSwitch.IsOn, Wake = was.Wake == null ? null : WakeSwitch.IsOn, MagicOnly = was.MagicOnly == null ? null : MagicSwitch.IsOn };
        await _window.RunAsync("Saving the power setting…", "The power setting was not changed", () => { PowerSettings.Write(d.Id, was, now); return true; });
        var read = await Task.Run(() => PowerSettings.Read(d.Id)); if (_device?.Id == d.Id) SetPower(read); // show what Windows really has
    }

    // ---------- actions ----------

    async void OnFix(object sender, RoutedEventArgs e)
    {
        if (_device is not { } d || _window == null) return;
        if (d.Problem == 22) await Actions.ToggleAsync(_window, Main, d); else if (d.Problem == 14) await _window.OfferRestartAsync(); else await Actions.UpdateAsync(_window, Main, d);
    }
    async void OnUpdate(object sender, RoutedEventArgs e) { if (_device is { } d && _window != null) await Actions.UpdateAsync(_window, Main, d); }
    async void OnToggle(object sender, RoutedEventArgs e) { if (_device is { } d && _window != null) await Actions.ToggleAsync(_window, Main, d); }
    async void OnUninstall(object sender, RoutedEventArgs e) { if (_device is { } d && _window != null) await Actions.UninstallAsync(_window, Main, d); }
    async void OnRollback(object sender, RoutedEventArgs e) { if (_device is { } d && _window != null) await Actions.RollbackAsync(_window, Main, d); }
    async void OnDriverPages(object sender, RoutedEventArgs e)
    {
        if (_device is not { } d || _window is not { } w) return; var h = w.Handle;
        var (ok, any) = await w.RunAsync("The driver's pages are open in another window.", "The driver's pages could not be opened", () => Drivers.ShowDriverPages(d, h));
        if (ok && !any) await w.TellAsync("No extra pages", "This device's driver doesn't add any pages of its own."); if (Main != null) await Main.RefreshAsync();
    }
    async void OnResourcePage(object sender, RoutedEventArgs e)
    {
        if (_device is not { } d || _window is not { } w) return; var h = w.Handle;
        var (ok, any) = await w.RunAsync("Windows' resource page is open in another window.", "The resource page could not be opened", () => Drivers.ShowResourcePage(d, h));
        if (ok && !any) await w.TellAsync("Nothing to change", "Windows doesn't allow this device's resources to be changed by hand."); if (Main != null) await Main.RefreshAsync();
    }
}
