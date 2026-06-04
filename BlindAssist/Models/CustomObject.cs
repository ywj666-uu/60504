namespace BlindAssist.Models;

public class CustomObject
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ChineseName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
