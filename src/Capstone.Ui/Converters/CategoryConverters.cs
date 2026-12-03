using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Capstone.Ui.Converters;

public sealed class HexColorToBrushConverter : IValueConverter
{
    private static readonly IBrush FallbackBrush = new SolidColorBrush(Color.Parse("#D8B59D"));

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && Color.TryParse(hex, out var color))
            return new SolidColorBrush(color);

        return FallbackBrush;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class CategoryIconToImageConverter : IValueConverter
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = (value as string)?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(key))
            return null;

        if (Cache.TryGetValue(key, out var cached))
            return cached;

        Bitmap? bitmap = null;
        try
        {
            var uri = new Uri($"avares://Capstone.Ui/Assets/categories/{key}.jpg");
            if (AssetLoader.Exists(uri))
                bitmap = new Bitmap(AssetLoader.Open(uri));
        }
        catch (Exception)
        {
            bitmap = null;
        }

        Cache[key] = bitmap;
        return bitmap;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class ValuesEqualConverter : IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count >= 2 && Equals(values[0], values[1]);
}

/// <summary>Emoji shown behind a category image; it is what you see when a category has no image file yet.</summary>
public sealed class CategoryIconToEmojiConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string)?.Trim().ToLowerInvariant() switch
        {
            "coffee" => "☕",
            "tea" => "🍵",
            "croissant" => "🥐",
            "sandwich" => "🥪",
            "snowflake" => "🧊",
            "combo" => "🍱",
            "juice" => "🧃",
            "cake" => "🍰",
            "snack" => "🍪",
            "breakfast" => "🍳",
            "leaf" => "🥗",
            "star" => "⭐",
            "all" => "🍽",
            _ => "🍴"
        };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
