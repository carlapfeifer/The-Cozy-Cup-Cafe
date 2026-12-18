using System.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Reflection;

public static class CheckRunner
{
    public static IReadOnlyList<CheckResult> Run(Type fixture, Type marker)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(marker);

        if (!typeof(Attribute).IsAssignableFrom(marker))
            throw new ArgumentException("Marker must be an Attribute type.", nameof(marker));

        var results = new List<CheckResult>();
        var methods = fixture.GetMethods(
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy);

        foreach (var method in methods)
        {
            var attrs = method.GetCustomAttributes(marker, inherit: true);
            if (attrs.Length == 0)
                continue;

            var attr = attrs[0];
            var skipProp = marker.GetProperty("Skip", BindingFlags.Public | BindingFlags.Instance);
            var skipReason = skipProp?.GetValue(attr) as string;
            if (!string.IsNullOrWhiteSpace(skipReason))
            {
                results.Add(new CheckResult(fixture.Name, method.Name, CheckOutcome.Skipped, skipReason));
                continue;
            }

            if (method.GetParameters().Length > 0)
            {
                results.Add(new CheckResult(
                    fixture.Name,
                    method.Name,
                    CheckOutcome.Failed,
                    "Check method cannot take parameters."));
                continue;
            }

            object? instance = null;
            if (!method.IsStatic)
            {
                try
                {
                    instance = Activator.CreateInstance(fixture);
                }
                catch (Exception ex)
                {
                    results.Add(new CheckResult(
                        fixture.Name,
                        method.Name,
                        CheckOutcome.Failed,
                        Unwrap(ex).Message));
                    continue;
                }
            }

            try
            {
                var returned = method.Invoke(instance, null);
                if (returned is Task task)
                {
                    task.GetAwaiter().GetResult();
                }

                results.Add(new CheckResult(fixture.Name, method.Name, CheckOutcome.Passed, null));
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult(
                    fixture.Name,
                    method.Name,
                    CheckOutcome.Failed,
                    Unwrap(ex).Message));
            }
        }

        return results;
    }

    public static IReadOnlyList<CheckResult> RunAll(Assembly assembly, Type marker)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(marker);

        if (!typeof(Attribute).IsAssignableFrom(marker))
            throw new ArgumentException("Marker must be an Attribute type.", nameof(marker));

        var results = new List<CheckResult>();

        foreach (var type in assembly.GetTypes())
        {
            if (!type.IsClass || type.IsAbstract)
                continue;

            results.AddRange(Run(type, marker));
        }

        return results;
    }

    private static Exception Unwrap(Exception ex)
    {
        while (ex is TargetInvocationException { InnerException: { } inner })
            ex = inner;

        return ex;
    }
}