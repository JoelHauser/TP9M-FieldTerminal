using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace FieldTerminal.Core;

/// <summary>
/// Uses another mod by name instead of being built against one version of it. A function that got an extra optional
/// parameter, another overload, or an enum instead of a text still works, and a missing one is an ordinary error.
/// </summary>
public static class LooseCall
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public static object? Invoke(object target, string name, params object?[] args)
    {
        // Public functions first, then the ones with the fewest parameters we know nothing about.
        foreach (MethodInfo method in Types(target.GetType()).SelectMany(t => t.GetMethods(All)).Where(m => m.Name == name && !m.IsGenericMethodDefinition)
            .OrderBy(m => m.IsPublic ? 0 : 1).ThenBy(m => m.GetParameters().Length))
            if (Fit(method.GetParameters(), args) is { } fitted) return method.Invoke(target, fitted);
        throw new MissingMethodException(target.GetType().Name, name);
    }

    public static bool Has(object target, string method) => Types(target.GetType()).Any(t => t.GetMethods(All).Any(m => m.Name == method));

    /// <summary>A field or property, also a private one.</summary>
    public static object? Get(object target, string name)
    {
        foreach (Type type in Types(target.GetType()))
        {
            if (type.GetField(name, All) is { } field) return field.GetValue(target);
            if (type.GetProperty(name, All) is { CanRead: true } property) return property.GetValue(target);
        }
        throw new MissingMemberException(target.GetType().Name, name);
    }

    /// <summary>
    /// Looks through the fields of an object, and the fields of those, for the first part that fits. Private names
    /// change easily between versions, but what a part can do changes less.
    /// </summary>
    /// <param name="follow">Which objects to look inside.</param>
    public static object? FindPart(object from, Func<object, bool> fits, Func<Type, bool> follow, int depth = 4)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance) { from };
        var level = new List<object> { from };
        for (int i = 0; i < depth && level.Count > 0; i++)
        {
            var next = new List<object>();
            foreach (object holder in level)
                foreach (FieldInfo field in Types(holder.GetType()).SelectMany(t => t.GetFields(All)))
                {
                    if (field.FieldType.IsValueType || !follow(field.FieldType) && field.FieldType != typeof(object)) continue;
                    if (field.GetValue(holder) is not { } part || !follow(part.GetType()) || !seen.Add(part)) continue;
                    if (fits(part)) return part;
                    next.Add(part);
                }
            level = next;
        }
        return null;
    }

    private static IEnumerable<Type> Types(Type? type)
    {
        for (; type != null && type != typeof(object); type = type.BaseType) yield return type;
    }

    private static object?[]? Fit(ParameterInfo[] parameters, object?[] args)
    {
        var fitted = new object?[parameters.Length];
        int used = 0;
        for (int i = 0; i < parameters.Length; i++)
        {
            Type type = parameters[i].ParameterType;
            if (used < args.Length && Convert(args[used], type, out object? value)) { fitted[i] = value; used++; }
            else if (parameters[i].HasDefaultValue) fitted[i] = parameters[i].DefaultValue;
            else return null;
        }
        return used == args.Length ? fitted : null;
    }

    private static bool Convert(object? arg, Type type, out object? value)
    {
        value = arg;
        if (arg == null) return !type.IsValueType;
        if (type.IsInstanceOfType(arg)) return true;
        return type.IsEnum && arg is string text && Enum.TryParse(type, text, true, out value);
    }
}
