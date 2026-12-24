using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using ModernDeviceManager.Core;

namespace ModernDeviceManager.UI;

/// <summary>A Mica window with one place for questions, errors and "please wait".</summary>
public partial class BaseWindow : Window
{
    readonly SemaphoreSlim _dialogs = new(1, 1);
    readonly BusyOverlay _busy = new();
    readonly Grid _root = new();

    public BaseWindow()
    {
        SystemBackdrop = new MicaBackdrop();
        // Everything follows Windows' light or dark setting while the app runs. The caption buttons have to be told to.
        AppWindow.TitleBar.PreferredTheme = Microsoft.UI.Windowing.TitleBarTheme.UseDefaultAppMode;
        Closed += (_, _) => IsClosed = true;
        AppWindow.Closing += (_, e) => e.Cancel = IsBusy; // an install must not lose its window halfway
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
    }

    public bool IsBusy { get; private set; }
    public bool IsClosed { get; private set; }
    public nint Handle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    public static void Open(string what, string args = "") => Process.Start(new ProcessStartInfo(what, args) { UseShellExecute = true });

    public async Task<ContentDialogResult> ShowAsync(ContentDialog d)
    {
        await _dialogs.WaitAsync();
        try
        {
            if (IsClosed || _root.XamlRoot == null) return ContentDialogResult.None;
            d.XamlRoot = _root.XamlRoot;
            d.Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"];
            return await d.ShowAsync();
        }
        finally { _dialogs.Release(); }
    }

    public Task TellAsync(string title, string text) => ShowAsync(new ContentDialog { Title = title, Content = Body(text), CloseButtonText = "OK", DefaultButton = ContentDialogButton.Close });

    /// <summary>Asks before something that changes the computer. Cancel is the default answer.</summary>
    public async Task<bool> AskAsync(string title, string text, string yes, string no = "Cancel") =>
        await ShowAsync(new ContentDialog { Title = title, Content = Body(text), PrimaryButtonText = yes, CloseButtonText = no, DefaultButton = ContentDialogButton.Close }) == ContentDialogResult.Primary;

    /// <summary>Runs work off the UI thread, keeps the window still meanwhile, and shows what went wrong if it fails.</summary>
    public async Task<(bool Ok, T? Value)> RunAsync<T>(string doing, string failed, Func<T> work)
    {
        if (IsBusy) return (false, default);
        IsBusy = true; _busy.Begin(doing); Exception? error = null; T? value = default;
        try { value = await OnStaAsync(work); } catch (Exception e) { error = e; }
        IsBusy = false; _busy.End();
        if (error == null) return (true, value);
        if (error is DeviceException { Code: 1223 }) return (false, default); // the user cancelled a Windows prompt
        await TellAsync(failed, error.Message);
        return (false, default);
    }

    /// <summary>Tells the user a restart is needed and offers it.</summary>
    public async Task OfferRestartAsync()
    {
        if (await AskAsync("Restart to finish", "Your hardware settings have changed. You must restart your computer for these changes to take effect.\r\n\r\nDo you want to restart your computer now? Save your work first.", "Restart now", "Later"))
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 0") { UseShellExecute = false, CreateNoWindow = true });
    }

    public async Task<string?> PickFolderAsync() => (await new Microsoft.Windows.Storage.Pickers.FolderPicker(AppWindow.Id).PickSingleFolderAsync())?.Path;

    public async Task<string?> PickInfAsync()
    {
        var p = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id); p.FileTypeFilter.Add(".inf");
        return (await p.PickSingleFileAsync())?.Path;
    }

    protected void SetBody(UIElement body) { Content = null; _root.Children.Clear(); _root.Children.Add(body); _root.Children.Add(_busy); Content = _root; }

    /// <summary>Sizes the window in effective pixels, inside the screen, over its owner if it has one.</summary>
    protected void SetSize(int w, int h, Window? owner = null)
    {
        var scale = GetDpiForWindow(Handle) / 96.0;
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId((owner ?? this).AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest).WorkArea;
        int pw = Math.Min((int)(w * scale), area.Width), ph = Math.Min((int)(h * scale), area.Height);
        AppWindow.Resize(new(pw, ph));
        if (owner == null) { AppWindow.Move(new(area.X + (area.Width - pw) / 2, area.Y + (area.Height - ph) / 2)); return; }
        SetWindowLongPtr(Handle, -8, WinRT.Interop.WindowNative.GetWindowHandle(owner));
        var o = owner.AppWindow;
        AppWindow.Move(new(Math.Clamp(o.Position.X + (o.Size.Width - pw) / 2, area.X, area.X + area.Width - pw), Math.Clamp(o.Position.Y + (o.Size.Height - ph) / 3, area.Y, area.Y + area.Height - ph)));
    }

    static ScrollViewer Body(string text) => new() { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true }, MaxHeight = 360 };

    /// <summary>Class installers and Windows Update expect a single-threaded apartment.</summary>
    static Task<T> OnStaAsync<T>(Func<T> f)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var t = new Thread(() => { try { done.SetResult(f()); } catch (Exception e) { done.SetException(e); } }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start();
        return done.Task;
    }

    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint h, int i, nint v);
}
