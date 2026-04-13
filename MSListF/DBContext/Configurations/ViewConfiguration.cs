using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class ViewConfiguration : IEntityTypeConfiguration<ViewEntity>
{
    public void Configure(EntityTypeBuilder<ViewEntity> builder)
    {
        builder.ToTable("Views");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.Name)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(v => v.ViewType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(v => v.IsPublic)
            .HasDefaultValue(false);

        builder.Property(v => v.IsDefault)
            .HasDefaultValue(false);

        builder.Property(v => v.ConfigJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(v => v.ViewFormattingJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(v => v.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");
    }
}
