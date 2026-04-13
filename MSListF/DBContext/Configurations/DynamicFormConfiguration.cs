using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class DynamicFormConfiguration : IEntityTypeConfiguration<DynamicForm>
{
    public void Configure(EntityTypeBuilder<DynamicForm> builder)
    {
        builder.ToTable("DynamicForms");

        builder.HasKey(df => df.Id);

        builder.Property(df => df.HeaderFormattingJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(df => df.BodyFormattingJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(df => df.FooterFormattingJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(df => df.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        builder.Property(df => df.ModifiedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");
    }
}
