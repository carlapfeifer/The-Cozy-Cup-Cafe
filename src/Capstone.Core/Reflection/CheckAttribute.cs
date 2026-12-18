namespace Capstone.Core.Reflection;

[AttributeUsage(AttributeTargets.Method)]
public sealed class CheckAttribute : Attribute
{
    public string? Skip { get; init; }
}