using Microsoft.EntityFrameworkCore;
using MSListF.Commands.View.CreateView;
using MSListF.Entities;
using MSListF.Handler.Views;
using MSListF.Tests.Infrastructure;
using System.Text.Json;
using Xunit; // Đã đổi namespace

namespace MSListF.Tests.Integration;

[Collection(Collections.MsSql)]
public class CreateViewHandlerTests : IAsyncLifetime
{
    private readonly MsSqlContainerFixture _fixture;
    private MSListF.DBContext.MSListContext _db = default!;
    private TestDataBuilder _seed = default!;
    private CreateViewHandler _handler = default!;

    private User _owner = default!;
    private ListEntity _list = default!;
    private Column _textCol = default!;
    private Column _dateCol1 = default!;
    private Column _dateCol2 = default!;

    public CreateViewHandlerTests(MsSqlContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _db = _fixture.CreateContext();
        _seed = new TestDataBuilder(_db);
        _handler = new CreateViewHandler(_db);

        _owner = await _seed.CreateUserAsync("Owner");
        _list = await _seed.CreateListAsync(_owner.Id);
        _textCol = await _seed.AddColumnAsync(_list.Id, "Title", "Text", 0);
        _dateCol1 = await _seed.AddColumnAsync(_list.Id, "Start", "DateTime", 1);
        _dateCol2 = await _seed.AddColumnAsync(_list.Id, "End", "DateTime", 2);
    }

    public async Task DisposeAsync()
    {
        await _db.Views.ExecuteDeleteAsync();
        await _db.Permissions.ExecuteDeleteAsync();
        await _db.Columns.ExecuteDeleteAsync();
        await _db.Lists.ExecuteDeleteAsync();
        await _db.Users.ExecuteDeleteAsync();
        await _db.DisposeAsync();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // LIST VIEW
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task List_ValidCommand_CreatesViewWithNullConfig()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "My List View",
            ViewType = ViewType.List,
            IsPublic = false
        };

        var result = await _handler.HandleAsync(cmd);

        Assert.True(result.ViewId > 0);
        Assert.Equal("My List View", result.Name);
        Assert.Equal("List", result.ViewType);
        Assert.False(result.IsPublic);

