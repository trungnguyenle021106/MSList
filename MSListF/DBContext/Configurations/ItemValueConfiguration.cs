using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class ItemValueConfiguration : IEntityTypeConfiguration<ItemValue>
{
    public void Configure(EntityTypeBuilder<ItemValue> builder)
    {
        builder.ToTable("ItemValues");

        builder.HasKey(iv => iv.Id);

        builder.Property(iv => iv.TextValue)
            .HasColumnType("nvarchar(max)");

        builder.Property(iv => iv.NumberValue)
            .HasColumnType("decimal(18,2)");

        builder.Property(iv => iv.DateTimeValue)
            .HasColumnType("datetime2");

        builder.Property(iv => iv.JsonValue)
            .HasColumnType("nvarchar(max)");

        builder.Property(iv => iv.ValueType)
            .IsRequired()
            .HasMaxLength(50);
    }
}
