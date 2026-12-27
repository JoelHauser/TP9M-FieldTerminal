using System;

namespace FieldTerminal.Core;

public enum PdaPage { Map, Tasks, Notices, Stats, Settings }

public static class PdaPages
{
    public const int Count = 5;

    /// <summary>The page next to this one, or the same page at either end.</summary>
    public static PdaPage Beside(PdaPage page, int direction) => (PdaPage)Math.Clamp((int)page + direction, 0, Count - 1);

    /// <summary>For the single key that goes through all pages.</summary>
    public static PdaPage After(PdaPage page) => (PdaPage)(((int)page + 1) % Count);

    /// <summary>The page the PDA opens on.</summary>
    public static PdaPage First(PdaStart start, PdaPage last) => start switch
    {
        PdaStart.Map => PdaPage.Map, PdaStart.Tasks => PdaPage.Tasks, PdaStart.Diary => PdaPage.Notices, PdaStart.Stats => PdaPage.Stats, _ => last,
    };
}
