using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MSListF.Entities;

namespace MSListF.DBContext.Configurations;

public class ListTemplateConfiguration : IEntityTypeConfiguration<ListTemplate>
{
    public void Configure(EntityTypeBuilder<ListTemplate> builder)
    {
        builder.ToTable("ListTemplates");

        builder.HasKey(lt => lt.Id);

        builder.Property(lt => lt.Name)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(lt => lt.SourceType)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(lt => lt.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETDATE()");

        // C?u hình tham chi?u t?i ListEntity
        // M?t Template có m?t Source List, m?t List có th? làm ngu?n cho nhi?u Template
        builder.HasOne(lt => lt.SourceList)
            .WithMany()
            .HasForeignKey(lt => lt.SourceListId)
            .OnDelete(DeleteBehavior.Restrict); // Tránh xóa List làm m?t Template ho?c dùng SetNull tùy logic
    }
}