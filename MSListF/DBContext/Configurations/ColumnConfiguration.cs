using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class ColumnConfiguration : IEntityTypeConfiguration<Column>
{
    public void Configure(EntityTypeBuilder<Column> builder)
    {
        builder.ToTable("Columns");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(c => c.InternalName)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(c => c.Description)
            .HasColumnType("nvarchar(max)");

        builder.Property(c => c.ColumnType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(c => c.IsRequired)
            .HasDefaultValue(false);

        builder.Property(c => c.IsUnique)
            .HasDefaultValue(false);

        builder.Property(c => c.IsIndexed)
            .HasDefaultValue(false);

        builder.Property(c => c.DefaultWidth)
            .HasColumnType("decimal(18,2)");

        builder.Property(c => c.DefaultValueJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(c => c.SettingsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(c => c.ValidationJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(c => c.FormulaJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(c => c.ColumnFormattingJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(c => c.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        // Navigation: one Column -> many ItemValues (no cascade — avoids multiple cascade paths)
        builder.HasMany(c => c.ItemValues)
            .WithOne(iv => iv.Column)
            .HasForeignKey(iv => iv.ColumnId)
            .OnDelete(DeleteBehavior.Restrict);

        // Navigation: one Column -> many Rules (as TriggerColumn)
        builder.HasMany(c => c.TriggerRules)
            .WithOne(r => r.TriggerColumn)
            .HasForeignKey(r => r.TriggerColumnId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
