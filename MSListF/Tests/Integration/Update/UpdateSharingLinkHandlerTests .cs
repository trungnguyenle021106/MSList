using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Sharing.UpdateLink;
using MSListF.Entities;
using MSListF.Handler.SharingLinks;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpdateSharingLinkHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpdateSharingLinkHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private SharingLink _link = default!;

    public UpdateSharingLinkHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpdateSharingLinkHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _link = await SeedLinkAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.SharingLinks.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<SharingLink> SeedLinkAsync(
        string? passwordHash = null,
        DateTime? expiresAt = null)
    {
        var link = new SharingLink
        {
            ListId = _list.Id,
            LinkToken = Guid.NewGuid().ToString("N"),
            Audience = "Anyone",
            PermissionLevel = "CanView",
            RequireSignIn = false,
            PasswordHash = passwordHash,
            ExpiresAt = expiresAt,
            CreatedBy = _owner.Id,
            CreatedAt = DateTime.UtcNow
        };
        _db.SharingLinks.Add(link);
        await _db.SaveChangesAsync();
        return link;
    }

    private UpdateSharingLinkCommand BaseCmd() => new()
    {
        LinkId = _link.Id,
        UpdatedBy = _owner.Id
    };

    // ═════════════════════════════════════════════════════════════════════════
    // FIELDS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_PasswordHash_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.PasswordHash = "hashed_secret_123";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("hashed_secret_123", result.PasswordHash);
        var link = await _db.SharingLinks.FindAsync(_link.Id);
        Assert.Equal("hashed_secret_123", link!.PasswordHash);
    }

    [Fact]
    public async Task Update_PasswordHash_ToNull_RemovesPassword()
    {
        _link.PasswordHash = "old_hash";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.PasswordHash = null;

        var result = await _handler.HandleAsync(cmd);

        Assert.Null(result.PasswordHash);
        var link = await _db.SharingLinks.FindAsync(_link.Id);
        Assert.Null(link!.PasswordHash);
    }

    [Fact]
    public async Task Update_ExpiresAt_PersistedCorrectly()
    {
        var future = DateTime.UtcNow.AddDays(30);
        var cmd = BaseCmd();
        cmd.ExpiresAt = future;

        var result = await _handler.HandleAsync(cmd);

        Assert.NotNull(result.ExpiresAt);
        var link = await _db.SharingLinks.FindAsync(_link.Id);
        Assert.Equal(future, link!.ExpiresAt);
    }

    [Fact]
    public async Task Update_ExpiresAt_ToNull_RemovesExpiry()
    {
        _link.ExpiresAt = DateTime.UtcNow.AddDays(7);
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.ExpiresAt = null;

        var result = await _handler.HandleAsync(cmd);

        Assert.Null(result.ExpiresAt);
        var link = await _db.SharingLinks.FindAsync(_link.Id);
        Assert.Null(link!.ExpiresAt);
    }

    [Fact]
    public async Task Update_BothFields_PersistedCorrectly()
    {
        var future = DateTime.UtcNow.AddDays(14);
        var cmd = BaseCmd();
        cmd.PasswordHash = "new_hash";
        cmd.ExpiresAt = future;

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("new_hash", result.PasswordHash);
        Assert.Equal(future, result.ExpiresAt);
    }

    [Fact]
    public async Task Update_LinkToken_NotChanged()
    {
        var originalToken = _link.LinkToken;
        var cmd = BaseCmd();
        cmd.PasswordHash = "hash";

        await _handler.HandleAsync(cmd);

        var link = await _db.SharingLinks.FindAsync(_link.Id);
        Assert.Equal(originalToken, link!.LinkToken);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // EXPIRES AT VALIDATION
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_ExpiresAt_InPast_ThrowsArgumentException()
    {
        var cmd = BaseCmd();
        cmd.ExpiresAt = DateTime.UtcNow.AddDays(-1);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("ExpiresAt", ex.Message);
    }

    [Fact]
    public async Task Update_ExpiresAt_Now_ThrowsArgumentException()
    {
        var cmd = BaseCmd();
        cmd.ExpiresAt = DateTime.UtcNow.AddSeconds(-1);

        await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_LinkNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd();
        cmd.LinkId = 99999;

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
    public async Task Access_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        var cmd = BaseCmd();
        cmd.UpdatedBy = stranger.Id;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_CanView_ThrowsUnauthorizedAccessException()
    {
        var viewer = await _seed.CreateUserAsync("Viewer");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = viewer.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.UpdatedBy = viewer.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    [Theory]
    [InlineData("CanEditItems")]
    [InlineData("CanEditList")]
    public async Task Access_SufficientPermission_Succeeds(string level)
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
        cmd.PasswordHash = "hash";

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.LinkId > 0);
    }

    [Fact]
    public async Task Access_ExpiredPermission_ThrowsUnauthorizedAccessException()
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

        var cmd = BaseCmd();
        cmd.UpdatedBy = editor.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // MULTIPLE LINKS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_OnlyTargetLink_OtherLinksUnchanged()
    {
        var otherLink = await SeedLinkAsync(passwordHash: "original_hash");

        var cmd = BaseCmd();
        cmd.PasswordHash = "changed_hash";
        await _handler.HandleAsync(cmd);

        var other = await _db.SharingLinks.FindAsync(otherLink.Id);
        Assert.Equal("original_hash", other!.PasswordHash);
    }
}