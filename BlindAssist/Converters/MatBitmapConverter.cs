using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenCvSharp;

namespace BlindAssist.Converters;

public static class MatBitmapConverter
{
    public static BitmapSource ToBitmapSource(Mat mat)
    {
        if (mat.Empty())
            return BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new byte[3], 3);

        var format = mat.Channels() switch
        {
            1 => PixelFormats.Gray8,
            3 => PixelFormats.Bgr24,
            4 => PixelFormats.Bgra32,
            _ => PixelFormats.Bgr24
        };

        var width = mat.Width;
        var height = mat.Height;
        var stride = (int)mat.Step();

        var bitmap = BitmapSource.Create(
            width, height,
            96, 96,
            format, null,
            mat.Data, height * stride,
            stride);

        bitmap.Freeze();
        return bitmap;
    }
}
