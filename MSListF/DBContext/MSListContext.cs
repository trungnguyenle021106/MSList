using Microsoft.EntityFrameworkCore;
using MSListF.DBContext.Configurations;
using MSListF.Entities;

namespace MSListF.DBContext;

public class MSListContext : DbContext
{
    public MSListContext(DbContextOptions<MSListContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<ListEntity> Lists => Set<ListEntity>();
    public DbSet<Column> Columns => Set<Column>();
    public DbSet<ListItem> ListItems => Set<ListItem>();
    public DbSet<ItemValue> ItemValues => Set<ItemValue>();
    public DbSet<ViewEntity> Views => Set<ViewEntity>();
    public DbSet<RuleEntity> Rules => Set<RuleEntity>();
    public DbSet<DynamicForm> DynamicForms => Set<DynamicForm>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<SharingLink> SharingLinks => Set<SharingLink>();
    public DbSet<ListTemplate> ListTemplates => Set<ListTemplate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new ListConfiguration());
        modelBuilder.ApplyConfiguration(new ColumnConfiguration());
        modelBuilder.ApplyConfiguration(new ListItemConfiguration());
        modelBuilder.ApplyConfiguration(new ItemValueConfiguration());
        modelBuilder.ApplyConfiguration(new ViewConfiguration());
        modelBuilder.ApplyConfiguration(new RuleConfiguration());
        modelBuilder.ApplyConfiguration(new DynamicFormConfiguration());
        modelBuilder.ApplyConfiguration(new CommentConfiguration());
        modelBuilder.ApplyConfiguration(new PermissionConfiguration());
        modelBuilder.ApplyConfiguration(new SharingLinkConfiguration());
        modelBuilder.ApplyConfiguration(new ListTemplateConfiguration());
    }
}
