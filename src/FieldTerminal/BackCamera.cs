using FieldTerminal.Core;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// The camera on the back of the tablets. While it is open it draws the world a set number of times a second into the viewfinder, and a photo is
/// drawn larger for a few frames, read from the graphics card and saved beside the game. A video is what the viewfinder shows. Closed, it costs nothing: its camera is switched off then, and the next opening only wakes it.
/// </summary>
internal sealed class BackCamera
{
    public const float MostZoom = 6f;
    private const int Wide = 800, High = 600, MeterWide = 32, MeterHigh = 24;
    // The picture changes its size for a photo, and what the game keeps from frame to frame has to follow.
    private const int Settles = 4;
    private const float Field = 50f, Ahead = 0.10f; // degrees up and down as of an ordinary camera, and metres in front of the lens: past the fingers around the case

    private Compat.WorldCamera? _scope, _kept; // the one that is open, and the one that is there
    private readonly PhotoFlash _flash = new();
    private bool _flashes;
    private float? _seen; // how bright the last picture was, in stops
    private int _dark; // so many looks in a row have found nothing at all
    private RenderTexture? _view, _last, _meter, _photo;
    private Material? _copy;
    private Compat.PictureReader? _measures, _reads;
    private Task<(string? Path, float? Exposure)>? _saves;
    private int _settle;
    private bool _drawn, _shoots, _hasLast;
    private float _next, _nextMeter, _exposure = 1f, _goal = 1f, _noteUntil;
    private string _note = "", _place = "";
    // The video: what reads the pictures, and what makes a file out of them. It is over when both have nothing left to do.
    private const int Live = 60; // pictures a second in the viewfinder
    private Compat.FilmReader? _reel;
    private FilmMaker? _film;
    private Task<FilmMaker>? _starts;
    private FilmPace? _pace;
    private bool _ends;
    private float _began, _drawnAt, _endsBy;

    public bool IsOpen => _scope != null;
    /// <summary>A photo is being taken: one at a time.</summary>
    public bool IsBusy => _shoots || _photo != null || _saves != null;
    /// <summary>The shutter starts and ends a video instead of taking a photo.</summary>
    public bool TakesVideos { get; private set; }
    public bool IsFilming => _pace != null && !_ends;
    /// <summary>How long the video is so far, in seconds.</summary>
    public float Filmed => IsFilming ? Time.unscaledTime - _began : 0f;
    public float Zoom { get; private set; } = 1f;
    public string Note => Time.unscaledTime < _noteUntil ? _note : "";
    public Texture? View => _view;
    public Texture? Last => _hasLast ? _last : null;

    /// <summary>Where the photos go: beside the game, where the player looks for them.</summary>
    public static string Folder => Path.Combine(BepInEx.Paths.GameRootPath, "PDA Photos");
    public static string Films => Path.Combine(BepInEx.Paths.GameRootPath, "PDA Videos");

    /// <returns>False: the game is not ready for it.</returns>
    public bool Open()
    {
        if (IsOpen) return true;
        Ready();
        if (_kept is { IsGone: true }) { _kept.Destroy(); _kept = null; }
        if ((_kept ??= Compat.WorldCamera.Make(Wide, High)) is not { } scope) return false;
        scope.Resize(Wide, High);
        try { Plugin.Logger.LogInfo($"The camera draws the world: {scope.Wake()}"); }
        catch (Exception e) { Plugin.Logger.LogWarning($"The camera sees only a part of the world: {e}"); }
        (_scope, _dark, _seen) = (scope, 0, RoomLight.Stops);
        (_settle, _drawn, _next, _nextMeter, Zoom, _noteUntil) = (Settles, false, 0f, 0f, 1f, 0f);
        _exposure = _goal = Darkroom.Exposure(RoomLight.Stops);
        return true;
    }

