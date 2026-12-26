using System;
using System.Text.RegularExpressions;
using InControl;

namespace PoiGps
{
    /// <summary>
    /// The key that shows the way as an InControl action, so Gears can rebind it with the game's own
    /// rebind window. The game doesn't know about this set, so it never saves or loads it, and the
    /// rebind window doesn't check it against vanilla's keys.
    /// <see cref="PoiGpsGears"/> keeps the binding in the player's prefs while Gears is installed.
    /// Without Gears, settings.xml picks the key through <see cref="ParseKey"/>.
    /// </summary>
    internal sealed class GpsActions : PlayerActionsBase
    {
        private const string PrefsKey = "PoiGps.Bindings";

        public PlayerAction Show;

        public GpsActions()
        {
            Name = "poiGps";
        }

        public override void CreateActions()
        {
            Show = CreatePlayerAction("ShowWay");
            Show.UserData = new PlayerActionData.ActionUserData("poiGpsKey", "poiGpsKeyTooltip", PlayerActionData.GroupPlayerControl);
        }

        // Vanilla uses every letter and number. The period key does nothing in it.
        public override void CreateDefaultKeyboardBindings()
        {
            Show.AddDefaultBinding(Key.Period);
        }

        public override void CreateDefaultJoystickBindings()
        {
        }

        /// <summary>Replaces the key with the binding Gears saved, or the default if there is none.</summary>
        internal void LoadSavedBinding()
        {
            Show.ResetBindings();
            string saved = SdPlayerPrefs.GetString(PrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(saved))
            {
                Load(saved);
            }
        }

        /// <summary>Saves the key after the player applies a change in Gears.</summary>
        internal void SaveBinding()
        {
            SdPlayerPrefs.SetString(PrefsKey, Save());
            SdPlayerPrefs.Save();
        }

        private static readonly Regex MouseButton = new Regex(@"^Mouse([0-6])$", RegexOptions.IgnoreCase);

        private static readonly Mouse[] MouseButtons =
        {
            Mouse.LeftButton, Mouse.RightButton, Mouse.MiddleButton,
            Mouse.Button4, Mouse.Button5, Mouse.Button6, Mouse.Button7,
        };

        /// <summary>
        /// Turns a Unity KeyCode name such as Period, Mouse3, Alpha5, or KeypadEnter into a binding, or
        /// returns null when it isn't a key InControl knows. Only names count, never numbers or
        /// comma lists. A few rare keys, such as Pause and ScrollLock, have no InControl name.
        /// </summary>
        internal static BindingSource ParseKey(string name)
        {
            Match mouse = MouseButton.Match(name);
            if (mouse.Success)
            {
                return new MouseBindingSource(MouseButtons[mouse.Groups[1].Value[0] - '0']);
            }

            // Unity's AlphaN and KeypadX are InControl's KeyN and PadX. Most other names, such as
            // X, F2, Space, or LeftShift, are the same in both.
            string renamed = Regex.Replace(name, "^Alpha", "Key", RegexOptions.IgnoreCase);
            renamed = Regex.Replace(renamed, "^Keypad", "Pad", RegexOptions.IgnoreCase);
            string keyName = Array.Find(Enum.GetNames(typeof(Key)), n => n.Equals(renamed, StringComparison.OrdinalIgnoreCase));
            if (keyName == null || keyName == nameof(Key.None))
            {
                return null;
            }

            return new KeyBindingSource((Key)Enum.Parse(typeof(Key), keyName));
        }
    }
}
