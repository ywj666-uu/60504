using System.Windows.Media.Imaging;

namespace BlindAssist.Models;

public class SampleDisplayItem
{
    public int Id { get; set; }
    public int CustomObjectId { get; set; }
    public string BoundingBoxJson { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public BitmapSource? Thumbnail { get; set; }
    public string CreatedAtText => CreatedAt.ToString("MM-dd HH:mm:ss");
}
