using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModernDeviceManager.Core;

namespace ModernDeviceManager.UI;

/// <summary>One device in a window of its own, so that several can be compared.</summary>
public sealed partial class PropertiesWindow : BaseWindow
{
    readonly DeviceView _view = new() { Margin = new Thickness(12, 0, 12, 12) };
    readonly string _id;

    public PropertiesWindow(MainWindow main, Device d, List<Device> all)
    {
        _id = d.Id; Title = $"{d.Name} properties"; var bar = new TitleBar { Title = Title }; var g = new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() } };
        Grid.SetRow(_view, 1); g.Children.Add(bar); g.Children.Add(_view); SetBody(g); ExtendsContentIntoTitleBar = true; SetTitleBar(bar); SetSize(640, 720, main);
        _view.Main = main; _view.Attach(this); _view.Load(d, all);
    }

    /// <summary>Follows changes to the device. Closes when it is gone.</summary>
    public void Refresh(List<Device> all)
    {
        if (all.FirstOrDefault(d => d.Id.Equals(_id, StringComparison.OrdinalIgnoreCase)) is { } d) _view.Load(d, all); else if (!IsBusy) Close();
    }
}
