using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using ModernDeviceManager.Core;
using VirtualKey = Windows.System.VirtualKey;
using VirtualKeyModifiers = Windows.System.VirtualKeyModifiers;

namespace ModernDeviceManager.UI;

public sealed partial class MainWindow : BaseWindow
{
    readonly DispatcherQueueTimer _hardwareTimer, _searchTimer, _typeTimer;
    readonly Dictionary<string, PropertiesWindow> _windows = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string[]> _hardwareIds = new(StringComparer.OrdinalIgnoreCase);
    List<Device> _all = [];
    Item? _root;
    ViewMode _mode = ViewMode.DevicesByType;
    bool _showHidden, _loading, _again, _filling;
    string _typed = "", _selectedKey = "root";

    public MainWindow()
    {
        InitializeComponent();
        SetBody(Page);
        Title = "Modern Device Manager";
        ExtendsContentIntoTitleBar = true; SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;
        SetSize(1180, 800);
        BuildViewMenu();
        AdminBar.IsOpen = !Devices.IsAdmin;
        if (RuntimeInformation.OSArchitecture == Architecture.Arm64 && RuntimeInformation.ProcessArchitecture != Architecture.Arm64) { AdminBar.IsOpen = true; AdminBar.Title = "Wrong version for this PC"; AdminBar.Message = "This is the app for Intel and AMD processors. You can look at devices, but to change drivers on this ARM PC, get the ARM64 version."; }
        foreach (var b in new[] { AddDriversButton, LegacyButton }) b.IsEnabled = Devices.IsAdmin;
        DevicePane.Attach(this);
        _hardwareTimer = Timer(700, () => _ = RefreshAsync()); _searchTimer = Timer(250, FillTree); _typeTimer = Timer(1000, () => _typed = "");
        Accelerate(VirtualKey.Delete, VirtualKeyModifiers.None, () => OnRemove(this, new()), RemoveButton); Accelerate(VirtualKey.Enter, VirtualKeyModifiers.Menu, () => OnProperties(this, new()), PropertiesButton);
        Accelerate(VirtualKey.F1, VirtualKeyModifiers.None, () => OnHelp(this, new()), null);
        HardwareWatch.Start(Handle, () => { _hardwareTimer.Stop(); _hardwareTimer.Start(); });
        Closed += (_, _) => { HardwareWatch.Stop(); foreach (var w in _windows.Values.ToList()) w.Close(); };
        _ = RefreshAsync();
    }

    /// <summary>One pane when there is no room for two. Details then open in a window of their own.</summary>
    void OnPageSize(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < 800; if (DetailPane.Visibility == Show.Vis(!narrow)) return;
        DetailPane.Visibility = Show.Vis(!narrow); DetailColumn.Width = narrow ? new GridLength(0) : new GridLength(3, GridUnitType.Star);
        TreeColumn.Width = new GridLength(narrow ? 1 : 2, GridUnitType.Star); TreeColumn.MaxWidth = narrow ? double.PositiveInfinity : 520; SearchBox.MinWidth = narrow ? 180 : 320;
    }

    Item? Selected => Tree.SelectedNode?.Content as Item;

    DispatcherQueueTimer Timer(int ms, Action tick)
    {
        var t = DispatcherQueue.CreateTimer(); t.Interval = TimeSpan.FromMilliseconds(ms); t.IsRepeating = false; t.Tick += (_, _) => tick(); return t;
    }

    void Accelerate(VirtualKey key, VirtualKeyModifiers mods, Action act, Control? needs)
    {
        var k = new KeyboardAccelerator { Key = key, Modifiers = mods };
        k.Invoked += (_, e) => { if (FocusManager.GetFocusedElement(Page.XamlRoot) is TextBox) return; e.Handled = true; if (needs is null or { IsEnabled: true, Visibility: Visibility.Visible }) act(); };
        Page.KeyboardAccelerators.Add(k); Page.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
    }

    // ---------- loading ----------

