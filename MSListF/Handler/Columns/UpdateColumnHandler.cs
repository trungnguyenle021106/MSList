using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Column.UpdateColumn;
using MSListF.DBContext;
using System.Text.RegularExpressions;

namespace MSListF.Handler.Columns;

public class UpdateColumnHandler
{
    private readonly MSListContext _db;

    public UpdateColumnHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpdateColumnResult> HandleAsync(UpdateColumnCommand cmd,
                                                       CancellationToken ct = default)
    {
        var column = await ValidateAccessAsync(cmd.ColumnId, cmd.UpdatedBy, ct);

        column.Name = cmd.Name.Trim();
        column.InternalName = GenerateInternalName(cmd.Name);
        column.Description = cmd.Description;
        column.ColumnType = cmd.ColumnType;
        column.DisplayOrder = cmd.DisplayOrder;
        column.IsRequired = cmd.IsRequired;
        column.IsUnique = cmd.IsUnique;
        column.IsIndexed = cmd.IsIndexed;
        column.DefaultWidth = cmd.DefaultWidth;
        column.DefaultValueJson = cmd.DefaultValueJson;
        column.SettingsJson = cmd.SettingsJson;
        column.ValidationJson = cmd.ValidationJson;
        column.FormulaJson = cmd.FormulaJson;
        column.ColumnFormattingJson = cmd.ColumnFormattingJson;

        await _db.SaveChangesAsync(ct);

        return new UpdateColumnResult
        {
            ColumnId = column.Id,
            Name = column.Name,
            ColumnType = column.ColumnType,
            DisplayOrder = column.DisplayOrder,
            IsRequired = column.IsRequired,
            IsUnique = column.IsUnique,
            IsIndexed = column.IsIndexed
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task<MSListF.Entities.Column> ValidateAccessAsync(
        int columnId, int userId, CancellationToken ct)
    {
        var column = await _db.Columns
            .Include(c => c.List)
            .FirstOrDefaultAsync(c => c.Id == columnId, ct)
            ?? throw new InvalidOperationException($"Column {columnId} not found.");

        if (column.List.IsDeleted)
            throw new InvalidOperationException($"List {column.ListId} not found.");

        if (column.List.OwnerId == userId)
            return column;

        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == column.ListId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to update column {columnId}.");

        return column;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string GenerateInternalName(string name)
    {
        var lower = name.Trim().ToLower();
        var cleaned = Regex.Replace(lower, @"[^a-z0-9\s]", "");
        return Regex.Replace(cleaned.Trim(), @"\s+", "_");
    }
}