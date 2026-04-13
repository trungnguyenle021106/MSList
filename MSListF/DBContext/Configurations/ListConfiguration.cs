using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class ListConfiguration : IEntityTypeConfiguration<Entities.ListEntity>
{
    public void Configure(EntityTypeBuilder<Entities.ListEntity> builder)
    {
        builder.ToTable("Lists");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Name)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(l => l.Description)
            .HasColumnType("nvarchar(max)");

        builder.Property(l => l.IconJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(l => l.ColorJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(l => l.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        builder.Property(l => l.ModifiedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        builder.Property(l => l.IsDeleted)
            .HasDefaultValue(false);

        // Navigation: one List -> many Columns (cascade delete)
        builder.HasMany(l => l.Columns)
            .WithOne(c => c.List)
            .HasForeignKey(c => c.ListId)
            .OnDelete(DeleteBehavior.Cascade);

        // Navigation: one List -> many ListItems (cascade delete)
        builder.HasMany(l => l.ListItems)
            .WithOne(li => li.List)
            .HasForeignKey(li => li.ListId)
            .OnDelete(DeleteBehavior.Cascade);

        // Navigation: one List -> many Views (cascade delete)
        builder.HasMany(l => l.Views)
            .WithOne(v => v.List)
            .HasForeignKey(v => v.ListId)
            .OnDelete(DeleteBehavior.Cascade);

        // Navigation: one List -> many Rules (cascade delete)
        builder.HasMany(l => l.Rules)
            .WithOne(r => r.List)
            .HasForeignKey(r => r.ListId)
            .OnDelete(DeleteBehavior.Cascade);

        // Navigation: one List -> many DynamicForms (cascade delete)
        builder.HasMany(l => l.DynamicForms)
            .WithOne(df => df.List)
            .HasForeignKey(df => df.ListId)
            .OnDelete(DeleteBehavior.Cascade);

        // Navigation: one List -> many Permissions (cascade delete)
        builder.HasMany(l => l.Permissions)
            .WithOne(p => p.List)
            .HasForeignKey(p => p.ListId)
            .OnDelete(DeleteBehavior.Cascade);

        // Navigation: one List -> many SharingLinks (cascade delete)
        builder.HasMany(l => l.SharingLinks)
            .WithOne(sl => sl.List)
            .HasForeignKey(sl => sl.ListId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
