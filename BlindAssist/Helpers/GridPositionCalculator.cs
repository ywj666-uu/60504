using BlindAssist.Models;

namespace BlindAssist.Helpers;

public static class GridPositionCalculator
{
    /// <summary>
    /// Calculate object position using bbox bottom-edge midpoint.
    /// Distance: bottom-center Y relative to image bottom — closer to bottom = nearer.
    /// Direction: bottom-center X relative to image width for left/right.
    /// </summary>
    public static ObjectPosition Calculate(int imageWidth, int imageHeight, BoundingBox bbox)
    {
        // Bottom-edge midpoint
        double bottomCenterX = bbox.X + bbox.Width / 2.0;
        double bottomCenterY = bbox.Y + bbox.Height;

        // Horizontal offset: ratio of bottom-center X to image width
        double relX = bottomCenterX / imageWidth;

        // Depth: distance from bottom-center to image bottom edge, normalized.
        // bottomGap = 0 means object is touching bottom (very near),
        // bottomGap = 1 means object is at top of frame (very far).
        double bottomGap = 1.0 - (bottomCenterY / imageHeight);

        var hPos = ClassifyHorizontal(relX);
        var distance = EstimateDistanceFromBottomGap(bottomGap);

        return new ObjectPosition(hPos, VerticalPosition.Middle, distance)
        {
            RelativeX = relX,
            RelativeY = bottomCenterY / imageHeight,
            AreaRatio = (bbox.Width * bbox.Height) / (imageWidth * (double)imageHeight)
        };
    }

    /// <summary>
    /// Fallback: calculate from a single point (no bbox available).
    /// Uses the point's Y position relative to image bottom for depth.
    /// </summary>
    public static ObjectPosition CalculateFromPoint(int imageWidth, int imageHeight, double pointX, double pointY)
    {
        double relX = pointX / imageWidth;
        double bottomGap = 1.0 - (pointY / imageHeight);

        var hPos = ClassifyHorizontal(relX);
        var distance = EstimateDistanceFromBottomGap(bottomGap);

        return new ObjectPosition(hPos, VerticalPosition.Middle, distance)
        {
            RelativeX = relX,
            RelativeY = pointY / imageHeight,
            AreaRatio = 0
        };
    }

    /// <summary>
    /// Fallback: assume object is at image center (medium depth, center direction).
    /// </summary>
    public static ObjectPosition CalculateFromImageCenter(int imageWidth, int imageHeight)
    {
        return CalculateFromPoint(imageWidth, imageHeight, imageWidth / 2.0, imageHeight / 2.0);
    }

    private static HorizontalPosition ClassifyHorizontal(double relX)
    {
        if (relX < 0.2) return HorizontalPosition.Left;
        if (relX < 0.4) return HorizontalPosition.CenterLeft;
        if (relX < 0.6) return HorizontalPosition.Center;
        if (relX < 0.8) return HorizontalPosition.CenterRight;
        return HorizontalPosition.Right;
    }

    /// <summary>
    /// Estimate distance from the gap between bbox bottom and image bottom.
    /// bottomGap near 0 = object base is at image bottom = very close (near).
    /// bottomGap near 1 = object base is at image top = far away.
    /// </summary>
    private static DistanceEstimate EstimateDistanceFromBottomGap(double bottomGap)
    {
        if (bottomGap < 0.25) return DistanceEstimate.Near;
        if (bottomGap < 0.55) return DistanceEstimate.Medium;
        return DistanceEstimate.Far;
    }
}
