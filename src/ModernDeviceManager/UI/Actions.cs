using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModernDeviceManager.Core;

namespace ModernDeviceManager.UI;

/// <summary>Changes to devices and drivers, each with its question first and its result after.</summary>
static class Actions
{
    public static async Task ToggleAsync(BaseWindow w, MainWindow? main, Device d)
    {
        var on = d.Problem == 22;
        if (!on && !await w.AskAsync($"Disable {d.Name}?", "Disabling this device will cause it to stop functioning. Do you really want to disable it?", "Disable")) return;
        var h = w.Handle; await FinishAsync(w, main, await w.RunAsync(on ? $"Enabling {d.Name}…" : $"Disabling {d.Name}…", on ? "The device was not enabled" : "The device was not disabled", () => Devices.SetEnabled(d.Id, on, h)));
    }

    public static async Task UninstallAsync(BaseWindow w, MainWindow? main, Device d)
    {
        var drop = new CheckBox { Content = new TextBlock { Text = "Also try to remove the driver for this device", TextWrapping = TextWrapping.Wrap } };
        var oem = d.Inf is { } inf && inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase); var body = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = "Warning: You are about to uninstall this device from your system.", TextWrapping = TextWrapping.Wrap } } }; if (oem) body.Children.Add(drop);
        if (await w.ShowAsync(new ContentDialog { Title = $"Uninstall {d.Name}?", Content = body, PrimaryButtonText = "Uninstall", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close }) != ContentDialogResult.Primary) return;
        var h = w.Handle; var alsoDriver = oem && drop.IsChecked == true;
        var r = await w.RunAsync($"Uninstalling {d.Name}…", "The device was not uninstalled", () =>
        {
            var restart = Devices.Uninstall(d.Id, h); string? kept = null;
            if (alsoDriver && Drivers.Package(d.Inf!) is { } p) try { Drivers.Remove(p, false, h); } catch (DeviceException e) { kept = e.Message; }
            return (restart, kept);
        });
        if (main != null) await main.RefreshAsync(); var say = w.IsClosed && main != null ? main : w;
        if (r.Ok && r.Value.kept != null) await say.TellAsync("The device is gone, but its driver stayed", r.Value.kept);
        if (r.Ok && r.Value.restart) await say.OfferRestartAsync();
    }

    public static async Task RollbackAsync(BaseWindow w, MainWindow? main, Device d)
    {
        if (!await w.AskAsync($"Roll back the driver for {d.Name}?", "Windows will put back the driver this device had before the last update. The device may stop working for a moment, and you may lose features of the newer driver.", "Roll back")) return;
        var h = w.Handle; var r = await w.RunAsync("Rolling back the driver…", "The driver was not rolled back", () => Drivers.Rollback(d.Id, h));
        if (r is { Ok: true, Value: null }) { await w.TellAsync("Nothing to go back to", "Windows has no earlier driver saved for this device."); return; }
        await FinishAsync(w, main, (r.Ok, r.Value ?? false));
    }

    public static async Task RemoveDriverAsync(MainWindow w, DriverPackage p, List<Device> all)
    {
        var users = all.Where(d => p.Inf.Equals(d.Inf, StringComparison.OrdinalIgnoreCase)).ToList(); var off = new CheckBox { Content = new TextBlock { Text = "Remove it from the devices that use it", TextWrapping = TextWrapping.Wrap } }; Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(off, "FromDevices");
        var body = new StackPanel { Spacing = 12, Children = { new TextBlock { TextWrapping = TextWrapping.Wrap, Text = $"This deletes {p.OriginalName} ({p.Inf}) from Windows." + (users.Count == 0 ? " No device uses it." : $"\r\n\r\nUsed by: {string.Join(", ", users.Take(6).Select(u => u.Name))}{(users.Count > 6 ? $" and {users.Count - 6} more" : "")}. Those devices move to another driver if there is one, or stop working.") } } };
        if (users.Count > 0) body.Children.Add(off);
        if (await w.ShowAsync(new ContentDialog { Title = "Remove this driver?", Content = body, PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close }) != ContentDialogResult.Primary) return;
        var h = w.Handle; var force = off.IsChecked == true; await FinishAsync(w, w, await w.RunAsync($"Removing {p.OriginalName}…", "The driver was not removed", () => Drivers.Remove(p, force, h)));
    }

    public static Task UpdateAsync(BaseWindow w, MainWindow? main, Device d) { new UpdateWindow(w, main, d).Activate(); return Task.CompletedTask; }

    static async Task FinishAsync(BaseWindow w, MainWindow? main, (bool Ok, bool Restart) r)
    {
        if (main != null) await main.RefreshAsync(); if (r is { Ok: true, Restart: true }) await (w.IsClosed && main != null ? main : w).OfferRestartAsync();
    }
}
