using Microsoft.EntityFrameworkCore;
using MSListF.Commands.SharingLink.DeleteSharingLink;
using MSListF.Entities;
using MSListF.Handler.SharingLinks;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class DeleteSharingLinkHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private DeleteSharingLinkHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;

    public DeleteSharingLinkHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new DeleteSharingLinkHandler(_db);

        _owner = await _seed.CreateUserAsync("ListOwner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _db.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        // Dọn dẹp dữ liệu sau mỗi test
        await _db.SharingLinks.ExecuteDeleteAsync(); // Đảm bảo DbSet tên là SharingLinks
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private DeleteSharingLinkCommand Cmd(int linkId, int deletedBy) => new()
    {
        LinkId = linkId,
        DeletedBy = deletedBy
    };

    private async Task<SharingLink> AddSharingLinkAsync(int listId, int createdBy)
    {
        var link = new SharingLink
        {
            ListId = listId,
            LinkToken = Guid.NewGuid().ToString("N"),
            Audience = "Anyone",
            PermissionLevel = "CanView",
            RequireSignIn = false,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow
        };
        _db.SharingLinks.Add(link);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        return link;
    }

    // ═════════════════════════════════════════════════════════════════════════
    // HAPPY PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ByLinkCreator_Succeeds()
    {
        // Arrange
        var creator = await _seed.CreateUserAsync("LinkCreator");
        var link = await AddSharingLinkAsync(_list.Id, creator.Id);

        // Act
        var result = await _handler.HandleAsync(Cmd(link.Id, creator.Id));

        // Assert
        Assert.Equal(link.Id, result.LinkId);
        Assert.Equal(_list.Id, result.ListId);

        var deleted = await _db.SharingLinks.AsNoTracking()
            .FirstOrDefaultAsync(sl => sl.Id == link.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByListOwner_Succeeds()
    {
        // Arrange
        var creator = await _seed.CreateUserAsync("AnotherCreator");
        var link = await AddSharingLinkAsync(_list.Id, creator.Id); // Link do người khác tạo

        // Act - Nhưng List Owner là người xóa
        var result = await _handler.HandleAsync(Cmd(link.Id, _owner.Id));

        // Assert
        Assert.Equal(link.Id, result.LinkId);

        var deleted = await _db.SharingLinks.AsNoTracking()
            .FirstOrDefaultAsync(sl => sl.Id == link.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByUserWithCanEditListPermission_Succeeds()
    {
        // Arrange
        var link = await AddSharingLinkAsync(_list.Id, _owner.Id);
        var editor = await _seed.CreateUserAsync("EditorUser");

        // Cấp quyền CanEditList
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        // Act
        var result = await _handler.HandleAsync(Cmd(link.Id, editor.Id));

        // Assert
        Assert.Equal(link.Id, result.LinkId);

        var deleted = await _db.SharingLinks.AsNoTracking()
            .FirstOrDefaultAsync(sl => sl.Id == link.Id);
        Assert.Null(deleted);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // FAILURE PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_LinkNotFound_ThrowsInvalidOperationException()
    {
        // Arrange
        int nonExistentLinkId = 99999;

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.HandleAsync(Cmd(nonExistentLinkId, _owner.Id)));

        Assert.Equal($"Sharing Link {nonExistentLinkId} not found.", ex.Message);
    }

    [Fact]
    public async Task Delete_ByUnauthorizedUser_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var link = await AddSharingLinkAsync(_list.Id, _owner.Id);
        var randomUser = await _seed.CreateUserAsync("RandomUser");

        // Act & Assert
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _handler.HandleAsync(Cmd(link.Id, randomUser.Id)));

        Assert.Contains("does not have permission", ex.Message);

        // Kiểm tra link vẫn còn trong DB
        var notDeleted = await _db.SharingLinks.AsNoTracking()
            .FirstOrDefaultAsync(sl => sl.Id == link.Id);
        Assert.NotNull(notDeleted);
    }

    [Fact]
    public async Task Delete_ByExpiredPermissionUser_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var link = await AddSharingLinkAsync(_list.Id, _owner.Id);
        var expiredUser = await _seed.CreateUserAsync("ExpiredUser");

        // Quyền đã hết hạn
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = expiredUser.Id,
            PermissionLevel = "CanEditList",
            ExpiresAt = DateTime.UtcNow.AddDays(-1),
            GrantedAt = DateTime.UtcNow.AddDays(-10)
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _handler.HandleAsync(Cmd(link.Id, expiredUser.Id)));
    }

    [Fact]
    public async Task Delete_ByViewOnlyUser_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var link = await AddSharingLinkAsync(_list.Id, _owner.Id);
        var viewerUser = await _seed.CreateUserAsync("ViewerUser");

        // User chỉ có quyền View
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = viewerUser.Id,
            PermissionLevel = "CanViewList",
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _handler.HandleAsync(Cmd(link.Id, viewerUser.Id)));
    }
}