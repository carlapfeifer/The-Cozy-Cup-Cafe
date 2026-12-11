namespace Capstone.Core.Data;

public sealed class GroupRow
{
    public int Position { get; set; }
    public required string Name { get; set; }
    public List<ItemRow> Items { get; set; } = [];
}