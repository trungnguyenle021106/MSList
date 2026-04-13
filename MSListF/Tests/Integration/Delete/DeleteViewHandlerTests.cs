using Microsoft.EntityFrameworkCore;
using MSListF.Commands.View.DeleteView;
using MSListF.Entities;
using MSListF.Handler.Views;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class DeleteViewHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private DeleteViewHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;

    public DeleteViewHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new DeleteViewHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
    }

    public async Task DisposeAsync()
    {
        await _db.Views.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    /// Tạo view thường (không phải default).
    private Task<ViewEntity> AddNormalViewAsync(int ownerId, string name = "My View")
        => _seed.AddViewAsync(_list.Id, ownerId, name);

    /// Tạo view được đánh dấu IsDefault = true.
    private async Task<ViewEntity> AddDefaultViewAsync(string name = "All Items")
    {
        var view = await _seed.AddViewAsync(_list.Id, _owner.Id, name);
        // Đánh dấu IsDefault trực tiếp
        await _db.Views
            .Where(v => v.Id == view.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsDefault, true));
        view.IsDefault = true;
        return view;
    }

    private DeleteViewCommand Cmd(int viewId, int deletedBy) => new()
    {
        ViewId = viewId,
        DeletedBy = deletedBy
    };

    // ═════════════════════════════════════════════════════════════════════════
    // HAPPY PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ByListOwner_Succeeds()
    {
        var view = await AddNormalViewAsync(_owner.Id);

        var result = await _handler.HandleAsync(Cmd(view.Id, _owner.Id));

        Assert.Equal(view.Id, result.ViewId);
        Assert.Equal(_list.Id, result.ListId);

        var deleted = await _db.Views.AsNoTracking().FirstOrDefaultAsync(v => v.Id == view.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByViewOwner_WhoOnlyHasCanView_Succeeds()
    {
        // stranger chỉ có CanView nhưng là owner của view → được xóa
        var stranger = await _seed.CreateUserAsync("Stranger");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = stranger.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var view = await AddNormalViewAsync(stranger.Id, "Stranger's View");

        var result = await _handler.HandleAsync(Cmd(view.Id, stranger.Id));

        Assert.Equal(view.Id, result.ViewId);
        var deleted = await _db.Views.AsNoTracking().FirstOrDefaultAsync(v => v.Id == view.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByUserWithCanEditList_Succeeds()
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

        // View do owner tạo, nhưng editor có CanEditList → được xóa
        var view = await AddNormalViewAsync(_owner.Id, "Owner's View");

        var result = await _handler.HandleAsync(Cmd(view.Id, editor.Id));

        Assert.Equal(view.Id, result.ViewId);
        var deleted = await _db.Views.AsNoTracking().FirstOrDefaultAsync(v => v.Id == view.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_Result_ContainsCorrectListId()
    {
        var view = await AddNormalViewAsync(_owner.Id);

        var result = await _handler.HandleAsync(Cmd(view.Id, _owner.Id));

        Assert.Equal(_list.Id, result.ListId);
    }

    [Fact]
    public async Task Delete_OnlyTargetView_OtherViewsRemain()
    {
        var viewA = await AddNormalViewAsync(_owner.Id, "View A");
        var viewB = await AddNormalViewAsync(_owner.Id, "View B");
        var viewC = await AddNormalViewAsync(_owner.Id, "View C");

        await _handler.HandleAsync(Cmd(viewB.Id, _owner.Id));

        var remaining = await _db.Views.Where(v => v.ListId == _list.Id).ToListAsync();
        Assert.Equal(2, remaining.Count);
        Assert.Contains(remaining, v => v.Id == viewA.Id);
        Assert.Contains(remaining, v => v.Id == viewC.Id);
        Assert.DoesNotContain(remaining, v => v.Id == viewB.Id);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // DEFAULT VIEW PROTECTION
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_DefaultView_ThrowsInvalidOperationException()
    {
        var defaultView = await AddDefaultViewAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(defaultView.Id, _owner.Id)));

        Assert.Contains(defaultView.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Delete_DefaultView_ViewStillExists()
    {
        var defaultView = await AddDefaultViewAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(defaultView.Id, _owner.Id)));

        var still = await _db.Views.FindAsync(defaultView.Id);
        Assert.NotNull(still);
        Assert.True(still.IsDefault);
    }

    [Fact]
    public async Task Delete_NonDefaultView_WhenDefaultExists_Succeeds()
    {
        var defaultView = await AddDefaultViewAsync("All Items");
        var normalView = await AddNormalViewAsync(_owner.Id, "Custom View");

        // Xóa view bình thường → ok
        await _handler.HandleAsync(Cmd(normalView.Id, _owner.Id));

        // Default vẫn còn
        var still = await _db.Views.FindAsync(defaultView.Id);
        Assert.NotNull(still);
        Assert.True(still.IsDefault);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VIEW NOT FOUND
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ViewNotFound_ThrowsInvalidOperationException()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(Cmd(99999, _owner.Id)));

        Assert.Contains("99999", ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ACCESS CONTROL
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        // stranger không có permission nào, cũng không phải owner view
        var view = await AddNormalViewAsync(_owner.Id);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(view.Id, stranger.Id)));

        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanView")]
    [InlineData("CanEditItems")]
    public async Task Delete_InsufficientPermission_NotViewOwner_ThrowsUnauthorizedAccessException(string level)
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

        // View do owner tạo — user không phải owner view
        var view = await AddNormalViewAsync(_owner.Id, "Owner's View");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(view.Id, user.Id)));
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
            ExpiresAt = DateTime.UtcNow.AddDays(-1)   // đã hết hạn
        });
        await _db.SaveChangesAsync();

        var view = await AddNormalViewAsync(_owner.Id);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(Cmd(view.Id, editor.Id)));
    }

    [Fact]
    public async Task Delete_CanEditItemsUser_WhoOwnsView_Succeeds()
    {
        // Có CanEditItems (không đủ để xóa view người khác),
        // nhưng là owner của view → được xóa
        var user = await _seed.CreateUserAsync("ItemEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = user.Id,
            PermissionLevel = "CanEditItems",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var view = await AddNormalViewAsync(user.Id, "My Personal View");

        var result = await _handler.HandleAsync(Cmd(view.Id, user.Id));

        Assert.Equal(view.Id, result.ViewId);
        var deleted = await _db.Views.AsNoTracking().FirstOrDefaultAsync(v => v.Id == view.Id);
        Assert.Null(deleted);
    }
}