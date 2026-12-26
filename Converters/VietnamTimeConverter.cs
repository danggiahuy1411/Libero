using System.Globalization;
using System.Windows.Data;

namespace Libero.Converters;

public sealed class VietnamTimeConverter : IValueConverter
{
    public object Convert(object value, Type type, object parameter, CultureInfo culture) =>
        value is DateTime date ? date.ToUniversalTime().AddHours(7).ToString("dd/MM/yyyy HH:mm") : "";

    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
}
