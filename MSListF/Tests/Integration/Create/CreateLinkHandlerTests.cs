using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Sharing.CreateLink;
using MSListF.Entities;
using MSListF.Handler.Sharings;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class CreateLinkHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private CreateLinkHandler _handler = default!;

    public CreateLinkHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new CreateLinkHandler(_db);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.SharingLinks.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ANYONE
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Anyone_CreatesLinkWithNoPermissions()
    {
        var owner = await _seed.CreateUserAsync("Owner");
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView,
            RequireSignIn = false
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.SharingLinkId > 0);
        Assert.False(string.IsNullOrWhiteSpace(result.LinkToken));
        Assert.Contains(result.LinkToken, result.ShareUrl);
        Assert.Empty(result.PermissionsGranted);

        var link = await _db.SharingLinks.FindAsync(result.SharingLinkId);
        Assert.NotNull(link);
        Assert.Equal("Anyone", link.Audience);
        Assert.Equal("CanView", link.PermissionLevel);
        Assert.False(link.RequireSignIn);
        Assert.Null(link.PasswordHash);
        Assert.Null(link.ExpiresAt);
        Assert.Equal(owner.Id, link.CreatedBy);
    }

    [Fact]
    public async Task Anyone_WithRequireSignIn_PersistsFlag()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanEditItems,
            RequireSignIn = true
        };

        var result = await _handler.HandleAsync(cmd);

        var link = await _db.SharingLinks.FindAsync(result.SharingLinkId);
        Assert.NotNull(link);
        Assert.True(link.RequireSignIn);
    }

    [Fact]
    public async Task Anyone_WithPassword_StoresHashNotPlainText()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView,
            PlainTextPassword = "secret123"
        };

        var result = await _handler.HandleAsync(cmd);

        var link = await _db.SharingLinks.FindAsync(result.SharingLinkId);
        Assert.NotNull(link!.PasswordHash);
        Assert.NotEqual("secret123", link.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("secret123", link.PasswordHash));
    }

    [Fact]
    public async Task Anyone_WithExpiration_PersistsExpiresAt()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);
        var expiresAt = DateTime.UtcNow.AddDays(7);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView,
            ExpiresAt = expiresAt
        };

        var result = await _handler.HandleAsync(cmd);

        var link = await _db.SharingLinks.FindAsync(result.SharingLinkId);
        Assert.NotNull(link!.ExpiresAt);
        // xUnit so sánh DateTime với sai số 1 giây
        Assert.InRange(link.ExpiresAt.Value, expiresAt.AddSeconds(-1), expiresAt.AddSeconds(1));
    }

    [Fact]
    public async Task Anyone_EachCall_GeneratesUniqueToken()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView
        };

        var r1 = await _handler.HandleAsync(cmd);
        var r2 = await _handler.HandleAsync(cmd);

        Assert.NotEqual(r1.LinkToken, r2.LinkToken);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // EXISTING ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExistingAccess_CreatesLinkWithNoPermissions()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.ExistingAccess,
            PermissionLevel = LinkPermissionLevel.CanView
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Empty(result.PermissionsGranted);

        var permCount = await _db.Permissions.CountAsync(p => p.ListId == list.Id);
        Assert.Equal(0, permCount);

        var link = await _db.SharingLinks.FindAsync(result.SharingLinkId);
        Assert.NotNull(link);
        Assert.Equal("ExistingAccess", link.Audience);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // SPECIFIC PEOPLE
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SpecificPeople_CreatesPermissionsForAllEmails()
    {
        var owner = await _seed.CreateUserAsync("Owner");
        var user1 = await _seed.CreateUserAsync("Alice");
        var user2 = await _seed.CreateUserAsync("Bob");
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.SpecificPeople,
            PermissionLevel = LinkPermissionLevel.CanEditItems,
            Emails = [user1.Email, user2.Email]
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(2, result.PermissionsGranted.Count);
        Assert.All(result.PermissionsGranted, r => Assert.True(r.IsNewPermission));

        var expectedEmails = new[] { user1.Email, user2.Email };
        var actualEmails = result.PermissionsGranted.Select(r => r.Email);
        Assert.Equivalent(expectedEmails, actualEmails);

        var perms = await _db.Permissions.Where(p => p.ListId == list.Id).ToListAsync();
        Assert.Equal(2, perms.Count);
        Assert.All(perms, p => Assert.Equal("CanEditItems", p.PermissionLevel));
        Assert.All(perms, p => Assert.Equal(owner.Id, p.GrantedBy));
    }

    [Fact]
    public async Task SpecificPeople_ExistingPermission_UpdatesLevel()
    {
        var owner = await _seed.CreateUserAsync("Owner");
        var user = await _seed.CreateUserAsync("Alice");
        var list = await _seed.CreateListAsync(owner.Id);

        _db.Permissions.Add(new Permission
        {
            ListId = list.Id,
            UserId = user.Id,
            PermissionLevel = "CanView",
            GrantedBy = owner.Id,
            GrantedAt = DateTime.UtcNow.AddDays(-5)
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.SpecificPeople,
            PermissionLevel = LinkPermissionLevel.CanEditList,
            Emails = [user.Email]
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Single(result.PermissionsGranted);
        Assert.False(result.PermissionsGranted.Single().IsNewPermission);

        var perms = await _db.Permissions.Where(p => p.ListId == list.Id).ToListAsync();
        Assert.Single(perms);
        Assert.Equal("CanEditList", perms.Single().PermissionLevel);
        Assert.InRange(perms.Single().GrantedAt, DateTime.UtcNow.AddSeconds(-5), DateTime.UtcNow.AddSeconds(5));
    }

    [Fact]
    public async Task SpecificPeople_EmailNotFound_ThrowsInvalidOperationException()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.SpecificPeople,
            PermissionLevel = LinkPermissionLevel.CanView,
            Emails = ["nonexistent@test.com"]
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("nonexistent@test.com", ex.Message);
    }

    [Fact]
    public async Task SpecificPeople_EmailNotFound_DoesNotPersistSharingLink()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.SpecificPeople,
            PermissionLevel = LinkPermissionLevel.CanView,
            Emails = ["ghost@test.com"]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));

        var linkCount = await _db.SharingLinks.CountAsync(l => l.ListId == list.Id);
        Assert.Equal(1, linkCount);
    }

    [Fact]
    public async Task SpecificPeople_DuplicateEmails_DeduplicatedCorrectly()
    {
        var owner = await _seed.CreateUserAsync();
        var user = await _seed.CreateUserAsync("Bob");
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.SpecificPeople,
            PermissionLevel = LinkPermissionLevel.CanView,
            Emails = [user.Email, user.Email.ToUpper(), $"  {user.Email}  "]
        };

        await _handler.HandleAsync(cmd);

        var perms = await _db.Permissions.Where(p => p.ListId == list.Id).ToListAsync();
        Assert.Single(perms);
    }

    [Fact]
    public async Task SpecificPeople_WithExpiration_PermissionInheritsExpiry()
    {
        var owner = await _seed.CreateUserAsync();
        var user = await _seed.CreateUserAsync("Carol");
        var list = await _seed.CreateListAsync(owner.Id);
        var expiresAt = DateTime.UtcNow.AddDays(30);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.SpecificPeople,
            PermissionLevel = LinkPermissionLevel.CanView,
            ExpiresAt = expiresAt,
            Emails = [user.Email]
        };

        await _handler.HandleAsync(cmd);

        var perm = await _db.Permissions.SingleAsync(p => p.ListId == list.Id);
        Assert.NotNull(perm.ExpiresAt);
        Assert.InRange(perm.ExpiresAt.Value, expiresAt.AddSeconds(-1), expiresAt.AddSeconds(1));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE — LIST & PERMISSION
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Validate_ListNotFound_ThrowsInvalidOperationException()
    {
        var owner = await _seed.CreateUserAsync();

        var cmd = new CreateLinkCommand
        {
            ListId = 99999,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Validate_DeletedList_ThrowsInvalidOperationException()
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);
        list.IsDeleted = true;
        await _db.SaveChangesAsync();

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task Validate_NonOwnerWithoutPermission_ThrowsUnauthorizedAccessException()
    {
        var owner = await _seed.CreateUserAsync("Owner");
        var other = await _seed.CreateUserAsync("Other");
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = other.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(other.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Validate_NonOwnerWithCanEditListPermission_Succeeds()
    {
        var owner = await _seed.CreateUserAsync("Owner");
        var editor = await _seed.CreateUserAsync("Editor");
        var list = await _seed.CreateListAsync(owner.Id);

        _db.Permissions.Add(new Permission
        {
            ListId = list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = editor.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.SharingLinkId > 0);
    }

    [Fact]
    public async Task Validate_NonOwnerWithExpiredPermission_ThrowsUnauthorizedAccessException()
    {
        var owner = await _seed.CreateUserAsync("Owner");
        var editor = await _seed.CreateUserAsync("Editor");
        var list = await _seed.CreateListAsync(owner.Id);

        _db.Permissions.Add(new Permission
        {
            ListId = list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = owner.Id,
            GrantedAt = DateTime.UtcNow.AddDays(-10),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = editor.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = LinkPermissionLevel.CanView
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ALL PERMISSION LEVELS
    // ═════════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(LinkPermissionLevel.CanView)]
    [InlineData(LinkPermissionLevel.CanEditItems)]
    [InlineData(LinkPermissionLevel.CanEditList)]
    public async Task AllPermissionLevels_PersistedCorrectly(LinkPermissionLevel level)
    {
        var owner = await _seed.CreateUserAsync();
        var list = await _seed.CreateListAsync(owner.Id);

        var cmd = new CreateLinkCommand
        {
            ListId = list.Id,
            CreatedBy = owner.Id,
            Audience = LinkAudience.Anyone,
            PermissionLevel = level
        };

        var result = await _handler.HandleAsync(cmd);

        var link = await _db.SharingLinks.FindAsync(result.SharingLinkId);
        Assert.NotNull(link);
        Assert.Equal(level.ToString(), link.PermissionLevel);
    }
}