using System.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Reflection;

public static class ItemDescriber
{
    public static IReadOnlyList<DetailRow> Describe(object item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var rows = new List<(int Order, DetailRow Row)>();

        foreach (var prop in item.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0)
                continue;

            var show = prop.GetCustomAttribute<ShowAttribute>(inherit: true);
            if (show is null)
                continue;

            var value = prop.GetValue(item);
            rows.Add((show.Order, new DetailRow(show.Label, value?.ToString() ?? string.Empty)));
        }

        return rows
            .OrderBy(x => x.Order)
            .Select(x => x.Row)
            .ToList();
    }
}