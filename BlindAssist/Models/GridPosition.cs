namespace BlindAssist.Models;

public enum HorizontalPosition { Left, CenterLeft, Center, CenterRight, Right }
public enum VerticalPosition { Top, Middle, Bottom }
public enum DistanceEstimate { Near, Medium, Far }

public class ObjectPosition
{
    public HorizontalPosition HPos { get; set; }
    public VerticalPosition VPos { get; set; }
    public DistanceEstimate Distance { get; set; }

    /// <summary>
    /// Bbox center X as ratio of image width (0.0 = left edge, 1.0 = right edge)
    /// </summary>
    public double RelativeX { get; set; }

    /// <summary>
    /// Bbox center Y as ratio of image height (0.0 = top edge, 1.0 = bottom edge)
    /// </summary>
    public double RelativeY { get; set; }

    /// <summary>
    /// Bbox area as ratio of total image area (0.0~1.0), used for distance estimation
    /// </summary>
    public double AreaRatio { get; set; }

    public ObjectPosition(HorizontalPosition hPos, VerticalPosition vPos, DistanceEstimate distance)
    {
        HPos = hPos;
        VPos = vPos;
        Distance = distance;
    }
}
