using BepInEx.Configuration;
using FieldTerminal.Core;
using UnityEngine;

namespace FieldTerminal;

/// <summary>Every setting. BepInEx keeps them in BepInEx/config/com.maximozev.fieldterminal.cfg.</summary>
internal sealed class Settings(ConfigFile c)
{
    private float _saveAt = -1f;

    /// <summary>
    /// The file is written once, shortly after the last change: pulling a slider would write it at every step. If it
    /// cannot be written, for example because it is open elsewhere, the choice still counts and is tried again.
    /// </summary>
    public void KeepSaved()
    {
        c.SaveOnConfigSet = false;
        c.SettingChanged += (_, e) =>
        {
            _saveAt = Time.unscaledTime + 0.5f;
            ConfigEntryBase set = e.ChangedSetting;
            // A colour picked while a theme is on would otherwise change nothing.
            if (Theme.Value != PdaTheme.Own && (set == Accent || set == Tone)) Theme.Value = PdaTheme.Own;
            ActionLog.Goes($"setting {set.Definition.Section} / {set.Definition.Key} changed", () => $"{set.BoxedValue}");
        };
    }

    public void Save(bool now = false)
    {
        if (_saveAt < 0f || !now && Time.unscaledTime < _saveAt) return;
        try
        {
            c.Save();
            _saveAt = -1f;
            ActionLog.Did("settings saved");
        }
        catch (Exception e)
        {
            _saveAt = Time.unscaledTime + 10f;
            Plugin.Logger.LogWarning($"The settings could not be saved yet: {e.Message}");
        }
    }

    /// <summary>The colours of the screen now.</summary>
    public PageColours Colours => Themes.Page(Interface.Value, Theme.Value, Accent.Value, Tone.Value);

    /// <summary>The colours chosen for the interface that is on: each one keeps its own.</summary>
    public ConfigEntry<PdaTheme> Theme => Interface.Value switch { PdaInterface.Terminal => TerminalColours, PdaInterface.Handheld => HandheldColours, PdaInterface.Field => FieldColours, _ => ZoneColours };

    /// <summary>Changes when a key that the screen names is changed.</summary>
    public int KeyState => HashCode.Combine(HandsModifier.Value, Key.Value, Select.Value, Look.Value, HashCode.Combine(Up.Value, Down.Value, Left.Value, Right.Value, Wheel.Value, WheelModifier.Value));

    public readonly ConfigEntry<KeyCode> Inspect = c.Bind("Keys", "Inspect", KeyCode.L, "Look the PDA over from all sides. Again, or any other key of the PDA, stops it. Needs both hands on the PDA.");
    public readonly ConfigEntry<float> High = c.Bind("Screen", "Height", 0.25f,
        new ConfigDescription("How high both hands hold the PDA. 0 is low, 1 is high.", new AcceptableValueRange<float>(0f, 1f)));
    public readonly ConfigEntry<float> Motion = c.Bind("Screen", "Motion", 0.7f,
        new ConfigDescription("How much the PDA and the arms move when you walk, run, turn, jump and crouch. 1 is normal, 0 is off.", new AcceptableValueRange<float>(0f, 2f)));

    public readonly ConfigEntry<bool> Idle = c.Bind("Screen", "Idle movement", true, "Small shifts of the hands while you read. Motion sets how strong they are.");
    public readonly ConfigEntry<bool> Weather = c.Bind("Weather", "Rain and snow", true, "Drops and snowflakes land on the PDA when you stand under the open sky.");
    public readonly ConfigEntry<float> WeatherAmount = c.Bind("Weather", "Weather amount", 1f,
        new ConfigDescription("How quickly rain and snow gather on the PDA. 1 is normal, 2 is twice as much.", new AcceptableValueRange<float>(0.5f, 2f)));
    public readonly ConfigEntry<bool> WipeAlone = c.Bind("Weather", "Wipe by itself", true, "With both hands on the PDA, the right one wipes the glass when it gets hard to read and you are not using it.");

