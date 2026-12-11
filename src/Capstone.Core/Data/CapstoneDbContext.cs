using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Capstone.Core.Data;

public sealed class CapstoneDbContext(DbContextOptions<CapstoneDbContext> options) : DbContext(options)
{
    public DbSet<ItemRow> Items => Set<ItemRow>();
    public DbSet<GroupRow> Groups => Set<GroupRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GroupRow>(group =>
        {
            group.ToTable("Groups");
            group.HasKey(g => g.Position);
            group.Property(g => g.Position).ValueGeneratedOnAdd();
            group.Property(g => g.Name).IsRequired();
            group.HasIndex(g => g.Name).IsUnique();
        });

        modelBuilder.Entity<ItemRow>(item =>
        {
            item.ToTable("Items");
            item.HasKey(i => i.Position);
            item.Property(i => i.Position).ValueGeneratedOnAdd();
            item.Property(i => i.Id).IsRequired();
            item.Property(i => i.DisplayName).IsRequired();
            item.Property(i => i.ItemJson).IsRequired();
            item.HasIndex(i => i.Id).IsUnique();

            item.HasOne(i => i.Group)
                .WithMany(g => g.Items)
                .HasForeignKey(i => i.GroupPosition)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}

internal sealed class CapstoneDbContextFactory : IDesignTimeDbContextFactory<CapstoneDbContext>
{
    public CapstoneDbContext CreateDbContext(string[] args)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = "design-time-cozycup.db",
            Pooling = false
        }.ToString();

        var options = new DbContextOptionsBuilder<CapstoneDbContext>()
            .UseSqlite(connectionString)
            .Options;

        return new CapstoneDbContext(options);
    }
}