using Microsoft.EntityFrameworkCore;
using MSListF.Commands.View.UpdateView;
using MSListF.Entities;
using MSListF.Handler.Views;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpdateViewHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpdateViewHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private ViewEntity _view = default!;

    public UpdateViewHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpdateViewHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _view = await _seed.AddViewAsync(_list.Id, _owner.Id, "Original View");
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

    private UpdateViewCommand BaseCmd() => new()
    {
        ViewId = _view.Id,
        UpdatedBy = _owner.Id,
        Name = "Updated View"
    };

    private async Task MarkAsDefaultAsync(int viewId)
    {
        await _db.Views
            .Where(v => v.Id == viewId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsDefault, true));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // FIELDS (giữ nguyên từ test cũ)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_Name_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.Name = "  New View Name  ";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("New View Name", result.Name);
        var view = await _db.Views.FindAsync(_view.Id);
        Assert.Equal("New View Name", view!.Name);
    }

    [Fact]
    public async Task Update_ConfigJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ConfigJson = """{"columns":["Title","Status"],"sortBy":"Title"}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.ConfigJson, result.ConfigJson);
        var view = await _db.Views.FindAsync(_view.Id);
        Assert.Equal(cmd.ConfigJson, view!.ConfigJson);
    }

    [Fact]
    public async Task Update_ConfigJson_ToNull_Allowed()
    {
        _view.ConfigJson = """{"columns":["Title"]}""";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.ConfigJson = null;

        await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(_view.Id);
        Assert.Null(view!.ConfigJson);
    }

    [Fact]
    public async Task Update_ViewFormattingJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ViewFormattingJson = """{"rowFormatter":{"elmType":"div","style":{"background":"#f0f0f0"}}}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.ViewFormattingJson, result.ViewFormattingJson);
        var view = await _db.Views.FindAsync(_view.Id);
        Assert.Equal(cmd.ViewFormattingJson, view!.ViewFormattingJson);
    }

    [Fact]
    public async Task Update_ViewFormattingJson_ToNull_Allowed()
    {
        _view.ViewFormattingJson = """{"rowFormatter":{}}""";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.ViewFormattingJson = null;

        await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(_view.Id);
        Assert.Null(view!.ViewFormattingJson);
    }

    [Fact]
    public async Task Update_AllFields_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.Name = "Full Update View";
        cmd.ConfigJson = """{"columns":["Title","Due Date"]}""";
        cmd.ViewFormattingJson = """{"rowFormatter":{"elmType":"div"}}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("Full Update View", result.Name);
        Assert.Equal(cmd.ConfigJson, result.ConfigJson);
        Assert.Equal(cmd.ViewFormattingJson, result.ViewFormattingJson);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // IS PUBLIC — readonly, không được thay đổi
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_IsPublic_NotChanged_WhenViewIsPublic()
    {
        var publicView = await _seed.AddViewAsync(_list.Id, _owner.Id, "Public View");
        publicView.IsPublic = true;
        await _db.SaveChangesAsync();

        var cmd = new UpdateViewCommand
        {
            ViewId = publicView.Id,
            UpdatedBy = _owner.Id,
            Name = "Renamed Public View"
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsPublic);
        var view = await _db.Views.FindAsync(publicView.Id);
        Assert.True(view!.IsPublic);
    }

    [Fact]
    public async Task Update_IsPublic_NotChanged_WhenViewIsPrivate()
    {
        Assert.False(_view.IsPublic);

        await _handler.HandleAsync(BaseCmd());

        var view = await _db.Views.FindAsync(_view.Id);
        Assert.False(view!.IsPublic);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // IS DEFAULT — set default
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SetDefault_ByListOwner_Succeeds()
    {
        var cmd = BaseCmd();
        cmd.IsDefault = true;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsDefault);
        var view = await _db.Views.FindAsync(_view.Id);
        Assert.True(view!.IsDefault);
    }

    [Fact]
    public async Task SetDefault_ByCanEditList_Succeeds()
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
        cmd.IsDefault = true;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsDefault);
    }

    [Fact]
    public async Task SetDefault_UnsetsPreviousDefault()
    {
        // viewA là default cũ
        var viewA = await _seed.AddViewAsync(_list.Id, _owner.Id, "View A");
        await MarkAsDefaultAsync(viewA.Id);

        // Set _view thành default mới
        var cmd = BaseCmd();
        cmd.IsDefault = true;

        await _handler.HandleAsync(cmd);

        // _view giờ là default
        var newDefault = await _db.Views.FindAsync(_view.Id);
        Assert.True(newDefault!.IsDefault);

        // viewA không còn là default
        var oldDefault = await _db.Views.FindAsync(viewA.Id);
        Assert.False(oldDefault!.IsDefault);
    }

    [Fact]
    public async Task SetDefault_WhenNoCurrentDefault_Succeeds()
    {
        // Không có view default nào trước đó → vẫn set được bình thường
        var cmd = BaseCmd();
        cmd.IsDefault = true;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsDefault);
    }

    [Fact]
    public async Task SetDefault_ViewAlreadyDefault_RemainsDefault()
    {
        // view đã là default rồi, set lại true → không có gì thay đổi
        await MarkAsDefaultAsync(_view.Id);

        var cmd = BaseCmd();
        cmd.IsDefault = true;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsDefault);
        var view = await _db.Views.FindAsync(_view.Id);
        Assert.True(view!.IsDefault);
    }

    [Fact]
    public async Task SetDefault_OnlyOneViewIsDefault_AfterMultipleSets()
    {
        var viewA = await _seed.AddViewAsync(_list.Id, _owner.Id, "View A");
        var viewB = await _seed.AddViewAsync(_list.Id, _owner.Id, "View B");
        var viewC = await _seed.AddViewAsync(_list.Id, _owner.Id, "View C");

        // Set A → default
        await _handler.HandleAsync(new UpdateViewCommand
        {
            ViewId = viewA.Id,
            UpdatedBy = _owner.Id,
            Name = "View A",
            IsDefault = true
        });

        // Set B → default (A phải về false)
        await _handler.HandleAsync(new UpdateViewCommand
        {
            ViewId = viewB.Id,
            UpdatedBy = _owner.Id,
            Name = "View B",
            IsDefault = true
        });

        var views = await _db.Views
            .Where(v => v.ListId == _list.Id)
            .ToListAsync();

        var defaults = views.Where(v => v.IsDefault).ToList();
        Assert.Single(defaults);
        Assert.Equal(viewB.Id, defaults[0].Id);
    }

    [Fact]
    public async Task SetDefault_Null_IsDefaultNotChanged()
    {
        // IsDefault ban đầu = false, cmd.IsDefault = null → vẫn false
        var cmd = BaseCmd();
        cmd.IsDefault = null;

        await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(_view.Id);
        Assert.False(view!.IsDefault);
    }

    [Fact]
    public async Task SetDefault_False_IsDefaultNotChanged()
    {
        // IsDefault = false không làm thay đổi gì (không unset existing default)
        await MarkAsDefaultAsync(_view.Id);

        var cmd = BaseCmd();
        cmd.IsDefault = false;

        await _handler.HandleAsync(cmd);

        // Vẫn là default (false trong command không có tác dụng unset)
        var view = await _db.Views.AsNoTracking().FirstOrDefaultAsync(v => v.Id == _view.Id);
        Assert.True(view!.IsDefault);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // IS DEFAULT — quyền set default
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SetDefault_ByViewOwner_WhoIsNotListOwner_ThrowsUnauthorizedAccessException()
    {
        // viewOwner chỉ là owner của view, không phải owner list, không có CanEditList
        var viewOwner = await _seed.CreateUserAsync("ViewOwner");
        var ownView = await _seed.AddViewAsync(_list.Id, viewOwner.Id, "My View");

        var cmd = new UpdateViewCommand
        {
            ViewId = ownView.Id,
            UpdatedBy = viewOwner.Id,
            Name = "My View",
            IsDefault = true
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(cmd));

        Assert.Contains(viewOwner.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanEditItems")]
    [InlineData("CanView")]
    public async Task SetDefault_InsufficientPermission_ThrowsUnauthorizedAccessException(string level)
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

        // Tạo view của chính user đó để vượt qua validate update
        var userView = await _seed.AddViewAsync(_list.Id, user.Id, "User View");

        var cmd = new UpdateViewCommand
        {
            ViewId = userView.Id,
            UpdatedBy = user.Id,
            Name = "User View",
            IsDefault = true
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task SetDefault_ExpiredCanEditList_ThrowsUnauthorizedAccessException()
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
        cmd.IsDefault = true;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task SetDefault_PreviousDefaultUnchanged_WhenSetDefaultFails()
    {
        // viewA là default. User không có quyền set default → viewA vẫn là default
        var viewA = await _seed.AddViewAsync(_list.Id, _owner.Id, "View A");
        await MarkAsDefaultAsync(viewA.Id);

        var viewOwner = await _seed.CreateUserAsync("ViewOwner");
        var ownView = await _seed.AddViewAsync(_list.Id, viewOwner.Id, "Own View");

        var cmd = new UpdateViewCommand
        {
            ViewId = ownView.Id,
            UpdatedBy = viewOwner.Id,
            Name = "Own View",
            IsDefault = true
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _handler.HandleAsync(cmd));

        // viewA vẫn là default, không bị unset
        var stillDefault = await _db.Views.AsNoTracking().FirstOrDefaultAsync(v => v.Id == viewA.Id);
        Assert.True(stillDefault!.IsDefault);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS (giữ nguyên từ test cũ)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ViewNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd();
        cmd.ViewId = 99999;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_ListIsDeleted_ThrowsInvalidOperationException()
    {
        _list.IsDeleted = true;
        await _db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(BaseCmd()));
        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_OwnerOfView_CanUpdate()
    {
        var result = await _handler.HandleAsync(BaseCmd());
        Assert.True(result.ViewId > 0);
    }

    [Fact]
    public async Task Access_OwnerOfList_CanUpdateAnyViewInList()
    {
        var otherUser = await _seed.CreateUserAsync("OtherUser");
        var otherView = await _seed.AddViewAsync(_list.Id, otherUser.Id, "Other's View");

        var cmd = new UpdateViewCommand
        {
            ViewId = otherView.Id,
            UpdatedBy = _owner.Id,
            Name = "Owner Renamed"
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.Equal("Owner Renamed", result.Name);
    }

    [Fact]
    public async Task Access_OwnerOfView_CanUpdateOwnView_EvenIfNotListOwner()
    {
        var viewOwner = await _seed.CreateUserAsync("ViewOwner");
        var ownView = await _seed.AddViewAsync(_list.Id, viewOwner.Id, "My View");

        var cmd = new UpdateViewCommand
        {
            ViewId = ownView.Id,
            UpdatedBy = viewOwner.Id,
            Name = "My Updated View"
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.Equal("My Updated View", result.Name);
    }

    [Fact]
    public async Task Access_CanEditList_CanUpdateView()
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
        cmd.Name = "Editor Renamed";

        var result = await _handler.HandleAsync(cmd);
        Assert.Equal("Editor Renamed", result.Name);
    }

    [Fact]
    public async Task Access_CanEditList_CanUpdateAnyViewInList()
    {
        var editor = await _seed.CreateUserAsync("Editor2");
        var viewOwner = await _seed.CreateUserAsync("ViewOwner2");
        var someView = await _seed.AddViewAsync(_list.Id, viewOwner.Id, "SomeView");

        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = new UpdateViewCommand
        {
            ViewId = someView.Id,
            UpdatedBy = editor.Id,
            Name = "Editor Touched"
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.Equal("Editor Touched", result.Name);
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
    public async Task Access_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        var cmd = BaseCmd();
        cmd.UpdatedBy = stranger.Id;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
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

    // ═════════════════════════════════════════════════════════════════════════
    // MULTIPLE VIEWS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_OnlyTargetView_OtherViewsUnchanged()
    {
        var other = await _seed.AddViewAsync(_list.Id, _owner.Id, "Other View");

        var cmd = BaseCmd();
        cmd.Name = "Changed";
        await _handler.HandleAsync(cmd);

        var otherAfter = await _db.Views.FindAsync(other.Id);
        Assert.Equal("Other View", otherAfter!.Name);
    }
}