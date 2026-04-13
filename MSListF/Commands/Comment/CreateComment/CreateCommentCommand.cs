namespace MSListF.Commands.Comment.CreateComment;

public class CreateCommentCommand
{
    public int ItemId { get; set; }
    public int UserId { get; set; }
    public string Content { get; set; } = default!;
}