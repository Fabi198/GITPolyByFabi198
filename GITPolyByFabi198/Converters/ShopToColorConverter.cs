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
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#5a3286"));
                    case "SURFWEB":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00ffff"));
                    case "RMA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffd966"));
                    case "SHIRA":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ff00ff"));
                    case "GESTIONRESELLER":
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6aa84f"));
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
