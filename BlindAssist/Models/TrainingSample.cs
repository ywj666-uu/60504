namespace BlindAssist.Models;

public class TrainingSample
{
    public int Id { get; set; }
    public int CustomObjectId { get; set; }
    public byte[] ImageData { get; set; } = Array.Empty<byte>();
    public string BoundingBoxJson { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
