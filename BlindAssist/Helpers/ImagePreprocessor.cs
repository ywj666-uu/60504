using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace BlindAssist.Helpers;

public static class ImagePreprocessor
{
    private static readonly float[] Mean = { 0.485f, 0.456f, 0.406f };
    private static readonly float[] Std = { 0.229f, 0.224f, 0.225f };

    public static DenseTensor<float> PreprocessForMobileNet(Mat image)
    {
        using var resized = new Mat();
        Cv2.Resize(image, resized, new Size(224, 224));

        using var rgb = new Mat();
        Cv2.CvtColor(resized, rgb, ColorConversionCodes.BGR2RGB);

        var tensor = new DenseTensor<float>(new[] { 1, 3, 224, 224 });

        for (int y = 0; y < 224; y++)
        {
            for (int x = 0; x < 224; x++)
            {
                var pixel = rgb.At<Vec3b>(y, x);
                tensor[0, 0, y, x] = (pixel.Item0 / 255f - Mean[0]) / Std[0]; // R
                tensor[0, 1, y, x] = (pixel.Item1 / 255f - Mean[1]) / Std[1]; // G
                tensor[0, 2, y, x] = (pixel.Item2 / 255f - Mean[2]) / Std[2]; // B
            }
        }

        return tensor;
    }
}
