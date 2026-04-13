using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Rule.DeleteRule;
using MSListF.Entities;
using MSListF.Handler.Rules;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class DeleteRuleHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private DeleteRuleHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;

    public DeleteRuleHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new DeleteRuleHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _db.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        // Xóa data bảng Rules trước
        await _db.Rules.ExecuteDeleteAsync(); // Giả định DbSet trong MSListContext là Rules
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private DeleteRuleCommand Cmd(int ruleId, int deletedBy) => new()
    {
        RuleId = ruleId,
        DeletedBy = deletedBy
    };

    private async Task<RuleEntity> AddRuleAsync(int listId, string name = "Test Rule")
    {
        var rule = new RuleEntity
        {
            ListId = listId,
            Name = name,
            IsActive = true,
            TriggerType = "ItemCreated",
            ActionsJson = "[]",
            CreatedAt = DateTime.UtcNow
        };
        _db.Rules.Add(rule);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        return rule;
    }

    // ═════════════════════════════════════════════════════════════════════════
    // HAPPY PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ByListOwner_Succeeds()
    {
        // Arrange
        var rule = await AddRuleAsync(_list.Id);

        // Act
        var result = await _handler.HandleAsync(Cmd(rule.Id, _owner.Id));

        // Assert
        Assert.Equal(rule.Id, result.RuleId);
        Assert.Equal(_list.Id, result.ListId);

        var deleted = await _db.Rules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == rule.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_ByUserWithCanEditListPermission_Succeeds()
    {
        // Arrange
        var rule = await AddRuleAsync(_list.Id);
        var editor = await _seed.CreateUserAsync("Editor");

        // Cấp quyền CanEditList cho user này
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
        var result = await _handler.HandleAsync(Cmd(rule.Id, editor.Id));

        // Assert
        Assert.Equal(rule.Id, result.RuleId);

        var deleted = await _db.Rules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == rule.Id);
        Assert.Null(deleted);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // FAILURE PATH
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_ByUnauthorizedUser_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var rule = await AddRuleAsync(_list.Id);
        var randomUser = await _seed.CreateUserAsync("Random User");

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _handler.HandleAsync(Cmd(rule.Id, randomUser.Id)));

        // Kiểm tra rule vẫn còn trong DB
        var notDeleted = await _db.Rules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == rule.Id);
        Assert.NotNull(notDeleted);
    }

    [Fact]
    public async Task Delete_RuleNotFound_ThrowsInvalidOperationException()
    {
        // Arrange
        int nonExistentRuleId = 99999;

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.HandleAsync(Cmd(nonExistentRuleId, _owner.Id)));

        Assert.Equal($"Rule {nonExistentRuleId} not found.", ex.Message);
    }

    [Fact]
    public async Task Delete_ListIsDeleted_ThrowsInvalidOperationException()
    {
        // Arrange
        var rule = await AddRuleAsync(_list.Id);

        // Cố tình đánh dấu List đã bị xóa (soft delete)
        var listToUpdate = await _db.Lists.FindAsync(_list.Id);
        listToUpdate!.IsDeleted = true;
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.HandleAsync(Cmd(rule.Id, _owner.Id)));

        Assert.Equal($"List {_list.Id} not found.", ex.Message);
    }

    [Fact]
    public async Task Delete_ByExpiredPermissionUser_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var rule = await AddRuleAsync(_list.Id);
        var expiredUser = await _seed.CreateUserAsync("Expired User");

        // Cấp quyền CanEditList nhưng đã hết hạn từ ngày hôm qua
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
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _handler.HandleAsync(Cmd(rule.Id, expiredUser.Id)));

        Assert.Equal($"User {expiredUser.Id} does not have permission to delete rule on list {_list.Id}.", ex.Message);
    }

    [Fact]
    public async Task Delete_ByViewOnlyUser_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var rule = await AddRuleAsync(_list.Id);
        var viewerUser = await _seed.CreateUserAsync("Viewer User");

        // Cấp quyền nhưng chỉ là CanViewList (không có quyền Edit)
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
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _handler.HandleAsync(Cmd(rule.Id, viewerUser.Id)));

        Assert.Equal($"User {viewerUser.Id} does not have permission to delete rule on list {_list.Id}.", ex.Message);
    }
}