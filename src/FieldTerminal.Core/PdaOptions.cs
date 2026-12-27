using System;
using System.Collections.Generic;
using System.Linq;

namespace FieldTerminal.Core;

public enum PdaAccent { Teal, Amber, Green, Ice, Red, Bone }
/// <summary>What the mouse wheel moves.</summary>
public enum PdaWheel { Distance, Page }
public enum PdaTone { Charcoal, Olive, Slate, Black }
public enum PdaCase { Grey, Olive, Tan, Black }
public enum PdaStart { LastPage, Map, Tasks, Diary, Stats }

/// <summary>One line of the settings page. It reads and changes a setting, and knows how to show it.</summary>
public sealed class PdaOption
{
    private readonly Func<int, bool, bool> _step;
    private readonly Func<float, bool>? _to;

    public string Section { get; }
    public string Name { get; }
    public Func<string> Value { get; }
    /// <summary>0 to 1 for a number, null for anything else.</summary>
    public Func<float?> Part { get; }
    /// <summary>On or off, null for anything else.</summary>
    public Func<bool?> IsOn { get; }

    private PdaOption(string section, string name, Func<string> value, Func<float?> part, Func<bool?> isOn, Func<int, bool, bool> step, Func<float, bool>? to)
    {
        (Section, Name, Value, Part, IsOn, _step, _to) = (section, name, value, part, isOn, step, to);
    }

    /// <summary>One step further (1) or back (-1). Returns false when nothing changed.</summary>
    /// <param name="around">After the last value comes the first, for a key that only goes one way.</param>
    public bool Step(int direction, bool around = false) => _step(direction, around);

    /// <summary>Sets a number by the place on its bar, 0 to 1.</summary>
    public bool To(float part) => _to != null && _to(Math.Clamp(part, 0f, 1f));

    public static PdaOption Switch(string section, string name, Func<bool> get, Action<bool> set) =>
        new(section, name, () => get() ? "On" : "Off", () => null, () => get(), (_, _) => { set(!get()); return true; }, null);

    public static PdaOption Choice<T>(string section, string name, Func<T> get, Action<T> set, Func<T, string>? text = null) where T : struct, Enum
    {
        T[] all = Enum.GetValues<T>();
        return new(section, name, () => text != null ? text(get()) : get().ToString(), () => null, () => null, (direction, _) =>
        {
            // Choices always go around: there is no end to run into.
            int at = Math.Max(0, Array.IndexOf(all, get()));
            set(all[(at + direction + all.Length) % all.Length]);
            return all.Length > 1;
        }, null);
    }

    public static PdaOption Number(string section, string name, float least, float most, float step, Func<float> get, Action<float> set)
    {
        int steps = (int)MathF.Round((most - least) / step);
        bool Set(int n)
        {
            float next = Math.Clamp(least + n * step, least, most);
            if (Math.Abs(next - get()) < step * 0.01f) return false;
            set(MathF.Round(next * 100f) / 100f);
            return true;
        }
        return new(section, name, () => $"{MathF.Round(get() * 100f):0}%", () => Math.Clamp((get() - least) / (most - least), 0f, 1f), () => null, (direction, around) =>
        {
            // A value typed into the file, such as 1.23, first goes to the next whole step.
            float now = (get() - least) / step;
            int next = direction > 0 ? (int)MathF.Floor(now + 0.01f) + 1 : (int)MathF.Ceiling(now - 0.01f) - 1;
            if (around && next > steps) next = 0;
            return Set(Math.Clamp(next, 0, steps));
        }, part => Set((int)MathF.Round(part * steps)));
    }

    public static PdaOption Button(string section, string name, Func<string> value, Action press) =>
        new(section, name, value, () => null, () => null, (_, _) => { press(); return true; }, null);
}

/// <summary>Which line of the settings is picked. The keys go through all sections, one after the other.</summary>
public sealed class OptionCursor(IReadOnlyList<PdaOption> options)
{
    public int Index { get; private set; }
    public PdaOption Selected => options[Index];
    public string Section => Selected.Section;
    public IReadOnlyList<string> Sections { get; } = options.Select(o => o.Section).Distinct().ToList();

    /// <summary>The lines of the shown section, as places in the whole list.</summary>
    public IReadOnlyList<int> Shown => Enumerable.Range(0, options.Count).Where(i => options[i].Section == Section).ToList();

    public bool Move(int direction)
    {
        int before = Index;
        Index = Math.Clamp(Index + direction, 0, options.Count - 1);
        return Index != before;
    }

    public bool Pick(int index)
    {
        if (index < 0 || index >= options.Count || index == Index) return false;
        Index = index;
        return true;
    }

    public bool Open(string section)
    {
        if (section == Section) return false;
        return Pick(Enumerable.Range(0, options.Count).FirstOrDefault(i => options[i].Section == section, -1));
    }
}
