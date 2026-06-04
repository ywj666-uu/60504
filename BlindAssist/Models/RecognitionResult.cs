namespace BlindAssist.Models;

public class RecognitionResult
{
    public string ObjectName { get; set; } = string.Empty;
    public string ChineseName { get; set; } = string.Empty;
    public float Confidence { get; set; }
    public ObjectPosition Position { get; set; } = new(HorizontalPosition.Center, VerticalPosition.Middle, DistanceEstimate.Medium);
    public bool IsCustomObject { get; set; }
}
