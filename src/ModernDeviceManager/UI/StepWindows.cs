using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModernDeviceManager.Core;

namespace ModernDeviceManager.UI;

public abstract partial class StepWindow : BaseWindow
{
    readonly StepPage _page = new();
    Action? _back; Func<Task>? _next;

    protected StepWindow(string title, BaseWindow owner)
    {
        Title = title; _page.Bar.Title = title; SetBody(_page); ExtendsContentIntoTitleBar = true; SetTitleBar(_page.Bar); SetSize(660, 600, owner);
        _page.Back.Click += (_, _) => _back?.Invoke(); _page.Next.Click += async (_, _) => { if (_next != null) await _next(); }; _page.Cancel.Click += (_, _) => { if (!IsBusy) Close(); };
    }

    protected bool CanGoOn { set => _page.Next.IsEnabled = value; }

    protected void Step(string heading, string note, UIElement? body, Action? back, string? next = null, Func<Task>? go = null, bool ready = true)
    {
        _page.Heading.Text = heading; _page.Note.Text = note; _page.Note.Visibility = Show.Vis(note.Length > 0); _page.Body.Content = body; _back = back; _next = go;
        _page.Back.Visibility = Show.Vis(back != null); _page.Next.Visibility = Show.Vis(next != null); _page.Next.Content = next; _page.Next.IsEnabled = ready; _page.Cancel.Content = "Cancel";
    }

    /// <summary>The last page. Only Close is left.</summary>
    protected void Done(string heading, string note, UIElement? body = null) { Step(heading, note, body, null); _page.Cancel.Content = "Close"; }

    /// <summary>A big choice with a title and a line that says what it does.</summary>
    protected static Button Choice(string title, string text, string id, Action go)
    {
        var b = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new(16, 12, 16, 12), Content = new StackPanel { Spacing = 2, Children = { new TextBlock { Text = title, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] }, new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["QuietTextStyle"] } } } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, title); Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => go(); return b;
    }
}

/// <summary>Update driver: search automatically, look in a folder, or pick from a list.</summary>
public sealed partial class UpdateWindow : StepWindow
{
    readonly Device _device; readonly MainWindow? _main; readonly FolderBox _folder;

    public UpdateWindow(BaseWindow owner, MainWindow? main, Device d) : base($"Update driver: {d.Name}", owner) { _device = d; _main = main; _folder = new(this); _folder.Changed += () => CanGoOn = _folder.Exists; Start(); }

    void Start() => Step("How do you want to search for drivers?", _device.Name, new StackPanel { Spacing = 8, Children = {
        Choice("Search automatically for drivers", "Looks on this computer and on Windows Update for the best driver, and installs it.", "UpdateAuto", () => _ = AutomaticAsync()),
        Choice("Browse my computer for drivers", "Find a driver in a folder, or pick one from a list.", "UpdateBrowse", Browse) } }, null);

    async Task AutomaticAsync()
    {
        var h = Handle; string? offline = null;
        var (ok, found) = await RunAsync("Searching for drivers…", "The search did not finish", () =>
        {
            OnlineDriver? online = null; try { online = OnlineDriver.Find(_device.Id); } catch (Exception e) when (e is not OutOfMemoryException) { offline = "Windows Update could not be searched, so only this computer was. " + e.Message; }
            return (online, local: Best(Drivers.Choices(_device.Id, true)));
        });
        if (!ok) return;
        if (found.online is { } o)
        {
            var text = $"{o.Title}\r\nDate: {o.Version}" + (o.Eula.Length > 0 ? "\r\n\r\nInstalling it means you accept these terms:\r\n\r\n" + o.Eula : "");
            if (!await AskAsync("Install this driver from Windows Update?", text, o.Eula.Length > 0 ? "Accept and install" : "Install")) return;
            await InstallAsync(o.Title, () => o.Install(true)); return;
        }
        if (found.local is { Installed: false } best && await AskAsync("Install this driver?", best.Text + "\r\nIt is already on this computer and fits this device better than the one in use.", "Install")) { await InstallAsync(best.Description, () => Drivers.Install(_device.Id, best, h)); return; }
        if (found.local == null) { Done("Windows could not find a driver for this device", "If you know the manufacturer, look for a driver on its website, then choose Browse my computer for drivers." + (offline == null ? "" : "\r\n\r\n" + offline), Windows()); return; }
        Done("The best driver for your device is already installed", "There may be a better one on Windows Update or on the manufacturer's website." + (offline == null ? "" : "\r\n\r\n" + offline), Windows());
    }

