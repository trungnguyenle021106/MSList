using Microsoft.EntityFrameworkCore;
using MSListF.Commands.List.DeleteList;
using MSListF.DBContext;

namespace MSListF.Handler.Lists;

public class DeleteListHandler
{
    private readonly MSListContext _db;

    public DeleteListHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<DeleteListResult> HandleAsync(DeleteListCommand cmd,
                                                     CancellationToken ct = default)
    {
        await ValidateAccessAsync(cmd.ListId, cmd.DeletedBy, ct);

        await _db.Lists
            .Where(l => l.Id == cmd.ListId)
            .ExecuteDeleteAsync(ct);

        return new DeleteListResult
        {
            ListId = cmd.ListId,
            IsDeleted = true
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int userId, CancellationToken ct)
    {
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listId, ct)
            ?? throw new InvalidOperationException($"List {listId} not found.");

        if (list.OwnerId != userId)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to delete list {listId}.");

        if (!list.IsDeleted)
            throw new InvalidOperationException(
                $"List {listId} must be soft deleted before it can be permanently deleted.");
    }
}