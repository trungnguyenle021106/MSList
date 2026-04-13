using Microsoft.EntityFrameworkCore;
using MSListF.Commands.View.CreateView;
using MSListF.DBContext;
using MSListF.Entities;
using System.Text.Json;

namespace MSListF.Handler.Views;

public class CreateViewHandler
{
    private readonly MSListContext _db;

    public CreateViewHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<CreateViewResult> HandleAsync(CreateViewCommand cmd,
                                                    CancellationToken ct = default)
    {
        await ValidateAccessAsync(cmd, ct);
        await ValidateConfigAsync(cmd, ct);

        var view = BuildView(cmd);
        _db.Views.Add(view);
        await _db.SaveChangesAsync(ct);

        return new CreateViewResult
        {
            ViewId = view.Id,
            Name = view.Name,
            ViewType = view.ViewType,
            IsPublic = view.IsPublic
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(CreateViewCommand cmd, CancellationToken ct)
    {
        // 1. Kiểm tra List tồn tại
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == cmd.ListId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {cmd.ListId} not found.");

        // 2. Nếu là Owner thì cho qua luôn (Early Return)
        if (list.OwnerId == cmd.CreatedBy) return;

        // 3. Lấy quyền của User (Dùng ?? throw để phá if null)
        var permission = await _db.Permissions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ListId == cmd.ListId
                                   && p.UserId == cmd.CreatedBy
                                   && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct)
            ?? throw new UnauthorizedAccessException($"User {cmd.CreatedBy} does not have access to list {cmd.ListId}.");

        // 4. Guard Clause: Nếu tạo public view mà không có quyền CanEditList
        if (cmd.IsPublic && permission.PermissionLevel != "CanEditList")
        {
            throw new UnauthorizedAccessException($"User {cmd.CreatedBy} does not have permission to create public views on list {cmd.ListId}.");
        }
    }

    // ── Validate config ───────────────────────────────────────────────────────

    private async Task ValidateConfigAsync(CreateViewCommand cmd, CancellationToken ct)
    {
        switch (cmd.ViewType)
        {
            case ViewType.Calendar:
                ValidateCalendarConfig(cmd.CalendarConfig);
                await ValidateCalendarColumnsAsync(cmd, ct);
                break;

            case ViewType.Board:
                ValidateBoardConfig(cmd.BoardConfig);
                await ValidateBoardColumnAsync(cmd, ct);
                break;

            case ViewType.List:
            case ViewType.Gallery:
                break;
        }
    }

    private static void ValidateCalendarConfig(CalendarConfigDto? config)
    {
        if (config is null)
            throw new ArgumentException("Calendar view requires CalendarConfig.");

        if (config.StartDateColumnId == 0)
            throw new ArgumentException("Calendar view requires StartDateColumnId.");

        if (config.EndDateColumnId == 0)
            throw new ArgumentException("Calendar view requires EndDateColumnId.");
    }

    private static void ValidateBoardConfig(BoardConfigDto? config)
    {
        if (config is null)
            throw new ArgumentException("Board view requires BoardConfig.");

        if (config.GroupByColumnId == 0)
            throw new ArgumentException("Board view requires GroupByColumnId.");
    }

    private async Task ValidateCalendarColumnsAsync(CreateViewCommand cmd, CancellationToken ct)
    {
        var config = cmd.CalendarConfig!;
        var columnIds = new HashSet<int> { config.StartDateColumnId, config.EndDateColumnId };

        if (config.TitleColumnId.HasValue) columnIds.Add(config.TitleColumnId.Value);
        if (config.SubheadingColumnId.HasValue) columnIds.Add(config.SubheadingColumnId.Value);

        var validColumns = await _db.Columns
            .AsNoTracking()
            .Where(c => c.ListId == cmd.ListId && columnIds.Contains(c.Id))
            .Select(c => new { c.Id, c.ColumnType })
            .ToListAsync(ct);

        var validMap = validColumns.ToDictionary(c => c.Id, c => c.ColumnType);

        // StartDate và EndDate phải tồn tại và phải là DateTime column
        foreach (var id in new[] { config.StartDateColumnId, config.EndDateColumnId })
        {
            if (!validMap.TryGetValue(id, out var colType))
                throw new InvalidOperationException(
                    $"Column {id} not found in list {cmd.ListId}.");

            if (colType != "DateTime")
                throw new InvalidOperationException(
                    $"Column {id} must be a DateTime column for calendar view.");
        }

        // TitleColumnId và SubheadingColumnId chỉ cần thuộc list, không ép kiểu
        if (config.TitleColumnId.HasValue && !validMap.ContainsKey(config.TitleColumnId.Value))
            throw new InvalidOperationException(
                $"Column {config.TitleColumnId} not found in list {cmd.ListId}.");

        if (config.SubheadingColumnId.HasValue && !validMap.ContainsKey(config.SubheadingColumnId.Value))
            throw new InvalidOperationException(
                $"Column {config.SubheadingColumnId} not found in list {cmd.ListId}.");
    }

    private async Task ValidateBoardColumnAsync(CreateViewCommand cmd, CancellationToken ct)
    {
        var config = cmd.BoardConfig!;

        var exists = await _db.Columns
            .AsNoTracking()
            .AnyAsync(c => c.Id == config.GroupByColumnId && c.ListId == cmd.ListId, ct);

        if (!exists)
            throw new InvalidOperationException(
                $"Column {config.GroupByColumnId} not found in list {cmd.ListId}.");
    }

    // ── Build entity ──────────────────────────────────────────────────────────

    private static Entities.ViewEntity BuildView(CreateViewCommand cmd) => new()
    {
        ListId = cmd.ListId,
        Name = cmd.Name.Trim(),
        ViewType = cmd.ViewType.ToString(),
        IsPublic = cmd.IsPublic,
        OwnerId = cmd.CreatedBy,
        ConfigJson = BuildConfigJson(cmd),
        CreatedAt = DateTime.UtcNow
    };

    private static string? BuildConfigJson(CreateViewCommand cmd) =>
        cmd.ViewType switch
        {
            ViewType.Calendar => JsonSerializer.Serialize(cmd.CalendarConfig),
            ViewType.Board => JsonSerializer.Serialize(cmd.BoardConfig),
            _ => null
        };
}