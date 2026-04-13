using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Rule.CreateRule;
using MSListF.Entities;
using MSListF.Handler.Rules;
using MSListF.Tests.Infrastructure;
using System.Text.Json;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class CreateRuleHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private CreateRuleHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private Column _textColumn = default!;
    private Column _dateColumn = default!;

    public CreateRuleHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new CreateRuleHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _textColumn = await _seed.AddColumnAsync(_list.Id, "Status", "Text", 0);
        _dateColumn = await _seed.AddColumnAsync(_list.Id, "Due Date", "DateTime", 1);
    }

    public async Task DisposeAsync()
    {
        await _db.Rules.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    private static RuleActionDto EmailAction(string to = "notify@test.com", string? message = null) => new()
    {
        Type = "SendEmail",
        Recipients = [to],
        CustomMessage = message
    };

    // ITEM MODIFIED
    [Fact]
    public async Task ItemModified_ValidCommand_CreatesRuleAndPersistsJson()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Notify on status change",
            TriggerType = RuleTriggerType.ItemModified,
            TriggerColumnId = _textColumn.Id,
            Conditions = [new() { ColumnInternalName = "status", Operator = "Equals", Value = "Done" }],
            Actions = [EmailAction("team@test.com", "Status changed!")]
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.RuleId > 0);
        Assert.True(result.IsActive);
        Assert.Equal("Notify on status change", result.Name);

        var rule = await _db.Rules.FindAsync(result.RuleId);
        Assert.NotNull(rule);
        Assert.Equal("ItemModified", rule.TriggerType);
        Assert.Equal(_textColumn.Id, rule.TriggerColumnId);
        Assert.NotNull(rule.ConditionsJson);
        Assert.NotNull(rule.ActionsJson);

        var conditions = JsonSerializer.Deserialize<List<RuleConditionDto>>(rule.ConditionsJson!);
        Assert.Single(conditions!);
        Assert.Equal("Equals", conditions![0].Operator);
        Assert.Equal("Done", conditions[0].Value);

        var actions = JsonSerializer.Deserialize<List<RuleActionDto>>(rule.ActionsJson);
        Assert.NotNull(actions);
        Assert.Contains("team@test.com", actions![0].Recipients);
        Assert.Equal("Status changed!", actions[0].CustomMessage);
    }

    [Fact]
    public async Task ItemModified_NoConditions_ConditionsJsonIsNull()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Always notify on modify",
            TriggerType = RuleTriggerType.ItemModified,
            TriggerColumnId = _textColumn.Id,
            Actions = [EmailAction()]
        };

        var result = await _handler.HandleAsync(cmd);

        var rule = await _db.Rules.FindAsync(result.RuleId);
        Assert.NotNull(rule);
        Assert.Null(rule.ConditionsJson);
    }

    [Fact]
    public async Task ItemModified_MissingTriggerColumnId_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemModified,
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("TriggerColumnId", ex.Message);
    }

    [Fact]
    public async Task ItemModified_ColumnNotBelongToList_ThrowsInvalidOperationException()
    {
        var otherList = await _seed.CreateListAsync(_owner.Id, "Other List");
        var otherCol = await _seed.AddColumnAsync(otherList.Id, "Other Col", "Text", 0);

        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemModified,
            TriggerColumnId = otherCol.Id,
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(otherCol.Id.ToString(), ex.Message);
    }

    // ITEM CREATED
    [Fact]
    public async Task ItemCreated_ValidCommand_CreatesRule()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Notify on new item",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [EmailAction("manager@test.com")]
        };

        var result = await _handler.HandleAsync(cmd);

        var rule = await _db.Rules.FindAsync(result.RuleId);
        Assert.NotNull(rule);
        Assert.Equal("ItemCreated", rule.TriggerType);
        Assert.Null(rule.TriggerColumnId);
        Assert.Null(rule.TriggerDateJson);
    }

    [Fact]
    public async Task ItemCreated_WithTriggerColumnId_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemCreated,
            TriggerColumnId = _textColumn.Id,
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("ItemCreated", ex.Message);
    }

    // ITEM DELETED
    [Fact]
    public async Task ItemDeleted_ValidCommand_CreatesRule()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Notify on delete",
            TriggerType = RuleTriggerType.ItemDeleted,
            Actions = [EmailAction()]
        };

        var result = await _handler.HandleAsync(cmd);

        var rule = await _db.Rules.FindAsync(result.RuleId);
        Assert.NotNull(rule);
        Assert.Equal("ItemDeleted", rule.TriggerType);
        Assert.Null(rule.TriggerColumnId);
        Assert.Null(rule.ConditionsJson);
    }

    [Fact]
    public async Task ItemDeleted_WithTriggerColumnId_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemDeleted,
            TriggerColumnId = _textColumn.Id,
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("ItemDeleted", ex.Message);
    }

    // DATE APPROACHES
    [Fact]
    public async Task DateApproaches_ValidCommand_CreatesRuleWithTriggerDateJson()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Due date reminder",
            TriggerType = RuleTriggerType.DateApproaches,
            TriggerColumnId = _dateColumn.Id,
            TriggerDate = new() { DaysBefore = 3 },
            Actions = [EmailAction("remind@test.com", "Due soon!")]
        };

        var result = await _handler.HandleAsync(cmd);

        var rule = await _db.Rules.FindAsync(result.RuleId);
        Assert.NotNull(rule);
        Assert.Equal("DateApproaches", rule.TriggerType);
        Assert.Equal(_dateColumn.Id, rule.TriggerColumnId);
        Assert.NotNull(rule.TriggerDateJson);

        var triggerDate = JsonSerializer.Deserialize<RuleDateTriggerDto>(rule.TriggerDateJson!);
        Assert.Equal(3, triggerDate!.DaysBefore);
    }

    [Fact]
    public async Task DateApproaches_NonDateTimeColumn_ThrowsInvalidOperationException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.DateApproaches,
            TriggerColumnId = _textColumn.Id,
            TriggerDate = new() { DaysBefore = 1 },
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("DateTime", ex.Message);
    }

    [Fact]
    public async Task DateApproaches_MissingTriggerDate_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.DateApproaches,
            TriggerColumnId = _dateColumn.Id,
            TriggerDate = null,
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("TriggerDate", ex.Message);
    }

    [Fact]
    public async Task DateApproaches_NegativeDaysBefore_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.DateApproaches,
            TriggerColumnId = _dateColumn.Id,
            TriggerDate = new() { DaysBefore = -1 },
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("DaysBefore", ex.Message);
    }

    [Fact]
    public async Task DateApproaches_ZeroDaysBefore_IsValid()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Same day reminder",
            TriggerType = RuleTriggerType.DateApproaches,
            TriggerColumnId = _dateColumn.Id,
            TriggerDate = new() { DaysBefore = 0 },
            Actions = [EmailAction()]
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.RuleId > 0);
    }

    // VALIDATE ACTIONS
    [Fact]
    public async Task Actions_Empty_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = []
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("action", ex.Message);
    }

    [Fact]
    public async Task Actions_NoRecipients_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [new() { Type = "SendEmail", Recipients = [] }]
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("recipient", ex.Message);
    }

    [Fact]
    public async Task Actions_InvalidEmailRecipient_ThrowsArgumentException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [new() { Type = "SendEmail", Recipients = ["not-an-email"] }]
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("not-an-email", ex.Message);
    }

    [Fact]
    public async Task Actions_MultipleRecipients_PersistsAll()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Multi recipient rule",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [new() { Type = "SendEmail", Recipients = ["a@test.com", "b@test.com", "c@test.com"] }]
        };

        var result = await _handler.HandleAsync(cmd);

        var rule = await _db.Rules.FindAsync(result.RuleId);
        var actions = JsonSerializer.Deserialize<List<RuleActionDto>>(rule!.ActionsJson!);
        var actualRecipients = actions![0].Recipients;
        var expectedRecipients = new[] { "a@test.com", "b@test.com", "c@test.com" };

        // BeEquivalentTo thay thế bằng so sánh tập hợp (sắp xếp rồi so sánh)
        Assert.Equal(expectedRecipients.OrderBy(x => x), actualRecipients.OrderBy(x => x));
    }

    // VALIDATE ACCESS
    [Fact]
    public async Task Access_ListNotFound_ThrowsInvalidOperationException()
    {
        var cmd = new CreateRuleCommand
        {
            ListId = 99999,
            CreatedBy = _owner.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_NonOwnerWithoutPermission_ThrowsUnauthorizedAccessException()
    {
        var other = await _seed.CreateUserAsync("Other");

        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = other.Id,
            Name = "Bad rule",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [EmailAction()]
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(other.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_NonOwnerWithCanEditListPermission_Succeeds()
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

        var cmd = new CreateRuleCommand
        {
            ListId = _list.Id,
            CreatedBy = editor.Id,
            Name = "Editor rule",
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [EmailAction()]
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.RuleId > 0);
    }

    [Fact]
    public async Task Access_MultipleRulesOnSameList_AllPersisted()
    {
        // Tạo một hàm helper cục bộ để tránh lặp lại code khởi tạo base
        CreateRuleCommand CreateCommand(string name) => new()
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = name,
            TriggerType = RuleTriggerType.ItemCreated,
            Actions = [EmailAction()]
        };

        // Gọi handler với các instance riêng biệt
        var r1 = await _handler.HandleAsync(CreateCommand("Rule 1"));
        var r2 = await _handler.HandleAsync(CreateCommand("Rule 2"));
        var r3 = await _handler.HandleAsync(CreateCommand("Rule 3"));

        // Kiểm tra số lượng record trong DB
        var count = await _db.Rules.CountAsync(r => r.ListId == _list.Id);
        Assert.Equal(3, count);

        // Kiểm tra tính duy nhất của Id
        var ids = new[] { r1.RuleId, r2.RuleId, r3.RuleId };
        Assert.Equal(ids.Distinct().Count(), ids.Length);
    }
}