        var view = await _db.Views.FindAsync(result.ViewId);
        Assert.NotNull(view);
        Assert.Null(view.ConfigJson);
        Assert.Equal(_owner.Id, view.OwnerId);
        Assert.Equal(_list.Id, view.ListId);
    }

    [Fact]
    public async Task List_PublicView_PersistedCorrectly()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Public List View",
            ViewType = ViewType.List,
            IsPublic = true
        };

        var result = await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(result.ViewId);
        Assert.NotNull(view);
        Assert.True(view.IsPublic);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // GALLERY VIEW
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Gallery_ValidCommand_CreatesViewWithNullConfig()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "My Gallery",
            ViewType = ViewType.Gallery,
            IsPublic = false
        };

        var result = await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(result.ViewId);
        Assert.NotNull(view);
        Assert.Equal("Gallery", view.ViewType);
        Assert.Null(view.ConfigJson);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CALENDAR VIEW
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Calendar_ValidCommand_CreatesViewWithConfigJson()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "My Calendar",
            ViewType = ViewType.Calendar,
            IsPublic = false,
            CalendarConfig = new()
            {
                DefaultLayout = CalendarLayout.Week,
                StartDateColumnId = _dateCol1.Id,
                EndDateColumnId = _dateCol2.Id,
                TitleColumnId = _textCol.Id
            }
        };

        var result = await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(result.ViewId);
        Assert.NotNull(view);
        Assert.Equal("Calendar", view.ViewType);
        Assert.NotNull(view.ConfigJson);

        var config = JsonSerializer.Deserialize<CalendarConfigDto>(view.ConfigJson!);
        Assert.NotNull(config);
        Assert.Equal(CalendarLayout.Week, config.DefaultLayout);
        Assert.Equal(_dateCol1.Id, config.StartDateColumnId);
        Assert.Equal(_dateCol2.Id, config.EndDateColumnId);
        Assert.Equal(_textCol.Id, config.TitleColumnId);
    }

    [Fact]
    public async Task Calendar_AllLayouts_PersistedCorrectly()
    {
        foreach (var layout in Enum.GetValues<CalendarLayout>())
        {
            var cmd = new CreateViewCommand
            {
                ListId = _list.Id,
                CreatedBy = _owner.Id,
                Name = $"Calendar {layout}",
                ViewType = ViewType.Calendar,
                CalendarConfig = new()
                {
                    DefaultLayout = layout,
                    StartDateColumnId = _dateCol1.Id,
                    EndDateColumnId = _dateCol2.Id
                }
            };

            var result = await _handler.HandleAsync(cmd);
            var view = await _db.Views.FindAsync(result.ViewId);
            Assert.NotNull(view);
            var config = JsonSerializer.Deserialize<CalendarConfigDto>(view.ConfigJson!);
            Assert.Equal(layout, config!.DefaultLayout);
        }
    }

    [Fact]
    public async Task Calendar_MissingConfig_ThrowsArgumentException()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad Calendar",
            ViewType = ViewType.Calendar
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("CalendarConfig", ex.Message);
    }

    [Fact]
    public async Task Calendar_MissingStartDateColumnId_ThrowsArgumentException()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad Calendar",
            ViewType = ViewType.Calendar,
            CalendarConfig = new()
            {
                StartDateColumnId = 0,
                EndDateColumnId = _dateCol2.Id
            }
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("StartDateColumnId", ex.Message);
    }

    [Fact]
    public async Task Calendar_NonDateTimeStartColumn_ThrowsInvalidOperationException()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad Calendar",
            ViewType = ViewType.Calendar,
            CalendarConfig = new()
            {
                StartDateColumnId = _textCol.Id,
                EndDateColumnId = _dateCol2.Id
            }
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("DateTime", ex.Message);
    }

    [Fact]
    public async Task Calendar_ColumnNotInList_ThrowsInvalidOperationException()
    {
        var otherList = await _seed.CreateListAsync(_owner.Id, "Other");
        var otherDate = await _seed.AddColumnAsync(otherList.Id, "Other Date", "DateTime", 0);

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad Calendar",
            ViewType = ViewType.Calendar,
            CalendarConfig = new()
            {
                StartDateColumnId = otherDate.Id,
                EndDateColumnId = _dateCol2.Id
            }
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(otherDate.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Calendar_InvalidSubheadingColumnId_ThrowsInvalidOperationException()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad Calendar",
            ViewType = ViewType.Calendar,
            CalendarConfig = new()
            {
                StartDateColumnId = _dateCol1.Id,
                EndDateColumnId = _dateCol2.Id,
                SubheadingColumnId = 99999
            }
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // BOARD VIEW
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Board_ValidCommand_CreatesViewWithConfigJson()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "My Board",
            ViewType = ViewType.Board,
            IsPublic = false,
            BoardConfig = new() { GroupByColumnId = _textCol.Id }
        };

        var result = await _handler.HandleAsync(cmd);

        var view = await _db.Views.FindAsync(result.ViewId);
        Assert.NotNull(view);
        Assert.Equal("Board", view.ViewType);
        Assert.NotNull(view.ConfigJson);

        var config = JsonSerializer.Deserialize<BoardConfigDto>(view.ConfigJson!);
        Assert.Equal(_textCol.Id, config!.GroupByColumnId);
    }

    [Fact]
    public async Task Board_MissingConfig_ThrowsArgumentException()
    {
        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad Board",
            ViewType = ViewType.Board
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("BoardConfig", ex.Message);
    }

    [Fact]
    public async Task Board_ColumnNotInList_ThrowsInvalidOperationException()
    {
        var otherList = await _seed.CreateListAsync(_owner.Id, "Other");
        var otherCol = await _seed.AddColumnAsync(otherList.Id, "Other Col", "Text", 0);

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = _owner.Id,
            Name = "Bad Board",
            ViewType = ViewType.Board,
            BoardConfig = new() { GroupByColumnId = otherCol.Id }
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(otherCol.Id.ToString(), ex.Message);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // VALIDATE ACCESS
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Access_ListNotFound_ThrowsInvalidOperationException()
    {
        var cmd = new CreateViewCommand
        {
            ListId = 99999,
            CreatedBy = _owner.Id,
            Name = "Bad",
            ViewType = ViewType.List
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(cmd));
        Assert.Contains("99999", ex.Message);
    }

    [Fact]
    public async Task Access_UserWithNoPermission_ThrowsUnauthorizedAccessException()
    {
        var stranger = await _seed.CreateUserAsync("Stranger");

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = stranger.Id,
            Name = "Bad",
            ViewType = ViewType.List,
            IsPublic = false
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
        Assert.Contains(stranger.Id.ToString(), ex.Message);
    }

    [Fact]
    public async Task Access_UserWithCanViewPermission_CanCreatePrivateView()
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

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = viewer.Id,
            Name = "Viewer Private View",
            ViewType = ViewType.List,
            IsPublic = false
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.ViewId > 0);
    }

    [Fact]
    public async Task Access_UserWithCanViewPermission_CannotCreatePublicView()
    {
        var viewer = await _seed.CreateUserAsync("Viewer2");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = viewer.Id,
            PermissionLevel = "CanView",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = viewer.Id,
            Name = "Viewer Public View",
            ViewType = ViewType.List,
            IsPublic = true
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task Access_UserWithCanEditItemsPermission_CannotCreatePublicView()
    {
        var editor = await _seed.CreateUserAsync("ItemEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditItems",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = editor.Id,
            Name = "Editor Public View",
            ViewType = ViewType.List,
            IsPublic = true
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }

    [Fact]
    public async Task Access_UserWithCanEditListPermission_CanCreatePublicView()
    {
        var editor = await _seed.CreateUserAsync("ListEditor");
        _db.Permissions.Add(new Permission
        {
            ListId = _list.Id,
            UserId = editor.Id,
            PermissionLevel = "CanEditList",
            GrantedBy = _owner.Id,
            GrantedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = editor.Id,
            Name = "Editor Public View",
            ViewType = ViewType.List,
            IsPublic = true
        };

        var result = await _handler.HandleAsync(cmd);
        Assert.True(result.ViewId > 0);
        Assert.True(result.IsPublic);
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

        var cmd = new CreateViewCommand
        {
            ListId = _list.Id,
            CreatedBy = editor.Id,
            Name = "Bad",
            ViewType = ViewType.List
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _handler.HandleAsync(cmd));
    }
}