using Capstone.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SharpQuest.Contracts;

namespace Capstone.Core.Data;

public sealed class SqliteItemDatabase : IItemDatabase
{
    private readonly DbContextOptions<CapstoneDbContext> _options;
    private readonly MenuItemMapper _mapper = new();

    private SqliteItemDatabase(DbContextOptions<CapstoneDbContext> options)
    {
        _options = options;
    }

    public static SqliteItemDatabase Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Pooling = false
        }.ToString();

        var options = new DbContextOptionsBuilder<CapstoneDbContext>()
            .UseSqlite(connectionString)
            .Options;

        var database = new SqliteItemDatabase(options);

        try
        {
            using var db = database.Connect();
            db.Database.Migrate();
        }
        catch (SqliteException ex)
        {
            throw new InvalidDataException($"'{path}' is not a valid SQLite database.", ex);
        }

        return database;
    }

    private CapstoneDbContext Connect() => new(_options);

    public int Count
    {
        get
        {
            using var db = Connect();
            return db.Items.Count();
        }
    }

    public IItem? FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        using var db = Connect();
        var row = db.Items.AsNoTracking().FirstOrDefault(i => i.Id == id);
        return row is null ? null : Deserialize(row);
    }

    public void Add(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        using var db = Connect();
        if (db.Items.Any(i => i.Id == item.Id))
            throw new ArgumentException($"An item with id '{item.Id}' already exists.", nameof(item));

        db.Items.Add(new ItemRow
        {
            Id = item.Id,
            DisplayName = item.DisplayName,
            ItemJson = _mapper.ToJson(item)
        });
        db.SaveChanges();
    }

    public bool Remove(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return false;

        using var db = Connect();
        var row = db.Items.FirstOrDefault(i => i.Id == id);
        if (row is null)
            return false;

        db.Items.Remove(row);
        db.SaveChanges();
        return true;
    }

    public IReadOnlyList<IItem> All()
    {
        using var db = Connect();
        var rows = db.Items.AsNoTracking().OrderBy(i => i.Position).ToList();
        return rows.Select(Deserialize).ToList().AsReadOnly();
    }

    public IReadOnlyList<string> Groups()
    {
        using var db = Connect();
        return db.Groups
            .AsNoTracking()
            .OrderBy(g => g.Position)
            .Select(g => g.Name)
            .ToList()
            .AsReadOnly();
    }

    public void AddGroup(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Group name must not be blank.", nameof(name));

        using var db = Connect();
        if (db.Groups.Any(g => g.Name == name))
            throw new ArgumentException($"A group named '{name}' already exists.", nameof(name));

        db.Groups.Add(new GroupRow { Name = name });
        db.SaveChanges();
    }

    public bool RemoveGroup(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        using var db = Connect();
        var group = db.Groups.FirstOrDefault(g => g.Name == name);
        if (group is null)
            return false;

        db.Groups.Remove(group);
        db.SaveChanges();
        return true;
    }

    public void Assign(string itemId, string group)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(group);

        using var db = Connect();
        var item = db.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new ArgumentException($"No item with id '{itemId}' exists.", nameof(itemId));

        var groupRow = db.Groups.FirstOrDefault(g => g.Name == group)
            ?? throw new ArgumentException($"No group named '{group}' exists.", nameof(group));

        item.GroupPosition = groupRow.Position;
        db.SaveChanges();
    }

    public string? GroupOf(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return null;

        using var db = Connect();
        return db.Items
            .AsNoTracking()
            .Where(i => i.Id == itemId && i.Group != null)
            .Select(i => i.Group!.Name)
            .FirstOrDefault();
    }

    public IReadOnlyList<IItem> ItemsIn(string group)
    {
        if (string.IsNullOrWhiteSpace(group))
            return Array.Empty<IItem>();

        using var db = Connect();
        var rows = db.Items
            .AsNoTracking()
            .Where(i => i.Group != null && i.Group.Name == group)
            .OrderBy(i => i.Position)
            .ToList();

        return rows.Select(Deserialize).ToList().AsReadOnly();
    }

    private IItem Deserialize(ItemRow row) =>
        _mapper.FromJson(row.ItemJson)
        ?? throw new InvalidDataException($"Stored item '{row.Id}' could not be deserialized.");

    public void Dispose()
    {
        // Pooling = false ensures each DbContext closes its underlying SQLite handle on Dispose.
    }
}