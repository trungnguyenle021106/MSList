using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Item.CreateItem;
using MSListF.Entities;
using MSListF.Handler.Items;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class CreateItemHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private CreateItemHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private Column _textCol = default!;
    private Column _numberCol = default!;
    private Column _dateCol = default!;
    private Column _boolCol = default!;

    public CreateItemHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new CreateItemHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _textCol = await _seed.AddColumnAsync(_list.Id, "Title", "Text", 0);
        _numberCol = await _seed.AddColumnAsync(_list.Id, "Amount", "Number", 1);
        _dateCol = await _seed.AddColumnAsync(_list.Id, "Due Date", "DateTime", 2);
        _boolCol = await _seed.AddColumnAsync(_list.Id, "Done", "Boolean", 3);
    }

    public async Task DisposeAsync()
    {
        await _db.ItemValues.ExecuteDeleteAsync();
        await _db.ListItems.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CREATE ITEM
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task CreateItem_WithNoValues_CreatesEmptyItem()
    {
        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Values = []
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.ItemId > 0);
        Assert.Empty(result.ValueIds);

        var item = await _db.ListItems.FindAsync(result.ItemId);
        Assert.NotNull(item);
        Assert.Equal(_list.Id, item.ListId);
        Assert.Equal(_owner.Id, item.CreatedBy);
        Assert.Equal(_owner.Id, item.ModifiedBy);
        Assert.False(item.IsDeleted);

        // Kiểm tra thời gian với độ lệch cho phép (5 giây)
        var now = DateTime.UtcNow;
        Assert.True(Math.Abs((item.CreatedAt - now).TotalSeconds) < 5);
    }

    [Fact]
    public async Task CreateItem_WithAllColumnTypes_PersistsAllValues()
    {
        var due = DateTime.UtcNow.AddDays(7);

        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Values =
            [
                new() { ColumnId = _textCol.Id,   TextValue     = "Buy milk", ValueType = "Text"     },
                new() { ColumnId = _numberCol.Id, NumberValue   = 99.5m,      ValueType = "Number"   },
                new() { ColumnId = _dateCol.Id,   DateTimeValue = due,        ValueType = "DateTime" },
                new() { ColumnId = _boolCol.Id,   BoolValue     = true,       ValueType = "Boolean"  }
            ]
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(4, result.ValueIds.Count);

        var values = await _db.ItemValues
            .Where(v => v.ItemId == result.ItemId)
            .ToListAsync();

        Assert.Equal(4, values.Count);

        // xUnit's Assert.Single can take a predicate
        Assert.Single(values, v => v.ColumnId == _textCol.Id && v.TextValue == "Buy milk");
        Assert.Single(values, v => v.ColumnId == _numberCol.Id && v.NumberValue == 99.5m);
        Assert.Single(values, v => v.ColumnId == _dateCol.Id && v.DateTimeValue.HasValue && v.DateTimeValue.Value.IsCloseTo(due, TimeSpan.FromSeconds(1)));
        Assert.Single(values, v => v.ColumnId == _boolCol.Id && v.BoolValue == true);
    }

    [Fact]
    public async Task CreateItem_WithJsonValue_PersistsJsonCorrectly()
    {
        var jsonCol = await _seed.AddColumnAsync(_list.Id, "Meta", "Json", 4);
        var json = """{"tags":["urgent","review"]}""";

        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Values =
            [
                new() { ColumnId = jsonCol.Id, JsonValue = json, ValueType = "Json" }
            ]
        };

        var result = await _handler.HandleAsync(cmd);

        var value = await _db.ItemValues.SingleAsync(v => v.ItemId == result.ItemId);
        Assert.Equal(json, value.JsonValue);
    }

    [Fact]
    public async Task CreateItem_ColumnNotBelongingToList_SkipsValueSilently()
    {
        var otherList = await _seed.CreateListAsync(_owner.Id, "Other List");
        var otherCol = await _seed.AddColumnAsync(otherList.Id, "Other Col", "Text", 0);

        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Values =
            [
                new() { ColumnId = _textCol.Id, TextValue = "Valid",   ValueType = "Text" },
                new() { ColumnId = otherCol.Id, TextValue = "Ignored", ValueType = "Text" }
            ]
        };

        var result = await _handler.HandleAsync(cmd);

        var values = await _db.ItemValues.Where(v => v.ItemId == result.ItemId).ToListAsync();
        Assert.Single(values);
        Assert.Equal("Valid", values[0].TextValue);
    }

    [Fact]
    public async Task CreateItem_MultipleItemsOnSameList_EachHasOwnValues()
    {
        var cmd1 = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Values = [new() { ColumnId = _textCol.Id, TextValue = "Item 1", ValueType = "Text" }]
        };

        var cmd2 = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Values = [new() { ColumnId = _textCol.Id, TextValue = "Item 2", ValueType = "Text" }]
        };

        var r1 = await _handler.HandleAsync(cmd1);
        var r2 = await _handler.HandleAsync(cmd2);

        Assert.NotEqual(r1.ItemId, r2.ItemId);

        var v1 = await _db.ItemValues.SingleAsync(v => v.ItemId == r1.ItemId);
        var v2 = await _db.ItemValues.SingleAsync(v => v.ItemId == r2.ItemId);

        Assert.Equal("Item 1", v1.TextValue);
        Assert.Equal("Item 2", v2.TextValue);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ListNotFound_ThrowsInvalidOperationException()
    {
        var cmd = new CreateItemCommand
        {
            ListId = 99999,
            CreatedBy = _owner.Id,
            Values = []
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_DeletedList_ThrowsInvalidOperationException()
    {
        var deletedList = await _seed.CreateListAsync(_owner.Id, "Deleted");
        deletedList.IsDeleted = true;
        await _db.SaveChangesAsync();

        var cmd = new CreateItemCommand
        {
            ListId = deletedList.Id,
            CreatedBy = _owner.Id,
            Values = []
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task Access_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");

        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = stranger.Id,
            Values = []
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_UserWithCanViewOnly_ThrowsUnauthorizedAccessException()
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

        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = viewer.Id,
            Values = []
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    [Theory]
    [InlineData("CanEditItems")]
    [InlineData("CanEditList")]
    public async Task Access_UserWithEditPermission_Succeeds(string permLevel)
    {
        var editor = await _seed.CreateUserAsync($"Editor-{permLevel}");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = permLevel,
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = editor.Id,
            Values = [new() { ColumnId = _textCol.Id, TextValue = "Hi", ValueType = "Text" }]
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.ItemId > 0);
    }

    [Fact]
    public async Task Access_UserWithExpiredPermission_ThrowsUnauthorizedAccessException()
    {
        var editor = await _seed.CreateUserAsync("ExpiredEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditItems",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow.AddDays(-10),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateItemCommand
        {
            ListId = _list.Id,
            CreatedBy = editor.Id,
            Values = []
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }
}

internal static class DateTimeExtensions
{
    public static bool IsCloseTo(this DateTime actual, DateTime expected, TimeSpan tolerance) =>
        Math.Abs((actual - expected).TotalMilliseconds) <= tolerance.TotalMilliseconds;
}