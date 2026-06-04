using BlindAssist.Models;

namespace BlindAssist.Helpers;

public static class ChinesePositionMapper
{
    public static string ToChineseDescription(ObjectPosition position, string objectChineseName)
    {
        var direction = GetDirectionText(position.HPos);
        var distance = GetDistanceText(position.Distance);

        // Compose: "左前方近处有一个水杯" or "正前方较远处有一个椅子"
        return $"{direction}{distance}有一个{objectChineseName}";
    }

    private static string GetDirectionText(HorizontalPosition hPos)
    {
        return hPos switch
        {
            HorizontalPosition.Left => "左前方",
            HorizontalPosition.CenterLeft => "稍偏左",
            HorizontalPosition.Center => "正前方",
            HorizontalPosition.CenterRight => "稍偏右",
            HorizontalPosition.Right => "右前方",
            _ => "前方"
        };
    }

    private static string GetDistanceText(DistanceEstimate distance)
    {
        return distance switch
        {
            DistanceEstimate.Near => "近处",
            DistanceEstimate.Medium => "",
            DistanceEstimate.Far => "较远处",
            _ => ""
        };
    }
}
