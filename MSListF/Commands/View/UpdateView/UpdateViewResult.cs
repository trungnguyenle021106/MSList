namespace MSListF.Commands.View.UpdateView;

public class UpdateViewResult
{
    public int ViewId { get; set; }
    public string Name { get; set; } = default!;
    public bool IsPublic { get; set; }
    public bool IsDefault { get; set; }
    public string? ConfigJson { get; set; }
    public string? ViewFormattingJson { get; set; }
}