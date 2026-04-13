using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Comment.DeleteComment;
using MSListF.Entities;
using MSListF.Handler.Comments;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class DeleteCommentHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private DeleteCommentHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private ListItem _item = default!;

    public DeleteCommentHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new DeleteCommentHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _item = await _seed.AddListItemAsync(_list.Id, _owner.Id);
        _db.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        await _db.Comments.ExecuteDeleteAsync();
        await _db.ItemValues.ExecuteDeleteAsync();
        await _db.ListItems.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private DeleteCommentCommand Cmd(int commentId, int deletedBy) => new()
    {
        CommentId = commentId,
        DeletedBy = deletedBy
    };

    private async Task<Comment> AddCommentAsync(int userId, string content = "A comment")
    {
        var comment = new Comment
        {
            ItemId = _item.Id,
            UserId = userId,
            Content = content,
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        };
        _db.Comments.Add(comment);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        return comment;
    }

    // ═════════════════════════════════════════════════════════════════════════
    // HAPPY PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ByAuthor_Succeeds()
    {
        var author = await _seed.CreateUserAsync("Author");
        var comment = await AddCommentAsync(author.Id);

        var result = await _handler.HandleAsync(Cmd(comment.Id, author.Id));

        Assert.Equal(comment.Id, result.CommentId);
        Assert.Equal(_item.Id, result.ItemId);

        var deleted = await _db.Comments.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == comment.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByListOwner_Succeeds()
    {
        var author = await _seed.CreateUserAsync("Author");
        var comment = await AddCommentAsync(author.Id);

        // List owner xóa comment của người khác → được phép
        var result = await _handler.HandleAsync(Cmd(comment.Id, _owner.Id));

        Assert.Equal(comment.Id, result.CommentId);
        var deleted = await _db.Comments.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == comment.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByCanEditList_Succeeds()
    {
        var editor = await _seed.CreateUserAsync("Editor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var author = await _seed.CreateUserAsync("Author");
        var comment = await AddCommentAsync(author.Id);

        var result = await _handler.HandleAsync(Cmd(comment.Id, editor.Id));

        Assert.Equal(comment.Id, result.CommentId);
        var deleted = await _db.Comments.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == comment.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_Author_CanDeleteOwnComment_EvenWithOnlyCanView()
    {
        // Author chỉ có CanView nhưng là author → được xóa comment của mình
        var author = await _seed.CreateUserAsync("ViewerAuthor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = author.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var comment = await AddCommentAsync(author.Id);

        var result = await _handler.HandleAsync(Cmd(comment.Id, author.Id));

        Assert.Equal(comment.Id, result.CommentId);
        var deleted = await _db.Comments.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == comment.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_Result_ContainsCorrectItemId()
    {
        var comment = await AddCommentAsync(_owner.Id);

        var result = await _handler.HandleAsync(Cmd(comment.Id, _owner.Id));

        Assert.Equal(_item.Id, result.ItemId);
    }

    [Fact]
    public async Task Delete_OnlyTargetComment_OtherCommentsRemain()
    {
        var commentA = await AddCommentAsync(_owner.Id, "Comment A");
        var commentB = await AddCommentAsync(_owner.Id, "Comment B");
        var commentC = await AddCommentAsync(_owner.Id, "Comment C");

        await _handler.HandleAsync(Cmd(commentB.Id, _owner.Id));

        var remaining = await _db.Comments.AsNoTracking()
            .Where(c => c.ItemId == _item.Id)
            .ToListAsync();
        Assert.Equal(2, remaining.Count);
        Assert.Contains(remaining, c => c.Id == commentA.Id);
        Assert.Contains(remaining, c => c.Id == commentC.Id);
        Assert.DoesNotContain(remaining, c => c.Id == commentB.Id);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // NOT FOUND
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_CommentNotFound_ThrowsInvalidOperationException()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(99999, _owner.Id)));

        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Delete_ItemSoftDeleted_ThrowsInvalidOperationException()
    {
        var comment = await AddCommentAsync(_owner.Id);

        await _db.ListItems
            .Where(i => i.Id == _item.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(i => i.IsDeleted, true)
                .SetProperty(i => i.DeletedAt, DateTime.UtcNow));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(comment.Id, _owner.Id)));

        Assert.Contains(_item.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Delete_ListSoftDeleted_ThrowsInvalidOperationException()
    {
        var comment = await AddCommentAsync(_owner.Id);

        await _db.Lists
            .Where(l => l.Id == _list.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.IsDeleted, true));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(comment.Id, _owner.Id)));

        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ACCESS CONTROL
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_UserWithNoPermission_NotAuthor_ThrowsUnauthorizedAccessException()
    {
        var author = await _seed.CreateUserAsync("Author");
        var stranger = await _seed.CreateUserAsync("Stranger");
        var comment = await AddCommentAsync(author.Id);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(comment.Id, stranger.Id)));

        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanView")]
    [InlineData("CanEditItems")]
    public async Task Delete_InsufficientPermission_NotAuthor_ThrowsUnauthorizedAccessException(string level)
    {
        var author = await _seed.CreateUserAsync("Author");
        var user = await _seed.CreateUserAsync($"User-{level}");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = user.Id,
            PermissionLevel = level,
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var comment = await AddCommentAsync(author.Id);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(comment.Id, user.Id)));
    }

    [Fact]
    public async Task Delete_ExpiredCanEditList_ThrowsUnauthorizedAccessException()
    {
        var editor = await _seed.CreateUserAsync("ExpiredEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow.AddDays(-5),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var author = await _seed.CreateUserAsync("Author");
        var comment = await AddCommentAsync(author.Id);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(comment.Id, editor.Id)));
    }

    [Fact]
    public async Task Delete_CanEditItems_NotAuthor_ThrowsUnauthorizedAccessException()
    {
        // CanEditItems không được xóa comment của người khác
        var itemEditor = await _seed.CreateUserAsync("ItemEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = itemEditor.Id,
            PermissionLevel = "CanEditItems",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var author = await _seed.CreateUserAsync("Author");
        var comment = await AddCommentAsync(author.Id);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(comment.Id, itemEditor.Id)));
    }

    [Fact]
    public async Task Delete_CanEditItems_WhoIsAuthor_Succeeds()
    {
        // CanEditItems là author của comment → được xóa
        var itemEditor = await _seed.CreateUserAsync("ItemEditorAuthor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = itemEditor.Id,
            PermissionLevel = "CanEditItems",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var comment = await AddCommentAsync(itemEditor.Id);

        var result = await _handler.HandleAsync(Cmd(comment.Id, itemEditor.Id));

        Assert.Equal(comment.Id, result.CommentId);
        var deleted = await _db.Comments.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == comment.Id);
        Assert.Null(deleted);
    }
}