    /// <summary>Reads the devices again and keeps what is open and selected.</summary>
    public async Task RefreshAsync()
    {
        if (_loading || IsBusy) { _again = true; return; }
        _loading = true; if (_root == null) LoadingRing.IsActive = true;
        try
        {
            do
            {
                _again = false; var mode = _mode; var hidden = _showHidden;
                var (all, root) = await Task.Run(() =>
                {
                    var list = Devices.List(); List<DriverPackage>? packages = null;
                    var tree = Views.Build(mode, list, hidden, Environment.MachineName, () => packages ??= Drivers.Packages(list.Select(d => d.Inf!).Where(i => i != null), hidden), d => ResourceReader.Of(d).List, Props.ContainerName);
                    Icons.Load(tree.Walk().Where(i => i.Glyph == null).Select(i => i.IconClass)); return (list, tree);
                });
                if (IsClosed) return;
                _all = all; _root = root; if (!_again) FillTree();
            } while (_again);
        }
        catch (Exception e) { await TellAsync("The device list could not be read", e.Message); }
        finally { _loading = false; LoadingRing.IsActive = false; }
        foreach (var w in _windows.Values.ToList()) w.Refresh(_all);
    }

    void FillTree()
    {
        if (_root == null) return;
        var query = SearchBox.Text.Trim(); var root = query.Length == 0 ? _root : Search.Filter(_root, query, HardwareIds);
        var open = new Dictionary<string, bool>(); foreach (var n in Walk(Tree.RootNodes)) if (n.Content is Item i && n.HasChildren) open[i.Key] = n.IsExpanded;
        var searching = query.Length > 0; TreeViewNode? select = null;
        TreeViewNode Node(Item i)
        {
            var n = new TreeViewNode { Content = i, IsExpanded = searching || i.IsRoot || (!_wasSearching && open.TryGetValue(i.Key, out var o) ? o : i.Expand) };
            foreach (var c in i.Children) n.Children.Add(Node(c));
            if (i.Key == _selectedKey) select = n; return n;
        }
        var top = Node(root); select ??= top;
        for (var p = select.Parent; p != null; p = p.Parent) p.IsExpanded = true;
        _filling = true; Tree.RootNodes.Clear(); Tree.RootNodes.Add(top); Tree.SelectedNode = select; _filling = false; _wasSearching = searching;
        var none = searching && root.Children.Count == 0;
        Tree.Visibility = Show.Vis(!none); EmptyPanel.Visibility = Show.Vis(none);
        if (none) { EmptyText.Text = $"Nothing matches “{query}”."; EmptyButton.Content = _showHidden ? "Clear search" : "Search hidden devices too"; }
        int shown = _all.Count(d => _showHidden || !d.IsHidden), bad = _all.Count(d => d.Present && d.HasProblem), hid = _all.Count(d => d.IsHidden);
        CountText.Text = $"{Show.Plural(shown, "device")}{(bad > 0 ? $", {bad} with a problem" : "")}{(_showHidden || hid == 0 ? "" : $", {hid} hidden")}";
        ShowSelection();
    }
    bool _wasSearching;

    IEnumerable<string> HardwareIds(Device d)
    {
        if (!_hardwareIds.TryGetValue(d.Id, out var ids)) _hardwareIds[d.Id] = ids = Props.Get(d.DevInst, Keys.HardwareIds)?.StrList ?? [];
        return ids;
    }

    static IEnumerable<TreeViewNode> Walk(IList<TreeViewNode> nodes) => nodes.SelectMany(n => Walk(n.Children).Prepend(n));

    // ---------- selection ----------

    void OnTreeSelection(TreeView sender, TreeViewSelectionChangedEventArgs args) { if (!_filling && Selected is { } i) { _selectedKey = i.Key; ShowSelection(); } }

