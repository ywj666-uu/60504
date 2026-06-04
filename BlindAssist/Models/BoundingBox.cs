namespace BlindAssist.Models;

public class BoundingBox
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public string Label { get; set; } = string.Empty;

    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}
