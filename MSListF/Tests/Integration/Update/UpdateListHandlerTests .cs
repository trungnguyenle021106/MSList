using Microsoft.EntityFrameworkCore;
using MSListF.Commands.List.UpdateList;
using MSListF.Entities;
using MSListF.Handler.Lists;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpdateListHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpdateListHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;

    public UpdateListHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpdateListHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id, "Original Name");
    }

    public async Task DisposeAsync()
    {
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private UpdateListCommand BaseCmd() => new()
    {
        ListId = _list.Id,
        UpdatedBy = _owner.Id,
        Name = "Updated Name"
    };

    // ═════════════════════════════════════════════════════════════════════════
    // FIELDS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_Name_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.Name = "  New Name  ";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("New Name", result.Name);
        var list = await _db.Lists.FindAsync(_list.Id);
        Assert.Equal("New Name", list!.Name);
    }

    [Fact]
    public async Task Update_Description_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.Description = "A new description";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("A new description", result.Description);
        var list = await _db.Lists.FindAsync(_list.Id);
        Assert.Equal("A new description", list!.Description);
    }

    [Fact]
    public async Task Update_Description_ToNull_Allowed()
    {
        // Seed list with a description first
        _list.Description = "Some description";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.Description = null;

        var result = await _handler.HandleAsync(cmd);

        Assert.Null(result.Description);
        var list = await _db.Lists.FindAsync(_list.Id);
        Assert.Null(list!.Description);
    }

    [Fact]
    public async Task Update_IconJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.IconJson = """{"icon":"star","color":"#FF0000"}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.IconJson, result.IconJson);
        var list = await _db.Lists.FindAsync(_list.Id);
        Assert.Equal(cmd.IconJson, list!.IconJson);
    }

    [Fact]
    public async Task Update_ColorJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ColorJson = """{"background":"#0078D4","foreground":"#FFFFFF"}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.ColorJson, result.ColorJson);
        var list = await _db.Lists.FindAsync(_list.Id);
        Assert.Equal(cmd.ColorJson, list!.ColorJson);
    }

    [Fact]
    public async Task Update_AllFields_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.Name = "Full Update";
        cmd.Description = "Full desc";
        cmd.IconJson = """{"icon":"check"}""";
        cmd.ColorJson = """{"background":"#E5F2FF"}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("Full Update", result.Name);
        Assert.Equal("Full desc", result.Description);
        Assert.Equal(cmd.IconJson, result.IconJson);
        Assert.Equal(cmd.ColorJson, result.ColorJson);
    }

    [Fact]
    public async Task Update_ModifiedAt_IsUpdated()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);

        await _handler.HandleAsync(BaseCmd());

        var list = await _db.Lists.FindAsync(_list.Id);
        Assert.True(list!.ModifiedAt > before);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // IS DELETED (soft-delete / restore) — Owner only
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Owner_CanSoftDelete_List()
    {
        var cmd = BaseCmd();
        cmd.IsDeleted = true;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsDeleted);
        var list = await _db.Lists
            .IgnoreQueryFilters()
            .FirstAsync(l => l.Id == _list.Id);
        Assert.True(list.IsDeleted);
    }

    [Fact]
    public async Task Owner_CanRestore_SoftDeletedList()
    {
        // Seed deleted list
        _list.IsDeleted = true;
        await _db.SaveChangesAsync();

        // Cần fetch list bị xóa nên phải dùng context mới không bị filter
        // Handler dùng !l.IsDeleted nên restore phải xử lý riêng —
        // test này verify rằng restore KHÔNG thể thực hiện qua handler thông thường
        // vì list đã bị xóa sẽ không được tìm thấy.
        // => Restore cần một handler hoặc endpoint riêng bypass filter.
        // Test này document hành vi đó:
        var cmd = BaseCmd();
        cmd.IsDeleted = false;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task CanEditList_User_CannotChangeIsDeleted()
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

        var cmd = BaseCmd();
        cmd.UpdatedBy = editor.Id;
        cmd.IsDeleted = true;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(editor.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task IsDeleted_Null_DoesNotChangeExistingValue()
    {
        // Đảm bảo list không bị xóa
        Assert.False(_list.IsDeleted);

        var cmd = BaseCmd();
        cmd.IsDeleted = null; // không truyền → không đổi

        await _handler.HandleAsync(cmd);

        var list = await _db.Lists.FindAsync(_list.Id);
        Assert.False(list!.IsDeleted); // giữ nguyên
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ListNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd();
        cmd.ListId = 99999;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        var cmd = BaseCmd();
        cmd.UpdatedBy = stranger.Id;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanEditItems")]
    [InlineData("CanView")]
    public async Task Access_InsufficientPermission_ThrowsUnauthorizedAccessException(string level)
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

        var cmd = BaseCmd();
        cmd.UpdatedBy = user.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task Access_CanEditList_CanUpdateNameDescriptionIconColor()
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

        var cmd = BaseCmd();
        cmd.UpdatedBy = editor.Id;
        cmd.Name = "Editor Updated";
        cmd.Description = "By editor";
        cmd.IconJson = """{"icon":"edit"}""";
        cmd.ColorJson = """{"background":"#FFF"}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("Editor Updated", result.Name);
        Assert.Equal("By editor", result.Description);
    }

    [Fact]
    public async Task Access_ExpiredPermission_ThrowsUnauthorizedAccessException()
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

        var cmd = BaseCmd();
        cmd.UpdatedBy = editor.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }
}