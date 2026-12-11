using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace RikerCommander.Converters;

/// <summary>Maps the cursor flag of a file-panel row to a themed brush (null when the row is not the cursor).</summary>
public class CursorBrushConverter : IValueConverter
{
    public static readonly CursorBrushConverter Active = new("CursorBrush");

    public static readonly CursorBrushConverter Inactive = new("InactiveCursorBrush");

    private readonly string _resourceKey;

    private CursorBrushConverter(string resourceKey) => _resourceKey = resourceKey;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not true || Application.Current is not { } application)
        {
            return null;
        }

        return application.TryGetResource(_resourceKey, application.ActualThemeVariant, out var brush)
            ? brush as IBrush
            : null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
