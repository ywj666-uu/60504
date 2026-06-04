using BlindAssist.Models;

namespace BlindAssist.Helpers;

public class KnnClassifier
{
    private List<KnnEntry> _samples = new();
    private const int K = 5;
    private const float Threshold = 0.65f;

    public bool HasSamples => _samples.Count > 0;
    public int SampleCount => _samples.Count;

    public void LoadSamples(List<Embedding> embeddings)
    {
        _samples = embeddings
            .Select(e => new KnnEntry(e.FeatureVector, e.CustomObjectId, e.TrainingSampleId))
            .ToList();
    }

    public void AddSample(Embedding embedding)
    {
        _samples.Add(new KnnEntry(embedding.FeatureVector, embedding.CustomObjectId, embedding.TrainingSampleId));
    }

    /// <summary>
    /// Remove all entries associated with a specific training sample (incremental delete).
    /// </summary>
    public void RemoveBySampleId(int trainingSampleId)
    {
        _samples.RemoveAll(s => s.TrainingSampleId == trainingSampleId);
    }

    /// <summary>
    /// Remove all entries for an entire object class.
    /// </summary>
    public void RemoveByObjectId(int objectId)
    {
        _samples.RemoveAll(s => s.ObjectId == objectId);
    }

    /// <summary>
    /// Get count of samples for a specific object.
    /// </summary>
    public int CountForObject(int objectId)
    {
        return _samples.Count(s => s.ObjectId == objectId);
    }

    public (int objectId, float confidence)? Classify(float[] queryVector, int k = K, float threshold = Threshold)
    {
        if (_samples.Count == 0) return null;

        var actualK = Math.Min(k, _samples.Count);

        var distances = _samples
            .Select(s => (s.ObjectId, Similarity: CosineSimilarity(queryVector, s.Vector)))
            .OrderByDescending(x => x.Similarity)
            .Take(actualK)
            .ToList();

        var votes = distances
            .GroupBy(d => d.ObjectId)
            .Select(g => (
                ObjectId: g.Key,
                VoteCount: g.Count(),
                AvgSimilarity: g.Average(x => x.Similarity)
            ))
            .OrderByDescending(x => x.VoteCount)
            .ThenByDescending(x => x.AvgSimilarity)
            .First();

        var confidence = (float)votes.VoteCount / actualK * votes.AvgSimilarity;

        if (confidence < threshold) return null;

        return (votes.ObjectId, confidence);
    }

    private static float CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length) return 0f;

        float dotProduct = 0, normA = 0, normB = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dotProduct += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        var denominator = MathF.Sqrt(normA) * MathF.Sqrt(normB);
        if (denominator == 0) return 0f;

        return dotProduct / denominator;
    }

    private record KnnEntry(float[] Vector, int ObjectId, int TrainingSampleId);
}
