using System;
using System.Text.RegularExpressions;

namespace FieldTerminal.Core;

/// <summary>The texts of the PDA's tasks page.</summary>
public static class TaskPage
{
    public const string Empty = "No active tasks", EmptyHint = "Accept some from the traders before the raid.",
        NoObjectives = "The game shows no objectives for this task yet.";

    public static string Title(PdaTask task) => Plain(task.Name);

    /// <param name="shown">The number on screen, which counts up to the real one.</param>
    public static string Count(TaskObjective objective, double shown)
    {
        if (objective.Done) return "Done";
        return objective.Target <= 1.0 ? "" : $"{Math.Floor(Math.Clamp(shown, 0, objective.Target)):0} / {Math.Floor(objective.Target):0}";
    }

    /// <summary>0 to 1, or null when there is nothing to count.</summary>
    public static float? Part(TaskObjective objective, double shown) =>
        objective.Done || objective.Target <= 1.0 ? null : (float)Math.Clamp(shown / objective.Target, 0, 1);

    /// <summary>Game texts can hold their own markup and line breaks, which would upset the page.</summary>
    public static string Plain(string? text) =>
        Regex.Replace(Regex.Replace(text ?? string.Empty, "<[^<>]*>", string.Empty), @"\s+", " ").Replace('<', '(').Trim();
}
