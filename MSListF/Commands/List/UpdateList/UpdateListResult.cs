namespace MSListF.Commands.List.UpdateList;

public class UpdateListResult
{
    public int ListId { get; set; }
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? IconJson { get; set; }
    public string? ColorJson { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime ModifiedAt { get; set; }
}