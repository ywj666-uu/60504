using BlindAssist.Helpers;
using BlindAssist.Models;
using OpenCvSharp;

namespace BlindAssist.Services;

public class TrainingService
{
    private readonly DatabaseService _dbService;
    private readonly InferenceService _inferenceService;
    private readonly KnnClassifier _knnClassifier = new();
    private Dictionary<int, CustomObject> _objectMap = new();

    public TrainingService(DatabaseService dbService, InferenceService inferenceService)
    {
        _dbService = dbService;
        _inferenceService = inferenceService;
    }

    public async Task LoadAsync()
    {
        var objects = await _dbService.GetAllObjectsAsync();
        _objectMap = objects.ToDictionary(o => o.Id);

        var embeddings = await _dbService.GetAllEmbeddingsAsync();
        _knnClassifier.LoadSamples(embeddings);
    }

    public async Task<int> AddCustomObjectAsync(string name, string chineseName)
    {
        var obj = new CustomObject
        {
            Name = name,
            ChineseName = chineseName,
            CreatedAt = DateTime.Now
        };

        obj.Id = await _dbService.InsertObjectAsync(obj);
        _objectMap[obj.Id] = obj;
        return obj.Id;
    }

    public async Task AddTrainingSampleAsync(int objectId, Mat image, BoundingBox bbox)
    {
        // Crop the bounding box region
        var rect = new Rect(
            (int)bbox.X, (int)bbox.Y,
            (int)bbox.Width, (int)bbox.Height);

        // Clamp to image bounds
        rect.X = Math.Max(0, rect.X);
        rect.Y = Math.Max(0, rect.Y);
        rect.Width = Math.Min(image.Width - rect.X, rect.Width);
        rect.Height = Math.Min(image.Height - rect.Y, rect.Height);

        if (rect.Width <= 0 || rect.Height <= 0) return;

        using var cropped = new Mat(image, rect);

        // Encode image to PNG bytes
        Cv2.ImEncode(".png", cropped, out var imageBytes);

        var sample = new TrainingSample
        {
            CustomObjectId = objectId,
            ImageData = imageBytes,
            BoundingBoxJson = System.Text.Json.JsonSerializer.Serialize(bbox),
            CreatedAt = DateTime.Now
        };

        sample.Id = await _dbService.InsertSampleAsync(sample);

        // Extract features and store embedding
        var features = await _inferenceService.ExtractFeaturesAsync(cropped);
        var embedding = new Embedding
        {
            CustomObjectId = objectId,
            TrainingSampleId = sample.Id,
            FeatureVector = features,
            CreatedAt = DateTime.Now
        };

        await _dbService.InsertEmbeddingAsync(embedding);
        _knnClassifier.AddSample(embedding);
    }

    public async Task RetrainAsync()
    {
        var embeddings = await _dbService.GetAllEmbeddingsAsync();
        _knnClassifier.LoadSamples(embeddings);

        var objects = await _dbService.GetAllObjectsAsync();
        _objectMap = objects.ToDictionary(o => o.Id);
    }

    public Task<RecognitionResult?> RecognizeCustomAsync(Mat image)
    {
        return Task.Run(async () =>
        {
            if (!_knnClassifier.HasSamples) return null;

            var features = await _inferenceService.ExtractFeaturesAsync(image);
            var result = _knnClassifier.Classify(features);

            if (result == null) return null;

            var (objectId, confidence) = result.Value;
            if (!_objectMap.TryGetValue(objectId, out var obj)) return null;

            return new RecognitionResult
            {
                ObjectName = obj.Name,
                ChineseName = obj.ChineseName,
                Confidence = confidence,
                IsCustomObject = true
            };
        });
    }

    public async Task DeleteObjectAsync(int objectId)
    {
        await _dbService.DeleteObjectAsync(objectId);
        _objectMap.Remove(objectId);
        // Incremental: remove all embeddings for this class from KNN
        _knnClassifier.RemoveByObjectId(objectId);
    }

    public async Task<List<CustomObject>> GetAllObjectsAsync()
    {
        return await _dbService.GetAllObjectsAsync();
    }

    public async Task<int> GetSampleCountAsync(int objectId)
    {
        return await _dbService.GetSampleCountForObjectAsync(objectId);
    }

    public async Task<List<TrainingSample>> GetSamplesForObjectAsync(int objectId)
    {
        return await _dbService.GetSamplesForObjectAsync(objectId);
    }

    public async Task DeleteSampleAsync(int sampleId)
    {
        await _dbService.DeleteSampleAsync(sampleId);
        // Incremental: remove only this sample's embeddings from KNN index
        _knnClassifier.RemoveBySampleId(sampleId);
    }

    public async Task ReAnnotateSampleAsync(int sampleId, int objectId, Mat fullImage, BoundingBox newBbox)
    {
        // Crop the new bounding box region
        var rect = new Rect(
            (int)newBbox.X, (int)newBbox.Y,
            (int)newBbox.Width, (int)newBbox.Height);

        rect.X = Math.Max(0, rect.X);
        rect.Y = Math.Max(0, rect.Y);
        rect.Width = Math.Min(fullImage.Width - rect.X, rect.Width);
        rect.Height = Math.Min(fullImage.Height - rect.Y, rect.Height);

        if (rect.Width <= 0 || rect.Height <= 0) return;

        using var cropped = new Mat(fullImage, rect);
        Cv2.ImEncode(".png", cropped, out var imageBytes);

        var bboxJson = System.Text.Json.JsonSerializer.Serialize(newBbox);
        await _dbService.UpdateSampleBoundingBoxAsync(sampleId, imageBytes, bboxJson);

        // Re-extract features
        var features = await _inferenceService.ExtractFeaturesAsync(cropped);
        var embedding = new Embedding
        {
            CustomObjectId = objectId,
            TrainingSampleId = sampleId,
            FeatureVector = features,
            CreatedAt = DateTime.Now
        };
        await _dbService.InsertEmbeddingAsync(embedding);

        // Incremental: remove old entry, add new one
        _knnClassifier.RemoveBySampleId(sampleId);
        _knnClassifier.AddSample(embedding);
    }
}
