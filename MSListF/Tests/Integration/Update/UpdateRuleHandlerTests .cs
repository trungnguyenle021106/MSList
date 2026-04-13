using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Rule.UpdateRule;
using MSListF.Entities;
using MSListF.Handler.Rules;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpdateRuleHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpdateRuleHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private Column _column = default!;
    private RuleEntity _rule = default!;

    public UpdateRuleHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpdateRuleHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _column = await _seed.AddColumnAsync(_list.Id, "Status", "Choice", 0);
        _rule = await SeedRuleAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.Rules.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<RuleEntity> SeedRuleAsync(
        string name = "My Rule",
        bool isActive = true,
        string actionsJson = """[{"type":"sendEmail"}]""")
    {
        var rule = new RuleEntity
        {
            ListId = _list.Id,
            Name = name,
            IsActive = isActive,
            TriggerType = "ColumnChange",
            ActionsJson = actionsJson,
            CreatedAt = DateTime.UtcNow
        };
        _db.Rules.Add(rule);
        await _db.SaveChangesAsync();
        return rule;
    }

    private UpdateRuleCommand BaseCmd() => new()
    {
        RuleId = _rule.Id,
        UpdatedBy = _owner.Id,
        IsActive = true,
        ActionsJson = """[{"type":"sendEmail"}]"""
    };

    // ═════════════════════════════════════════════════════════════════════════
    // FIELDS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_IsActive_ToFalse_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.IsActive = false;

        var result = await _handler.HandleAsync(cmd);

        Assert.False(result.IsActive);
        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.False(rule!.IsActive);
    }

    [Fact]
    public async Task Update_IsActive_ToTrue_PersistedCorrectly()
    {
        // Seed rule inactive
        _rule.IsActive = false;
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.IsActive = true;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsActive);
        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.True(rule!.IsActive);
    }

    [Fact]
    public async Task Update_TriggerColumnId_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.TriggerColumnId = _column.Id;

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(_column.Id, result.TriggerColumnId);
        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.Equal(_column.Id, rule!.TriggerColumnId);
    }

    [Fact]
    public async Task Update_TriggerColumnId_ToNull_Allowed()
    {
        _rule.TriggerColumnId = _column.Id;
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.TriggerColumnId = null;

        var result = await _handler.HandleAsync(cmd);

        Assert.Null(result.TriggerColumnId);
        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.Null(rule!.TriggerColumnId);
    }

    [Fact]
    public async Task Update_TriggerDateJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.TriggerDateJson = """{"type":"before","days":3,"columnId":1}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.TriggerDateJson, result.TriggerDateJson);
        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.Equal(cmd.TriggerDateJson, rule!.TriggerDateJson);
    }

    [Fact]
    public async Task Update_TriggerDateJson_ToNull_Allowed()
    {
        _rule.TriggerDateJson = """{"type":"before","days":1}""";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.TriggerDateJson = null;

        await _handler.HandleAsync(cmd);

        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.Null(rule!.TriggerDateJson);
    }

    [Fact]
    public async Task Update_ConditionsJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ConditionsJson = """[{"column":"Status","operator":"eq","value":"Active"}]""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.ConditionsJson, result.ConditionsJson);
        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.Equal(cmd.ConditionsJson, rule!.ConditionsJson);
    }

    [Fact]
    public async Task Update_ConditionsJson_ToNull_Allowed()
    {
        _rule.ConditionsJson = """[{"column":"Status"}]""";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.ConditionsJson = null;

        await _handler.HandleAsync(cmd);

        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.Null(rule!.ConditionsJson);
    }

    [Fact]
    public async Task Update_ActionsJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ActionsJson = """[{"type":"sendEmail","to":"user@test.com"},{"type":"setField","column":"Status","value":"Done"}]""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.ActionsJson, result.ActionsJson);
        var rule = await _db.Rules.FindAsync(_rule.Id);
        Assert.Equal(cmd.ActionsJson, rule!.ActionsJson);
    }

    [Fact]
    public async Task Update_AllFields_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.IsActive = false;
        cmd.TriggerColumnId = _column.Id;
        cmd.TriggerDateJson = """{"type":"after","days":1}""";
        cmd.ConditionsJson = """[{"column":"Status","operator":"eq","value":"Pending"}]""";
        cmd.ActionsJson = """[{"type":"setField","column":"Status","value":"Done"}]""";

        var result = await _handler.HandleAsync(cmd);

        Assert.False(result.IsActive);
        Assert.Equal(_column.Id, result.TriggerColumnId);
        Assert.Equal(cmd.TriggerDateJson, result.TriggerDateJson);
        Assert.Equal(cmd.ConditionsJson, result.ConditionsJson);
        Assert.Equal(cmd.ActionsJson, result.ActionsJson);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // TRIGGER COLUMN VALIDATION
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task TriggerColumn_NotInSameList_ThrowsInvalidOperationException()
    {
        // Tạo list khác và column thuộc list đó
        var otherOwner = await _seed.CreateUserAsync("OtherOwner");
        var otherList = await _seed.CreateListAsync(otherOwner.Id, "Other List");
        var otherColumn = await _seed.AddColumnAsync(otherList.Id, "OtherCol", "Text", 0);

        var cmd = BaseCmd();
        cmd.TriggerColumnId = otherColumn.Id;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(otherColumn.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task TriggerColumn_InSameList_Succeeds()
    {
        var anotherCol = await _seed.AddColumnAsync(_list.Id, "Due Date", "DateTime", 1);

        var cmd = BaseCmd();
        cmd.TriggerColumnId = anotherCol.Id;

        var result = await _handler.HandleAsync(cmd);
        Assert.Equal(anotherCol.Id, result.TriggerColumnId);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_RuleNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd();
        cmd.RuleId = 99999;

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
    public async Task Access_CanEditList_Succeeds()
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

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.RuleId > 0);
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
    // MULTIPLE RULES
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_OnlyTargetRule_OtherRulesUnchanged()
    {
        var otherRule = await SeedRuleAsync("Other Rule", isActive: true,
            actionsJson: """[{"type":"sendEmail"}]""");

        var cmd = BaseCmd();
        cmd.IsActive = false;
        await _handler.HandleAsync(cmd);

        var other = await _db.Rules.FindAsync(otherRule.Id);
        Assert.True(other!.IsActive);
    }
}