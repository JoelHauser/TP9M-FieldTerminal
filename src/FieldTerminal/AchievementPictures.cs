using Comfort.Common;
using EFT;
using EFT.Achievements;
using UnityEngine;

namespace FieldTerminal;

/// <summary>The pictures of achievements, which the game only loads when they are asked for.</summary>
internal static class AchievementPictures
{
    private static readonly Dictionary<string, Achievement> Asked = [];

    public static void Ask(string id, Achievement achievement)
    {
        Asked[id] = achievement;
        try
        {
            if (achievement.Sprite != null) return;
            IEftSession? session = Singleton<ClientApplication<IEftSession>>.Instance?.GetClientBackEndSession();
            if (session != null) achievement.LoadSprite(session.Cast<IImageLoader>());
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"No picture of achievement {id}: {e.Message}"); }
    }

    /// <summary>Null while the picture is loading, or when there is none.</summary>
    public static Sprite? Picture(string id)
    {
        try { return Asked.TryGetValue(id, out Achievement? a) ? a.Sprite : null; }
        catch (Exception) { return null; }
    }
}
