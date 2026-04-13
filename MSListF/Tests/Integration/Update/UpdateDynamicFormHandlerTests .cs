using Microsoft.EntityFrameworkCore;
using MSListF.Commands.DynamicForm.UpdateDynamicForm;
using MSListF.Entities;
using MSListF.Handler.DynamicForms;
using MSListF.Tests.Infrastructure;
using Xunit;

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class UpdateDynamicFormHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private UpdateDynamicFormHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private MSListF.Entities.DynamicForm _form = default!;

    public UpdateDynamicFormHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new UpdateDynamicFormHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _form = await _seed.AddDynamicFormAsync(_list.Id);
    }

    public async Task DisposeAsync()
    {
        await _db.DynamicForms.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private UpdateDynamicFormCommand BaseCmd() => new()
    {
        FormId = _form.Id,
        UpdatedBy = _owner.Id
    };

    // ═════════════════════════════════════════════════════════════════════════
    // FIELDS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Update_HeaderFormattingJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.HeaderFormattingJson = """{"elmType":"div","style":{"font-size":"18px"}}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.HeaderFormattingJson, result.HeaderFormattingJson);
        var form = await _db.DynamicForms.FindAsync(_form.Id);
        Assert.Equal(cmd.HeaderFormattingJson, form!.HeaderFormattingJson);
    }

    [Fact]
    public async Task Update_BodyFormattingJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.BodyFormattingJson = """{"elmType":"div","children":[]}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.BodyFormattingJson, result.BodyFormattingJson);
        var form = await _db.DynamicForms.FindAsync(_form.Id);
        Assert.Equal(cmd.BodyFormattingJson, form!.BodyFormattingJson);
    }

    [Fact]
    public async Task Update_FooterFormattingJson_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.FooterFormattingJson = """{"elmType":"div","style":{"color":"gray"}}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.FooterFormattingJson, result.FooterFormattingJson);
        var form = await _db.DynamicForms.FindAsync(_form.Id);
        Assert.Equal(cmd.FooterFormattingJson, form!.FooterFormattingJson);
    }

    [Fact]
    public async Task Update_AllFields_PersistedCorrectly()
    {
        var cmd = BaseCmd();
        cmd.HeaderFormattingJson = """{"elmType":"div","style":{"font-weight":"bold"}}""";
        cmd.BodyFormattingJson = """{"elmType":"div","children":[{"elmType":"span"}]}""";
        cmd.FooterFormattingJson = """{"elmType":"div","style":{"color":"gray"}}""";

        var result = await _handler.HandleAsync(cmd);

        Assert.Equal(cmd.HeaderFormattingJson, result.HeaderFormattingJson);
        Assert.Equal(cmd.BodyFormattingJson, result.BodyFormattingJson);
        Assert.Equal(cmd.FooterFormattingJson, result.FooterFormattingJson);
    }

    [Fact]
    public async Task Update_AllFields_ToNull_Allowed()
    {
        // Seed với giá trị sẵn
        _form.HeaderFormattingJson = """{"elmType":"div"}""";
        _form.BodyFormattingJson = """{"elmType":"div"}""";
        _form.FooterFormattingJson = """{"elmType":"div"}""";
        await _db.SaveChangesAsync();

        // Update với tất cả null
        await _handler.HandleAsync(BaseCmd());

        var form = await _db.DynamicForms.FindAsync(_form.Id);
        Assert.Null(form!.HeaderFormattingJson);
        Assert.Null(form.BodyFormattingJson);
        Assert.Null(form.FooterFormattingJson);
    }

    [Fact]
    public async Task Update_ModifiedAt_IsUpdated()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);

        var result = await _handler.HandleAsync(BaseCmd());

        Assert.True(result.ModifiedAt > before);
        var form = await _db.DynamicForms.FindAsync(_form.Id);
        Assert.True(form!.ModifiedAt > before);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_FormNotFound_ThrowsInvalidOperationException()
    {
        var cmd = BaseCmd();
        cmd.FormId = 99999;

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

        var cmd = BaseCmd();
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

        var cmd = BaseCmd();
        cmd.UpdatedBy = user.Id;
        cmd.BodyFormattingJson = """{"elmType":"div"}""";

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.FormId > 0);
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

        var cmd = BaseCmd();
        cmd.UpdatedBy = editor.Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }
}