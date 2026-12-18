namespace Capstone.Core.Reflection;

[AttributeUsage(AttributeTargets.Property)]
public sealed class ShowAttribute : Attribute
{
    public string Label { get; }
    public int Order { get; init; }

    public ShowAttribute(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Label = label;
    }
}