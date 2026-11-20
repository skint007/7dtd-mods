using System;
using System.Text.RegularExpressions;
using InControl;

namespace Lean
{
    /// <summary>
    /// The lean keys as InControl actions, so Gears can rebind them with the game's own rebind
    /// window. The game doesn't know about this set, so it never saves or loads it, and the rebind
    /// window doesn't check it against vanilla's keys.
    /// <see cref="LeanGears"/> keeps the bindings in the player's prefs while Gears is installed.
    /// Without Gears, settings.xml picks the keys through <see cref="ParseKey"/>.
    /// </summary>
    internal sealed class LeanActions : PlayerActionsBase
    {
        private const string PrefsKey = "Lean.Bindings";

        public PlayerAction Left;
        public PlayerAction Right;

        public LeanActions()
        {
            Name = "lean";
        }

        public override void CreateActions()
        {
            Left = CreatePlayerAction("LeanLeft");
            Left.UserData = new PlayerActionData.ActionUserData("leanLeftKey", "leanLeftKeyTooltip", PlayerActionData.GroupPlayerControl);
            Right = CreatePlayerAction("LeanRight");
            Right.UserData = new PlayerActionData.ActionUserData("leanRightKey", "leanRightKeyTooltip", PlayerActionData.GroupPlayerControl);
        }

        // Q only toggles god mode in debug mode, and Z only selects blocks in creative mode, so
        // neither does anything in normal survival play.
        public override void CreateDefaultKeyboardBindings()
        {
            Left.AddDefaultBinding(Key.Q);
            Right.AddDefaultBinding(Key.Z);
        }

        public override void CreateDefaultJoystickBindings()
        {
        }

        /// <summary>Replaces the lean keys with the bindings Gears saved, or the defaults if there are none.</summary>
        internal void LoadSavedBindings()
        {
            Left.ResetBindings();
            Right.ResetBindings();
            string saved = SdPlayerPrefs.GetString(PrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(saved))
            {
                Load(saved);
            }
        }

        /// <summary>Saves the lean keys after the player applies a change in Gears.</summary>
        internal void SaveBindings()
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
        /// Turns a Unity KeyCode name such as Q, Mouse3, Alpha5, or KeypadEnter into a binding, or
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
