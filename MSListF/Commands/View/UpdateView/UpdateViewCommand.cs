namespace MSListF.Commands.View.UpdateView;

public class UpdateViewCommand
{
    public int ViewId { get; set; }
    public int UpdatedBy { get; set; }
    public string Name { get; set; } = default!;
    public string? ConfigJson { get; set; }
    public string? ViewFormattingJson { get; set; }

    /// <summary>
    /// Nếu true → view này trở thành default, view default cũ bị unset.
    /// Nếu false hoặc null → không thay đổi trạng thái IsDefault.
    /// Chỉ owner list hoặc CanEditList mới được set = true.
    /// </summary>
    public bool? IsDefault { get; set; }
}