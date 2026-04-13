using Microsoft.EntityFrameworkCore;
using MSListF.Commands.DynamicForm.UpdateDynamicForm;
using MSListF.DBContext;

namespace MSListF.Handler.DynamicForms;

public class UpdateDynamicFormHandler
{
    private readonly MSListContext _db;

    public UpdateDynamicFormHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpdateDynamicFormResult> HandleAsync(UpdateDynamicFormCommand cmd,
                                                            CancellationToken ct = default)
    {
        var form = await ValidateAccessAsync(cmd.FormId, cmd.UpdatedBy, ct);

        form.HeaderFormattingJson = cmd.HeaderFormattingJson;
        form.BodyFormattingJson = cmd.BodyFormattingJson;
        form.FooterFormattingJson = cmd.FooterFormattingJson;
        form.ModifiedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return new UpdateDynamicFormResult
        {
            FormId = form.Id,
            HeaderFormattingJson = form.HeaderFormattingJson,
            BodyFormattingJson = form.BodyFormattingJson,
            FooterFormattingJson = form.FooterFormattingJson,
            ModifiedAt = form.ModifiedAt
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task<MSListF.Entities.DynamicForm> ValidateAccessAsync(
        int formId, int userId, CancellationToken ct)
    {
        var form = await _db.DynamicForms
            .Include(f => f.List)
            .FirstOrDefaultAsync(f => f.Id == formId, ct)
            ?? throw new InvalidOperationException($"DynamicForm {formId} not found.");

        if (form.List.IsDeleted)
            throw new InvalidOperationException($"List {form.ListId} not found.");

        // Owner của list
        if (form.List.OwnerId == userId)
            return form;

        // CanEditList hoặc CanEditItems
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == form.ListId
                        && p.UserId == userId
                        && (p.PermissionLevel == "CanEditList"
                         || p.PermissionLevel == "CanEditItems")
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to update form {formId}.");

        return form;
    }
}