namespace Capstone.Core.Data;

public sealed class ItemRow
{
    public int Position { get; set; }
    public required string Id { get; set; }
    public required string DisplayName { get; set; }
    public required string ItemJson { get; set; }
    public int? GroupPosition { get; set; }
    public GroupRow? Group { get; set; }
}