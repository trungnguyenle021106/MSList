using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Column.DeleteColumn;
using MSListF.Entities;
using MSListF.Handler.Columns;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class DeleteColumnHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private DeleteColumnHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;

    public DeleteColumnHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new DeleteColumnHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
    }

    public async Task DisposeAsync()
    {
        await _db.ItemValues.ExecuteDeleteAsync();
        await _db.ListItems.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private DeleteColumnCommand Cmd(int columnId, int deletedBy) => new()
    {
        ColumnId = columnId,
        DeletedBy = deletedBy
    };

    // ═════════════════════════════════════════════════════════════════════════
    // HAPPY PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ByListOwner_Succeeds()
    {
        var col = await _seed.AddColumnAsync(_list.Id, "Status");

        var result = await _handler.HandleAsync(Cmd(col.Id, _owner.Id));

        Assert.Equal(col.Id, result.ColumnId);
        Assert.Equal(_list.Id, result.ListId);

        var deleted = await _db.Columns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == col.Id);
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

        var col = await _seed.AddColumnAsync(_list.Id, "Priority");

        var result = await _handler.HandleAsync(Cmd(col.Id, editor.Id));

        Assert.Equal(col.Id, result.ColumnId);
        var deleted = await _db.Columns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == col.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_Result_ContainsCorrectListId()
    {
        var col = await _seed.AddColumnAsync(_list.Id, "Due Date");

        var result = await _handler.HandleAsync(Cmd(col.Id, _owner.Id));

        Assert.Equal(_list.Id, result.ListId);
    }

    [Fact]
    public async Task Delete_OnlyTargetColumn_OtherColumnsRemain()
    {
        var colA = await _seed.AddColumnAsync(_list.Id, "Col A", "Text", 0);
        var colB = await _seed.AddColumnAsync(_list.Id, "Col B", "Text", 1);
        var colC = await _seed.AddColumnAsync(_list.Id, "Col C", "Text", 2);

        await _handler.HandleAsync(Cmd(colB.Id, _owner.Id));

        var remaining = await _db.Columns
            .AsNoTracking()
            .Where(c => c.ListId == _list.Id)
            .ToListAsync();

        Assert.Equal(2, remaining.Count);
        Assert.Contains(remaining, c => c.Id == colA.Id);
        Assert.Contains(remaining, c => c.Id == colC.Id);
        Assert.DoesNotContain(remaining, c => c.Id == colB.Id);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CASCADE DELETE — ItemValues
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_CascadesItemValues()
    {
        var col = await _seed.AddColumnAsync(_list.Id, "Title");
        var item = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { [col.Id] = "Hello" });
        _db.ChangeTracker.Clear();
        // Đảm bảo ItemValue tồn tại trước khi xóa
        var beforeCount = await _db.ItemValues
            .AsNoTracking()
            .CountAsync(iv => iv.ColumnId == col.Id);
        Assert.Equal(1, beforeCount);

        await _handler.HandleAsync(Cmd(col.Id, _owner.Id));

        // Column đã xóa
        var deletedCol = await _db.Columns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == col.Id);
        Assert.Null(deletedCol);

        // ItemValues cũng bị xóa theo
        var afterCount = await _db.ItemValues
            .AsNoTracking()
            .CountAsync(iv => iv.ColumnId == col.Id);
        Assert.Equal(0, afterCount);
    }

    [Fact]
    public async Task Delete_CascadesMultipleItemValues_AcrossMultipleItems()
    {
        var col = await _seed.AddColumnAsync(_list.Id, "Notes");
        var item1 = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { [col.Id] = "Note 1" });
        var item2 = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { [col.Id] = "Note 2" });
        var item3 = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { [col.Id] = "Note 3" });
        _db.ChangeTracker.Clear();
        await _handler.HandleAsync(Cmd(col.Id, _owner.Id));

        var remaining = await _db.ItemValues
            .AsNoTracking()
            .CountAsync(iv => iv.ColumnId == col.Id);
        Assert.Equal(0, remaining);
    }

    [Fact]
    public async Task Delete_CascadesOnlyTargetColumnValues_OtherColumnValuesRemain()
    {
        var colA = await _seed.AddColumnAsync(_list.Id, "Col A");
        var colB = await _seed.AddColumnAsync(_list.Id, "Col B");

        var item = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string>
            {
                [colA.Id] = "Value A",
                [colB.Id] = "Value B"
            });
        _db.ChangeTracker.Clear();
        await _handler.HandleAsync(Cmd(colA.Id, _owner.Id));

        // colA values đã xóa
        var colAValues = await _db.ItemValues
            .AsNoTracking()
            .CountAsync(iv => iv.ColumnId == colA.Id);
        Assert.Equal(0, colAValues);

        // colB values vẫn còn
        var colBValues = await _db.ItemValues
            .AsNoTracking()
            .CountAsync(iv => iv.ColumnId == colB.Id);
        Assert.Equal(1, colBValues);
    }

    [Fact]
    public async Task Delete_ColumnWithNoItemValues_Succeeds()
    {
        // Column không có ItemValues nào vẫn xóa được bình thường
        var col = await _seed.AddColumnAsync(_list.Id, "Empty Column");

        var result = await _handler.HandleAsync(Cmd(col.Id, _owner.Id));

        Assert.Equal(col.Id, result.ColumnId);
        var deleted = await _db.Columns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == col.Id);
        Assert.Null(deleted);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // COLUMN NOT FOUND
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ColumnNotFound_ThrowsInvalidOperationException()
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
        var col = await _seed.AddColumnAsync(_list.Id, "Title");
        _list.IsDeleted = true;
        await _db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(col.Id, _owner.Id)));

        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ACCESS CONTROL
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        var col = await _seed.AddColumnAsync(_list.Id, "Title");

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(col.Id, stranger.Id)));

        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanView")]
    [InlineData("CanEditItems")]
    public async Task Delete_InsufficientPermission_ThrowsUnauthorizedAccessException(string level)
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

        var col = await _seed.AddColumnAsync(_list.Id, "Title");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(col.Id, user.Id)));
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

        var col = await _seed.AddColumnAsync(_list.Id, "Title");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(col.Id, editor.Id)));
    }

    [Fact]
    public async Task Delete_CanEditList_ValidPermission_Succeeds()
    {
        var editor = await _seed.CreateUserAsync("ValidEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(30)
        });
        await _db.SaveChangesAsync();

        var col = await _seed.AddColumnAsync(_list.Id, "Title");

        var result = await _handler.HandleAsync(Cmd(col.Id, editor.Id));
        Assert.True(result.ColumnId > 0);
    }
}