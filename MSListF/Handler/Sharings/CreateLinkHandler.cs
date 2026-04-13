using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Sharing.CreateLink;
using MSListF.DBContext;
using MSListF.Entities;

namespace MSListF.Handler.Sharings;

public class CreateLinkHandler
{
    // Base URL để build ShareUrl trả về client
    private const string ShareBaseUrl = "https://yourdomain.com/share";

    private readonly MSListContext _db;

    public CreateLinkHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<CreateLinkResult> HandleAsync(CreateLinkCommand cmd,
                                                    CancellationToken ct = default)
    {
        await ValidateListAsync(cmd.ListId, cmd.CreatedBy, ct);

        var link = await CreateSharingLinkAsync(cmd, ct);

        var permissionsGranted = await GrantPermissionsAsync(cmd, ct);

        await _db.SaveChangesAsync(ct);

        return new CreateLinkResult
        {
            SharingLinkId = link.Id,
            LinkToken = link.LinkToken,
            ShareUrl = $"{ShareBaseUrl}/{link.LinkToken}",
            PermissionsGranted = permissionsGranted
        };
    }

    // ── Validate ──────────────────────────────────────────────────────────────

    private async Task ValidateListAsync(int listId, int userId, CancellationToken ct)
    {
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {listId} not found.");

        // Chỉ owner hoặc người có canedit items đổ lên mới được tạo sharing link
        var hasAccess = list.OwnerId == userId
            || await _db.Permissions
                .AsNoTracking()
                .AnyAsync(p => p.ListId == listId
                            && p.UserId == userId
                            && (p.PermissionLevel == nameof(LinkPermissionLevel.CanEditItems)
                                || p.PermissionLevel == nameof(LinkPermissionLevel.CanEditList))
                            && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to share list {listId}.");
    }

    // ── SharingLink ───────────────────────────────────────────────────────────

    private async Task<SharingLink> CreateSharingLinkAsync(CreateLinkCommand cmd,
                                                            CancellationToken ct)
    {
        var link = new SharingLink
        {
            ListId = cmd.ListId,
            LinkToken = GenerateToken(),
            Audience = cmd.Audience.ToString(),
            PermissionLevel = cmd.PermissionLevel.ToString(),
            RequireSignIn = cmd.RequireSignIn,
            PasswordHash = HashPassword(cmd.PlainTextPassword),
            ExpiresAt = cmd.ExpiresAt,
            CreatedBy = cmd.CreatedBy,
            CreatedAt = DateTime.UtcNow
        };

        _db.SharingLinks.Add(link);
        await _db.SaveChangesAsync(ct); // flush để có link.Id thật

        return link;
    }

    // ── Permission ────────────────────────────────────────────────────────────

    private async Task<List<SpecificPersonResult>> GrantPermissionsAsync(
        CreateLinkCommand cmd, CancellationToken ct)
    {
        if (cmd.Audience != LinkAudience.SpecificPeople || cmd.Emails.Count == 0)
            return new();

        // Load tất cả user match email trong một query
        var emails = cmd.Emails.Select(e => e.Trim().ToLower()).Distinct().ToList();

        var users = await _db.Users
            .AsNoTracking()
            .Where(u => emails.Contains(u.Email.ToLower()))
            .ToListAsync(ct);

        // Load permissions hiện có của những user này trên list
        var userIds = users.Select(u => u.Id).ToList();
        var existingPerms = await _db.Permissions
            .Where(p => p.ListId == cmd.ListId && userIds.Contains(p.UserId))
            .ToListAsync(ct);

        var existingMap = existingPerms.ToDictionary(p => p.UserId);
        var permLevel = cmd.PermissionLevel.ToString();
        var results = new List<SpecificPersonResult>();

        foreach (var user in users)
        {
            if (existingMap.TryGetValue(user.Id, out var existing))
            {
                // Update permission level mới
                existing.PermissionLevel = permLevel;
                existing.GrantedBy = cmd.CreatedBy;
                existing.GrantedAt = DateTime.UtcNow;
                existing.ExpiresAt = cmd.ExpiresAt;

                results.Add(new SpecificPersonResult
                {
                    Email = user.Email,
                    UserId = user.Id,
                    IsNewPermission = false
                });
            }
            else
            {
                // Tạo permission mới
                _db.Permissions.Add(new Permission
                {
                    ListId = cmd.ListId,
                    UserId = user.Id,
                    PermissionLevel = permLevel,
                    GrantedBy = cmd.CreatedBy,
                    GrantedAt = DateTime.UtcNow,
                    ExpiresAt = cmd.ExpiresAt
                });

                results.Add(new SpecificPersonResult
                {
                    Email = user.Email,
                    UserId = user.Id,
                    IsNewPermission = true
                });
            }
        }

        var notFound = emails.Except(users.Select(u => u.Email.ToLower())).ToList();
        if (notFound.Count > 0)
            throw new InvalidOperationException(
                $"Users not found for emails: {string.Join(", ", notFound)}");

        return results;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string GenerateToken() =>
        Convert.ToBase64String(Guid.NewGuid().ToByteArray())
            .Replace("/", "_")
            .Replace("+", "-")
            .TrimEnd('=');

    private static string? HashPassword(string? plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText))
            return null;

        return BCrypt.Net.BCrypt.HashPassword(plainText, workFactor: 12);
    }
}