using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Item.UpdateItem;
using MSListF.Entities;
using MSListF.Handler.Items;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpdateItemHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpdateItemHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private Column _colText = default!;
    private Column _colNumber = default!;
    private Column _colBool = default!;
    private Column _colDateTime = default!;
    private Column _colJson = default!;
    private ListItem _item = default!;

    public UpdateItemHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpdateItemHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _colText = await _seed.AddColumnAsync(_list.Id, "Title", "Text", 0);
        _colNumber = await _seed.AddColumnAsync(_list.Id, "Budget", "Number", 1);
        _colBool = await _seed.AddColumnAsync(_list.Id, "Done", "YesNo", 2);
        _colDateTime = await _seed.AddColumnAsync(_list.Id, "Due Date", "DateTime", 3);
        _colJson = await _seed.AddColumnAsync(_list.Id, "Status", "Choice", 4);
        _item = await _seed.AddListItemAsync(_list.Id, _owner.Id);
    }

    public async Task DisposeAsync()
    {
        await _db.ItemValues.ExecuteDeleteAsync();
        await _db.ListItems.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private UpdateItemCommand BaseCmd(params ItemValueDto[] values) => new()
    {
        ItemId = _item.Id,
        UpdatedBy = _owner.Id,
        Values = values.ToList()
    };

    private ItemValueDto TextDto(string value) => new()
    {
        ColumnId = _colText.Id,
        ValueType = "Text",
        TextValue = value
    };

    private ItemValueDto NumberDto(decimal value) => new()
    {
        ColumnId = _colNumber.Id,
        ValueType = "Number",
        NumberValue = value
    };

    private ItemValueDto BoolDto(bool value) => new()
    {
        ColumnId = _colBool.Id,
        ValueType = "YesNo",
        BoolValue = value
    };

    private ItemValueDto DateTimeDto(DateTime value) => new()
    {
        ColumnId = _colDateTime.Id,
        ValueType = "DateTime",
        DateTimeValue = value
    };

    private ItemValueDto JsonDto(string json) => new()
    {
        ColumnId = _colJson.Id,
        ValueType = "Choice",
        JsonValue = json
    };

    // ═════════════════════════════════════════════════════════════════════════
    // INSERT (ItemValue chưa tồn tại)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Insert_TextValue_WhenNotExists()
    {
        var cmd = BaseCmd(TextDto("My Task"));

        await _handler.HandleAsync(cmd);

        var val = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == _item.Id && v.ColumnId == _colText.Id);
        Assert.NotNull(val);
        Assert.Equal("My Task", val.TextValue);
        Assert.Equal("Text", val.ValueType);
    }

    [Fact]
    public async Task Insert_NumberValue_WhenNotExists()
    {
        var cmd = BaseCmd(NumberDto(9999.99m));

        await _handler.HandleAsync(cmd);

        var val = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == _item.Id && v.ColumnId == _colNumber.Id);
        Assert.NotNull(val);
        Assert.Equal(9999.99m, val.NumberValue);
    }

    [Fact]
    public async Task Insert_BoolValue_WhenNotExists()
    {
        var cmd = BaseCmd(BoolDto(true));

        await _handler.HandleAsync(cmd);

        var val = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == _item.Id && v.ColumnId == _colBool.Id);
        Assert.NotNull(val);
        Assert.True(val.BoolValue);
    }

    [Fact]
    public async Task Insert_DateTimeValue_WhenNotExists()
    {
        var due = new DateTime(2026, 6, 30, 0, 0, 0, DateTimeKind.Utc);
        var cmd = BaseCmd(DateTimeDto(due));

        await _handler.HandleAsync(cmd);

        var val = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == _item.Id && v.ColumnId == _colDateTime.Id);
        Assert.NotNull(val);
        Assert.Equal(due, val.DateTimeValue);
    }

    [Fact]
    public async Task Insert_JsonValue_WhenNotExists()
    {
        var cmd = BaseCmd(JsonDto("""["Active","Flagged"]"""));

        await _handler.HandleAsync(cmd);

        var val = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == _item.Id && v.ColumnId == _colJson.Id);
        Assert.NotNull(val);
        Assert.Equal("""["Active","Flagged"]""", val.JsonValue);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // UPDATE (ItemValue đã tồn tại)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_TextValue_WhenAlreadyExists()
    {
        // Seed existing value
        await _handler.HandleAsync(BaseCmd(TextDto("Old Title")));

        // Update
        await _handler.HandleAsync(BaseCmd(TextDto("New Title")));

        var values = await _db.ItemValues
            .Where(v => v.ItemId == _item.Id && v.ColumnId == _colText.Id)
            .ToListAsync();

        // Phải chỉ có 1 row, không tạo thêm
        Assert.Single(values);
        Assert.Equal("New Title", values[0].TextValue);
    }

    [Fact]
    public async Task Update_NumberValue_WhenAlreadyExists()
    {
        await _handler.HandleAsync(BaseCmd(NumberDto(100m)));
        await _handler.HandleAsync(BaseCmd(NumberDto(250.5m)));

        var values = await _db.ItemValues
            .Where(v => v.ItemId == _item.Id && v.ColumnId == _colNumber.Id)
            .ToListAsync();

        Assert.Single(values);
        Assert.Equal(250.5m, values[0].NumberValue);
    }

    [Fact]
    public async Task Update_BoolValue_ToFalse()
    {
        await _handler.HandleAsync(BaseCmd(BoolDto(true)));
        await _handler.HandleAsync(BaseCmd(BoolDto(false)));

        var val = await _db.ItemValues
            .FirstAsync(v => v.ItemId == _item.Id && v.ColumnId == _colBool.Id);
        Assert.False(val.BoolValue);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // WHOLE ROW (upsert nhiều columns cùng lúc)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_WholeRow_AllValuesPersisted()
    {
        var due = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        var cmd = BaseCmd(
            TextDto("Full Row Task"),
            NumberDto(500m),
            BoolDto(false),
            DateTimeDto(due),
            JsonDto("""["Pending"]""")
        );

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(5, result.UpdatedValues.Count);

        var values = await _db.ItemValues
            .Where(v => v.ItemId == _item.Id)
            .ToListAsync();
        Assert.Equal(5, values.Count);

        Assert.Equal("Full Row Task", values.First(v => v.ColumnId == _colText.Id).TextValue);
        Assert.Equal(500m, values.First(v => v.ColumnId == _colNumber.Id).NumberValue);
        Assert.False(values.First(v => v.ColumnId == _colBool.Id).BoolValue);
        Assert.Equal(due, values.First(v => v.ColumnId == _colDateTime.Id).DateTimeValue);
        Assert.Equal("""["Pending"]""", values.First(v => v.ColumnId == _colJson.Id).JsonValue);
    }

    [Fact]
    public async Task Update_PartialRow_OnlySpecifiedColumnsChanged()
    {
        // Seed cả row
        var due = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await _handler.HandleAsync(BaseCmd(
            TextDto("Original"),
            NumberDto(100m),
            DateTimeDto(due)
        ));

        // Chỉ update Title, không gửi Number và DateTime
        await _handler.HandleAsync(BaseCmd(TextDto("Updated")));

        var numVal = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == _item.Id && v.ColumnId == _colNumber.Id);
        var dtVal = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == _item.Id && v.ColumnId == _colDateTime.Id);

        // Các column không gửi lên phải giữ nguyên
        Assert.Equal(100m, numVal!.NumberValue);
        Assert.Equal(due, dtVal!.DateTimeValue);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // MODIFIED AT
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_ModifiedAt_And_ModifiedBy_Updated()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);

        var result = await _handler.HandleAsync(BaseCmd(TextDto("x")));

        Assert.True(result.ModifiedAt > before);

        var item = await _db.ListItems.FindAsync(_item.Id);
        Assert.True(item!.ModifiedAt > before);
        Assert.Equal(_owner.Id, item.ModifiedBy);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ItemNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd(TextDto("x"));
        cmd.ItemId = 99999;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_ItemIsDeleted_ThrowsInvalidOperationException()
    {
        _item.IsDeleted = true;
        await _db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(BaseCmd(TextDto("x"))));
        Assert.Contains(_item.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_ListIsDeleted_ThrowsInvalidOperationException()
    {
        _list.IsDeleted = true;
        await _db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(BaseCmd(TextDto("x"))));
        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        var cmd = BaseCmd(TextDto("x"));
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

        var cmd = BaseCmd(TextDto("x"));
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

        var cmd = BaseCmd(TextDto("Permitted"));
        cmd.UpdatedBy = user.Id;

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.ItemId > 0);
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

        var cmd = BaseCmd(TextDto("x"));
        cmd.UpdatedBy = editor.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // MULTIPLE ITEMS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_OnlyTargetItem_OtherItemsUnchanged()
    {
        var otherItem = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { { _colText.Id, "Other Item" } });

        await _handler.HandleAsync(BaseCmd(TextDto("Target Item")));

        var otherVal = await _db.ItemValues
            .FirstOrDefaultAsync(v => v.ItemId == otherItem.Id && v.ColumnId == _colText.Id);
        Assert.Equal("Other Item", otherVal!.TextValue);
    }
}