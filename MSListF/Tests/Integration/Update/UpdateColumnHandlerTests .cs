using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Column.UpdateColumn;
using MSListF.Entities;
using MSListF.Handler.Columns;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpdateColumnHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpdateColumnHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private Column _column = default!;

    public UpdateColumnHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpdateColumnHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _column = await _seed.AddColumnAsync(_list.Id, "Original Name", "Text", order: 0);
    }

    public async Task DisposeAsync()
    {
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private UpdateColumnCommand BaseCmd() => new()
    {
        ColumnId = _column.Id,
        UpdatedBy = _owner.Id,
        Name = "Updated Column",
        ColumnType = "Text",
        DisplayOrder = 0
    };

    // ═════════════════════════════════════════════════════════════════════════
    // FIELDS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_Name_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.Name = "  New Column Name  ";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("New Column Name", result.Name);
        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal("New Column Name", col!.Name);
    }

    [Theory]
    [InlineData("Due Date", "due_date")]
    [InlineData("First Name", "first_name")]
    [InlineData("Title!", "title")]
    [InlineData("Col 123", "col_123")]
    public async Task Update_Name_RegeneratesInternalName(string name, string expectedInternal)
    {
        var cmd = BaseCmd();
        cmd.Name = name;

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal(expectedInternal, col!.InternalName);
    }

    [Fact]
    public async Task Update_Description_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.Description = "A helpful description";

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal("A helpful description", col!.Description);
    }

    [Fact]
    public async Task Update_Description_ToNull_Allowed()
    {
        _column.Description = "Existing";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.Description = null;

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Null(col!.Description);
    }

    [Fact]
    public async Task Update_ColumnType_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ColumnType = "Choice";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("Choice", result.ColumnType);
        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal("Choice", col!.ColumnType);
    }

    [Fact]
    public async Task Update_DisplayOrder_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.DisplayOrder = 7;

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(7, result.DisplayOrder);
        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal(7, col!.DisplayOrder);
    }

    [Fact]
    public async Task Update_IsRequired_IsUnique_IsIndexed_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.IsRequired = true;
        cmd.IsUnique = true;
        cmd.IsIndexed = true;

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.IsRequired);
        Assert.True(result.IsUnique);
        Assert.True(result.IsIndexed);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.True(col!.IsRequired);
        Assert.True(col.IsUnique);
        Assert.True(col.IsIndexed);
    }

    [Fact]
    public async Task Update_DefaultWidth_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.DefaultWidth = 250.5m;

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal(250.5m, col!.DefaultWidth);
    }

    [Fact]
    public async Task Update_DefaultWidth_ToNull_Allowed()
    {
        _column.DefaultWidth = 200m;
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        cmd.DefaultWidth = null;

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Null(col!.DefaultWidth);
    }

    [Fact]
    public async Task Update_DefaultValueJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.DefaultValueJson = """{"value":"Active"}""";

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal(cmd.DefaultValueJson, col!.DefaultValueJson);
    }

    [Fact]
    public async Task Update_SettingsJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.SettingsJson = """{"maxCharacters":500}""";

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal(cmd.SettingsJson, col!.SettingsJson);
    }

    [Fact]
    public async Task Update_ValidationJson_FormulaJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ValidationJson = """{"formula":"=[Title]<>\"\"","message":"Required"}""";
        cmd.FormulaJson = """{"expression":"=[Col1]+[Col2]"}""";

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal(cmd.ValidationJson, col!.ValidationJson);
        Assert.Equal(cmd.FormulaJson, col.FormulaJson);
    }

    [Fact]
    public async Task Update_ColumnFormattingJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.ColumnFormattingJson = """{"elmType":"div","style":{"color":"red"}}""";

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Equal(cmd.ColumnFormattingJson, col!.ColumnFormattingJson);
    }

    [Fact]
    public async Task Update_AllJsonFields_ToNull_Allowed()
    {
        // Seed với giá trị sẵn
        _column.DefaultValueJson = """{"value":"x"}""";
        _column.SettingsJson = """{"maxCharacters":100}""";
        _column.ValidationJson = """{"formula":"x"}""";
        _column.FormulaJson = """{"expression":"x"}""";
        _column.ColumnFormattingJson = """{"elmType":"div"}""";
        await _db.SaveChangesAsync();

        var cmd = BaseCmd();
        // Tất cả json fields để null

        await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(_column.Id);
        Assert.Null(col!.DefaultValueJson);
        Assert.Null(col.SettingsJson);
        Assert.Null(col.ValidationJson);
        Assert.Null(col.FormulaJson);
        Assert.Null(col.ColumnFormattingJson);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ColumnNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd();
        cmd.ColumnId = 99999;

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
    public async Task Access_CanEditList_CanUpdateColumn()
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
        cmd.Name = "Editor Updated Column";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal("Editor Updated Column", result.Name);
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
    // MULTIPLE COLUMNS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_OnlyTargetColumn_OtherColumnsUnchanged()
    {
        var other = await _seed.AddColumnAsync(_list.Id, "Other Column", "Number", order: 1);

        var cmd = BaseCmd();
        cmd.Name = "Changed";
        await _handler.HandleAsync(cmd);

        var otherAfter = await _db.Columns.FindAsync(other.Id);
        Assert.Equal("Other Column", otherAfter!.Name);
        Assert.Equal("Number", otherAfter.ColumnType);
    }
}