    private void Ready()
    {
        if (_copy == null)
        {
            Shader? shader = Shader.Find("Hidden/BlitCopy");
            if (shader == null) throw new InvalidOperationException("no shader to copy the picture with");
            _copy = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        // Without alpha, or the page would shine through where the game leaves some.
        _view = Made(_view, Wide, High, RenderTextureFormat.RGB111110Float);
        _last = Made(_last, 176, 132, RenderTextureFormat.RGB111110Float);
        _meter = Made(_meter, MeterWide, MeterHigh, RenderTextureFormat.ARGBHalf);
    }

    private static RenderTexture Made(RenderTexture? old, int wide, int high, RenderTextureFormat format)
    {
        if (old != null) { if (old.IsCreated()) return old; UnityEngine.Object.Destroy(old); }
        var made = new RenderTexture(wide, high, 0, format) { name = "FieldTerminal camera", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
        made.Create();
        // Nothing has been seen yet: black instead of what was in that memory before.
        RenderTexture before = RenderTexture.active;
        RenderTexture.active = made;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = before;
        return made;
    }

    public void Turn(float notches) => Zoom = Mathf.Clamp(Zoom * Mathf.Pow(1.25f, notches), 1f, MostZoom);

    /// <param name="place">The name of the map, for the file.</param>
    /// <returns>False: the last one is not done yet.</returns>
    public bool Shoot(string place)
    {
        if (!IsOpen || IsBusy || IsFilming) return false;
        (_shoots, _place, _settle, _flashes) = (true, place, Settles, Darkroom.Flashes(Plugin.Settings.Flash.Value, _seen));
        (int wide, int high) = Plugin.Settings.PhotoSize.Value switch { PdaPhotoSize.Small => (1024, 768), PdaPhotoSize.Large => (2048, 1536), _ => (1600, 1200) };
        _scope!.Resize(wide, high);
        return true;
    }

    /// <summary>Photos or videos. A video that is being taken ends.</summary>
    public void ChangeKind()
    {
        EndFilm("photos again");
        TakesVideos = !TakesVideos;
    }

    /// <param name="place">The name of the map, for the file.</param>
    /// <returns>False: not yet, the last one is still being saved.</returns>
    public bool Film(string place)
    {
        if (!IsOpen || IsBusy || _pace != null) return false;
        int rate = Plugin.Settings.VideoRate.Value;
        try { _reel = new Compat.FilmReader(_view!); }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"No video: {e}");
            Tell("Videos do not work here");
            return true;
        }
        (string folder, DateTime when) = (Films, DateTime.Now);
        // Its memory and the file are made beside the game too.
        _starts = Task.Run(() =>
        {
            int again = 1;
            string path;
            while (File.Exists(path = Path.Combine(folder, Darkroom.Name(when, place, again, ".avi")))) again++;
            return new FilmMaker(path, Wide, High, rate);
        });
        (_pace, _ends, _began, _noteUntil) = (new FilmPace(rate), false, Time.unscaledTime, 0f);
        ActionLog.Did($"video started, {rate} pictures a second");
        return true;
    }

    public void EndFilm(string why)
    {
        if (!IsFilming) return;
        ActionLog.Did($"video ended after {Filmed:F1} s, {why}");
        (_ends, _endsBy) = (true, Time.unscaledTime + 1f);
        Tell("Saving the video");
    }

    /// <returns>There is something new to tell.</returns>
    private bool UpdateFilm()
    {
        if (_pace == null) return false;
        if (_starts is { IsCompleted: true } started)
        {
            _starts = null;
            if (started.IsFaulted) { LoseFilm(started.Exception?.GetBaseException()); return true; }
            _film = started.Result;
        }
        if (_film is not { } film) return false;
        if (_reel != null)
        {
            try { _reel.Step(film); }
            catch (Exception e) { Plugin.Logger.LogWarning($"The video stopped: {e}"); EndFilm("it could not be read"); _endsBy = 0f; }
            if (film.Error != null) EndFilm("it could not be written");
            else if (film.IsFull) EndFilm("the file cannot get any larger");
            if (!_ends || _reel.Coming > 0 && Time.unscaledTime < _endsBy) return false;
            _reel.Drop();
            _reel = null;
            film.End();
        }
        if (!film.IsOver) return false;
        (_film, _pace) = (null, null);
        if (film.Error != null) { LoseFilm(film.Error); return true; }
        ActionLog.Did($"video saved, {film.Pictures} pictures, {film.Path}");
        Tell($"Saved: {Path.GetFileName(film.Path)}");
        return true;
    }