    /// <summary>Lower rank fits better. Date and version decide between equals, and the driver in use wins a tie.</summary>
    static DriverChoice? Best(List<DriverChoice> l) => l.OrderBy(c => c.Rank).ThenByDescending(c => c.Date).ThenByDescending(c => System.Version.TryParse(c.Version, out var v) ? v : new()).ThenByDescending(c => c.Installed).FirstOrDefault();

    StackPanel Windows()
    {
        var settings = new HyperlinkButton { Content = "Open Windows Update" }; settings.Click += (_, _) => Open("ms-settings:windowsupdate");
        var classic = new HyperlinkButton { Content = "Use Windows' own update window" }; classic.Click += async (_, _) => { var h = Handle; var r = await RunAsync("Windows' update window is open.", "Windows' update window could not be opened", () => Drivers.ShowWindowsWizard(_device.Id, h)); if (_main != null) await _main.RefreshAsync(); if (r is { Ok: true, Value: true }) await OfferRestartAsync(); };
        return new StackPanel { Children = { settings, classic }, HorizontalAlignment = HorizontalAlignment.Left };
    }

    void Browse()
    {
        if (_folder.Path.Length == 0) _folder.Path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (_folder.Parent is Panel p) p.Children.Remove(_folder);
        Step("Browse for drivers on your computer", "", new StackPanel { Spacing = 24, Children = { _folder, Choice("Let me pick from a list of available drivers", "Shows drivers that fit this device, and all drivers of the same type.", "UpdatePick", Pick) } }, Start, "Next", FromFolderAsync, _folder.Exists);
    }

    async Task FromFolderAsync()
    {
        var h = Handle; var path = _folder.Path; var deep = _folder.IncludeSubfolders;
        var (ok, best) = await RunAsync("Searching the folder…", "The folder could not be searched", () => Best(Drivers.Choices(_device.Id, true, path, deep))); if (!ok) return;
        if (best == null) { await TellAsync("No driver found", "That folder has no driver that fits this device. If you have a driver for it, make sure it was made for this version of Windows and is unpacked, with an INF file."); return; }
        if (best.Installed) { Done("The best driver for your device is already installed", best.Text); return; }
        await InstallAsync(best.Description, () => Drivers.Install(_device.Id, best, h));
    }

    void Pick()
    {
        var list = new DriverPicker(this, true, (compatible, inf) => Drivers.Choices(_device.Id, compatible && inf == null, inf)); var h = Handle; list.Changed += () => CanGoOn = list.Choice != null;
        Step("Select the driver you want to install", "Pick the manufacturer and model of your hardware. If you have a driver of your own, choose Have disk.", list, Browse, "Install", async () =>
        {
            if (list.Choice is not { } c) return;
            if (!list.CompatibleOnly && !await AskAsync("Install this driver anyway?", "Windows cannot confirm that this driver fits your hardware. If it doesn't, the device may not work and the computer may become unstable or stop working.\r\n\r\n" + c.Text, "Install")) return;
            await InstallAsync(c.Description, () => Drivers.Install(_device.Id, c, h));
        }, false);
    }

    async Task InstallAsync(string name, Func<bool> work)
    {
        var (ok, restart) = await RunAsync($"Installing {name}…", "Windows could not install the driver", work); if (_main != null) await _main.RefreshAsync(); if (!ok) return;
        var now = Devices.Find(_device.Id);
        Done("Windows has updated your driver", now is { Problem: not 0 and not 45 } ? $"{name} is installed, but the device reports a problem:\r\n\r\n{Devices.StatusText(now)}" : $"{name} is installed."); if (restart) await OfferRestartAsync();
    }
}

