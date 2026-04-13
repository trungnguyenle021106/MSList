using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.UserName)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(u => u.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(u => u.DisplayName)
            .HasMaxLength(256);

        builder.Property(u => u.PhotoUrl)
            .HasColumnType("nvarchar(max)");

        builder.Property(u => u.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        // Navigation: one User -> many Lists (as Owner)
        builder.HasMany(u => u.OwnedLists)
            .WithOne(l => l.Owner)
            .HasForeignKey(l => l.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many ListItems (CreatedBy)
        builder.HasMany(u => u.CreatedItems)
            .WithOne(li => li.CreatedByUser)
            .HasForeignKey(li => li.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many ListItems (ModifiedBy)
        builder.HasMany(u => u.ModifiedItems)
            .WithOne(li => li.ModifiedByUser)
            .HasForeignKey(li => li.ModifiedBy)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many ListItems (DeletedBy)
        builder.HasMany(u => u.DeletedItems)
            .WithOne(li => li.DeletedByUser)
            .HasForeignKey(li => li.DeletedBy)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many Views (Owner)
        builder.HasMany(u => u.Views)
            .WithOne(v => v.Owner)
            .HasForeignKey(v => v.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many Comments
        builder.HasMany(u => u.Comments)
            .WithOne(c => c.User)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many Permissions
        builder.HasMany(u => u.Permissions)
            .WithOne(p => p.User)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many SharingLinks (CreatedBy)
        builder.HasMany(u => u.SharingLinks)
            .WithOne(sl => sl.CreatedByUser)
            .HasForeignKey(sl => sl.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one User -> many ListTemplates (CreatedBy)
        builder.HasMany(u => u.ListTemplates)
            .WithOne(lt => lt.CreatedByUser)
            .HasForeignKey(lt => lt.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