    void ShowSelection()
    {
        var i = Selected; var d = i?.Device; var admin = Devices.IsAdmin;
        UpdateButton.Visibility = Show.Vis(d is { Present: true }); UpdateButton.IsEnabled = admin;
        ToggleButton.Visibility = Show.Vis(d != null && (d.CanDisable || d.Problem == 22)); ToggleButton.IsEnabled = admin; ToggleButton.Label = d?.Problem == 22 ? "Enable device" : "Disable device"; ToggleIcon.Glyph = d?.Problem == 22 ? "\uE73E" : "\uE733";
        RemoveButton.Visibility = Show.Vis(d != null || i?.Driver is { IsOem: true }); RemoveButton.IsEnabled = admin; RemoveButton.Label = d != null ? "Uninstall device" : "Remove driver";
        DeviceSeparator.Visibility = RemoveButton.Visibility; PropertiesButton.IsEnabled = d != null;
        DevicePane.Visibility = Show.Vis(d != null); SummaryPane.Visibility = Show.Vis(d == null);
        if (d != null) DevicePane.Load(d, _all); else { DevicePane.Clear(); if (i != null) ShowSummary(i); }
    }

    void ShowSummary(Item i)
    {
        SummaryIcon.Source = Show.Icon(i); SummaryTitle.Text = i.Text; SummaryActions.Children.Clear(); List<Row> rows = []; IEnumerable<Item> list = i.Children; var heading = "In this group";
        var all = _root!.Walk().Where(x => x.Device != null).DistinctBy(x => x.Device!.Id).ToList();
        if (i.IsRoot)
        {
            var bad = _all.Where(d => d.Present && d.HasProblem).ToList(); var off = _all.Count(d => d.Present && d.Disabled);
            SummarySub.Text = bad.Count == 0 ? "Every connected device is working." : $"{Show.Plural(bad.Count, "device")} with a problem";
            rows = [new("Windows", Devices.WindowsName), new("Connected devices", $"{_all.Count(d => d.Present)}"), new("Turned off", $"{off}"), new("Not connected now", $"{_all.Count(d => !d.Present)}"), new("Hidden devices", _showHidden ? "Shown" : $"{_all.Count(d => d.IsHidden)} hidden")];
            list = all.Where(x => x.Device!.Present && x.Device.HasProblem); heading = "Needs attention";
            Button("Scan for hardware changes", OnScan, true, true);
        }
        else if (i.Class is { } c) { SummarySub.Text = Show.Plural(i.Children.Count, _mode == ViewMode.DriversByType ? "driver" : "device"); rows = ClassRows(c); }
        else if (i.Driver is { } p)
        {
            SummarySub.Text = $"Driver package from {p.Provider}"; heading = "Devices using this driver"; list = all.Where(x => p.Inf.Equals(x.Device!.Inf, StringComparison.OrdinalIgnoreCase));
            var users = _all.Where(d => p.Inf.Equals(d.Inf, StringComparison.OrdinalIgnoreCase)).ToList(); if (!list.Any()) list = users.Select(d => new Item { Key = "", Text = d.Name, Device = d, IconClass = d.ClassGuid });
            rows = [new("Provider", p.Provider), new("Version", p.Version), new("Date", p.Date?.ToShortDateString() ?? "Not given"), new("Device type", Devices.ClassName(p.ClassGuid)), new("Published name", p.Inf), new("Original name", p.OriginalName), new("Came with Windows", p.IsOem ? "No" : "Yes")];
            if (p.IsOem) Button("Remove driver", OnRemove, Devices.IsAdmin, false);
        }
        else SummarySub.Text = Show.Plural(i.Children.Count, "entry").Replace("entrys", "entries");
        SummaryRows.ItemsSource = rows; SummaryCard.Visibility = Show.Vis(rows.Count > 0);
        var shown = list.ToList(); SummaryList.ItemsSource = shown; SummaryListTitle.Text = heading; SummaryListTitle.Visibility = SummaryList.Visibility = Show.Vis(shown.Count > 0);

        void Button(string text, RoutedEventHandler click, bool enabled, bool accent)
        {
            var b = new Button { Content = text, IsEnabled = enabled }; if (accent) b.Style = (Style)Application.Current.Resources["AccentButtonStyle"]; b.Click += click; SummaryActions.Children.Add(b);
        }
    }

    static List<Row> ClassRows(Guid c) => c == Devices.UnknownClass ? [] : [.. Props.AllClass(c).Where(p => !p.Name.StartsWith('{') && p.Value.Type != 0x1003).Select(p => new Row(p.Name, string.Join("\n", p.Value.Lines(p.Key)))).Append(new Row("Class GUID", c.ToString("B")))];

