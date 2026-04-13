using Microsoft.EntityFrameworkCore;
using MSListF.Commands.List.CreateList;
using MSListF.DBContext;
using MSListF.Handler.Lists;
using MSListF.Tests.Infrastructure;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class CreateListHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private CreateListHandler _handler = default!;

    public CreateListHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new CreateListHandler(_db);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM ItemValues");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Comments");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM ListItems");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Rules");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Columns");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Views");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM DynamicForms");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Permissions");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM SharingLinks");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM ListTemplates");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Lists");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Users");

        await _db.DisposeAsync();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // IMPORT
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Import_WithColumnsOnly_CreatesListAndColumns()
    {
        var user = await _seed.CreateUserAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Import List",
            ListType = CreateListType.Import,
            ImportColumns =
            [
                new() { Name = "Title",    InternalName = "title",    ColumnType = "Text",    DisplayOrder = 0 },
                new() { Name = "Due Date", InternalName = "due_date", ColumnType = "DateTime", DisplayOrder = 1 }
            ]
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.ListId > 0);
        Assert.Equal(2, result.ColumnIds.Count);
        Assert.Empty(result.ListItemIds);
        Assert.True(result.DefaultViewId > 0);
        Assert.True(result.DynamicFormId > 0);

        var list = await _db.Lists.FindAsync(result.ListId);
        Assert.Equal("Import List", list!.Name);
        Assert.Equal(user.Id, list.OwnerId);

        var columns = await _db.Columns.Where(c => c.ListId == result.ListId).ToListAsync();
        Assert.Equal(2, columns.Count);
        Assert.Single(columns, c => c.InternalName == "title");
        Assert.Single(columns, c => c.InternalName == "due_date");
    }

    [Fact]
    public async Task Import_WithColumnsAndItems_CreatesAllEntities()
    {
        var user = await _seed.CreateUserAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Import With Items",
            ListType = CreateListType.Import,
            ImportColumns =
            [
                new() { Name = "Task", InternalName = "task", ColumnType = "Text", DisplayOrder = 0 },
                new() { Name = "Done", InternalName = "done", ColumnType = "Boolean", DisplayOrder = 1 }
            ],
            ImportItems =
            [
                new()
                {
                    Values =
                    [
                        new() { ColumnInternalName = "task", TextValue = "Buy milk",   ValueType = "Text" },
                        new() { ColumnInternalName = "done", BoolValue = false,         ValueType = "Boolean" }
                    ]
                },
                new()
                {
                    Values =
                    [
                        new() { ColumnInternalName = "task", TextValue = "Write tests", ValueType = "Text" },
                        new() { ColumnInternalName = "done", BoolValue = true,          ValueType = "Boolean" }
                    ]
                }
            ]
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(2, result.ListItemIds.Count);

        var values = await _db.ItemValues
            .Where(v => _db.ListItems
                .Where(i => i.ListId == result.ListId)
                .Select(i => i.Id)
                .Contains(v.ItemId))
            .ToListAsync();

        Assert.Equal(4, values.Count);
        Assert.Single(values, v => v.TextValue == "Buy milk");
        Assert.Single(values, v => v.TextValue == "Write tests");
        Assert.Single(values, v => v.BoolValue == false);
        Assert.Single(values, v => v.BoolValue == true);
    }

    [Fact]
    public async Task Import_WithUnknownColumnInValues_SkipsUnknownColumn()
    {
        var user = await _seed.CreateUserAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Import Skip Unknown",
            ListType = CreateListType.Import,
            ImportColumns =
            [
                new() { Name = "Title", InternalName = "title", ColumnType = "Text", DisplayOrder = 0 }
            ],
            ImportItems =
            [
                new()
                {
                    Values =
                    [
                        new() { ColumnInternalName = "title",   TextValue = "Known",   ValueType = "Text" },
                        new() { ColumnInternalName = "unknown", TextValue = "Ignored", ValueType = "Text" }
                    ]
                }
            ]
        };

        var result = await _handler.HandleAsync(cmd);

        var values = await _db.ItemValues
            .Where(v => v.ItemId == result.ListItemIds.First())
            .ToListAsync();

        // Chỉ lưu value của column đã biết, bỏ qua unknown
        Assert.Single(values);
        Assert.Equal("Known", values.Single().TextValue);
    }

    [Fact]
    public async Task Import_CreatesDefaultViewAndBlankDynamicForm()
    {
        var user = await _seed.CreateUserAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Import View Check",
            ListType = CreateListType.Import,
            ImportColumns =
            [
                new() { Name = "Col", InternalName = "col", ColumnType = "Text", DisplayOrder = 0 }
            ]
        };

        var result = await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(result.DefaultViewId);
        Assert.Equal("All items", view!.Name);
        Assert.Equal("Grid", view.ViewType);
        Assert.Equal(user.Id, view.OwnerId);

        var form = await _db.DynamicForms.FindAsync(result.DynamicFormId);
        Assert.Null(form!.HeaderFormattingJson);
        Assert.Null(form.BodyFormattingJson);
        Assert.Null(form.FooterFormattingJson);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // TEMPLATE
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Template_ClonesColumnsAndViews_CreatesDynamicFormBlank()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id, "Template Source");
        await _seed.AddColumnAsync(sourceList.Id, "Name", "Text", 0);
        await _seed.AddColumnAsync(sourceList.Id, "Priority", "Choice", 1);
        await _seed.AddViewAsync(sourceList.Id, user.Id, "All items", "Grid", """{"columns":["name","priority"]}""");
        await _seed.AddViewAsync(sourceList.Id, user.Id, "Kanban", "Kanban", """{"groupBy":"priority"}""");
        await _seed.AddDynamicFormAsync(sourceList.Id, header: """{"title":"Source"}""");

        var template = await _seed.CreateTemplateAsync(sourceList.Id, user.Id);

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "From Template",
            ListType = CreateListType.Template,
            TemplateId = template.Id
        };

        var result = await _handler.HandleAsync(cmd);

        // Columns clone đúng
        var columns = await _db.Columns.Where(c => c.ListId == result.ListId).ToListAsync();
        Assert.Equal(2, columns.Count);
        Assert.Single(columns, c => c.InternalName == "name" && c.ColumnType == "Text");
        Assert.Single(columns, c => c.InternalName == "priority" && c.ColumnType == "Choice");

        // Views clone đúng — cả 2 view
        var views = await _db.Views.Where(v => v.ListId == result.ListId).ToListAsync();
        Assert.Equal(2, views.Count);
        Assert.Single(views, v => v.ViewType == "Grid" && v.ConfigJson!.Contains("name"));
        Assert.Single(views, v => v.ViewType == "Kanban" && v.ConfigJson!.Contains("priority"));
        Assert.All(views, v => Assert.Equal(user.Id, v.OwnerId));

        // DynamicForm tạo mới blank — KHÔNG clone từ source
        var form = await _db.DynamicForms.FindAsync(result.DynamicFormId);
        Assert.Null(form!.HeaderFormattingJson);
    }

    [Fact]
    public async Task Template_ClonesItemsAndValues_WithCorrectColumnMapping()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id);
        var colName = await _seed.AddColumnAsync(sourceList.Id, "Name", "Text", 0);
        var colStatus = await _seed.AddColumnAsync(sourceList.Id, "Status", "Choice", 1);
        await _seed.AddViewAsync(sourceList.Id, user.Id);
        await _seed.AddListItemAsync(sourceList.Id, user.Id, new()
        {
            [colName.Id] = "Task Alpha",
            [colStatus.Id] = "Active"
        });
        await _seed.AddListItemAsync(sourceList.Id, user.Id, new()
        {
            [colName.Id] = "Task Beta",
            [colStatus.Id] = "Done"
        });

        var template = await _seed.CreateTemplateAsync(sourceList.Id);

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Template With Items",
            ListType = CreateListType.Template,
            TemplateId = template.Id
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(2, result.ListItemIds.Count);

        // Lấy column mới (Id khác source)
        var newCols = await _db.Columns.Where(c => c.ListId == result.ListId).ToListAsync();
        var newColName = newCols.Single(c => c.InternalName == "name");
        var newColStatus = newCols.Single(c => c.InternalName == "status");

        // Id column mới phải khác source
        Assert.NotEqual(colName.Id, newColName.Id);
        Assert.NotEqual(colStatus.Id, newColStatus.Id);

        // Values phải trỏ đúng column mới
        var values = await _db.ItemValues
            .Where(v => result.ListItemIds.Contains(v.ItemId))
            .ToListAsync();

        Assert.Equal(4, values.Count);
        Assert.Single(values, v => v.ColumnId == newColName.Id && v.TextValue == "Task Alpha");
        Assert.Single(values, v => v.ColumnId == newColName.Id && v.TextValue == "Task Beta");
        Assert.Single(values, v => v.ColumnId == newColStatus.Id && v.TextValue == "Active");
        Assert.Single(values, v => v.ColumnId == newColStatus.Id && v.TextValue == "Done");
    }

    [Fact]
    public async Task Template_NotFound_ThrowsInvalidOperationException()
    {
        var user = await _seed.CreateUserAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Bad Template",
            ListType = CreateListType.Template,
            TemplateId = 99999
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", exception.Message);
    }

    [Fact]
    public async Task Template_SourceListIdNull_ThrowsInvalidOperationException()
    {
        var user = await _seed.CreateUserAsync();

        // Template không có SourceListId
        var template = new MSListF.Entities.ListTemplate
        {
            Name = "No Source",
            SourceType = "System",
            SourceListId = null,
            CreatedAt = DateTime.UtcNow
        };
        _db.ListTemplates.Add(template);
        await _db.SaveChangesAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Bad Template",
            ListType = CreateListType.Template,
            TemplateId = template.Id
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("does not have a source list", exception.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // FROM LIST
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task FromList_ClonesColumnsViewsAndDynamicForm()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id, "My Existing List");
        await _seed.AddColumnAsync(sourceList.Id, "Title", "Text", 0);
        await _seed.AddColumnAsync(sourceList.Id, "Amount", "Number", 1);
        await _seed.AddViewAsync(sourceList.Id, user.Id, "All items", "Grid");
        await _seed.AddViewAsync(sourceList.Id, user.Id, "Calendar", "Calendar");
        await _seed.AddDynamicFormAsync(sourceList.Id,
            header: """{"bg":"#fff"}""",
            body: """{"layout":"single"}""",
            footer: """{"showSubmit":true}""");

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Clone Of My List",
            ListType = CreateListType.FromList,
            SourceListId = sourceList.Id
        };

        var result = await _handler.HandleAsync(cmd);

        // Columns
        var columns = await _db.Columns.Where(c => c.ListId == result.ListId).ToListAsync();
        Assert.Equal(2, columns.Count);

        // Views — clone cả 2
        var views = await _db.Views.Where(v => v.ListId == result.ListId).ToListAsync();
        Assert.Equal(2, views.Count);
        Assert.Single(views, v => v.ViewType == "Grid");
        Assert.Single(views, v => v.ViewType == "Calendar");

        // DynamicForm — clone từ source (khác Template!)
        var form = await _db.DynamicForms.FindAsync(result.DynamicFormId);
        Assert.Equal("""{"bg":"#fff"}""", form!.HeaderFormattingJson);
        Assert.Equal("""{"layout":"single"}""", form.BodyFormattingJson);
        Assert.Equal("""{"showSubmit":true}""", form.FooterFormattingJson);
    }

    [Fact]
    public async Task FromList_ClonesItemsWithValues()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id);
        var col = await _seed.AddColumnAsync(sourceList.Id, "Note", "Text", 0);
        await _seed.AddViewAsync(sourceList.Id, user.Id);
        await _seed.AddDynamicFormAsync(sourceList.Id);
        await _seed.AddListItemAsync(sourceList.Id, user.Id, new() { [col.Id] = "Row 1" });
        await _seed.AddListItemAsync(sourceList.Id, user.Id, new() { [col.Id] = "Row 2" });
        await _seed.AddListItemAsync(sourceList.Id, user.Id, new() { [col.Id] = "Row 3" });

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Clone With Items",
            ListType = CreateListType.FromList,
            SourceListId = sourceList.Id
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(3, result.ListItemIds.Count);

        var newCol = await _db.Columns
            .SingleAsync(c => c.ListId == result.ListId && c.InternalName == "note");

        var values = await _db.ItemValues
            .Where(v => result.ListItemIds.Contains(v.ItemId))
            .ToListAsync();

        Assert.Equal(3, values.Count);
        Assert.All(values, v => Assert.Equal(newCol.Id, v.ColumnId));
        Assert.Equivalent(new[] { "Row 1", "Row 2", "Row 3" }, values.Select(v => v.TextValue));
    }

    [Fact]
    public async Task FromList_NoDynamicFormInSource_CreatesBlankForm()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id);
        await _seed.AddColumnAsync(sourceList.Id, "Col", "Text", 0);
        await _seed.AddViewAsync(sourceList.Id, user.Id);
        // Không seed DynamicForm cho source

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Clone No Form",
            ListType = CreateListType.FromList,
            SourceListId = sourceList.Id
        };

        var result = await _handler.HandleAsync(cmd);

        var form = await _db.DynamicForms.FindAsync(result.DynamicFormId);
        Assert.NotNull(form);
        Assert.Null(form!.HeaderFormattingJson);
    }

    [Fact]
    public async Task FromList_DeletedSourceList_ThrowsInvalidOperationException()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id);
        sourceList.IsDeleted = true;
        await _db.SaveChangesAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Clone Deleted",
            ListType = CreateListType.FromList,
            SourceListId = sourceList.Id
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(sourceList.Id.ToString(), exception.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CROSS-CUTTING
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task AllTypes_NewListHasItsOwnId_NotSourceId()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id, "Source");
        await _seed.AddColumnAsync(sourceList.Id, "X", "Text", 0);
        await _seed.AddViewAsync(sourceList.Id, user.Id);
        await _seed.AddDynamicFormAsync(sourceList.Id);
        var template = await _seed.CreateTemplateAsync(sourceList.Id);

        var fromTemplate = await _handler.HandleAsync(new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "From Template",
            ListType = CreateListType.Template,
            TemplateId = template.Id
        });

        var fromList = await _handler.HandleAsync(new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "From List",
            ListType = CreateListType.FromList,
            SourceListId = sourceList.Id
        });

        Assert.NotEqual(sourceList.Id, fromTemplate.ListId);
        Assert.NotEqual(sourceList.Id, fromList.ListId);
        Assert.NotEqual(fromList.ListId, fromTemplate.ListId);
    }

    [Fact]
    public async Task Clone_LargeNumberOfItems_PersistsAll()
    {
        const int itemCount = 10;

        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id, "Big List");
        var col = await _seed.AddColumnAsync(sourceList.Id, "Data", "Text", 0);
        await _seed.AddViewAsync(sourceList.Id, user.Id);
        await _seed.AddDynamicFormAsync(sourceList.Id);

        for (var i = 0; i < itemCount; i++)
            await _seed.AddListItemAsync(sourceList.Id, user.Id,
                new() { [col.Id] = $"Item {i}" });

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Big Clone",
            ListType = CreateListType.FromList,
            SourceListId = sourceList.Id
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(itemCount, result.ListItemIds.Count);

        var valueCount = await _db.ItemValues
            .CountAsync(v => result.ListItemIds.Contains(v.ItemId));

        Assert.Equal(itemCount, valueCount);
    }

    [Fact]
    public async Task Clone_MultipleColumnTypes_PreservesAllMetadata()
    {
        var user = await _seed.CreateUserAsync();
        var sourceList = await _seed.CreateListAsync(user.Id);
        await _seed.AddViewAsync(sourceList.Id, user.Id);
        await _seed.AddDynamicFormAsync(sourceList.Id);

        // Seed column với đầy đủ metadata
        var col = new MSListF.Entities.Column
        {
            ListId = sourceList.Id,
            Name = "Complex Col",
            InternalName = "complex_col",
            ColumnType = "Choice",
            DisplayOrder = 0,
            IsRequired = true,
            IsUnique = true,
            IsIndexed = true,
            DefaultWidth = 200,
            SettingsJson = """{"choices":["A","B","C"]}""",
            ValidationJson = """{"min":1}""",
            ColumnFormattingJson = """{"color":"red"}""",
            CreatedAt = DateTime.UtcNow
        };
        _db.Columns.Add(col);
        await _db.SaveChangesAsync();

        var cmd = new CreateListCommand
        {
            OwnerId = user.Id,
            Name = "Metadata Clone",
            ListType = CreateListType.FromList,
            SourceListId = sourceList.Id
        };

        var result = await _handler.HandleAsync(cmd);

        var cloned = await _db.Columns
            .SingleAsync(c => c.ListId == result.ListId && c.InternalName == "complex_col");

        Assert.NotEqual(col.Id, cloned.Id);                          // Id mới
        Assert.True(cloned.IsRequired);
        Assert.True(cloned.IsUnique);
        Assert.True(cloned.IsIndexed);
        Assert.Equal(200, cloned.DefaultWidth);
        Assert.Equal("""{"choices":["A","B","C"]}""", cloned.SettingsJson);
        Assert.Equal("""{"min":1}""", cloned.ValidationJson);
        Assert.Equal("""{"color":"red"}""", cloned.ColumnFormattingJson);
    }
}