    // A letter, so it works on small keyboards without an F row and on any layout.
    public readonly ConfigEntry<KeyCode> Key = c.Bind("Keys", "PDA key", KeyCode.J, "Take the PDA out or put it away.");
    public readonly ConfigEntry<bool> TabCloses = c.Bind("Keys", "Inventory key closes the PDA", true,
        "The game's inventory key (Tab) puts the PDA away, like the PDA key. Off: that key does nothing while the PDA is out.");
    public readonly ConfigEntry<KeyCode> Wipe = c.Bind("Keys", "Wipe the screen", KeyCode.None, "Wipes rain and snow off the glass. Without a key it happens by itself, see Wipe by itself.");
    public readonly ConfigEntry<KeyCode> HandsModifier = c.Bind("Keys", "Hands modifier", KeyCode.LeftControl,
        "Hold this and press the PDA key to switch between two hands and one hand with a handgun.");
    public readonly ConfigEntry<KeyCode> TabModifier = c.Bind("Keys", "Tab modifier", KeyCode.LeftAlt,
        "Hold this and press the PDA key to switch between the map and the tasks. Needs both hands on the PDA.");
    public readonly ConfigEntry<bool> InvertScroll = c.Bind("Keys", "Invert scroll", false,
        "Turns the direction around in which the mouse wheel zooms the map and scrolls the lists.");
    public readonly ConfigEntry<PdaWheel> Wheel = c.Bind("Mouse", "Wheel", PdaWheel.Distance,
        "What the mouse wheel does with both hands on the PDA. Distance: brings it closer to your eyes or further away. Page: zooms the map and scrolls the lists. With the wheel key held it does the other one.");
    public readonly ConfigEntry<KeyCode> WheelModifier = c.Bind("Mouse", "Wheel key", KeyCode.LeftAlt, "Hold this and the wheel does the other thing. None: it only does what is chosen.");
    public readonly ConfigEntry<bool> InvertDistance = c.Bind("Mouse", "Invert distance", false, "Off: wheel up brings the PDA closer. On: wheel down does.");
    public readonly ConfigEntry<float> WheelStep = c.Bind("Mouse", "Distance step", 0.2f,
        new ConfigDescription("How far one notch of the wheel moves the PDA. 0.2 is five notches from far to close.", new AcceptableValueRange<float>(0.05f, 1f)));
    public readonly ConfigEntry<float> Distance = c.Bind("Screen", "Closeness", 0f,
        new ConfigDescription("How close both hands hold the PDA to your eyes. 0 is the usual distance, 1 fills the view. The wheel changes this too, and it is remembered.", new AcceptableValueRange<float>(0f, 1f)));
    public readonly ConfigEntry<KeyCode> Look = c.Bind("Mouse", "Look around", KeyCode.Mouse1, "Hold this to turn the view while the PDA is out. The pointer waits where it is.");
    public readonly ConfigEntry<bool> MapButtons = c.Bind("Mouse", "Map buttons", true, "Buttons on the map to move and zoom it with the mouse.");
    public readonly ConfigEntry<KeyCode> Up = c.Bind("Keys", "Previous task", KeyCode.UpArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Down = c.Bind("Keys", "Next task", KeyCode.DownArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Left = c.Bind("Keys", "Show map", KeyCode.LeftArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Right = c.Bind("Keys", "Show tasks", KeyCode.RightArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Select = c.Bind("Keys", "Unfold task", KeyCode.Return, "Shows or hides the description and progress of the picked task. On the map: back to where you are, after it has been moved.");
    public readonly ConfigEntry<KeyCode> Dimmer = c.Bind("Keys", "Screen darker", KeyCode.Minus, "Works while the PDA is out, with one or two hands. Hold it to go on.");
    public readonly ConfigEntry<KeyCode> Brighter = c.Bind("Keys", "Screen brighter", KeyCode.Equals, "Works while the PDA is out, with one or two hands. Hold it to go on.");
    public readonly ConfigEntry<float> Brightness = c.Bind("Screen", "PDA screen brightness", 1f,
        new ConfigDescription("1 is normal. The brightness keys change this too.", new AcceptableValueRange<float>(ScreenLight.Least, ScreenLight.Most)));
    public readonly ConfigEntry<PdaStart> OpenOn = c.Bind("Screen", "Open on", PdaStart.LastPage, "The page the PDA shows when it is taken out.");
    public readonly ConfigEntry<bool> LongClock = c.Bind("Screen", "24 hour clock", true, "Off: 2:07 PM instead of 14:07.");
    public readonly ConfigEntry<bool> Hints = c.Bind("Screen", "Key hints", true, "The keys that work right now, at the bottom of the screen.");
    public readonly ConfigEntry<float> Reflections = c.Bind("Screen", "Reflections", 1f,
        new ConfigDescription("How strongly sun, lamps and torches shine on the glass. 1 is normal. 0 is off.", new AcceptableValueRange<float>(0f, 2f)));
    public readonly ConfigEntry<float> Volume = c.Bind("Sound", "PDA volume", 1f,
        new ConfigDescription("Volume of the PDA and of handling it. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
    public readonly ConfigEntry<bool> KeySounds = c.Bind("Sound", "Key sounds", true, "The sounds of the PDA's buttons, wheel and refusals.");
    public readonly ConfigEntry<bool> DiarySound = c.Bind("Sound", "Diary sound", true, "A short signal when something new is in the diary, also while the PDA is put away.");
    public readonly ConfigEntry<PdaUnit> Device = c.Bind("Look", "Device", PdaUnit.FieldPda, "The device itself. If it is out, it is put away and the new one is taken out. All of them show the same pages.");
    public readonly ConfigEntry<PdaInterface> Interface = c.Bind("Look", "Interface", PdaInterface.Zone, "How the whole screen looks and is laid out. The PDA restarts when you change it, and comes back to where you were.");
    public readonly ConfigEntry<PdaTheme> ZoneColours = c.Bind("Look", "Theme", PdaTheme.Own, "The colours of the Zone interface. Own: the accent and the background below. Original: as it was made."),
        TerminalColours = c.Bind("Look", "Colours, Terminal", PdaTheme.Original, "The colours of the Terminal interface."), HandheldColours = c.Bind("Look", "Colours, Handheld", PdaTheme.Original, "The colours of the Handheld interface."),
        FieldColours = c.Bind("Look", "Colours, Field", PdaTheme.Original, "The colours of the Field interface.");
    public readonly ConfigEntry<PdaAccent> Accent = c.Bind("Look", "Accent", PdaAccent.Teal, "The colour of what is chosen on the screen. Changing it goes back to your own colours.");
    public readonly ConfigEntry<PdaTone> Tone = c.Bind("Look", "Background", PdaTone.Charcoal, "The dark colours of the screen. Changing it goes back to your own colours.");
    public readonly ConfigEntry<PdaMapFrom> MapFrom = c.Bind("Map", "Map from", PdaMapFrom.Automatic, "Which mod the map on the PDA comes from. Automatic: Satellite when it is installed, else Dynamic Maps. You can change it during a raid. When the chosen one is missing or does not work, the other one is used.");
    public readonly ConfigEntry<bool> MapColours = c.Bind("Look", "Map in theme colours", true, "Draws the map on the PDA in the colours of the theme. Off: the map's own colours. Your own map screen always keeps those.");
    public readonly ConfigEntry<PdaCase> Case = c.Bind("Look", "Case paint", PdaCase.Grey, "The paint of the device itself.");
    public readonly ConfigEntry<bool> Lines = c.Bind("Look", "Screen lines", true, "The faint rows of an older display.");
    public readonly ConfigEntry<float> Wear = c.Bind("Look", "Glass wear", 1f,
        new ConfigDescription("Dust and finger marks that show where light falls on the glass. 1 is normal, 0 is clean.", new AcceptableValueRange<float>(0f, 2f)));
    public readonly ConfigEntry<bool> TasksHere = c.Bind("Pages", "Tasks on this map", true, "Show them on the tasks page.");
    public readonly ConfigEntry<bool> TasksAny = c.Bind("Pages", "Tasks on any map", true, "Show them on the tasks page.");
    public readonly ConfigEntry<bool> TasksOther = c.Bind("Pages", "Tasks on other maps", true, "Show them on the tasks page.");
    public readonly ConfigEntry<bool> DiaryObjectives = c.Bind("Pages", "Diary objectives", true, "Show finished objectives in the diary.");
    public readonly ConfigEntry<bool> DiaryAchievements = c.Bind("Pages", "Diary achievements", true, "Show achievements in the diary.");

    /// <summary>The section of the settings page for the map.</summary>
    public const string Map = "Map";

    /// <summary>What the PDA's own settings page offers. The file and the F12 menu have the same settings, and the keys too.</summary>
    /// <param name="reset">What the last line shows, and what it does.</param>
    public IReadOnlyList<PdaOption> Page(Func<string> reset, Action press)
    {
        static PdaOption Switch(string section, string name, ConfigEntry<bool> e) => PdaOption.Switch(section, name, () => e.Value, on => e.Value = on);
        static PdaOption Number(string section, string name, ConfigEntry<float> e, float least, float most, float step) => PdaOption.Number(section, name, least, most, step, () => e.Value, v => e.Value = v);
        static PdaOption Choice<T>(string section, string name, ConfigEntry<T> e, Func<T, string>? text = null) where T : struct, Enum => PdaOption.Choice(section, name, () => e.Value, v => e.Value = v, text);
        const string look = "Look", screen = "Screen", hold = "Hold", pages = "Pages", sound = "Sound", weather = "Weather", mouse = "Mouse";
        return
        [
            Choice(look, "Device", Device, d => d switch { PdaUnit.RuggedTablet => "Rugged tablet", PdaUnit.HandheldConsole => "Handheld console", _ => "Field PDA" }), Choice(look, "Theme", Interface), PdaOption.Choice(look, "Colours", () => Theme.Value, v => Theme.Value = v, Themes.Name), Choice(look, "Accent", Accent), Choice(look, "Background", Tone), Choice(look, "Case paint", Case), Switch(look, "Screen lines", Lines),
            Number(screen, "Brightness", Brightness, ScreenLight.Least, ScreenLight.Most, 0.1f), Number(screen, "Reflections", Reflections, 0f, 2f, 0.1f), Number(screen, "Glass wear", Wear, 0f, 2f, 0.1f),
            Choice(screen, "Open on", OpenOn, p => p == PdaStart.LastPage ? "Last page" : p.ToString()), Switch(screen, "24 hour clock", LongClock), Switch(screen, "Key hints", Hints),
            Number(hold, "Height", High, 0f, 1f, 0.05f), Number(hold, "Closeness", Distance, 0f, 1f, 0.05f), Number(hold, "Motion", Motion, 0f, 2f, 0.1f), Switch(hold, "Idle movement", Idle),
            Choice(hold, "Wheel moves", Wheel, w => w == PdaWheel.Distance ? "The PDA" : "The page"), Number(hold, "Wheel step", WheelStep, 0.05f, 1f, 0.05f),
            Switch(pages, "Tasks: this map", TasksHere), Switch(pages, "Tasks: any map", TasksAny), Switch(pages, "Tasks: other maps", TasksOther),
            Switch(pages, "Diary: objectives", DiaryObjectives), Switch(pages, "Diary: achievements", DiaryAchievements),
            Number(sound, "Volume", Volume, 0f, 1f, 0.05f), Switch(sound, "Key sounds", KeySounds), Switch(sound, "Diary sound", DiarySound),
            Switch(weather, "Rain and snow", Weather), Number(weather, "Weather amount", WeatherAmount, 0.5f, 2f, 0.1f), Switch(weather, "Wipe by itself", WipeAlone),
            Switch(mouse, "Invert scroll", InvertScroll), Switch(mouse, "Invert closeness", InvertDistance), Switch(mouse, "Tab closes the PDA", TabCloses),
            // Its first group is about any map, the others come from the mod that makes the map.
            Choice("General", "Map from", MapFrom, m => m == PdaMapFrom.DynamicMaps ? "Dynamic Maps" : m.ToString()).Noted(() => PdaMap.Note).In(Map), Switch("General", "Map in theme colours", MapColours).In(Map), Switch("General", "Map buttons", MapButtons).In(Map),
            .. PdaMap.Options.Select(o => o.In(Map)),
            PdaOption.Button("Reset", "All settings on these pages", reset, press),
        ];
    }

    /// <summary>Back to how it came. The keys stay as they are.</summary>
    public void Reset()
    {
        foreach (ConfigEntryBase e in new ConfigEntryBase[]
        {
            Device, Accent, Tone, Interface, ZoneColours, TerminalColours, HandheldColours, FieldColours, MapColours, Case, Lines, Wear, Brightness, Reflections, OpenOn, LongClock, Hints, Volume, KeySounds, DiarySound, Wheel, WheelStep, InvertDistance, Distance, High, Motion, Idle, Weather, WeatherAmount, WipeAlone, TabCloses, InvertScroll, MapButtons,
            TasksHere, TasksAny, TasksOther, DiaryObjectives, DiaryAchievements,
        }) e.BoxedValue = e.DefaultValue;
        MapFrom.Value = (PdaMapFrom)MapFrom.DefaultValue;
        PdaMap.Reset();
    }
}
