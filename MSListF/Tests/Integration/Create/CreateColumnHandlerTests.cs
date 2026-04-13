using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Column.CreateColumn;
using MSListF.Entities;
using MSListF.Handler.Columns;
using MSListF.Tests.Infrastructure;
using System.Text.Json;
using Xunit; // Sử dụng xUnit

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class CreateColumnHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private CreateColumnHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;

    public CreateColumnHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new CreateColumnHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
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

    private CreateColumnCommand BaseCmd(ColumnType type, string name = "My Column") => new()
    {
        ListId = _list.Id,
        CreatedBy = _owner.Id,
        Name = name,
        ColumnType = type,
        DisplayOrder = 0
    };

    // ═════════════════════════════════════════════════════════════════════════
    // INTERNAL NAME GENERATION
    // ═════════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("Title", "title")]
    [InlineData("Due Date", "due_date")]
    [InlineData("First Name", "first_name")]
    [InlineData("  Spaces  ", "spaces")]
    [InlineData("Hello World!", "hello_world")]
    [InlineData("Col 123", "col_123")]
    public async Task InternalName_GeneratedCorrectlyFromName(string name, string expected)
    {
        var cmd = BaseCmd(ColumnType.Text, name);
        var result = await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col);
        Assert.Equal(expected, col.InternalName);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // TEXT
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Text_NoSettings_SettingsJsonIsNull()
    {
        var result = await _handler.HandleAsync(BaseCmd(ColumnType.Text));

        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col);
        Assert.Equal("Text", col.ColumnType);
        Assert.Null(col.SettingsJson);
    }

    [Fact]
    public async Task Text_WithSettings_PersistsMaxCharacters()
    {
        var cmd = BaseCmd(ColumnType.Text);
        cmd.TextSettings = new() { MaxCharacters = 100 };

        var result = await _handler.HandleAsync(cmd);

        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col?.SettingsJson);
        var settings = JsonSerializer.Deserialize<TextSettingsDto>(col.SettingsJson!);
        Assert.Equal(100, settings!.MaxCharacters);
    }

    [Fact]
    public async Task Text_MaxCharactersZero_ThrowsArgumentException()
    {
        var cmd = BaseCmd(ColumnType.Text);
        cmd.TextSettings = new() { MaxCharacters = 0 };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("MaxCharacters", ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // MULTILINE TEXT
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task MultilineText_WithSettings_PersistsCorrectly()
    {
        var cmd = BaseCmd(ColumnType.MultilineText);
        cmd.MultilineTextSettings = new()
        {
            UseEnhancedRichText = true,
            AppendChanges = true
        };

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col?.SettingsJson);
        var settings = JsonSerializer.Deserialize<MultilineTextSettingsDto>(col.SettingsJson!);

        Assert.True(settings!.UseEnhancedRichText);
        Assert.True(settings.AppendChanges);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CHOICE
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Choice_ValidSettings_PersistsChoicesAndStyle()
    {
        var expectedChoices = new List<string> { "Active", "Inactive", "Pending" };
        var cmd = BaseCmd(ColumnType.Choice);
        cmd.ChoiceSettings = new()
        {
            Choices = expectedChoices,
            DisplayStyle = "RadioButtons",
            AllowMultiple = false
        };

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col?.SettingsJson);
        var settings = JsonSerializer.Deserialize<ChoiceSettingsDto>(col.SettingsJson!);

        // So sánh tập hợp (BeEquivalentTo thay bằng OrderBy và Equal)
        Assert.Equal(expectedChoices.OrderBy(x => x), settings!.Choices.OrderBy(x => x));
        Assert.Equal("RadioButtons", settings.DisplayStyle);
        Assert.False(settings.AllowMultiple);
    }

    [Fact]
    public async Task Choice_MissingSettings_ThrowsArgumentException()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(BaseCmd(ColumnType.Choice)));
        Assert.Contains("ChoiceSettings", ex.Message);
    }

    [Fact]
    public async Task Choice_EmptyChoices_ThrowsArgumentException()
    {
        var cmd = BaseCmd(ColumnType.Choice);
        cmd.ChoiceSettings = new() { Choices = [] };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("choice", ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // NUMBER
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Number_WithSettings_PersistsCorrectly()
    {
        var cmd = BaseCmd(ColumnType.Number);
        cmd.NumberSettings = new()
        {
            Symbol = "$",
            DecimalPlaces = 2,
            UseThousandsSeparator = true,
            MinValue = 0,
            MaxValue = 10000
        };

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col?.SettingsJson);
        var settings = JsonSerializer.Deserialize<NumberSettingsDto>(col.SettingsJson!);

        Assert.Equal("$", settings!.Symbol);
        Assert.Equal(2, settings.DecimalPlaces);
        Assert.True(settings.UseThousandsSeparator);
        Assert.Equal(0, settings.MinValue);
        Assert.Equal(10000, settings.MaxValue);
    }

    [Fact]
    public async Task Number_MinGreaterThanMax_ThrowsArgumentException()
    {
        var cmd = BaseCmd(ColumnType.Number);
        cmd.NumberSettings = new() { MinValue = 100, MaxValue = 10 };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("MinValue", ex.Message);
    }

    [Fact]
    public async Task Number_NoSettings_SettingsJsonIsNull()
    {
        var result = await _handler.HandleAsync(BaseCmd(ColumnType.Number));
        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col);
        Assert.Null(col.SettingsJson);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // DATETIME
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task DateTime_WithSettings_PersistsCorrectly()
    {
        var cmd = BaseCmd(ColumnType.DateTime);
        cmd.DateTimeSettings = new() { IncludeTime = true, FriendlyFormat = true };

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col?.SettingsJson);
        var settings = JsonSerializer.Deserialize<DateTimeSettingsDto>(col.SettingsJson!);

        Assert.True(settings!.IncludeTime);
        Assert.True(settings.FriendlyFormat);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // PERSON OR GROUP
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task PersonOrGroup_WithSettings_PersistsCorrectly()
    {
        var cmd = BaseCmd(ColumnType.PersonOrGroup);
        cmd.PersonOrGroupSettings = new()
        {
            AllowGroups = true,
            AllowMultiple = true,
            ShowProfilePhotos = true
        };

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col?.SettingsJson);
        var settings = JsonSerializer.Deserialize<PersonOrGroupSettingsDto>(col.SettingsJson!);

        Assert.True(settings!.AllowGroups);
        Assert.True(settings.AllowMultiple);
        Assert.True(settings.ShowProfilePhotos);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // LOOKUP
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Lookup_ValidSettings_PersistsCorrectly()
    {
        var additional = new List<string> { "Created", "Modified" };
        var cmd = BaseCmd(ColumnType.Lookup);
        cmd.LookupSettings = new()
        {
            SourceListId = 99,
            SourceColumnName = "Title",
            AllowMultiple = true,
            AdditionalColumns = additional
        };

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);
        Assert.NotNull(col?.SettingsJson);
        var settings = JsonSerializer.Deserialize<LookupSettingsDto>(col.SettingsJson!);

        Assert.Equal(99, settings!.SourceListId);
        Assert.Equal("Title", settings.SourceColumnName);
        Assert.True(settings.AllowMultiple);
        Assert.Equal(additional.OrderBy(x => x), settings.AdditionalColumns.OrderBy(x => x));
    }

    [Fact]
    public async Task Lookup_MissingSettings_ThrowsArgumentException()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(BaseCmd(ColumnType.Lookup)));
        Assert.Contains("LookupSettings", ex.Message);
    }

    [Fact]
    public async Task Lookup_MissingSourceColumnName_ThrowsArgumentException()
    {
        var cmd = BaseCmd(ColumnType.Lookup);
        cmd.LookupSettings = new() { SourceListId = 1, SourceColumnName = "" };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("SourceColumnName", ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // SIMPLE TYPES (no settings)
    // ═════════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(ColumnType.YesNo)]
    [InlineData(ColumnType.Hyperlink)]
    [InlineData(ColumnType.Image)]
    [InlineData(ColumnType.AverageRating)]
    public async Task SimpleTypes_CreatedWithNullSettings(ColumnType type)
    {
        var result = await _handler.HandleAsync(BaseCmd(type));
        var col = await _db.Columns.FindAsync(result.ColumnId);

        Assert.NotNull(col);
        Assert.Equal(type.ToString(), col.ColumnType);
        Assert.Null(col.SettingsJson);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // COMMON FIELDS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Common_IsRequired_IsUnique_PersistedCorrectly()
    {
        var cmd = BaseCmd(ColumnType.Text);
        cmd.IsRequired = true;
        cmd.IsUnique = true;

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);

        Assert.NotNull(col);
        Assert.True(col.IsRequired);
        Assert.True(col.IsUnique);
    }

    [Fact]
    public async Task Common_DisplayOrder_PersistedCorrectly()
    {
        var cmd = BaseCmd(ColumnType.Text);
        cmd.DisplayOrder = 5;

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);

        Assert.NotNull(col);
        Assert.Equal(5, col.DisplayOrder);
        Assert.Equal(5, result.DisplayOrder);
    }

    [Fact]
    public async Task Common_ValidationJson_FormulaJson_PersistedCorrectly()
    {
        var cmd = BaseCmd(ColumnType.Text);
        cmd.ValidationJson = """{"formula":"=[Title]<>\"\"","message":"Title required"}""";
        cmd.FormulaJson = """{"expression":"=[Col1]+[Col2]"}""";

        var result = await _handler.HandleAsync(cmd);
        var col = await _db.Columns.FindAsync(result.ColumnId);

        Assert.NotNull(col);
        Assert.Equal(cmd.ValidationJson, col.ValidationJson);
        Assert.Equal(cmd.FormulaJson, col.FormulaJson);
    }

    [Fact]
    public async Task Common_MultipleColumnsOnSameList_AllPersisted()
    {
        var cmdA = BaseCmd(ColumnType.Text, "Col A");
        cmdA.DisplayOrder = 0;
        await _handler.HandleAsync(cmdA);

        var cmdB = BaseCmd(ColumnType.Number, "Col B");
        cmdB.DisplayOrder = 1;
        await _handler.HandleAsync(cmdB);

        var cmdC = BaseCmd(ColumnType.YesNo, "Col C");
        cmdC.DisplayOrder = 2;
        await _handler.HandleAsync(cmdC);

        var cols = await _db.Columns.Where(c => c.ListId == _list.Id).ToListAsync();
        Assert.Equal(3, cols.Count);

        var names = cols.Select(c => c.Name).ToList();
        var expectedNames = new List<string> { "Col A", "Col B", "Col C" };
        Assert.Equal(expectedNames.OrderBy(n => n), names.OrderBy(n => n));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ListNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd(ColumnType.Text);
        cmd.ListId = 99999;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");
        var cmd = BaseCmd(ColumnType.Text);
        cmd.CreatedBy = stranger.Id;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanView")]
    [InlineData("CanEditItems")]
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

        var cmd = BaseCmd(ColumnType.Text);
        cmd.CreatedBy = user.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task Access_UserWithCanEditListPermission_Succeeds()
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

        var cmd = BaseCmd(ColumnType.Text);
        cmd.CreatedBy = editor.Id;
        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.ColumnId > 0);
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

        var cmd = BaseCmd(ColumnType.Text);
        cmd.CreatedBy = editor.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }
}