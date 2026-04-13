namespace MSListF.Entities;

public class ListTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string SourceType { get; set; } = null!;
    public int? CreatedBy { get; set; }

    // Thay th? TemplateJson b?ng tham chi?u t?i ListEntity
    public int? SourceListId { get; set; }
    public ListEntity? SourceList { get; set; }

    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public User? CreatedByUser { get; set; }
}