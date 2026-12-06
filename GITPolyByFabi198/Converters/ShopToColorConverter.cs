using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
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
                
                switch (tienda.ToUpper().Trim())
                {
                    case "MALLWEB":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#b4a7d6"));
                    case "SURFWEB":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#a4c2f4"));
                    case "RMA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffd966"));
                    case "SHIRA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ff00ff"));
                    case "GESTIONRESELLER":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#b6d7a8"));
                    case "SHOPIFY":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#f9cb9c"));
                    case "PROBLEMA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ea4335"));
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
