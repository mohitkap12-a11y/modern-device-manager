using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ModernDeviceManager.UI;

public sealed partial class BusyOverlay : UserControl
{
    public BusyOverlay() => InitializeComponent();
    public void Begin(string text) { Message.Text = text; Ring.IsActive = true; Visibility = Visibility.Visible; }
    public void End() { Ring.IsActive = false; Visibility = Visibility.Collapsed; }
}