    private void LoseFilm(Exception? why)
    {
        Plugin.Logger.LogWarning($"The video could not be saved in {Films}: {why?.Message}");
        Tell("The video could not be saved");
        _reel?.Drop();
        _film?.End();
        (_reel, _film, _pace, _ends) = (null, null, null, false);
    }

    /// <summary>The game is being closed: the video gets a moment to be finished.</summary>
    public void Finish()
    {
        if (_pace == null) return;
        try
        {
            FilmMaker? film = _film ?? (_starts != null && _starts.Wait(500) ? _starts.Result : null);
            film?.End();
            film?.Wait(1500);
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"The video could not be finished: {e.Message}"); }
    }

    /// <summary>While the PDA is away: the last photo or video may still be on its way.</summary>
    public void Step() { UpdatePhoto(); UpdateFilm(); }

    /// <summary>Every frame after the PDA has been placed, also while it is closed: the last photo may still be on its way.</summary>
    /// <param name="lens">Where the lens is.</param>
    /// <returns>There is something new to see.</returns>
    public bool Update(Vector3 eyes, Vector3 lens, Quaternion way, float dt)
    {
        bool news = UpdatePhoto() | UpdateFilm();
        if (_scope is not { } scope) return news;
        Camera camera = scope.Camera;
        scope.Before();
        if (_drawn)
        {
            // What was drawn in the frame before.
            _drawn = false;
            if (_settle > 0) _settle--;
            else if (_shoots) { Take(scope); return true; }
            else
            {
                Measure(scope.Picture);
                // About what the film's curve makes of the middle tones.
                _copy!.color = Color.white * (1.45f * _exposure);
                Copy(scope.Picture, _view!, _copy);
                if (IsFilming && _pace!.At(_drawnAt) is { } place) _reel?.Ask(place);
                news = true;
            }
        }
        _exposure = Mathf.Lerp(_exposure, _goal, 1f - Mathf.Exp(-4f * dt));
        bool due = _settle > 0 || _shoots || Time.unscaledTime >= _next;
        if (camera.enabled != due) camera.enabled = due;
        if (!due) return news;
        _next = Mathf.Max(_next + 1f / (IsFilming ? _pace!.Rate : Live), Time.unscaledTime - 0.05f);
        (_drawn, _drawnAt) = (true, Time.unscaledTime);
        // Not through the wall that the player stands at.
        Vector3 at = lens + way * Vector3.forward * Ahead, there = at - eyes;
        if (Physics.Raycast(eyes, there.normalized, out RaycastHit wall, there.magnitude + 0.12f, Walls)) at = eyes + there.normalized * Mathf.Max(0.05f, wall.distance - 0.12f);
        camera.transform.SetPositionAndRotation(at, way);
        camera.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(Field * 0.5f * Mathf.Deg2Rad) / Zoom) * Mathf.Rad2Deg;
        if (_shoots && _flashes) _flash.On(at, way);
        scope.Drawing();
        return news;
    }

    private static int _walls;
    private static int Walls => _walls != 0 ? _walls : _walls = LayerMask.GetMask("HighPolyCollider", "LowPolyCollider", "Terrain", "DoorLowPolyCollider");

    private static void Copy(Texture from, RenderTexture to, Material? with = null)
    {
        RenderTexture before = RenderTexture.active;
        if (with != null) Graphics.Blit(from, to, with); else Graphics.Blit(from, to);
        RenderTexture.active = before;
    }

    /// <summary>How bright the picture is. Where reading has to be waited for, only a few times: after opening it, and then seldom.</summary>
    private void Measure(RenderTexture picture)
    {
        if (_measures == null)
        {
            if (Time.unscaledTime < _nextMeter) return;
            _nextMeter = Time.unscaledTime + Compat.PictureReader.Pause;
            Copy(picture, _meter!);
            _measures = new Compat.PictureReader(_meter!);
            return;
        }
        if (!_measures.Step(out Func<byte[]>? read)) return;
        _measures = null;
        if (read == null) return;
        byte[] seen = read();
        _seen = Darkroom.Stops(seen, MeterWide * MeterHigh);
        _dark = _seen == null ? _dark + 1 : 0;
        if (_dark == 3) Plugin.Logger.LogWarning("The camera's picture is empty, something keeps it from being drawn");
        if (Darkroom.Exposure(seen, MeterWide * MeterHigh) is { } exposure) _goal = exposure;
    }

    private void Take(Compat.WorldCamera scope)
    {
        RenderTexture picture = scope.Picture;
        _shoots = false;
        _flash.Off();
        _photo = Made(null, picture.width, picture.height, RenderTextureFormat.ARGBHalf);
        Copy(picture, _photo);
        _reads = new Compat.PictureReader(_photo);
        scope.Resize(Wide, High);
        _settle = Settles;
    }

    private bool UpdatePhoto()
    {
        if (_reads != null)
        {
            Func<byte[]>? read = null;
            try { if (!_reads.Step(out read)) return false; }
            catch (Exception e) { Plugin.Logger.LogWarning($"The photo could not be read: {e}"); }
            (int wide, int high, string folder, string place) = (_photo!.width, _photo.height, Folder, _place);
            _reads = null;
            if (read == null) { DropPhoto(); ActionLog.Did("photo could not be read"); Tell("The photo did not work out"); return true; }
            DateTime when = DateTime.Now;
            _saves = Task.Run(() =>
            {
                byte[] seen = read();
                return (Darkroom.Develop(seen, wide, high) is { } photo ? Darkroom.Save(photo, wide, high, folder, when, place) : null, Darkroom.Exposure(seen, wide * high, 37));
            });
            return false;
        }
        if (_saves is not { IsCompleted: true } done) return false;
        _saves = null;
        // The small one looks like the file: with the exposure that was right for it.
        if (!done.IsFaulted && done.Result is { Path: not null, Exposure: { } exposure } && _photo != null && _copy != null && _last != null)
        {
            _copy.color = Color.white * (1.45f * exposure);
            Copy(_photo, _last, _copy);
            _hasLast = true;
        }
        DropPhoto();
        if (done.IsFaulted)
        {
            Plugin.Logger.LogWarning($"The photo could not be saved in {Folder}: {done.Exception?.GetBaseException().Message}");
            Tell("The photo could not be saved");
        }
        else if (done.Result.Path is { } path)
        {
            ActionLog.Did($"photo saved, {path}");
            Tell($"Saved: {Path.GetFileName(path)}");
        }
        else { ActionLog.Did("photo not saved, there was nothing in it"); Tell("Too dark, nothing to see"); }
        return true;
    }

    private void DropPhoto()
    {
        if (_photo != null) { _photo.Release(); UnityEngine.Object.Destroy(_photo); }
        _photo = null;
    }

    private void Tell(string what) { _note = what; _noteUntil = Time.unscaledTime + 5f; }

    /// <summary>Something has destroyed its camera while it was open.</summary>
    public bool IsTaken => _scope is { IsGone: true };

    public void Close()
    {
        EndFilm("the camera is closed");
        Compat.WorldCamera? scope = _scope;
        (_scope, _shoots, _drawn) = (null, false, false);
        _flash.Off();
        if (scope == null) return;
        try { scope.Rest(); }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"The camera could not be laid to rest, the next opening makes a new one: {e}");
            _kept = null;
            scope.Destroy();
        }
    }

    public void Destroy()
    {
        Close();
        _kept?.Destroy();
        _kept = null;
        _flash.Destroy();
        // What has been filmed so far becomes a file, the threads for that go on by themselves.
        _reel?.Drop();
        _film?.End();
        _starts?.ContinueWith(started => { if (!started.IsFaulted) started.Result.End(); });
        (_reel, _film, _starts, _pace, _ends) = (null, null, null, null, false);
        // A photo that is being read ends here, and the memory it is read into has to be given back.
        foreach (Compat.PictureReader? reader in new[] { _reads, _measures }) reader?.Drop();
        foreach (RenderTexture? picture in new[] { _view, _last, _meter, _photo }) if (picture != null) { picture.Release(); UnityEngine.Object.Destroy(picture); }
        if (_copy != null) UnityEngine.Object.Destroy(_copy);
        (_reads, _measures, _view, _last, _meter, _photo, _copy, _hasLast) = (null, null, null, null, null, null, null, false);
    }
}
