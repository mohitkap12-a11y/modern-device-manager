using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using ModernDeviceManager.Core;

namespace ModernDeviceManager.UI;

/// <summary>One label and value on a card.</summary>
/// <summary>In all of these lists, ToString is what a screen reader says for the row.</summary>
public sealed record Row(string Label, string Value) { public override string ToString() => $"{Label}: {Value}"; }

/// <summary>Small functions the XAML binds to.</summary>
public static class Show
{
    public static ImageSource? Icon(Item i) => i.Glyph == null ? Icons.Class(i.IconClass) : null;
    public static string Glyph(Item i) => i.Glyph ?? "";
    public static double Fade(Item i) => i.Dim ? 0.6 : 1;
    public static Visibility HasNote(Item i) => Vis(Note(i).Length > 0);
    public static Visibility IsProblem(Item i) => Vis(i.Badge == Badge.Problem);
    public static string NoteGlyph(Item i) => i.Badge == Badge.Problem ? "\uE7BA" : "";
    public static string Note(Item i) => i.Badge switch { Badge.Disabled => "Disabled", Badge.Problem => $"Code {i.Device!.Problem}", _ => i.Dim ? "Not connected" : "" };
    public static string LongNote(Item i) => i.Device is { } d ? d.Problem == 0 ? d.ClassName : Devices.StatusText(d).Split('\r', '\n')[0] : i.Driver is { } p ? $"Version {p.Version}" : "";
    /// <summary>What a screen reader says, so that no state is shown by looks alone.</summary>
    public static string Spoken(Item i) => i.Badge == Badge.Problem ? $"{i.Text}, has a problem, code {i.Device!.Problem}" : Note(i) is { Length: > 0 } n ? $"{i.Text}, {n}" : i.Text;
    public static Visibility Vis(bool v) => v ? Visibility.Visible : Visibility.Collapsed;
    public static string Plural(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";
}
