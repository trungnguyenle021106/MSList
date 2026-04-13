using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Comment.CreateComment;
using MSListF.Entities;
using MSListF.Handler.Comments;
using MSListF.Tests.Infrastructure;
using Xunit; // Sử dụng Assert của xUnit

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class CreateCommentHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private CreateCommentHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private ListItem _item = default!;

    public CreateCommentHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new CreateCommentHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _item = await _seed.AddListItemAsync(_list.Id, _owner.Id);
    }

    public async Task DisposeAsync()
    {
        await _db.Comments.ExecuteDeleteAsync();
        await _db.ListItems.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CREATE COMMENT
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task CreateComment_ValidContent_PersistsComment()
    {
        var cmd = new CreateCommentCommand
        {
            ItemId = _item.Id,
            UserId = _owner.Id,
            Content = "This is a comment"
        };

        var result = await _handler.HandleAsync(cmd);

        // xUnit Assert
        Assert.NotNull(result);
        Assert.True(result.CommentId > 0);
        // Kiểm tra thời gian gần đúng (trong vòng 5 giây)
        Assert.True((DateTime.UtcNow - result.CreatedAt).TotalSeconds < 5);

        var comment = await _db.Comments.FindAsync(result.CommentId);
        Assert.NotNull(comment);
        Assert.Equal(_item.Id, comment.ItemId);
        Assert.Equal(_owner.Id, comment.UserId);
        Assert.Equal("This is a comment", comment.Content);
        Assert.False(comment.IsDeleted);
    }

    [Fact]
    public async Task CreateComment_TrimsWhitespace_PersistsTrimmedContent()
    {
        var cmd = new CreateCommentCommand
        {
            ItemId = _item.Id,
            UserId = _owner.Id,
            Content = "  hello world  "
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.NotNull(result);

        var comment = await _db.Comments.FindAsync(result.CommentId);
        Assert.Equal("hello world", comment!.Content);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public async Task CreateComment_EmptyOrWhitespaceContent_ReturnsNull(string content)
    {
        var cmd = new CreateCommentCommand
        {
            ItemId = _item.Id,
            UserId = _owner.Id,
            Content = content
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Null(result);

        var commentCount = await _db.Comments.CountAsync(c => c.ItemId == _item.Id);
        Assert.Equal(0, commentCount);
    }

    [Fact]
    public async Task CreateComment_MultipleComments_EachPersistedIndependently()
    {
        var user2 = await _seed.CreateUserAsync("User2");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = user2.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _handler.HandleAsync(new() { ItemId = _item.Id, UserId = _owner.Id, Content = "First" });
        await _handler.HandleAsync(new() { ItemId = _item.Id, UserId = user2.Id, Content = "Second" });
        await _handler.HandleAsync(new() { ItemId = _item.Id, UserId = _owner.Id, Content = "Third" });

        var comments = await _db.Comments
            .Where(c => c.ItemId == _item.Id)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync();

        Assert.Equal(3, comments.Count);
        Assert.Equal("First", comments[0].Content);
        Assert.Equal("Second", comments[1].Content);
        Assert.Equal("Third", comments[2].Content);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Validate_ItemNotFound_ThrowsInvalidOperationException()
    {
        var cmd = new CreateCommentCommand
        {
            ItemId = 99999,
            UserId = _owner.Id,
            Content = "Hello"
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Validate_DeletedItem_ThrowsInvalidOperationException()
    {
        var deletedItem = await _seed.AddListItemAsync(_list.Id, _owner.Id);
        deletedItem.IsDeleted = true;
        await _db.SaveChangesAsync();

        var cmd = new CreateCommentCommand
        {
            ItemId = deletedItem.Id,
            UserId = _owner.Id,
            Content = "Hello"
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task Validate_UserWithNoAccess_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");

        var cmd = new CreateCommentCommand
        {
            ItemId = _item.Id,
            UserId = stranger.Id,
            Content = "Hello"
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanView")]
    [InlineData("CanEditItems")]
    [InlineData("CanEditList")]
    public async Task Validate_AnyPermissionLevel_CanComment(string permLevel)
    {
        var user = await _seed.CreateUserAsync($"User-{permLevel}");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = user.Id,
            PermissionLevel = permLevel,
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateCommentCommand
        {
            ItemId = _item.Id,
            UserId = user.Id,
            Content = $"Comment from {permLevel}"
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.NotNull(result);
        Assert.True(result.CommentId > 0);
    }

    [Fact]
    public async Task Validate_ExpiredPermission_ThrowsUnauthorizedAccessException()
    {
        var user = await _seed.CreateUserAsync("ExpiredUser");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = user.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow.AddDays(-5),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateCommentCommand
        {
            ItemId = _item.Id,
            UserId = user.Id,
            Content = "Hello"
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }
}