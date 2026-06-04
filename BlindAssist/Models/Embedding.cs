namespace BlindAssist.Models;

public class Embedding
{
    public int Id { get; set; }
    public int CustomObjectId { get; set; }
    public int TrainingSampleId { get; set; }
    public float[] FeatureVector { get; set; } = Array.Empty<float>();
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
