using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class ListItemConfiguration : IEntityTypeConfiguration<ListItem>
{
    public void Configure(EntityTypeBuilder<ListItem> builder)
    {
        builder.ToTable("ListItems");

        builder.HasKey(li => li.Id);

        builder.Property(li => li.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        builder.Property(li => li.ModifiedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        builder.Property(li => li.IsDeleted)
            .HasDefaultValue(false);

        builder.Property(li => li.DeletedAt)
            .HasColumnType("datetime2");

        // Navigation: one ListItem -> many ItemValues (cascade delete)
        builder.HasMany(li => li.ItemValues)
            .WithOne(iv => iv.Item)
            .HasForeignKey(iv => iv.ItemId)
            .OnDelete(DeleteBehavior.Cascade);

        // Navigation: one ListItem -> many Comments (cascade delete)
        builder.HasMany(li => li.Comments)
            .WithOne(c => c.Item)
            .HasForeignKey(c => c.ItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
