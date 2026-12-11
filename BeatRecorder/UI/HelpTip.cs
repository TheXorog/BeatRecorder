using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BeatRecorder.UI;

/// <summary>
/// A small "?" that explains an option, on hover after a short delay or on click
/// </summary>
public class HelpTip : Button
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<HelpTip, string>(nameof(Text));

    public string Text
    {
        get => this.GetValue(TextProperty);
        set => this.SetValue(TextProperty, value);
    }

    // Styled as a plain Button, the Fluent theme has no template for subclasses
    protected override Type StyleKeyOverride => typeof(Button);

    public HelpTip()
    {
        this.Classes.Add("help");
        this.Content = new PathIcon { Data = (Geometry)Avalonia.Application.Current.FindResource("IconHelpOutline") };
        ToolTip.SetShowDelay(this, 500);
        this.Focusable = false;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property != TextProperty)
            return;

        ToolTip.SetTip(this, Label());
        this.Flyout = new Flyout { Content = Label() };

        // Separate instances, a control can only have one parent
        TextBlock Label() => new() { Text = this.Text, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 };
    }
}
