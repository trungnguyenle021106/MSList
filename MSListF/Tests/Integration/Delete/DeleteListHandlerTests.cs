using Microsoft.EntityFrameworkCore;
using MSListF.Commands.List.DeleteList;
using MSListF.Entities;
using MSListF.Handler.Lists;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class DeleteListHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private DeleteListHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;

    public DeleteListHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new DeleteListHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
    }

    public async Task DisposeAsync()
    {
        await _db.SharingLinks.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.DynamicForms.ExecuteDeleteAsync();
        await _db.Rules.ExecuteDeleteAsync();
        await _db.Views.ExecuteDeleteAsync();
        await _db.ItemValues.ExecuteDeleteAsync();
        await _db.ListItems.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private DeleteListCommand BaseCmd() => new()
    {
        ListId = _list.Id,
        DeletedBy = _owner.Id
    };

    private Task<ListEntity?> FindListAsync(int id) =>
        _db.Lists.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id);

    /// <summary>Soft delete list trước — điều kiện bắt buộc để hard delete.</summary>
    private async Task SoftDeleteAsync()
    {
        _list.IsDeleted = true;
        await _db.SaveChangesAsync();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // HARD DELETE — chỉ được khi đã soft delete
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_SoftDeletedList_RemovedFromDb()
    {
        await SoftDeleteAsync();

        var result = await _handler.HandleAsync(BaseCmd());

        Assert.True(result.IsDeleted);
        Assert.Null(await FindListAsync(_list.Id));
    }

    [Fact]
    public async Task Delete_NotSoftDeleted_ThrowsInvalidOperationException()
    {
        // List chưa soft delete → không được hard delete
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(BaseCmd()));

        Assert.Contains(_list.Id.ToString(), ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CASCADE
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_CascadesTo_Columns()
    {
        await _seed.AddColumnAsync(_list.Id, "Title", "Text", 0);
        await _seed.AddColumnAsync(_list.Id, "Status", "Choice", 1);
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        var cols = await _db.Columns.AsNoTracking()
            .Where(c => c.ListId == _list.Id).ToListAsync();
        Assert.Empty(cols);
    }

    [Fact]
    public async Task Delete_CascadesTo_ListItems_And_ItemValues()
    {
        var col = await _seed.AddColumnAsync(_list.Id, "Title", "Text", 0);
        var item = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { { col.Id, "Task A" } });
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        var items = await _db.ListItems.AsNoTracking()
            .Where(i => i.ListId == _list.Id).ToListAsync();
        var values = await _db.ItemValues.AsNoTracking()
            .Where(v => v.ItemId == item.Id).ToListAsync();
        Assert.Empty(items);
        Assert.Empty(values);
    }

    [Fact]
    public async Task Delete_CascadesTo_Views()
    {
        await _seed.AddViewAsync(_list.Id, _owner.Id, "All Items");
        await _seed.AddViewAsync(_list.Id, _owner.Id, "My Items");
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        var views = await _db.Views.AsNoTracking()
            .Where(v => v.ListId == _list.Id).ToListAsync();
        Assert.Empty(views);
    }

    [Fact]
    public async Task Delete_CascadesTo_Rules()
    {
        _db.Rules.Add(new RuleEntity
        {
            ListId = _list.Id,
            Name = "My Rule",
            IsActive = true,
            TriggerType = "ColumnChange",
            ActionsJson = """[{"type":"sendEmail"}]""",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        var rules = await _db.Rules.AsNoTracking()
            .Where(r => r.ListId == _list.Id).ToListAsync();
        Assert.Empty(rules);
    }

    [Fact]
    public async Task Delete_CascadesTo_DynamicForms()
    {
        await _seed.AddDynamicFormAsync(_list.Id, header: """{"elmType":"div"}""");
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        var forms = await _db.DynamicForms.AsNoTracking()
            .Where(f => f.ListId == _list.Id).ToListAsync();
        Assert.Empty(forms);
    }

    [Fact]
    public async Task Delete_CascadesTo_Permissions()
    {
        var user = await _seed.CreateUserAsync("Editor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = user.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        var perms = await _db.Permissions.AsNoTracking()
            .Where(p => p.ListId == _list.Id).ToListAsync();
        Assert.Empty(perms);
    }

    [Fact]
    public async Task Delete_CascadesTo_SharingLinks()
    {
        _db.SharingLinks.Add(new SharingLink
        {
            ListId = _list.Id,
            LinkToken = Guid.NewGuid().ToString("N"),
            Audience = "Anyone",
            PermissionLevel = "CanView",
            RequireSignIn = false,
            CreatedBy = _owner.Id,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        var links = await _db.SharingLinks.AsNoTracking()
            .Where(sl => sl.ListId == _list.Id).ToListAsync();
        Assert.Empty(links);
    }

    [Fact]
    public async Task Delete_FullList_AllRelatedEntitiesGone()
    {
        var col = await _seed.AddColumnAsync(_list.Id, "Title", "Text", 0);
        var item = await _seed.AddListItemAsync(_list.Id, _owner.Id,
            new Dictionary<int, string> { { col.Id, "Task A" } });
        await _seed.AddViewAsync(_list.Id, _owner.Id, "All Items");
        await _seed.AddDynamicFormAsync(_list.Id);
        _db.Rules.Add(new RuleEntity
        {
            ListId = _list.Id,
            Name = "Rule",
            IsActive = true,
            TriggerType = "ColumnChange",
            ActionsJson = """[{"type":"sendEmail"}]""",
            CreatedAt = DateTime.UtcNow
        });
        var editor = await _seed.CreateUserAsync("Editor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        _db.SharingLinks.Add(new SharingLink
        {
            ListId = _list.Id,
            LinkToken = Guid.NewGuid().ToString("N"),
            Audience = "Anyone",
            PermissionLevel = "CanView",
            RequireSignIn = false,
            CreatedBy = _owner.Id,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        Assert.Null(await FindListAsync(_list.Id));
        Assert.Empty(await _db.Columns.AsNoTracking().Where(c => c.ListId == _list.Id).ToListAsync());
        Assert.Empty(await _db.ListItems.AsNoTracking().Where(i => i.ListId == _list.Id).ToListAsync());
        Assert.Empty(await _db.ItemValues.AsNoTracking().Where(v => v.ItemId == item.Id).ToListAsync());
        Assert.Empty(await _db.Views.AsNoTracking().Where(v => v.ListId == _list.Id).ToListAsync());
        Assert.Empty(await _db.Rules.AsNoTracking().Where(r => r.ListId == _list.Id).ToListAsync());
        Assert.Empty(await _db.DynamicForms.AsNoTracking().Where(f => f.ListId == _list.Id).ToListAsync());
        Assert.Empty(await _db.Permissions.AsNoTracking().Where(p => p.ListId == _list.Id).ToListAsync());
        Assert.Empty(await _db.SharingLinks.AsNoTracking().Where(sl => sl.ListId == _list.Id).ToListAsync());
    }

    // ═════════════════════════════════════════════════════════════════════════
    // OTHER LISTS UNAFFECTED
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_OnlyTargetList_OtherListsUnchanged()
    {
        var otherList = await _seed.CreateListAsync(_owner.Id, "Other List");
        await _seed.AddColumnAsync(otherList.Id, "Title", "Text", 0);
        await SoftDeleteAsync();

        await _handler.HandleAsync(BaseCmd());

        Assert.NotNull(await FindListAsync(otherList.Id));
        var otherCols = await _db.Columns.AsNoTracking()
            .Where(c => c.ListId == otherList.Id).ToListAsync();
        Assert.Single(otherCols);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ListNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd();
        cmd.ListId = 99999;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_NonOwner_ThrowsUnauthorizedAccessException()
    {
        await SoftDeleteAsync();

        var stranger = await _seed.CreateUserAsync("Stranger");
        var cmd = BaseCmd();
        cmd.DeletedBy = stranger.Id;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("CanEditList")]
    [InlineData("CanEditItems")]
    [InlineData("CanView")]
    public async Task Access_AnyPermissionLevel_NonOwner_ThrowsUnauthorizedAccessException(string level)
    {
        await SoftDeleteAsync();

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
        cmd.DeletedBy = user.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }
}