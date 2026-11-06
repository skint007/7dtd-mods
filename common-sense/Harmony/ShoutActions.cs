using System;
using System.Text.RegularExpressions;
using InControl;

namespace CommonSense
{
    /// <summary>
    /// The shout key as an InControl action, so Gears can rebind it with the game's own rebind
    /// window. The game doesn't know about this set, so it never saves or loads it, and the
    /// rebind window doesn't check it against vanilla's keys, so a key can do both, as the
    /// default already does.
    /// <see cref="CommonSenseGears"/> keeps the binding in the player's prefs while Gears is
    /// installed. Without Gears, settings.xml picks the key through <see cref="ParseKey"/>.
    /// </summary>
    internal sealed class ShoutActions : PlayerActionsBase
    {
        private const string PrefsKey = "CommonSense.Bindings";

        public PlayerAction Shout;

        public ShoutActions()
        {
            Name = "commonSenseShout";
        }

        public override void CreateActions()
        {
            Shout = CreatePlayerAction("Shout");
            Shout.UserData = new PlayerActionData.ActionUserData("commonSenseShoutKey", "commonSenseShoutKeyTooltip", PlayerActionData.GroupPlayerControl);
        }

        public override void CreateDefaultKeyboardBindings()
        {
            Shout.AddDefaultBinding(Key.X);
        }

        public override void CreateDefaultJoystickBindings()
        {
        }

        /// <summary>Replaces the shout key with the binding Gears saved, or the default if there is none.</summary>
        internal void LoadSavedBinding()
        {
            Shout.ResetBindings();
            string saved = SdPlayerPrefs.GetString(PrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(saved))
            {
                Load(saved);
            }
        }

        /// <summary>Saves the shout key after the player applies a change in Gears.</summary>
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
        /// Turns a Unity KeyCode name such as Mouse2, Alpha5, KeypadEnter, or F2 into a binding, or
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
