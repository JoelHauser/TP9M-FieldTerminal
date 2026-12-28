using EFT.EnvironmentEffect;
using EFT.Weather;
using FieldTerminal.Core;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// How bright it is around the player. The camera on the back begins with it, and a case of metal mirrors as much.
/// </summary>
internal sealed class RoomLight
{
    private readonly SkySense _above = new();
    private float _nextLook, _clouds = 0.3f;
    private Vector3 _sun = new(0f, 0.5f, 0.87f);
    private bool _inside, _told;

    /// <summary>In stops: one more is twice as bright.</summary>
    public static float Stops { get; private set; } = -3f;

    public void Update(Camera camera)
    {
        if (Time.time >= _nextLook) { _nextLook = Time.time + 0.3f; Look(); }
        _above.Update(camera.transform.position, _sun);
        Stops = Surroundings.Stops(_sun.y, _clouds, _above.Open, _above.Sunlit, _inside);
    }

    /// <summary>The sun, the clouds and whether the game takes this for a building.</summary>
    private void Look()
    {
        try
        {
            _inside = EnvironmentManager.Instance is { } place && place.Environment != EnvironmentType.Outdoor;
            if (TODSkyProvider.IsAvailable && TODSkyProvider.Instance is { } sky) _sun = sky.SunDirection;
            if (WeatherController.Instance?.WeatherCurve is { } weather) _clouds = Mathf.Clamp01((weather.Cloudiness + 1f) / 2f);
        }
        catch (Exception e)
        {
            if (!_told) Plugin.Logger.LogInfo($"The light outside is not known, the PDA takes it as an ordinary day: {e.Message}");
            _told = true;
        }
    }

    /// <summary>It is put away.</summary>
    public void Rest()
    {
        _above.Rest();
        _nextLook = 0f;
    }
}
