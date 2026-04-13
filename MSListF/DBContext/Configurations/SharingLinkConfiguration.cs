using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class SharingLinkConfiguration : IEntityTypeConfiguration<SharingLink>
{
    public void Configure(EntityTypeBuilder<SharingLink> builder)
    {
        builder.ToTable("SharingLinks");

        builder.HasKey(sl => sl.Id);

        builder.Property(sl => sl.LinkToken)
            .IsRequired()
            .HasMaxLength(256);

        builder.HasIndex(sl => sl.LinkToken)
            .IsUnique();

        builder.Property(sl => sl.Audience)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(sl => sl.PermissionLevel)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(sl => sl.RequireSignIn)
            .HasDefaultValue(false);

        builder.Property(sl => sl.PasswordHash)
            .HasMaxLength(256);

        builder.Property(sl => sl.ExpiresAt)
            .HasColumnType("datetime2");

        builder.Property(sl => sl.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");
    }
}
