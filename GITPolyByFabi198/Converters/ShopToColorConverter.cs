using GITPolyByFabi198.Services.ConfigServices;
using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace GITPolyByFabi198.Converters
{
    public class ShopToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string tienda)
            {
                bool oscuro = ThemeService.Instance.EsModoOscuro;

                switch (tienda.ToUpper().Trim())
                {
                    case "MALLWEB":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? "#4C3D75" : "#b4a7d6"));
                    case "SURFWEB":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? "#2B4C7E" : "#a4c2f4"));
                    case "RMA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? "#785D1A" : "#ffd966"));
                    case "SHIRA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? "#7A1F7A" : "#ff00ff"));
                    case "GESTIONRESELLER":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? "#2E5B36" : "#b6d7a8"));
                    case "SHOPIFY":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? "#7C4A21" : "#f9cb9c"));
                    case "PROBLEMA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? "#991B1B" : "#ea4335"));
                    default:
                        return Brushes.Transparent;
                }
            }
            return Brushes.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}