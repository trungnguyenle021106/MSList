namespace MSListF.Commands.List.UpdateList;

public class UpdateListCommand
{
    public int ListId { get; set; }
    public int UpdatedBy { get; set; }

    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? IconJson { get; set; }
    public string? ColorJson { get; set; }

    /// <summary>
    /// Chỉ Owner mới được thay đổi field này.
    /// </summary>
    public bool? IsDeleted { get; set; }
}