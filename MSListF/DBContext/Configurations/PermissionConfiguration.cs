using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.PermissionLevel)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(p => p.GrantedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        builder.Property(p => p.ExpiresAt)
            .HasColumnType("datetime2");

    }
}
