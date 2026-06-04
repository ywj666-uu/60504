using BlindAssist.Helpers;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace BlindAssist.Services;

public class InferenceService : IDisposable
{
    private InferenceSession? _session;
    private string[] _labels = Array.Empty<string>();
    private string[] _chineseLabels = Array.Empty<string>();
    private string? _featureOutputName;

    public bool IsModelLoaded => _session != null;

    public void LoadModel(string modelPath, string labelsPath)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("ONNX模型文件未找到", modelPath);

        var options = new SessionOptions();
        options.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL;
        _session = new InferenceSession(modelPath, options);

        // Find the feature output node (penultimate layer, 1280-dim)
        foreach (var output in _session.OutputMetadata)
        {
            if (output.Value.Dimensions.Length == 2 && output.Value.Dimensions[1] == 1280)
            {
                _featureOutputName = output.Key;
                break;
            }
        }

        LoadLabels(labelsPath);
    }

    private void LoadLabels(string labelsPath)
    {
        if (!File.Exists(labelsPath))
        {
            _labels = Array.Empty<string>();
            _chineseLabels = Array.Empty<string>();
            return;
        }

        var json = File.ReadAllText(labelsPath);
        var lines = json.Trim('[', ']', '\r', '\n')
            .Split('\n')
            .Select(l => l.Trim().Trim(',').Trim('"'))
            .Where(l => !string.IsNullOrEmpty(l))
            .ToArray();

        _chineseLabels = lines;
        _labels = lines;
    }

    public Task<List<(string label, float confidence)>> ClassifyAsync(Mat image)
    {
        return Task.Run(() =>
        {
            if (_session == null)
                throw new InvalidOperationException("模型未加载");

            var tensor = ImagePreprocessor.PreprocessForMobileNet(image);
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("input", tensor)
            };

            using var results = _session.Run(inputs);
            var output = results.First().AsEnumerable<float>().ToArray();

            var softmax = Softmax(output);
            var topResults = softmax
                .Select((conf, idx) => (idx, conf))
                .OrderByDescending(x => x.conf)
                .Take(5)
                .Select(x => (
                    label: x.idx < _chineseLabels.Length ? _chineseLabels[x.idx] : $"类别{x.idx}",
                    confidence: x.conf
                ))
                .ToList();

            return topResults;
        });
    }

    public Task<float[]> ExtractFeaturesAsync(Mat image)
    {
        return Task.Run(() =>
        {
            if (_session == null)
                throw new InvalidOperationException("模型未加载");

            var tensor = ImagePreprocessor.PreprocessForMobileNet(image);
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("input", tensor)
            };

            // If we found a 1280-dim feature output, use it
            if (_featureOutputName != null)
            {
                using var results = _session.Run(inputs, new[] { _featureOutputName });
                return results.First().AsEnumerable<float>().ToArray();
            }

            // Fallback: use the classification output as feature vector
            using var allResults = _session.Run(inputs);
            return allResults.First().AsEnumerable<float>().ToArray();
        });
    }

    private static float[] Softmax(float[] logits)
    {
        var max = logits.Max();
        var exps = logits.Select(x => MathF.Exp(x - max)).ToArray();
        var sum = exps.Sum();
        return exps.Select(x => x / sum).ToArray();
    }

    public void Dispose()
    {
        _session?.Dispose();
    }
}
