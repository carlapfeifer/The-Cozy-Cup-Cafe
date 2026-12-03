namespace Capstone.Core.ViewModels;

public sealed record CategoryTile(
    string Name,
    string Icon,
    string DisplayColor,
    int ItemCount,
    bool IsAllCategories = false);
