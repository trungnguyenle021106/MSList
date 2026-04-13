using MSListF.DBContext;
using MSListF.Entities;

namespace MSListF.Tests.Infrastructure;

/// <summary>
/// Fluent builder để seed data cho từng test — mỗi test tự seed, tự clean.
/// </summary>
public class TestDataBuilder
{
    private readonly MSListContext _db;

    public TestDataBuilder(MSListContext db) => _db = db;

    // ── User ─────────────────────────────────────────────────────────────────

    public async Task<User> CreateUserAsync(string name = "Test User")
    {
        var user = new User
        {
            UserName = name.ToLower().Replace(" ", "."),
            Email = $"{name.ToLower().Replace(" ", ".")}@test.com",
            DisplayName = name,
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    // ── List ─────────────────────────────────────────────────────────────────

    public async Task<ListEntity> CreateListAsync(int ownerId, string name = "Source List")
    {
        var list = new ListEntity
        {
            Name = name,
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow,
            ModifiedAt = DateTime.UtcNow,
            IsDeleted = false
        };
        _db.Lists.Add(list);
        await _db.SaveChangesAsync();
        return list;
    }

    // ── Column ───────────────────────────────────────────────────────────────

    public async Task<Column> AddColumnAsync(int listId, string name,
                                              string type = "Text", int order = 0)
    {
        var col = new Column
        {
            ListId = listId,
            Name = name,
            InternalName = name.ToLower().Replace(" ", "_"),
            ColumnType = type,
            DisplayOrder = order,
            IsRequired = false,
            IsUnique = false,
            IsIndexed = false,
            CreatedAt = DateTime.UtcNow
        };
        _db.Columns.Add(col);
        await _db.SaveChangesAsync();
        return col;
    }

    // ── View ─────────────────────────────────────────────────────────────────

    public async Task<ViewEntity> AddViewAsync(int listId, int ownerId,
                                          string name = "All items",
                                          string type = "Grid",
                                          string? configJson = null)
    {
        var view = new ViewEntity
        {
            ListId = listId,
            Name = name,
            ViewType = type,
            IsPublic = false,
            OwnerId = ownerId,
            ConfigJson = configJson ?? """{"columns":[]}""",
            CreatedAt = DateTime.UtcNow
        };
        _db.Views.Add(view);
        await _db.SaveChangesAsync();
        return view;
    }

    // ── DynamicForm ───────────────────────────────────────────────────────────

    public async Task<DynamicForm> AddDynamicFormAsync(int listId,
                                                        string? header = null,
                                                        string? body = null,
                                                        string? footer = null)
    {
        var form = new DynamicForm
        {
            ListId = listId,
            HeaderFormattingJson = header,
            BodyFormattingJson = body,
            FooterFormattingJson = footer,
            CreatedAt = DateTime.UtcNow,
            ModifiedAt = DateTime.UtcNow
        };
        _db.DynamicForms.Add(form);
        await _db.SaveChangesAsync();
        return form;
    }

    // ── ListItem + ItemValues ─────────────────────────────────────────────────

    public async Task<ListItem> AddListItemAsync(int listId, int userId,
                                                  Dictionary<int, string>? textValues = null)
    {
        var item = new ListItem
        {
            ListId = listId,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId,
            ModifiedAt = DateTime.UtcNow,
            ModifiedBy = userId,
            IsDeleted = false
        };
        _db.ListItems.Add(item);
        await _db.SaveChangesAsync();

        if (textValues is not null)
        {
            foreach (var (colId, text) in textValues)
            {
                _db.ItemValues.Add(new ItemValue
                {
                    ItemId = item.Id,
                    ColumnId = colId,
                    TextValue = text,
                    ValueType = "Text"
                });
            }
            await _db.SaveChangesAsync();
        }

        return item;
    }

    // ── Template ─────────────────────────────────────────────────────────────

    public async Task<ListTemplate> CreateTemplateAsync(int sourceListId,
                                                         int? createdBy = null,
                                                         string name = "Test Template",
                                                         string sourceType = "System")
    {
        var template = new ListTemplate
        {
            Name = name,
            SourceType = sourceType,
            SourceListId = sourceListId,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow
        };
        _db.ListTemplates.Add(template);
        await _db.SaveChangesAsync();
        return template;
    }
}