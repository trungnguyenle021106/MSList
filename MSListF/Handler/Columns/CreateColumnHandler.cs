using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Column.CreateColumn;
using MSListF.DBContext;
using MSListF.Entities;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MSListF.Handler.Columns;

public class CreateColumnHandler
{
    private readonly MSListContext _db;

    public CreateColumnHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<CreateColumnResult> HandleAsync(CreateColumnCommand cmd,
                                                      CancellationToken ct = default)
    {
        await ValidateAccessAsync(cmd.ListId, cmd.CreatedBy, ct);
        ValidateSettings(cmd);

        var column = BuildColumn(cmd);
        _db.Columns.Add(column);
        await _db.SaveChangesAsync(ct);

        return new CreateColumnResult
        {
            ColumnId = column.Id,
            Name = column.Name,
            ColumnType = column.ColumnType,
            DisplayOrder = column.DisplayOrder
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int userId, CancellationToken ct)
    {
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {listId} not found.");

        if (list.OwnerId == userId)
            return;

        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to create columns on list {listId}.");
    }

    // ── Validate settings ─────────────────────────────────────────────────────

    private static void ValidateSettings(CreateColumnCommand cmd)
    {
        switch (cmd.ColumnType)
        {
            case ColumnType.Choice:
                if (cmd.ChoiceSettings == null)
                    throw new ArgumentException("Choice column requires ChoiceSettings.");
                if (cmd.ChoiceSettings.Choices.Count == 0)
                    throw new ArgumentException("Choice column requires at least one choice.");
                break;

            case ColumnType.Lookup:
                var lookup = cmd.LookupSettings; // Gán biến ngắn cho dễ nhìn
                if (lookup == null)
                    throw new ArgumentException("Lookup column requires LookupSettings.");
                if (lookup.SourceListId == 0)
                    throw new ArgumentException("Lookup column requires SourceListId.");
                if (string.IsNullOrWhiteSpace(lookup.SourceColumnName))
                    throw new ArgumentException("Lookup column requires SourceColumnName.");
                break;

            case ColumnType.Number:
                var num = cmd.NumberSettings;
                // Dùng ?. để check nhanh, không cần "not null"
                if (num?.MinValue > num?.MaxValue)
                    throw new ArgumentException("MinValue cannot be greater than MaxValue.");
                break;

            case ColumnType.Text:
                if (cmd.TextSettings?.MaxCharacters <= 0)
                    throw new ArgumentException("MaxCharacters must be greater than 0.");
                break;
        }
    }

    // ── Build entity ──────────────────────────────────────────────────────────

    private static Column BuildColumn(CreateColumnCommand cmd) => new()
    {
        ListId = cmd.ListId,
        Name = cmd.Name.Trim(),
        InternalName = GenerateInternalName(cmd.Name),
        Description = cmd.Description,
        ColumnType = cmd.ColumnType.ToString(),
        DisplayOrder = cmd.DisplayOrder,
        IsRequired = cmd.IsRequired,
        IsUnique = cmd.IsUnique,
        IsIndexed = false,
        DefaultValueJson = cmd.DefaultValueJson,
        SettingsJson = BuildSettingsJson(cmd),
        ValidationJson = cmd.ValidationJson,
        FormulaJson = cmd.FormulaJson,
        CreatedAt = DateTime.UtcNow
    };

    private static string GenerateInternalName(string name)
    {
        // "Due Date" → "due_date", "Title 2" → "title_2"
        var lower = name.Trim().ToLower();
        var cleaned = Regex.Replace(lower, @"[^a-z0-9\s]", "");
        return Regex.Replace(cleaned.Trim(), @"\s+", "_");
    }

    private static string? BuildSettingsJson(CreateColumnCommand cmd) =>
        cmd.ColumnType switch
        {
            ColumnType.Text => cmd.TextSettings is null
                                            ? null
                                            : JsonSerializer.Serialize(cmd.TextSettings),
            ColumnType.MultilineText => cmd.MultilineTextSettings is null
                                            ? null
                                            : JsonSerializer.Serialize(cmd.MultilineTextSettings),
            ColumnType.Choice => JsonSerializer.Serialize(cmd.ChoiceSettings),
            ColumnType.Number => cmd.NumberSettings is null
                                            ? null
                                            : JsonSerializer.Serialize(cmd.NumberSettings),
            ColumnType.DateTime => cmd.DateTimeSettings is null
                                            ? null
                                            : JsonSerializer.Serialize(cmd.DateTimeSettings),
            ColumnType.PersonOrGroup => cmd.PersonOrGroupSettings is null
                                            ? null
                                            : JsonSerializer.Serialize(cmd.PersonOrGroupSettings),
            ColumnType.Lookup => JsonSerializer.Serialize(cmd.LookupSettings),
            // YesNo, Hyperlink, Image, AverageRating không có settings riêng
            _ => null
        };
}