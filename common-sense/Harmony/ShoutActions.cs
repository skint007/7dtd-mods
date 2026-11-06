using System;
using System.Text.RegularExpressions;
using InControl;
using Platform;

namespace CommonSense
{
    /// <summary>
    /// The shout key as an InControl action, so Gears can rebind it with the game's own rebind
    /// window. The game doesn't know about this set, so it never saves or loads it.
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

            // Have the rebind window warn when a new key is already one of vanilla's on-foot keys.
            PlayerActionsLocal vanilla = PlatformManager.NativePlatform.Input.PrimaryPlayer;
            UserData = new PlayerActionData.ActionSetUserData(vanilla, vanilla.PermanentActions);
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

        private static readonly Regex NumberedKey = new Regex(@"^(Mouse|Alpha|Keypad)([0-9])$", RegexOptions.IgnoreCase);

        private static readonly Mouse[] MouseButtons =
        {
            Mouse.LeftButton, Mouse.RightButton, Mouse.MiddleButton,
            Mouse.Button4, Mouse.Button5, Mouse.Button6, Mouse.Button7,
        };

        /// <summary>
        /// Turns a Unity KeyCode name such as Mouse2, Alpha5, or F2 into a binding, or returns
        /// null when it isn't a key. Only names count, never numbers or comma lists.
        /// </summary>
        internal static BindingSource ParseKey(string name)
        {
            Match numbered = NumberedKey.Match(name);
            if (numbered.Success)
            {
                int digit = numbered.Groups[2].Value[0] - '0';
                switch (numbered.Groups[1].Value.ToLowerInvariant())
                {
                    case "mouse":
                        return digit < MouseButtons.Length ? new MouseBindingSource(MouseButtons[digit]) : null;
                    case "alpha":
                        return new KeyBindingSource(Key.Key0 + digit);
                    default:
                        return new KeyBindingSource(Key.Pad0 + digit);
                }
            }

            // Most other KeyCode names, such as X, F2, Space, or LeftShift, match InControl's names.
            string keyName = Array.Find(Enum.GetNames(typeof(Key)), n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (keyName == null || keyName == nameof(Key.None))
            {
                return null;
            }

            return new KeyBindingSource((Key)Enum.Parse(typeof(Key), keyName));
        }
    }
}
