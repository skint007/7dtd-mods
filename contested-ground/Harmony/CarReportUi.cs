using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// The report window's client side: "Look it over" on a salvage car opens it on that car.
    /// The window reads the car's tile entity as this client has it, which is what the server
    /// last sent (TEFeatureCgCar.Read ignores what clients send), and its buttons run the car's
    /// radial commands through Block.OnBlockActivated, the same code the radial menu runs, so
    /// every check and the request to the server stay where they are.
    /// </summary>
    internal static class CarReport
    {
        internal const string WindowGroup = "cgCarReport";

        /// <summary>As far as the server lets a player be from a car to work on it (CarServer).</summary>
        internal const float Reach = 7f;

        /// <summary>The car the window shows: its block's position.</summary>
        internal static Vector3i Pos;

        // A button's job: the game's timer is a modal window and closes this one, so the
        // server's answer to that job puts it back. jobTimer is true while the job's timer runs;
        // when it finishes, the job's request goes out and waitingFor is its ticket, which the
        // answer carries back. A cancelled timer sends nothing.
        private static bool jobTimer;
        private static int waitingFor;

        // true while a button of the window runs its command
        private static bool fromWindow;

        // goes up with each Look it over, so an open or reopen still waiting to happen gives
        // way to a newer one (which may be on another car)
        private static int opened;

        internal static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            // any Look it over ends what an earlier report was waiting for
            opened++;
            jobTimer = false;
            waitingFor = 0;
            World world = GameManager.Instance.World;
            if (!InReach(world, player, pos))
            {
                // further than the window works (the console's cgcar reaches 8 m): the report
                // as it was before the window, as a tooltip
                TEFeatureCgCar car = CarAt(world, pos);
                if (car != null)
                {
                    CarActions.Tip(player, car.Report());
                }

                return;
            }

            Pos = pos;
            // after the radial menu (or the console) that asked has closed
            GameManager.Instance.StartCoroutine(OpenSoon(0f, false));
        }

        /// <summary>A car action's timer is opening (CarActions.Timed).</summary>
        internal static void TimerStarting(TimerEventData timer)
        {
            // only a button's job; one from the radial menu isn't the report's to reopen on
            jobTimer = fromWindow;
            if (fromWindow)
            {
                // after the job's own finish handler, which sends the request (Sending)
                timer.FullTimeFinishEvent += _ => jobTimer = false;
                timer.CloseEvent += _ => jobTimer = false;
            }
        }

        /// <summary>A car action's request is going to the server (CarActions.Send).</summary>
        internal static void Sending(int ticket)
        {
            if (jobTimer)
            {
                jobTimer = false;
                waitingFor = ticket;
            }
        }

        /// <summary>The server answered a car action (CarActions.Reply).</summary>
        internal static void Replied(int ticket)
        {
            if (ticket == 0 || ticket != waitingFor)
            {
                return;
            }

            waitingFor = 0;
            GameManager.Instance.StartCoroutine(OpenSoon(0.2f, true));
        }

        private static IEnumerator OpenSoon(float delay, bool reopen)
        {
            int asked = opened;
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }
            else
            {
                yield return null;
            }

            World world = GameManager.Instance.World;
            EntityPlayerLocal player = world?.GetPrimaryPlayer();
            GUIWindowManager windows = player?.PlayerUI?.windowManager;
            if (asked != opened || windows == null || player.IsDead() || windows.IsWindowOpen(WindowGroup) || !InReach(world, player, Pos))
            {
                yield break;
            }

            // the player has opened something else meanwhile (their pack, the map), or it is
            // queued to open this frame: leave it
            if (reopen && (windows.IsModalWindowOpen() || windows.windowsToOpen.Exists(w => w.isModal)))
            {
                yield break;
            }

            windows.Open(WindowGroup, true);
        }

        /// <summary>The salvage car at a position, or null.</summary>
        internal static TEFeatureCgCar CarAt(World world, Vector3i pos)
        {
            BlockValue bv = world.GetBlock(pos);
            return !bv.ischild && world.GetTileEntity(pos) is TileEntityComposite te ? te.GetFeature<TEFeatureCgCar>() : null;
        }

        /// <summary>
        /// Whether the player may take gas, parts or the car itself here: not in a trader's
        /// compound or someone else's land claim. The server checks the same (CarServer.Handle).
        /// </summary>
        internal static bool MayTake(World world, EntityPlayer player, Vector3i pos)
        {
            PersistentPlayerData owner = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId);
            return world.CanPickupBlockAt(pos, owner);
        }

        internal static bool InReach(World world, EntityPlayer player, Vector3i pos)
        {
            return world != null && player != null && CarAt(world, pos) != null &&
                   (player.position - (pos.ToVector3() + Vector3.one * 0.5f)).magnitude <= Reach;
        }

        /// <summary>The car's radial commands the menu would offer now, by name (cgEngine...).</summary>
        internal static HashSet<string> Offered(World world, EntityPlayerLocal player, Vector3i pos, HashSet<string> into)
        {
            into.Clear();
            BlockValue bv = world.GetBlock(pos);
            foreach (BlockActivationCommand cmd in bv.Block.GetBlockActivationCommands(world, bv, pos, player))
            {
                if (cmd.enabled)
                {
                    int colon = cmd.text.IndexOf(':');
                    into.Add(colon >= 0 ? cmd.text.Substring(colon + 1) : cmd.text);
                }
            }

            return into;
        }

        /// <summary>
        /// Runs one of the car's radial commands, as if picked from the menu, if the menu would
        /// offer it now.
        /// </summary>
        internal static void Use(EntityPlayerLocal player, string command)
        {
            World world = GameManager.Instance.World;
            BlockValue bv = world.GetBlock(Pos);
            foreach (BlockActivationCommand cmd in bv.Block.GetBlockActivationCommands(world, bv, Pos, player))
            {
                if (cmd.enabled && (cmd.text == command || cmd.text.EndsWith(":" + command)))
                {
                    fromWindow = true;
                    try
                    {
                        bv.Block.OnBlockActivated(cmd.text, world, Pos, bv, player);
                    }
                    finally
                    {
                        fromWindow = false;
                    }

                    return;
                }
            }
        }
    }

    /// <summary>
    /// The report window (Config/XUi_InGame/windows.xml, window cgCarReportWindow): the car and
    /// how it looks, a row per part with its condition, what fixing it takes and whether you
    /// have that on you, the gas, the ignition, and what still stops it from being driven.
    /// It reads the car again four times a second while open, so it follows changes others
    /// make, and closes when the car is gone or you walk away.
    /// </summary>
    [Preserve]
    public class XUiC_CgCarReport : XUiController
    {
        private const string Green = "66ff66";
        private const string Orange = "ff8866";

        // Each button and the radial command it runs.
        private static readonly string[][] Buttons =
        {
            new[] { "btnEngine", "cgEngine" },
            new[] { "btnBattery", "cgBattery" },
            new[] { "btnTakeBattery", "cgTakeBattery" },
            new[] { "btnTyre", "cgTyre" },
            new[] { "btnTakeTyre", "cgTakeTyre" },
            new[] { "btnTank", "cgTank" },
            new[] { "btnSiphon", "cgSiphon" },
            new[] { "btnHotwire", "cgHotwire" },
            new[] { "btnDrive", "cgDrive" },
        };

        private static readonly string[] Rows = { "engine", "battery", "tyres", "tank", "gas", "start" };

        private readonly Dictionary<string, string> values = new Dictionary<string, string>();
        private readonly HashSet<string> offered = new HashSet<string>();
        private float nextRefresh;

        public XUiC_CgCarReport()
        {
            // answered before there's a car or a player, or the bindings are left unwired (see
            // XUiC_CgFactionsWindow)
            foreach (string key in new[] { "title", "icon", "verdict", "looktext", "stops" })
            {
                values[key] = "";
            }

            values["paintcolor"] = values["verdictcolor"] = "255,255,255,255";
            foreach (string row in Rows)
            {
                values[row + "fill"] = "0";
                values[row + "color"] = "255,255,255,255";
                values[row + "value"] = "";
                values[row + "needs"] = "";
            }

            foreach (string[] button in Buttons)
            {
                values["can" + button[1]] = "false";
            }
        }

        public override void Init()
        {
            base.Init();
            foreach (string[] button in Buttons)
            {
                string command = button[1];
                if (GetChildById(button[0]) is XUiC_SimpleButton b)
                {
                    b.OnPressed += (_sender, _mouse) =>
                    {
                        if (xui.playerUI.entityPlayer is EntityPlayerLocal player)
                        {
                            CarReport.Use(player, command);
                            nextRefresh = 0f;
                        }
                    };
                }
            }

            if (GetChildById("btnClose") is XUiC_SimpleButton close)
            {
                close.OnPressed += (_sender, _mouse) => xui.playerUI.windowManager.Close(windowGroup);
            }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Read();
            RefreshBindings();
            nextRefresh = Time.time + 0.25f;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (Time.time < nextRefresh)
            {
                return;
            }

            nextRefresh = Time.time + 0.25f;
            if (!Read())
            {
                xui.playerUI.windowManager.Close(windowGroup);
                return;
            }

            if (changed)
            {
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (values.TryGetValue(bindingName, out string v))
            {
                value = v;
                return true;
            }

            return base.GetBindingValueInternal(ref value, bindingName);
        }

        private bool changed;

        private void Set(string key, string value)
        {
            if (!values.TryGetValue(key, out string old) || old != value)
            {
                values[key] = value;
                changed = true;
            }
        }

        private void Row(string row, float fill, bool ok, string value, string needs)
        {
            Set(row + "fill", Mathf.Clamp01(fill).ToCultureInvariantString());
            Set(row + "color", ok ? "102,220,102,255" : "235,128,96,255");
            Set(row + "value", value);
            Set(row + "needs", needs);
        }

        /// <summary>Reads the car into the bindings; false when there's no car to show.</summary>
        private bool Read()
        {
            changed = false;
            World world = GameManager.Instance.World;
            if (!(xui?.playerUI?.entityPlayer is EntityPlayerLocal player) || player.IsDead() || !CarReport.InReach(world, player, CarReport.Pos))
            {
                return false;
            }

            Vector3i pos = CarReport.Pos;
            TEFeatureCgCar car = CarReport.CarAt(world, pos);
            TEFeatureCgFuel fuel = car.Parent.GetFeature<TEFeatureCgFuel>();
            Block block = world.GetBlock(pos).Block;
            car.Resolve();
            CarReport.Offered(world, player, pos, offered);

            // the car: its model, and how this one is dressed
            Set("title", Localization.Get(block.GetIconName()));
            Set("icon", block.GetIconName());
            Transform model = car.Parent.GetChunk()?.GetBlockEntity(pos)?.transform;
            CarLook look = CarLook.For(car.LookSeed(), CarModelInfo.Read(model));
            Set("paintcolor", Xui(look.Paint));
            Set("looktext", look.Words());

            string wrench = Wrench(player);
            int engine = car.Engine;
            Row("engine", engine / 100f, engine >= TEFeatureCgCar.EngineRuns,
                engine + "%" + (engine >= 100 ? ", like new" : engine >= TEFeatureCgCar.EngineRuns ? ", it runs" : ", won't run"),
                engine >= 100 ? "Nothing to fix."
                    : $"A repair kit ({Have(player, TEFeatureCgCar.RepairKit, 1)}) and a wrench ({wrench}): +{TEFeatureCgCar.EnginePerKit}% a kit, {TEFeatureCgCar.EngineRuns}% to run.");

            int charge = car.BatteryCharge;
            bool battery = charge >= TEFeatureCgCar.BatteryStarts;
            Row("battery", charge / 100f, battery, battery ? $"{charge}% charged" : charge > 0 ? $"{charge}%, dead" : "dead",
                battery ? $"Works. A wrench ({wrench}) takes it out."
                    : $"Fit a car battery with {TEFeatureCgCar.BatteryStarts}% charge or more ({Have(ChargedBatteries(player), 1)}) with a wrench ({wrench}).");

            int flats = car.Flats;
            Row("tyres", (4 - flats) / 4f, flats == 0, flats == 0 ? "all four good" : $"{4 - flats} of 4 good",
                flats > 0 ? $"A car tyre for each flat ({Have(player, TEFeatureCgCar.Tyre, flats)}) and a wrench ({wrench})."
                    : $"All good. A wrench ({wrench}) takes a wheel off.");

            bool holds = car.Tank >= TEFeatureCgCar.TankHolds;
            Row("tank", car.Tank / 100f, holds, holds ? "holds" : "leaks",
                holds ? "Nothing to fix."
                    : $"{TEFeatureCgCar.TankPatchTape} duct tape ({Have(player, TEFeatureCgCar.DuctTape, TEFeatureCgCar.TankPatchTape)}) and a wrench ({wrench}).");

            int gas = fuel?.Fuel ?? 0;
            int capacity = Mathf.Max(1, fuel?.Capacity ?? 1);
            Row("gas", gas / (float)capacity, gas > 0, $"{gas} of {fuel?.Capacity ?? 0}",
                gas > 0 ? $"A siphon hose ({Have(player, TEFeatureCgFuel.HoseItem, 1)}) gets it out into gas cans; it goes with the car if you drive it." : "The tank is dry.");

            Row("start", car.CanStart ? 1f : 0f, car.CanStart, car.Keys ? "the keys are in it" : car.Hotwired ? "hotwired" : "no keys",
                car.CanStart ? "Nothing to fix." : $"Hotwire it with a wire tool ({Have(player, TEFeatureCgCar.WireTool, 1)}). That needs a working battery.");

            // taking gas, parts or the car: the server refuses it in a trader's compound, a
            // faction base or someone else's land claim, so say so. The buttons stay as the
            // radial menu offers them and the server decides: this client's view of a land
            // claim's expiry can be hours off the server's (its own clock and time zone).
            bool mayTake = CarReport.MayTake(world, player, pos);
            string stops = car.WhatStopsIt();
            bool ready = stops == null && mayTake;
            Set("verdict", ready ? (gas > 0 ? "Ready to drive" : "Starts, but no gas") : stops == null ? "Can't take it here" : "Won't drive yet");
            Set("verdictcolor", ready && gas > 0 ? "102,220,102,255" : "235,128,96,255");
            string inTheWay = stops ?? "";
            if (!mayTake)
            {
                inTheWay = (inTheWay + " You can't take anything from it here (a trader's compound, a faction base or someone else's land claim), only work on it.").Trim();
            }

            Set("stops", !ready ? inTheWay
                : gas > 0 ? "Nothing is in the way: drive it away."
                : "Nothing is in the way, but the tank is dry: put gas in it before you go anywhere.");

            foreach (string[] button in Buttons)
            {
                Set("can" + button[1], offered.Contains(button[1]).ToString());
            }

            return true;
        }

        // "2 on you" in green, or "none on you" in orange
        private static string Have(EntityPlayerLocal player, string item, int count) => Have(CarActions.Count(player, item), count);

        private static string Have(int n, int count)
        {
            return n >= count ? $"[{Green}]{n} on you[-]" : n == 0 ? $"[{Orange}]none on you[-]" : $"[{Orange}]only {n} on you[-]";
        }

        // car batteries with enough charge to start a car: the server refuses a flatter one
        private static int ChargedBatteries(EntityPlayerLocal player)
        {
            int type = ItemClass.GetItem(TEFeatureCgCar.Battery).type;
            int n = 0;
            foreach (ItemStack stack in player.PlayerUI.xui.PlayerInventory.GetAllItemStacks())
            {
                if (stack != null && !stack.IsEmpty() && stack.itemValue.type == type)
                {
                    CarBattery.Unpack(CarBattery.Pack(stack.itemValue), out _, out int charge);
                    if (charge >= TEFeatureCgCar.BatteryStarts)
                    {
                        n += stack.count;
                    }
                }
            }

            return n;
        }

        private static string Wrench(EntityPlayerLocal player)
        {
            foreach (string item in TEFeatureCgCar.Wrenches)
            {
                if (CarActions.Has(player, item))
                {
                    return $"[{Green}]{Localization.Get(item)}[-]";
                }
            }

            return $"[{Orange}]none on you[-]";
        }

        private static string Xui(Color c)
        {
            Color32 c32 = c;
            return $"{c32.r},{c32.g},{c32.b},255";
        }
    }
}
