namespace STREAM.Mobile;

/// <summary>The desktop app's palette.</summary>
public static class Theme
{
    public static readonly Color Background = Color.FromArgb("#0F111A");
    public static readonly Color Surface = Color.FromArgb("#181B28");
    public static readonly Color Raised = Color.FromArgb("#232738");
    public static readonly Color Accent = Color.FromArgb("#00F2FE");
    public static readonly Color Muted = Color.FromArgb("#8C92AC");
    public static readonly Color Text = Colors.White;

    public static Label Title(string text, double size = 20) => new() { Text = text, FontSize = size, FontAttributes = FontAttributes.Bold, TextColor = Text };
    public static Label Small(string text = "") => new() { Text = text, FontSize = 13, TextColor = Muted, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 };

    public static Button Chip(string text, bool selected = false) => Style(new Button { Text = text, HeightRequest = 36, Padding = new Thickness(14, 0), CornerRadius = 18, FontSize = 14 }, selected);
    public static Button Style(Button b, bool selected)
    {
        b.BackgroundColor = selected ? Accent : Raised;
        b.TextColor = selected ? Background : Text;
        return b;
    }
    public static Button Icon(string glyph, double size = 22) => new() { Text = glyph, FontSize = size, BackgroundColor = Colors.Transparent, TextColor = Text, Padding = 0, WidthRequest = 44, HeightRequest = 44, CornerRadius = 22 };

    /// <summary>An image source for a web address, or none (the placeholder's color shows instead).</summary>
    public static ImageSource? Image(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? new UriImageSource { Uri = uri, CacheValidity = TimeSpan.FromDays(7) } : null;
}

/// <summary>Binds an artwork address to an Image (see <see cref="Theme.Image"/>).</summary>
public sealed class ArtworkConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => Theme.Image(value as string ?? "");
    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}
