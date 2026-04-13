using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Permissions.UpsertPermission;
using MSListF.Entities;
using MSListF.Handler.Permissions;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpsertPermissionHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpsertPermissionHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private User _targetUser = default!;

    public UpsertPermissionHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpsertPermissionHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _targetUser = await _seed.CreateUserAsync("TargetUser");
    }

    public async Task DisposeAsync()
    {
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private UpsertPermissionCommand BaseCmd(string level = "CanView") => new()
    {
        ListId = _list.Id,
        GrantedBy = _owner.Id,
        TargetUserId = _targetUser.Id,
        PermissionLevel = level
    };

    // ═════════════════════════════════════════════════════════════════════════
    // GRANT (insert mới)
    // ═════════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("CanView")]
    [InlineData("CanEditItems")]
    [InlineData("CanEditList")]
    public async Task Grant_NewPermission_PersistedCorrectly(string level)
    {
        var result = await _handler.HandleAsync(BaseCmd(level));

        Assert.True(result.WasCreated);
        Assert.Equal(level, result.PermissionLevel);
        Assert.Equal(_targetUser.Id, result.TargetUserId);
        Assert.Equal(_list.Id, result.ListId);

        var perm = await _db.Permissions.FindAsync(result.PermissionId);
        Assert.NotNull(perm);
        Assert.Equal(level, perm!.PermissionLevel);
        Assert.Equal(_owner.Id, perm.GrantedBy);
    }

    [Fact]
    public async Task Grant_WithExpiresAt_PersistedCorrectly()
    {
        var future = DateTime.UtcNow.AddDays(30);
        var cmd = BaseCmd();
        cmd.ExpiresAt = future;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.WasCreated);
        Assert.Equal(future, result.ExpiresAt);

        var perm = await _db.Permissions.FindAsync(result.PermissionId);
        Assert.Equal(future, perm!.ExpiresAt);
    }

    [Fact]
    public async Task Grant_WithoutExpiresAt_ExpiresAtIsNull()
    {
        var result = await _handler.HandleAsync(BaseCmd());

        Assert.Null(result.ExpiresAt);
    }

    [Fact]
    public async Task Grant_GrantedAt_IsSetToNow()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);

        var result = await _handler.HandleAsync(BaseCmd());

        var perm = await _db.Permissions.FindAsync(result.PermissionId);
        Assert.True(perm!.GrantedAt > before);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // UPDATE (đã có permission)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_ExistingPermission_LevelChanged()
    {
        await _handler.HandleAsync(BaseCmd("CanView"));

        var result = await _handler.HandleAsync(BaseCmd("CanEditList"));

        Assert.False(result.WasCreated);
        Assert.Equal("CanEditList", result.PermissionLevel);

        var perms = await _db.Permissions
            .Where(p => p.ListId == _list.Id && p.UserId == _targetUser.Id)
            .ToListAsync();

        // Phải chỉ có 1 row, không tạo thêm
        Assert.Single(perms);
        Assert.Equal("CanEditList", perms[0].PermissionLevel);
    }

    [Fact]
    public async Task Update_ExistingPermission_ExpiresAtChanged()
    {
        await _handler.HandleAsync(BaseCmd());

        var future = DateTime.UtcNow.AddDays(7);
        var cmd = BaseCmd();
        cmd.ExpiresAt = future;

        var result = await _handler.HandleAsync(cmd);

        Assert.False(result.WasCreated);
        Assert.Equal(future, result.ExpiresAt);
    }

    [Fact]
    public async Task Update_ExistingPermission_ExpiresAt_ToNull()
    {
        var cmd = BaseCmd();
        cmd.ExpiresAt = DateTime.UtcNow.AddDays(7);
        await _handler.HandleAsync(cmd);

        // Update lại, xóa expiry
        var result = await _handler.HandleAsync(BaseCmd());

        Assert.Null(result.ExpiresAt);
        var perm = await _db.Permissions.FindAsync(result.PermissionId);
        Assert.Null(perm!.ExpiresAt);
    }

    [Fact]
    public async Task Update_ExistingPermission_GrantedAt_Refreshed()
    {
        await _handler.HandleAsync(BaseCmd("CanView"));

        await Task.Delay(10); // đảm bảo GrantedAt khác nhau
        var before = DateTime.UtcNow;

        await _handler.HandleAsync(BaseCmd("CanEditItems"));

        var perm = await _db.Permissions
            .FirstAsync(p => p.ListId == _list.Id && p.UserId == _targetUser.Id);
        Assert.True(perm.GrantedAt >= before);
    }

    [Fact]
    public async Task Update_ExistingExpiredPermission_ResetsCorrectly()
    {
        // Seed expired permission
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = _targetUser.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow.AddDays(-10),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await _db.SaveChangesAsync();

        // Upsert mới — update lại permission đã expired
        var result = await _handler.HandleAsync(BaseCmd("CanEditItems"));

        Assert.False(result.WasCreated);
        Assert.Equal("CanEditItems", result.PermissionLevel);
        Assert.Null(result.ExpiresAt);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // MULTIPLE USERS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Grant_MultipleUsers_EachGetOwnPermission()
    {
        var userA = await _seed.CreateUserAsync("UserA");
        var userB = await _seed.CreateUserAsync("UserB");

        var cmdA = BaseCmd("CanView");
        cmdA.TargetUserId = userA.Id;
        await _handler.HandleAsync(cmdA);

        var cmdB = BaseCmd("CanEditItems");
        cmdB.TargetUserId = userB.Id;
        await _handler.HandleAsync(cmdB);

        var permA = await _db.Permissions.FirstAsync(p => p.UserId == userA.Id && p.ListId == _list.Id);
        var permB = await _db.Permissions.FirstAsync(p => p.UserId == userB.Id && p.ListId == _list.Id);

        Assert.Equal("CanView", permA.PermissionLevel);
        Assert.Equal("CanEditItems", permB.PermissionLevel);
    }

    [Fact]
    public async Task Update_OnlyTargetUser_OtherUsersUnchanged()
    {
        var otherUser = await _seed.CreateUserAsync("OtherUser");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = otherUser.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _handler.HandleAsync(BaseCmd("CanEditList"));

        var otherPerm = await _db.Permissions
            .FirstAsync(p => p.UserId == otherUser.Id && p.ListId == _list.Id);
        Assert.Equal("CanView", otherPerm.PermissionLevel);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE COMMAND
    // ═════════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("FullControl")]
    [InlineData("Admin")]
    [InlineData("")]
    [InlineData("caneditlist")]
    public async Task InvalidPermissionLevel_ThrowsArgumentException(string level)
    {
        var cmd = BaseCmd(level);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("PermissionLevel", ex.Message);
    }

    [Fact]
    public async Task ExpiresAt_InPast_ThrowsArgumentException()
    {
        var cmd = BaseCmd();
        cmd.ExpiresAt = DateTime.UtcNow.AddDays(-1);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("ExpiresAt", ex.Message);
    }

    [Fact]
    public async Task TargetUser_IsOwner_ThrowsArgumentException()
    {
        var cmd = BaseCmd();
        cmd.TargetUserId = _owner.Id;

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("Owner", ex.Message);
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
    public async Task Access_ListIsDeleted_ThrowsInvalidOperationException()
    {
        _list.IsDeleted = true;
        await _db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(BaseCmd()));
        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_NonOwner_ThrowsUnauthorizedAccessException()
    {
        var nonOwner = await _seed.CreateUserAsync("NonOwner");

        // Dù có CanEditList cũng không được grant permission
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = nonOwner.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.GrantedBy = nonOwner.Id;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(nonOwner.Id.ToString(), ex.Message);
    }
}