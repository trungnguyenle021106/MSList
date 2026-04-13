using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Item.DeleteItem;
using MSListF.Entities;
using MSListF.Handler.Items;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class DeleteItemHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private DeleteItemHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private Column _col = default!;

    public DeleteItemHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new DeleteItemHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _col = await _seed.AddColumnAsync(_list.Id, "Title");
    }

    public async Task DisposeAsync()
    {
        await _db.Comments.ExecuteDeleteAsync();
        await _db.ItemValues.ExecuteDeleteAsync();
        await _db.ListItems.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private DeleteItemCommand Cmd(int itemId, int deletedBy) => new()
    {
        ItemId = itemId,
        DeletedBy = deletedBy
    };

    /// Tạo item đã được soft delete — điều kiện tiên quyết để hard delete.
    private async Task<ListItem> CreateSoftDeletedItemAsync(
        int? createdBy = null,
        Dictionary<int, string>? values = null)
    {
        var userId = createdBy ?? _owner.Id;
        var item = await _seed.AddListItemAsync(_list.Id, userId, values);
        _db.ChangeTracker.Clear();

        await _db.ListItems
            .Where(i => i.Id == item.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(i => i.IsDeleted, true)
                .SetProperty(i => i.DeletedAt, DateTime.UtcNow)
                .SetProperty(i => i.DeletedBy, userId));

        return item;
    }

    /// Thêm Comment vào item đã có.
    private async Task AddCommentAsync(int itemId, int userId, string content = "A comment")
    {
        _db.Comments.Add(new Comment
        {
            ItemId = itemId,
            UserId = userId,
            Content = content,
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // SOFT DELETE GUARD
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ItemNotSoftDeleted_ThrowsInvalidOperationException()
    {
        var item = await _seed.AddListItemAsync(_list.Id, _owner.Id);
        _db.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(item.Id, _owner.Id)));

        Assert.Contains(item.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Delete_ItemNotSoftDeleted_ItemStillExists()
    {
        var item = await _seed.AddListItemAsync(_list.Id, _owner.Id);
        _db.ChangeTracker.Clear();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(item.Id, _owner.Id)));

        var still = await _db.ListItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == item.Id);
        Assert.NotNull(still);
        Assert.False(still.IsDeleted);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // HAPPY PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ByListOwner_Succeeds()
    {
        var item = await CreateSoftDeletedItemAsync();

        var result = await _handler.HandleAsync(Cmd(item.Id, _owner.Id));

        Assert.Equal(item.Id, result.ItemId);
        Assert.Equal(_list.Id, result.ListId);

        var deleted = await _db.ListItems.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == item.Id);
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

        var item = await CreateSoftDeletedItemAsync();

        var result = await _handler.HandleAsync(Cmd(item.Id, editor.Id));

        Assert.Equal(item.Id, result.ItemId);
        var deleted = await _db.ListItems.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == item.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByCanEditItems_Succeeds()
    {
        var editor = await _seed.CreateUserAsync("ItemEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditItems",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var item = await CreateSoftDeletedItemAsync();

        var result = await _handler.HandleAsync(Cmd(item.Id, editor.Id));

        Assert.Equal(item.Id, result.ItemId);
        var deleted = await _db.ListItems.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == item.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_Result_ContainsCorrectListId()
    {
        var item = await CreateSoftDeletedItemAsync();

        var result = await _handler.HandleAsync(Cmd(item.Id, _owner.Id));

        Assert.Equal(_list.Id, result.ListId);
    }

    [Fact]
    public async Task Delete_OnlyTargetItem_OtherItemsRemain()
    {
        var itemA = await CreateSoftDeletedItemAsync();
        var itemB = await _seed.AddListItemAsync(_list.Id, _owner.Id);
        _db.ChangeTracker.Clear();

        await _handler.HandleAsync(Cmd(itemA.Id, _owner.Id));

        var remaining = await _db.ListItems.AsNoTracking()
            .Where(i => i.ListId == _list.Id)
            .ToListAsync();
        Assert.Single(remaining);
        Assert.Equal(itemB.Id, remaining[0].Id);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CASCADE DELETE
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_CascadesItemValues()
    {
        var item = await CreateSoftDeletedItemAsync(
            values: new Dictionary<int, string> { [_col.Id] = "Hello" });

        var beforeCount = await _db.ItemValues.AsNoTracking()
            .CountAsync(iv => iv.ItemId == item.Id);
        Assert.Equal(1, beforeCount);

        await _handler.HandleAsync(Cmd(item.Id, _owner.Id));

        var afterCount = await _db.ItemValues.AsNoTracking()
            .CountAsync(iv => iv.ItemId == item.Id);
        Assert.Equal(0, afterCount);
    }

    [Fact]
    public async Task Delete_CascadesComments()
    {
        var item = await CreateSoftDeletedItemAsync();
        await AddCommentAsync(item.Id, _owner.Id, "Comment 1");
        await AddCommentAsync(item.Id, _owner.Id, "Comment 2");

        var beforeCount = await _db.Comments.AsNoTracking()
            .CountAsync(c => c.ItemId == item.Id);
        Assert.Equal(2, beforeCount);

        await _handler.HandleAsync(Cmd(item.Id, _owner.Id));

        var afterCount = await _db.Comments.AsNoTracking()
            .CountAsync(c => c.ItemId == item.Id);
        Assert.Equal(0, afterCount);
    }

    [Fact]
    public async Task Delete_CascadesBothCommentsAndItemValues()
    {
        var item = await CreateSoftDeletedItemAsync(
            values: new Dictionary<int, string> { [_col.Id] = "Value" });
        await AddCommentAsync(item.Id, _owner.Id);

        await _handler.HandleAsync(Cmd(item.Id, _owner.Id));

        var itemDeleted = await _db.ListItems.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == item.Id);
        Assert.Null(itemDeleted);

        var valuesLeft = await _db.ItemValues.AsNoTracking()
            .CountAsync(iv => iv.ItemId == item.Id);
        Assert.Equal(0, valuesLeft);

        var commentsLeft = await _db.Comments.AsNoTracking()
            .CountAsync(c => c.ItemId == item.Id);
        Assert.Equal(0, commentsLeft);
    }

    [Fact]
    public async Task Delete_OnlyTargetItemData_OtherItemDataRemains()
    {
        var itemA = await CreateSoftDeletedItemAsync(
            values: new Dictionary<int, string> { [_col.Id] = "A" });
        var itemB = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { [_col.Id] = "B" });
        _db.ChangeTracker.Clear();

        await _handler.HandleAsync(Cmd(itemA.Id, _owner.Id));

        var itemBValues = await _db.ItemValues.AsNoTracking()
            .CountAsync(iv => iv.ItemId == itemB.Id);
        Assert.Equal(1, itemBValues);
    }

    [Fact]
    public async Task Delete_ItemWithNoCommentsOrValues_Succeeds()
    {
        var item = await CreateSoftDeletedItemAsync();

        var result = await _handler.HandleAsync(Cmd(item.Id, _owner.Id));

        Assert.Equal(item.Id, result.ItemId);
        var deleted = await _db.ListItems.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == item.Id);
        Assert.Null(deleted);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ITEM NOT FOUND
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ItemNotFound_ThrowsInvalidOperationException()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(99999, _owner.Id)));

        Assert.Contains("99999", ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // LIST NOT FOUND / DELETED
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ListIsDeleted_ThrowsInvalidOperationException()
    {
        var item = await CreateSoftDeletedItemAsync();

        // Dùng ExecuteUpdateAsync vì CreateSoftDeletedItemAsync đã Clear tracker
        // _list đã bị detach, gán trực tiếp rồi SaveChangesAsync sẽ không ghi được
        await _db.Lists
            .Where(l => l.Id == _list.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.IsDeleted, true));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(item.Id, _owner.Id)));

        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ACCESS CONTROL
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        var item = await CreateSoftDeletedItemAsync();

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(item.Id, stranger.Id)));

        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Delete_CanView_ThrowsUnauthorizedAccessException()
    {
        var user = await _seed.CreateUserAsync("Viewer");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = user.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var item = await CreateSoftDeletedItemAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(item.Id, user.Id)));
    }

    [Theory]
    [InlineData("CanEditList")]
    [InlineData("CanEditItems")]
    public async Task Delete_ValidPermission_Succeeds(string level)
    {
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

        var item = await CreateSoftDeletedItemAsync();

        var result = await _handler.HandleAsync(Cmd(item.Id, user.Id));
        Assert.True(result.ItemId > 0);
    }

    [Fact]
    public async Task Delete_ExpiredPermission_ThrowsUnauthorizedAccessException()
    {
        var editor = await _seed.CreateUserAsync("ExpiredEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditItems",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow.AddDays(-5),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await _db.SaveChangesAsync();

        var item = await CreateSoftDeletedItemAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(item.Id, editor.Id)));
    }
}