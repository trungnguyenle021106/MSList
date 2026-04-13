using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class RuleConfiguration : IEntityTypeConfiguration<RuleEntity>
{
    public void Configure(EntityTypeBuilder<RuleEntity> builder)
    {
        builder.ToTable("Rules");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(r => r.IsActive)
            .HasDefaultValue(true);

        builder.Property(r => r.TriggerType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(r => r.TriggerDateJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(r => r.ConditionsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(r => r.ActionsJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        builder.Property(r => r.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");
    }
}