    void OnSummaryClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not Item i) return;
        var n = Walk(Tree.RootNodes).FirstOrDefault(n => n.Content is Item t && (t.Key == i.Key || i.Key == "" && t.Device?.Id == i.Device?.Id));
        if (n == null) { if (i.Device != null) OpenProperties(i.Device); return; }
        for (var p = n.Parent; p != null; p = p.Parent) p.IsExpanded = true;
        Tree.SelectedNode = n;
    }

    // ---------- tree input ----------

    void OnTreeContext(UIElement sender, ContextRequestedEventArgs e)
    {
        var item = e.OriginalSource as DependencyObject; while (item != null && item is not TreeViewItem) item = VisualTreeHelper.GetParent(item);
        if (item is not TreeViewItem t || Tree.NodeFromContainer(t) is not { } n) return;
        Tree.SelectedNode = n; var m = new MenuFlyout(); var d = Selected?.Device; var i = Selected;
        void Add(string text, string glyph, RoutedEventHandler click, bool on = true, string key = "") { var x = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph }, IsEnabled = on, KeyboardAcceleratorTextOverride = key }; x.Click += click; m.Items.Add(x); }
        var admin = Devices.IsAdmin;
        if (d != null)
        {
            if (d.Present) Add("Update driver", "\uE896", OnUpdate, admin);
            if (d.CanDisable || d.Problem == 22) Add(ToggleButton.Label, ToggleIcon.Glyph, OnToggle, admin);
            Add("Uninstall device", "\uE74D", OnRemove, admin, "Del"); m.Items.Add(new MenuFlyoutSeparator());
        }
        else if (i?.Driver is { IsOem: true }) { Add("Remove driver", "\uE74D", OnRemove, admin, "Del"); m.Items.Add(new MenuFlyoutSeparator()); }
        if (i?.IsRoot == true) { Add("Add drivers", "\uE8F4", OnAddDrivers, admin); Add("Add legacy hardware", "\uE710", OnAddLegacy, admin); m.Items.Add(new MenuFlyoutSeparator()); }
        Add("Scan for hardware changes", "\uE72C", OnScan, true, "F5");
        if (d != null) { m.Items.Add(new MenuFlyoutSeparator()); Add("Properties", "\uE946", OnProperties, true, "Alt+Enter"); }
        if (e.TryGetPosition(t, out var pt)) m.ShowAt(t, pt); else m.ShowAt(t);
        e.Handled = true;
    }

    void OnTreeDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) { if (Selected?.Device is { } d && Tree.SelectedNode is { HasChildren: false }) OpenProperties(d); }

    void OnTreeKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && Selected?.Device is { } d && !Down(VirtualKey.Menu)) { OpenProperties(d); e.Handled = true; return; }
        // Typing jumps to the next visible row that starts with those letters, as in the old Device Manager.
        if (e.Key is < VirtualKey.Number0 or > VirtualKey.Z || Down(VirtualKey.Control) || Down(VirtualKey.Menu)) return;
        _typed += (char)e.Key; _typeTimer.Stop(); _typeTimer.Start(); var seen = Visible(Tree.RootNodes).ToList(); if (seen.Count == 0) return;
        var at = Tree.SelectedNode == null ? 0 : seen.IndexOf(Tree.SelectedNode); var from = _typed.Length == 1 ? at + 1 : Math.Max(at, 0);
        var hit = Enumerable.Range(0, seen.Count).Select(k => seen[(from + k) % seen.Count]).FirstOrDefault(n => ((Item)n.Content).Text.StartsWith(_typed, StringComparison.CurrentCultureIgnoreCase));
        if (hit != null) { Tree.SelectedNode = hit; (Tree.ContainerFromNode(hit) as Control)?.Focus(FocusState.Keyboard); e.Handled = true; }
        static IEnumerable<TreeViewNode> Visible(IList<TreeViewNode> l) => l.SelectMany(n => (n.IsExpanded ? Visible(n.Children) : []).Prepend(n));
        static bool Down(VirtualKey k) => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(k).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    }

    void OnSearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) { _searchTimer.Stop(); _searchTimer.Start(); }
    void OnFocusSearch(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e) { SearchBox.Focus(FocusState.Keyboard); e.Handled = true; }
    void OnEmptyAction(object sender, RoutedEventArgs e) { if (_showHidden) SearchBox.Text = ""; else SetHidden(true); }

    // ---------- view ----------

    void BuildViewMenu()
    {
        foreach (var m in Enum.GetValues<ViewMode>())
        {
            if (m is ViewMode.DevicesByDriver or ViewMode.ResourcesByType) ViewMenu.Items.Add(new MenuFlyoutSeparator());
            var i = new RadioMenuFlyoutItem { Text = Views.Name(m), GroupName = "view", IsChecked = m == _mode }; AutomationProperties.SetAutomationId(i, "View" + m);
            i.Click += (_, _) => { _mode = m; ViewText.Text = Views.Name(m); _selectedKey = "root"; Tree.RootNodes.Clear(); LoadingRing.IsActive = true; _ = RefreshAsync(); }; ViewMenu.Items.Add(i);
        }
        ViewMenu.Items.Add(new MenuFlyoutSeparator());
        var h = new ToggleMenuFlyoutItem { Text = "Show hidden devices" }; h.Click += (_, _) => SetHidden(!_showHidden); ViewMenu.Items.Add(h); ViewMenu.Opening += (_, _) => h.IsChecked = _showHidden;
    }
    void OnHiddenButton(object sender, RoutedEventArgs e) => SetHidden(HiddenButton.IsChecked == true);
    void SetHidden(bool on) { _showHidden = on; HiddenButton.IsChecked = on; _ = RefreshAsync(); }
    void OnExpandAll(object sender, RoutedEventArgs e) { foreach (var n in Walk(Tree.RootNodes)) n.IsExpanded = true; }
    void OnCollapseAll(object sender, RoutedEventArgs e) { foreach (var n in Walk(Tree.RootNodes).Where(n => n.Depth > 0)) n.IsExpanded = false; }

    // ---------- actions ----------

    async void OnScan(object sender, RoutedEventArgs e)
    {
        await RunAsync("Scanning for hardware changes…", "The scan did not finish", () => { Devices.Rescan(); return true; }); await RefreshAsync();
    }
    void OnUpdate(object sender, RoutedEventArgs e) { if (Selected?.Device is { } d) _ = Actions.UpdateAsync(this, this, d); }
    async void OnToggle(object sender, RoutedEventArgs e) { if (Selected?.Device is { } d) await Actions.ToggleAsync(this, this, d); }
    async void OnRemove(object sender, RoutedEventArgs e)
    {
        if (Selected?.Device is { } d) await Actions.UninstallAsync(this, this, d); else if (Selected?.Driver is { IsOem: true } p) await Actions.RemoveDriverAsync(this, p, _all);
    }
    void OnAddDrivers(object sender, RoutedEventArgs e) => new AddDriversWindow(this).Activate();
    void OnAddLegacy(object sender, RoutedEventArgs e) => new LegacyWindow(this).Activate();
    void OnProperties(object sender, RoutedEventArgs e) { if (Selected?.Device is { } d) OpenProperties(d); }
    void OnPrinters(object sender, RoutedEventArgs e) => Open("explorer.exe", "shell:::{A8A91A66-3A7D-4424-8D24-04E180695C7A}");
    void OnHelp(object sender, RoutedEventArgs e) => Open("https://learn.microsoft.com/windows-hardware/drivers/install/using-device-manager");
    async void OnAbout(object sender, RoutedEventArgs e) => await TellAsync("Modern Device Manager", $"Version {typeof(App).Assembly.GetName().Version?.ToString(3)}\r\n\r\nShows and changes the devices and drivers on this computer, through the same Windows interfaces as the built-in Device Manager.\r\n\r\nThis is an independent app. It is not made or endorsed by Microsoft. Device icons and some messages come from your copy of Windows.");

    void OpenProperties(Device d)
    {
        if (_windows.TryGetValue(d.Id, out var w)) { w.Activate(); return; }
        w = _windows[d.Id] = new PropertiesWindow(this, d, _all); w.Closed += (_, _) => _windows.Remove(d.Id); w.Activate();
    }
}