/// <summary>Add drivers: puts every package in a folder into Windows and on the devices it fits.</summary>
public sealed partial class AddDriversWindow : StepWindow
{
    public AddDriversWindow(MainWindow main) : base("Add drivers", main)
    {
        var f = new FolderBox(this); f.Changed += () => CanGoOn = f.Exists; var h = Handle;
        Step("Choose a folder with drivers", "Windows adds each driver in the folder and installs it on the devices it fits.", f, null, "Add", async () =>
        {
            var path = f.Path; var deep = f.IncludeSubfolders; var files = Directory.EnumerateFiles(path, "*.inf", new EnumerationOptions { RecurseSubdirectories = deep, IgnoreInaccessible = true }).ToList();
            if (files.Count == 0) { await TellAsync("No drivers there", "That folder has no INF files. Unpack the driver first, then choose the folder it was unpacked to."); return; }
            if (!await AskAsync($"Add {Show.Plural(files.Count, "driver")}?", string.Join("\r\n", files.Take(20).Select(x => Path.GetRelativePath(path, x))) + (files.Count > 20 ? $"\r\nand {files.Count - 20} more" : ""), "Add")) return;
            var (ok, r) = await RunAsync("Adding drivers. Windows may show its own questions…", "The drivers were not added", () =>
            {
                var rows = new List<Row>(); var restart = false;
                foreach (var x in files)
                {
                    try
                    {
                        var (inf, again) = Drivers.Add(x, h); restart |= again; var users = Devices.List().Where(d => d.Present && inf.Equals(d.Inf, StringComparison.OrdinalIgnoreCase)).ToList();
                        rows.Add(new(Path.GetFileName(x), users.Count > 0 ? "Added. In use by " + string.Join(", ", users.Take(3).Select(u => u.Name)) + (users.Count > 3 ? $" and {users.Count - 3} more" : "") : "Added. No connected device needs it, or a better driver is in use."));
                    }
                    catch (DeviceException e) { rows.Add(new(Path.GetFileName(x), "Not added. " + e.Message)); }
                }
                return (rows, restart);
            });
            if (!ok) return; await main.RefreshAsync(); var bad = r.rows.Count(x => x.Value.StartsWith("Not"));
            Done(bad == 0 ? "The drivers were added" : $"{Show.Plural(bad, "driver")} could not be added", "", new ListView { SelectionMode = ListViewSelectionMode.None, ItemsSource = r.rows.Select(x => $"{x.Label}: {x.Value}").ToList() }); if (r.restart) await OfferRestartAsync();
        }, false);
    }
}

/// <summary>Add legacy hardware: for old devices Windows can't find by itself.</summary>
public sealed partial class LegacyWindow : StepWindow
{
    readonly MainWindow _main; readonly List<(Guid Id, string Name)> _classes; readonly ListView _types = new();

    public LegacyWindow(MainWindow main) : base("Add legacy hardware", main)
    {
        _main = main; _classes = Devices.Classes(); _types.ItemsSource = _classes.Select(c => c.Name).ToList(); _types.SelectionChanged += (_, _) => CanGoOn = _types.SelectedIndex >= 0;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_types, "Hardware types"); Start();
    }

    void Start() => Step("Add hardware Windows can't detect", "Use this only for older devices that don't support Plug and Play. If your hardware came with an installation CD or a setup program, close this window and use that instead.", new StackPanel { Spacing = 8, Children = {
        Choice("Search for new hardware", "Scans the computer for connected devices Windows hasn't set up yet.", "LegacyScan", () => _ = ScanAsync()), Choice("Choose the hardware from a list", "Pick the type, manufacturer and model yourself.", "LegacyList", Types) } }, null);

    async Task ScanAsync()
    {
        var before = (await Task.Run(Devices.List)).Where(d => d.Present).Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (ok, _) = await RunAsync("Searching for new hardware…", "The search did not finish", () => { Devices.Rescan(); return true; }); await _main.RefreshAsync(); if (!ok) return;
        var fresh = (await Task.Run(Devices.List)).Where(d => d.Present && !before.Contains(d.Id)).ToList();
        if (fresh.Count > 0) Done(Show.Plural(fresh.Count, "new device") + " found", string.Join("\r\n", fresh.Select(d => d.Name))); else Step("No new hardware was found", "If you know what you want to install, choose it from a list.", null, Start, "Choose from a list", () => { Types(); return Task.CompletedTask; });
    }

    void Types() => Step("What type of hardware is it?", "", _types, Start, "Next", () => { Models(_classes[_types.SelectedIndex].Id); return Task.CompletedTask; }, _types.SelectedIndex >= 0);

    void Models(Guid cls)
    {
        var list = new DriverPicker(this, false, (_, inf) => Drivers.ClassChoices(cls, inf)); list.Changed += () => CanGoOn = list.Choice != null; var h = Handle;
        Step("Select the hardware to install", Devices.ClassName(cls), list, Types, "Install", async () =>
        {
            if (list.Choice is not { } c || !await AskAsync("Install this hardware?", c.Text + "\r\n\r\nWindows cannot check that this hardware is really there. The wrong driver can make the computer unstable.", "Install")) return;
            var (ok, restart) = await RunAsync($"Installing {c.Description}…", "The hardware was not installed", () => Drivers.AddLegacy(c, h)); await _main.RefreshAsync(); if (!ok) return;
            Done("The hardware was installed", c.Description); if (restart) await OfferRestartAsync();
        }, false);
    }
}
