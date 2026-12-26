using System;
using System.Collections.Generic;
using Audio;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Gas left in a car by the road. Every car that used to give gas when you scrapped it has
    /// this instead (Config/blocks.xml), and so does every salvageable car. You siphon it out
    /// with a siphon hose; scrapping the car gives none.
    ///
    /// The amount starts as a roll seeded by the world and the car's position, so the client and
    /// the server agree on it without a word between them, and the tile entity only stores it
    /// once someone has taken some.
    /// </summary>
    [Preserve]
    public class TEFeatureCgFuel : TEFeatureAbs
    {
        internal const string HoseItem = "cgSiphonHose";
        internal const string GasItem = "ammoGasCan";
        private const byte Version = 1;

        private int min;
        private int max;

        // -1 until someone siphons: then the gas that is left
        internal int Stored = -1;

        public override void Init(TileEntityComposite _parent, TileEntityFeatureData _featureData)
        {
            base.Init(_parent, _featureData);
            string range = "0,0";
            _featureData.Props.ParseString("Fuel", ref range);
            CarRolls.ParseRange(range, out min, out max);
        }

        public override void CopyFromInternal(TileEntityComposite _other)
        {
            if (_other.TryGetSelfOrFeature(out TEFeatureCgFuel other))
            {
                Stored = other.Stored;
            }
        }

        // a damaged car turning into its next wreck keeps what is left in the tank
        public override void UpgradeDowngradeFrom(TileEntityComposite _other)
        {
            base.UpgradeDowngradeFrom(_other);
            CopyFromInternal(_other);
        }

        public int Fuel => Stored >= 0 ? Stored : CarRolls.Range(ToWorldPos(), 11, min, max);

        public int Capacity => max;

        public override void Read(PooledBinaryReader _br, StreamModeRead _eStreamMode)
        {
            base.Read(_br, _eStreamMode);
            _br.ReadByte();
            int stored = _br.ReadInt32();
            // only the server changes the gas (CarServer); a client sending the whole tile entity
            // back for a glovebox change must not put back gas it had not heard was gone
            if (_eStreamMode != StreamModeRead.FromClient)
            {
                Stored = stored;
            }
        }

        public override void Write(PooledBinaryWriter _bw, StreamModeWrite _eStreamMode)
        {
            base.Write(_bw, _eStreamMode);
            _bw.Write(Version);
            _bw.Write(Stored);
        }

        public override void InitBlockActivationCommands(Action<BlockActivationCommand, TileEntityComposite.EBlockCommandOrder, TileEntityFeatureData> _addCallback)
        {
            base.InitBlockActivationCommands(_addCallback);
            _addCallback(new BlockActivationCommand("cgSiphon", "gas", _enabled: true), TileEntityComposite.EBlockCommandOrder.Normal, FeatureData);
        }

        public override bool AllowBlockActivationCommand(ITileEntityFeature _module, ReadOnlySpan<char> _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityAlive _entityFocusing)
        {
            if (!base.AllowBlockActivationCommand(_module, _commandName, _world, _blockPos, _blockValue, _entityFocusing))
            {
                return false;
            }

            if (Equals(_module) && CommandIs(_commandName, "cgSiphon"))
            {
                return Fuel > 0;
            }

            return true;
        }

        public override bool OnBlockActivated(ReadOnlySpan<char> _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            base.OnBlockActivated(_commandName, _world, _blockPos, _blockValue, _player);
            if (!CommandIs(_commandName, "cgSiphon"))
            {
                return false;
            }

            if (!CarActions.Has(_player, HoseItem))
            {
                CarActions.Missing(_player, HoseItem, "You need a siphon hose to get the gas out.");
                return true;
            }

            float seconds = Mathf.Clamp(2f + Fuel / 40f, 2f, 7f);
            Vector3i pos = ToWorldPos();
            CarActions.Timed(_player, seconds, pos, "Vehicles/Minibike/minibike_refuel", () => CarActions.Send(pos, CarAction.Siphon));
            return true;
        }
    }

    /// <summary>
    /// A car by the road that can be got going again: an engine, a battery, a gas tank and four
    /// tyres, each in its own state, and maybe the keys. Hotwire it (or find the keys), fix what
    /// is broken, and drive it away: the block becomes an <see cref="EntityCgCar"/> with its gas,
    /// paint and engine condition.
    ///
    /// Like the gas, the starting state is a roll seeded by the world and the position, stored
    /// only once something changes.
    /// </summary>
    [Preserve]
    public class TEFeatureCgCar : TEFeatureAbs
    {
        internal const string WireTool = "meleeToolWireTool";
        internal const string RepairKit = "resourceRepairKit";
        internal const string Battery = "carBattery";
        internal const string Tyre = "cgCarTyre";
        internal const string DuctTape = "resourceDuctTape";
        internal static readonly string[] Wrenches = { "meleeToolSalvageT1Wrench", "meleeToolSalvageT2Ratchet", "meleeToolSalvageT3ImpactDriver", "meleeToolRepairT1ClawHammer", "meleeToolRepairT3Nailgun" };

        internal const int EngineRuns = 25;
        internal const int BatteryStarts = 25;
        internal const int TankHolds = 35;
        internal const int EnginePerKit = 30;
        internal const int TankPatchTape = 2;
        private const byte Version = 2;

        internal string Vehicle = "";

        // a block with a TintColor is that paint; one without takes whatever its look rolls
        internal Color Paint = Color.white;
        internal bool Painted;

        // set once anything about the car changes; until then it is the roll
        internal bool Changed;
        internal int Engine;
        internal int BatteryCharge;
        internal int Tank;
        internal int FlatTyres; // bit per wheel: front left, front right, rear left, rear right
        internal bool Keys;
        internal bool Hotwired;
        internal int BatteryQuality = 1; // the fitted battery's, so taking it out gives that one back

        public override void Init(TileEntityComposite _parent, TileEntityFeatureData _featureData)
        {
            base.Init(_parent, _featureData);
            _featureData.Props.ParseString("Vehicle", ref Vehicle);
            Block block = _parent.TeData.Block;
            if (block.tintColor.a > 0f)
            {
                Paint = block.tintColor;
                Painted = true;
            }
        }

        public override void CopyFromInternal(TileEntityComposite _other)
        {
            if (_other.TryGetSelfOrFeature(out TEFeatureCgCar other))
            {
                Changed = other.Changed;
                Engine = other.Engine;
                BatteryCharge = other.BatteryCharge;
                Tank = other.Tank;
                FlatTyres = other.FlatTyres;
                Keys = other.Keys;
                Hotwired = other.Hotwired;
                BatteryQuality = other.BatteryQuality;
            }
        }

        public override void UpgradeDowngradeFrom(TileEntityComposite _other)
        {
            base.UpgradeDowngradeFrom(_other);
            CopyFromInternal(_other);
        }

        /// <summary>
        /// The seed of how this car looks (<see cref="CarLook"/>): rolled from where it stands,
        /// so it is the same on every client without being sent, with the block's paint, if it
        /// has one, in the low five bits. The car you drive away keeps it.
        /// </summary>
        internal int LookSeed()
        {
            int seed = (int)(CarRolls.Bits(ToWorldPos(), 40) & CarLook.Rolled);
            if (Painted)
            {
                seed = CarLook.PaintChosen | (seed & ~31) | CarLook.NearestPaint(Paint);
            }

            return seed == 0 ? 32 : seed;
        }

        /// <summary>Fills in the roll when nothing has changed yet.</summary>
        internal void Resolve()
        {
            if (Changed)
            {
                return;
            }

            Vector3i pos = ToWorldPos();
            Engine = CarRolls.Chance(pos, 1, 0.35f) ? CarRolls.Range(pos, 2, 55, 100) : CarRolls.Range(pos, 3, 0, 55);
            BatteryCharge = CarRolls.Chance(pos, 4, 0.4f) ? CarRolls.Range(pos, 5, 30, 100) : CarRolls.Range(pos, 6, 0, 20);
            Tank = CarRolls.Chance(pos, 7, 0.75f) ? CarRolls.Range(pos, 8, 50, 100) : CarRolls.Range(pos, 9, 5, 30);
            FlatTyres = 0;
            for (int i = 0; i < 4; i++)
            {
                if (CarRolls.Chance(pos, 20 + i, 0.3f))
                {
                    FlatTyres |= 1 << i;
                }
            }

            Keys = CarRolls.Chance(pos, 10, 0.12f);
            Hotwired = false;
            BatteryQuality = CarRolls.Range(pos, 12, 1, 3);
        }

        /// <summary>
        /// Call before changing anything: fixes the roll in place, so the change is made to it
        /// and not undone by the next <see cref="Resolve"/>. Call <see cref="TEFeatureAbs.SetModified"/>
        /// after the change, which is when the game sends the car to clients.
        /// </summary>
        internal void BeginChange()
        {
            Resolve();
            Changed = true;
        }

        internal int Flats
        {
            get
            {
                int n = 0;
                for (int i = 0; i < 4; i++)
                {
                    if ((FlatTyres & (1 << i)) != 0)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        internal bool CanStart => Keys || Hotwired;

        /// <summary>What still stops the car from being driven, or null when nothing does.</summary>
        internal string WhatStopsIt()
        {
            Resolve();
            var problems = new List<string>();
            if (Engine < EngineRuns)
            {
                problems.Add("the engine needs work");
            }

            if (BatteryCharge < BatteryStarts)
            {
                problems.Add("the battery is dead");
            }

            if (Flats > 0)
            {
                problems.Add(Flats == 1 ? "a tyre is flat" : $"{Flats} tyres are flat");
            }

            if (Tank < TankHolds)
            {
                problems.Add("the gas tank leaks");
            }

            if (!CanStart)
            {
                problems.Add("there are no keys: hotwire it");
            }

            if (problems.Count == 0)
            {
                return null;
            }

            string text = string.Join(", ", problems);
            return char.ToUpperInvariant(text[0]) + text.Substring(1) + ".";
        }

        public override void Read(PooledBinaryReader _br, StreamModeRead _eStreamMode)
        {
            base.Read(_br, _eStreamMode);
            byte version = _br.ReadByte();
            bool changed = _br.ReadBoolean();
            int engine = _br.ReadByte();
            int battery = _br.ReadByte();
            int tank = _br.ReadByte();
            int flats = _br.ReadByte();
            bool keys = _br.ReadBoolean();
            bool hotwired = _br.ReadBoolean();
            int quality = version >= 2 ? _br.ReadByte() : 2;
            // only the server changes the car (CarServer): see TEFeatureCgFuel.Read
            if (_eStreamMode == StreamModeRead.FromClient)
            {
                return;
            }

            Changed = changed;
            Engine = engine;
            BatteryCharge = battery;
            Tank = tank;
            FlatTyres = flats;
            Keys = keys;
            Hotwired = hotwired;
            BatteryQuality = quality;
            CarModel.Refresh(this);
        }

        public override void Write(PooledBinaryWriter _bw, StreamModeWrite _eStreamMode)
        {
            base.Write(_bw, _eStreamMode);
            _bw.Write(Version);
            _bw.Write(Changed);
            _bw.Write((byte)Engine);
            _bw.Write((byte)BatteryCharge);
            _bw.Write((byte)Tank);
            _bw.Write((byte)FlatTyres);
            _bw.Write(Keys);
            _bw.Write(Hotwired);
            _bw.Write((byte)BatteryQuality);
        }

        public override void SetBlockEntityData(BlockEntityData _blockEntityData)
        {
            base.SetBlockEntityData(_blockEntityData);
            CarModel.Refresh(this);
        }

        public override string GetActivationText(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityAlive _entityFocusing, string _activateHotkeyMarkup, string _focusedTileEntityName)
        {
            Resolve();
            string state = WhatStopsIt() == null ? "[66ff66]ready to drive[-]" : $"engine {Engine}%";
            return $"{_activateHotkeyMarkup} {_focusedTileEntityName} ({state})";
        }

        public override void InitBlockActivationCommands(Action<BlockActivationCommand, TileEntityComposite.EBlockCommandOrder, TileEntityFeatureData> _addCallback)
        {
            base.InitBlockActivationCommands(_addCallback);
            _addCallback(new BlockActivationCommand("cgInspect", "report", _enabled: true), TileEntityComposite.EBlockCommandOrder.First, FeatureData);
            _addCallback(new BlockActivationCommand("cgDrive", "drive", _enabled: true), TileEntityComposite.EBlockCommandOrder.First, FeatureData);
            _addCallback(new BlockActivationCommand("cgHotwire", "electric_switch", _enabled: true), TileEntityComposite.EBlockCommandOrder.Normal, FeatureData);
            _addCallback(new BlockActivationCommand("cgEngine", "wrench", _enabled: true), TileEntityComposite.EBlockCommandOrder.Normal, FeatureData);
            _addCallback(new BlockActivationCommand("cgBattery", "battery", _enabled: true), TileEntityComposite.EBlockCommandOrder.Normal, FeatureData);
            _addCallback(new BlockActivationCommand("cgTyre", "tool", _enabled: true), TileEntityComposite.EBlockCommandOrder.Normal, FeatureData);
            _addCallback(new BlockActivationCommand("cgTank", "tool", _enabled: true), TileEntityComposite.EBlockCommandOrder.Normal, FeatureData);
            _addCallback(new BlockActivationCommand("cgTakeBattery", "hand", _enabled: true), TileEntityComposite.EBlockCommandOrder.Last, FeatureData);
            _addCallback(new BlockActivationCommand("cgTakeTyre", "hand", _enabled: true), TileEntityComposite.EBlockCommandOrder.Last, FeatureData);
        }

        public override bool AllowBlockActivationCommand(ITileEntityFeature _module, ReadOnlySpan<char> _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityAlive _entityFocusing)
        {
            if (!base.AllowBlockActivationCommand(_module, _commandName, _world, _blockPos, _blockValue, _entityFocusing))
            {
                return false;
            }

            if (!Equals(_module))
            {
                return true;
            }

            Resolve();
            if (CommandIs(_commandName, "cgInspect"))
            {
                return true;
            }

            if (CommandIs(_commandName, "cgDrive"))
            {
                return WhatStopsIt() == null;
            }

            if (CommandIs(_commandName, "cgHotwire"))
            {
                return !CanStart;
            }

            if (CommandIs(_commandName, "cgEngine"))
            {
                return Engine < 100;
            }

            if (CommandIs(_commandName, "cgBattery"))
            {
                return BatteryCharge < BatteryStarts;
            }

            if (CommandIs(_commandName, "cgTyre"))
            {
                return Flats > 0;
            }

            if (CommandIs(_commandName, "cgTank"))
            {
                return Tank < TankHolds;
            }

            if (CommandIs(_commandName, "cgTakeBattery"))
            {
                return BatteryCharge >= BatteryStarts;
            }

            if (CommandIs(_commandName, "cgTakeTyre"))
            {
                return Flats < 4;
            }

            return true;
        }

        public override bool OnBlockActivated(ReadOnlySpan<char> _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            base.OnBlockActivated(_commandName, _world, _blockPos, _blockValue, _player);
            Resolve();
            Vector3i pos = ToWorldPos();
            if (CommandIs(_commandName, "cgInspect"))
            {
                CarReport.Open(_player, pos);
                return true;
            }

            if (CommandIs(_commandName, "cgDrive"))
            {
                CarActions.Timed(_player, 2f, pos, "Vehicles/Suv/suv_startup", () => CarActions.Send(pos, CarAction.Drive));
                return true;
            }

            if (CommandIs(_commandName, "cgHotwire"))
            {
                if (!CarActions.Has(_player, WireTool))
                {
                    CarActions.Missing(_player, WireTool, "You need a wire tool to hotwire it.");
                    return true;
                }

                if (BatteryCharge < BatteryStarts)
                {
                    CarActions.Tip(_player, "The battery is dead: there's nothing to hotwire with.");
                    return true;
                }

                CarActions.Timed(_player, 8f, pos, "Misc/unlocking", () => CarActions.Send(pos, CarAction.Hotwire));
                return true;
            }

            if (CommandIs(_commandName, "cgEngine"))
            {
                return Repair(_player, pos, CarAction.Engine, 6f, RepairKit, 1, "You need a repair kit for the engine.");
            }

            if (CommandIs(_commandName, "cgBattery"))
            {
                return Repair(_player, pos, CarAction.Battery, 4f, Battery, 1, "You need a car battery.");
            }

            if (CommandIs(_commandName, "cgTyre"))
            {
                return Repair(_player, pos, CarAction.Tyre, 5f, Tyre, 1, "You need a car tyre.");
            }

            if (CommandIs(_commandName, "cgTank"))
            {
                return Repair(_player, pos, CarAction.Tank, 4f, DuctTape, TankPatchTape, $"You need {TankPatchTape} duct tape to patch the tank.");
            }

            if (CommandIs(_commandName, "cgTakeBattery"))
            {
                if (!CarActions.HasAny(_player, Wrenches))
                {
                    CarActions.Missing(_player, Wrenches[0], "You need a wrench to take the battery out.");
                    return true;
                }

                CarActions.Timed(_player, 4f, pos, "UseActions/salvage_metal", () => CarActions.Send(pos, CarAction.TakeBattery));
                return true;
            }

            if (CommandIs(_commandName, "cgTakeTyre"))
            {
                if (!CarActions.HasAny(_player, Wrenches))
                {
                    CarActions.Missing(_player, Wrenches[0], "You need a wrench to take a wheel off.");
                    return true;
                }

                CarActions.Timed(_player, 5f, pos, "UseActions/salvage_metal", () => CarActions.Send(pos, CarAction.TakeTyre));
                return true;
            }

            return false;
        }

        private static bool Repair(EntityPlayerLocal player, Vector3i pos, CarAction action, float seconds, string part, int count, string missing)
        {
            if (!CarActions.HasAny(player, Wrenches))
            {
                CarActions.Missing(player, Wrenches[0], "You need a wrench (or a hammer) to work on it.");
                return true;
            }

            if (!CarActions.Has(player, part, count))
            {
                CarActions.Missing(player, part, missing);
                return true;
            }

            CarActions.Timed(player, seconds, pos, "UseActions/repair_metal", () =>
            {
                // taken here, on the client that holds the inventory; the server gives it back
                // if the car changed meanwhile
                if (CarActions.Take(player, part, count, out int ticket))
                {
                    CarActions.Send(pos, action, ticket, action == CarAction.Battery ? CarActions.BatteryTaken(ticket) : 0);
                }
            });
            return true;
        }

        internal string Report()
        {
            Resolve();
            TEFeatureCgFuel fuel = Parent.GetFeature<TEFeatureCgFuel>();
            string Good(bool ok, string text) => ok ? text : $"[ff8866]{text}[-]";
            string tyres = Flats == 0 ? "all four good" : Flats == 4 ? "all four flat" : $"{4 - Flats} good, {Flats} flat";
            string gas = fuel == null ? "" : $"\nGas: {fuel.Fuel} of {fuel.Capacity}";
            string start = Keys ? "The keys are in it." : Hotwired ? "Hotwired." : "No keys.";
            string verdict = WhatStopsIt() ?? "[66ff66]It should start.[-]";
            return $"Engine: {Good(Engine >= EngineRuns, Engine + "%")}  Battery: {Good(BatteryCharge >= BatteryStarts, BatteryCharge + "%")}\n" +
                   $"Tyres: {Good(Flats == 0, tyres)}  Tank: {Good(Tank >= TankHolds, Tank >= TankHolds ? "holds" : "leaks")}{gas}\n{start} {verdict}";
        }
    }

    /// <summary>Deterministic rolls from the world seed and a block position.</summary>
    internal static class CarRolls
    {
        internal static void ParseRange(string text, out int min, out int max)
        {
            string[] parts = text.Split(',');
            min = int.Parse(parts[0].Trim());
            max = parts.Length > 1 ? int.Parse(parts[1].Trim()) : min;
            if (max < min)
            {
                (min, max) = (max, min);
            }
        }

        private static uint Hash(Vector3i pos, int salt)
        {
            // not World.Seed: a server reads that from the save, a client hashes the game name,
            // and they differ once a save is restored under another name. The name they share.
            bool client = SingletonMonoBehaviour<ConnectionManager>.Instance?.IsClient ?? false;
            int seed = GamePrefs.GetString(client ? EnumGamePrefs.GameNameClient : EnumGamePrefs.GameName).GetHashCode();
            unchecked
            {
                uint h = 2166136261u;
                foreach (int v in new[] { seed, pos.x, pos.y, pos.z, salt })
                {
                    h = (h ^ (uint)v) * 16777619u;
                    h ^= h >> 15;
                    h *= 2246822519u;
                    h ^= h >> 13;
                }

                return h;
            }
        }

        internal static uint Bits(Vector3i pos, int salt) => Hash(pos, salt);

        internal static float Unit(Vector3i pos, int salt) => (Hash(pos, salt) & 0xFFFFFF) / (float)0x1000000;

        internal static bool Chance(Vector3i pos, int salt, float p) => Unit(pos, salt) < p;

        internal static int Range(Vector3i pos, int salt, int min, int max) => min + (int)(Unit(pos, salt) * (max - min + 1));
    }

    /// <summary>
    /// A car battery's quality and charge in one int, for the trip between client and server.
    /// The game keeps a battery's charge as wear: UseTimes out of MaxUseTimes.
    /// </summary>
    internal static class CarBattery
    {
        internal static int Pack(int quality, int charge) => (Mathf.Clamp(quality, 1, 6) << 8) | Mathf.Clamp(charge, 0, 100);

        internal static int Pack(ItemValue value) => Pack(value.Quality, Charge(value));

        /// <summary>A battery's charge, 0 to 100.</summary>
        internal static int Charge(ItemValue value)
        {
            float max = value.MaxUseTimes;
            return max > 0f ? Mathf.RoundToInt(100f * (1f - value.UseTimes / max)) : 100;
        }

        internal static void Unpack(int packed, out int quality, out int charge)
        {
            quality = Mathf.Clamp(packed >> 8, 1, 6);
            charge = Mathf.Clamp(packed & 0xFF, 0, 100);
        }

        internal static ItemValue Make(int packed)
        {
            Unpack(packed, out int quality, out int charge);
            var value = new ItemValue(ItemClass.GetItem(TEFeatureCgCar.Battery).type, quality, quality);
            value.UseTimes = value.MaxUseTimes * (1f - charge / 100f);
            return value;
        }
    }

    /// <summary>Shows a roadside car's state on its model: flat tyres sit low, and its look.</summary>
    internal static class CarModel
    {
        internal static void Refresh(TEFeatureCgCar car)
        {
            if (GameManager.IsDedicatedServer)
            {
                return;
            }

            BlockEntityData data = car.Parent?.GetChunk()?.GetBlockEntity(car.ToWorldPos());
            Transform model = data?.transform;
            if (model == null)
            {
                return;
            }

            car.Resolve();
            for (int i = 0; i < 4; i++)
            {
                bool flat = (car.FlatTyres & (1 << i)) != 0;
                model.Find("Wheel" + i)?.gameObject.SetActive(!flat);
                model.Find("Wheel" + i + "Flat")?.gameObject.SetActive(flat);
            }

            CarPaint.Apply(model, car.LookSeed(), false);
        }
    }

    internal enum CarAction : byte
    {
        Siphon,
        Hotwire,
        Engine,
        Battery,
        Tyre,
        Tank,
        TakeBattery,
        TakeTyre,
        Drive,
    }

    /// <summary>The client half: checks, timers, inventory, and the request to the server.</summary>
    internal static class CarActions
    {
        internal static bool Has(EntityPlayerLocal player, string item, int count = 1) => Count(player, item) >= count;

        /// <summary>How many of an item the player has in their pack and toolbelt.</summary>
        internal static int Count(EntityPlayerLocal player, string item)
        {
            ItemValue value = ItemClass.GetItem(item);
            if (value.IsEmpty())
            {
                return 0;
            }

            // counting modded ones too: a wrench with a grip on it is still a wrench
            XUiM_PlayerInventory inventory = player.PlayerUI.xui.PlayerInventory;
            return inventory.Backpack.GetItemCount(value, -1, -1, false) + inventory.Toolbelt.GetItemCount(value, false, -1, -1, false);
        }

        internal static bool HasAny(EntityPlayerLocal player, string[] items)
        {
            foreach (string item in items)
            {
                if (Has(player, item))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool Take(EntityPlayerLocal player, string item, int count, out int ticket)
        {
            ticket = 0;
            ItemValue value = ItemClass.GetItem(item);
            if (!Has(player, item, count))
            {
                Tip(player, "You don't have the parts any more.");
                return false;
            }

            if (item == TEFeatureCgCar.Battery && count == 1)
            {
                ticket = TakeBestBattery(player);
                return true;
            }

            var stack = new ItemStack(value, count);
            var removed = new List<ItemStack>();
            player.PlayerUI.xui.PlayerInventory.RemoveItems(new[] { stack }, 1, removed);
            player.PlayerUI.xui.CollectedItemList.RemoveItemStack(stack);
            ticket = NextTicket();
            taken[ticket] = removed;
            return true;
        }

        /// <summary>
        /// Takes the best-charged car battery in the pack or toolbelt, not the first one found:
        /// the server refuses a flat one, so a flat battery ahead of a charged one would block
        /// fitting it. Batteries don't stack, so each is a slot of its own. Returns the ticket.
        /// </summary>
        private static int TakeBestBattery(EntityPlayerLocal player)
        {
            XUiM_PlayerInventory inventory = player.PlayerUI.xui.PlayerInventory;
            int type = ItemClass.GetItem(TEFeatureCgCar.Battery).type;
            Bag pack = inventory.Backpack;
            Inventory belt = inventory.Toolbelt;

            int best = -1;
            int bestCharge = -1;
            bool inPack = false;
            for (int i = 0; i < pack.SlotCount; i++)
            {
                ItemStack stack = pack.ItemGrid[i];
                if (stack.itemValue.type == type && CarBattery.Charge(stack.itemValue) > bestCharge)
                {
                    (best, bestCharge, inPack) = (i, CarBattery.Charge(stack.itemValue), true);
                }
            }

            for (int i = 0; i < belt.Length; i++)
            {
                ItemStack stack = belt.GetItem(i);
                if (stack.itemValue.type == type && CarBattery.Charge(stack.itemValue) > bestCharge)
                {
                    (best, bestCharge, inPack) = (i, CarBattery.Charge(stack.itemValue), false);
                }
            }

            // Has() found one, so best is set
            ItemStack removed = (inPack ? pack.ItemGrid[best] : belt.GetItem(best)).Clone();
            if (inPack)
            {
                pack.SetSlot(best, ItemStack.Empty.Clone());
                inventory.dispatchBackpackItemsChanged();
            }
            else
            {
                belt.clearSlotByIndex(best);
                inventory.dispatchToolbeltItemsChanged();
            }

            player.PlayerUI.xui.CollectedItemList.RemoveItemStack(new ItemStack(removed.itemValue, 1));
            int ticket = NextTicket();
            taken[ticket] = new List<ItemStack> { removed };
            return ticket;
        }

        private static int NextTicket()
        {
            if (++lastTicket <= 0)
            {
                lastTicket = 1;
            }

            return lastTicket;
        }

        // what each Take removed, as it was (quality and all), until the server answers: a
        // refusal gives it back
        private static readonly Dictionary<int, List<ItemStack>> taken = new Dictionary<int, List<ItemStack>>();
        private static int lastTicket;

        internal static void Give(EntityPlayerLocal player, string item, int count)
        {
            ItemValue value = ItemClass.GetItem(item);
            if (!value.IsEmpty() && count > 0)
            {
                Give(player, new ItemStack(value, count));
            }
        }

        private static void Give(EntityPlayerLocal player, ItemStack stack)
        {
            if (stack == null || stack.IsEmpty())
            {
                return;
            }

            // AddItem shows the pickup itself; what doesn't fit lands at the player's feet
            if (!player.PlayerUI.xui.PlayerInventory.AddItem(stack) && !stack.IsEmpty())
            {
                GameManager.Instance.ItemDropServer(stack, player.GetPosition(), Vector3.zero, player.entityId, 60f);
            }
        }

        internal static void Tip(EntityPlayerLocal player, string text, bool denied = false)
        {
            GameManager.ShowTooltip(player, text, string.Empty, denied ? "ui_denied" : null);
        }

        internal static void Missing(EntityPlayerLocal player, string item, string text)
        {
            ItemValue value = ItemClass.GetItem(item);
            if (!value.IsEmpty())
            {
                player.PlayerUI.xui.CollectedItemList.AddItemStack(new ItemStack(value, 0), _bAddOnlyIfNotExisting: true);
            }

            Tip(player, text, true);
        }

        internal static void Timed(EntityPlayerLocal player, float seconds, Vector3i pos, string sound, Action done)
        {
            player.AimingGun = false;
            var data = new TimerEventData { Data = player };
            data.FullTimeFinishEvent += _ => done();
            CarReport.TimerStarting(data);
            XUiC_Timer.OpenTimer(player.PlayerUI.xui, seconds, data);
            if (!string.IsNullOrEmpty(sound))
            {
                Manager.BroadcastPlayByLocalPlayer(pos.ToVector3() + Vector3.one * 0.5f, sound);
            }
        }

        /// <summary>The charge and quality of the battery a Take removed, for the server.</summary>
        internal static int BatteryTaken(int ticket)
        {
            return taken.TryGetValue(ticket, out List<ItemStack> stacks) && stacks.Count > 0 ? CarBattery.Pack(stacks[0].itemValue) : 0;
        }

        internal static void Send(Vector3i pos, CarAction action, int ticket = 0, int detail = 0)
        {
            // every request gets a ticket, which the server's answer carries back: the report
            // window knows its own job's answer by it
            if (ticket == 0)
            {
                ticket = NextTicket();
            }

            CarReport.Sending(ticket);
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections.IsServer)
            {
                EntityPlayerLocal local = GameManager.Instance.World.GetPrimaryPlayer();
                CarServer.Handle(local, pos, action, null, ticket, detail);
            }
            else
            {
                connections.SendToServer(NetPackageManager.GetPackage<NetPackageCgCar>().Setup(pos, action, ticket, detail));
            }
        }

        /// <summary>The server's answer, on the player's own client.</summary>
        internal static void Reply(string text, string item, int count, bool denied, bool refund, int ticket, int detail)
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player == null)
            {
                return;
            }

            if (taken.TryGetValue(ticket, out List<ItemStack> mine))
            {
                taken.Remove(ticket);
            }

            if (refund && mine != null && mine.Count > 0)
            {
                // back as they went, not a fresh roll of the same item
                foreach (ItemStack stack in mine)
                {
                    Give(player, stack);
                }
            }
            else if (item == TEFeatureCgCar.Battery && detail != 0)
            {
                // the battery that was in the car, as it was
                Give(player, new ItemStack(CarBattery.Make(detail), 1));
            }
            else if (!string.IsNullOrEmpty(item))
            {
                Give(player, item, count);
            }

            if (!string.IsNullOrEmpty(text))
            {
                Tip(player, text, denied);
            }

            // a button in the report window started this: put the window back on the car
            CarReport.Replied(ticket);
        }
    }

    /// <summary>The server half: what each action does to a car, and driving it away.</summary>
    internal static class CarServer
    {
        private const float Reach = 7f;

        internal static void Handle(EntityPlayer player, Vector3i pos, CarAction action, ClientInfo client, int ticket, int detail)
        {
            World world = GameManager.Instance.World;
            if (player == null || world == null)
            {
                return;
            }

            void Answer(string text, string item = null, int count = 0, bool denied = false, bool refund = false, int given = 0)
            {
                if (client == null)
                {
                    CarActions.Reply(text, item, count, denied, refund, ticket, given);
                }
                else
                {
                    client.SendPackage(NetPackageManager.GetPackage<NetPackageCgCarReply>().Setup(text, item, count, denied, refund, ticket, given));
                }
            }

            // what a client took for this action and gets back if it can't be done
            string paid = action switch
            {
                CarAction.Engine => TEFeatureCgCar.RepairKit,
                CarAction.Battery => TEFeatureCgCar.Battery,
                CarAction.Tyre => TEFeatureCgCar.Tyre,
                CarAction.Tank => TEFeatureCgCar.DuctTape,
                _ => null,
            };
            int paidCount = action == CarAction.Tank ? TEFeatureCgCar.TankPatchTape : 1;
            void Refuse(string text) => Answer(text, paid, paid == null ? 0 : paidCount, true, paid != null);

            if ((player.position - (pos.ToVector3() + Vector3.one * 0.5f)).magnitude > Reach)
            {
                Refuse("You're too far from the car.");
                return;
            }

            BlockValue block = world.GetBlock(pos);
            if (block.ischild || !(world.GetTileEntity(pos) is TileEntityComposite te))
            {
                Refuse("There's no car there any more.");
                return;
            }

            // taking gas, parts or the car itself: not inside a trader's compound or someone
            // else's land claim, where a wrench couldn't salvage it either
            if (action == CarAction.Siphon || action == CarAction.TakeBattery || action == CarAction.TakeTyre || action == CarAction.Drive)
            {
                PersistentPlayerData owner = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId);
                if (!world.CanPickupBlockAt(pos, owner))
                {
                    Answer("You can't take anything from this car here.", denied: true);
                    return;
                }
            }

            if (action == CarAction.Siphon)
            {
                TEFeatureCgFuel fuel = te.GetFeature<TEFeatureCgFuel>();
                int gas = fuel?.Fuel ?? 0;
                if (gas <= 0)
                {
                    Answer("The tank is dry.", denied: true);
                    return;
                }

                fuel.Stored = 0;
                fuel.SetModified();
                Answer($"You siphon {gas} gas out of the tank.", TEFeatureCgFuel.GasItem, gas);
                return;
            }

            TEFeatureCgCar car = te.GetFeature<TEFeatureCgCar>();
            if (car == null)
            {
                Refuse("You can't do that to this car.");
                return;
            }

            car.Resolve();
            switch (action)
            {
                case CarAction.Hotwire:
                    if (car.CanStart)
                    {
                        Answer("It's already wired.");
                        return;
                    }

                    if (car.BatteryCharge < TEFeatureCgCar.BatteryStarts)
                    {
                        Answer("The battery is dead.", denied: true);
                        return;
                    }

                    int level = player.Progression?.GetProgressionValue("perkGreaseMonkey")?.Level ?? 0;
                    float chance = Mathf.Clamp01(0.45f + 0.11f * level);
                    if (world.GetGameRandom().RandomFloat < chance)
                    {
                        car.BeginChange();
                        car.Hotwired = true;
                        car.SetModified();
                        Answer("The dash lights up. It's hotwired.");
                    }
                    else if (world.GetGameRandom().RandomFloat < 0.4f)
                    {
                        CarAlarm.Sound(pos, player);
                        Answer("Wrong wire: the alarm goes off!", denied: true);
                    }
                    else
                    {
                        Answer("Nothing happens. Try another pair of wires.", denied: true);
                    }

                    return;
                case CarAction.Engine:
                    if (car.Engine >= 100)
                    {
                        Refuse("The engine doesn't need any work.");
                        return;
                    }

                    car.BeginChange();
                    car.Engine = Math.Min(100, car.Engine + TEFeatureCgCar.EnginePerKit);
                    car.SetModified();
                    Answer($"You work on the engine: {car.Engine}%.");
                    return;
                case CarAction.Battery:
                    if (car.BatteryCharge >= TEFeatureCgCar.BatteryStarts)
                    {
                        Refuse("The battery is fine.");
                        return;
                    }

                    CarBattery.Unpack(detail, out int fitQuality, out int fitCharge);
                    if (fitCharge < TEFeatureCgCar.BatteryStarts)
                    {
                        Refuse("That battery is flat too.");
                        return;
                    }

                    car.BeginChange();
                    car.BatteryCharge = fitCharge;
                    car.BatteryQuality = fitQuality;
                    car.SetModified();
                    Answer("You fit the battery.");
                    return;
                case CarAction.Tyre:
                    if (car.Flats == 0)
                    {
                        Refuse("None of the tyres are flat.");
                        return;
                    }

                    car.BeginChange();
                    for (int i = 0; i < 4; i++)
                    {
                        if ((car.FlatTyres & (1 << i)) != 0)
                        {
                            car.FlatTyres &= ~(1 << i);
                            break;
                        }
                    }

                    car.SetModified();
                    CarModel.Refresh(car);
                    Answer(car.Flats == 0 ? "You fit the tyre. All four are good." : $"You fit the tyre. {car.Flats} still flat.");
                    return;
                case CarAction.Tank:
                    if (car.Tank >= TEFeatureCgCar.TankHolds)
                    {
                        Refuse("The tank doesn't leak.");
                        return;
                    }

                    car.BeginChange();
                    car.Tank = 60;
                    car.SetModified();
                    Answer("You tape up the tank. It holds.");
                    return;
                case CarAction.TakeBattery:
                    if (car.BatteryCharge < TEFeatureCgCar.BatteryStarts)
                    {
                        Answer("The battery is dead; it isn't worth taking.", denied: true);
                        return;
                    }

                    car.BeginChange();
                    int takenCharge = car.BatteryCharge;
                    car.BatteryCharge = 0;
                    car.Hotwired = false;
                    car.SetModified();
                    Answer("You take the battery out.", TEFeatureCgCar.Battery, 1, given: CarBattery.Pack(car.BatteryQuality, takenCharge));
                    return;
                case CarAction.TakeTyre:
                    if (car.Flats >= 4)
                    {
                        Answer("Every tyre on it is flat.", denied: true);
                        return;
                    }

                    car.BeginChange();
                    for (int i = 3; i >= 0; i--)
                    {
                        if ((car.FlatTyres & (1 << i)) == 0)
                        {
                            car.FlatTyres |= 1 << i;
                            break;
                        }
                    }

                    car.SetModified();
                    CarModel.Refresh(car);
                    Answer("You take a wheel off.", TEFeatureCgCar.Tyre, 1);
                    return;
                case CarAction.Drive:
                    string stops = car.WhatStopsIt();
                    if (stops != null)
                    {
                        Answer(stops, denied: true);
                        return;
                    }

                    // someone going through the glovebox would keep what they take out after
                    // its contents had gone into the car's storage
                    // the game locks the storage feature itself, not the tile entity around it
                    TEFeatureStorage glovebox = te.GetFeature<TEFeatureStorage>();
                    if (glovebox != null && LockManager.Instance.IsLockedServer(glovebox, 0))
                    {
                        Answer("Someone is going through the glovebox.", denied: true);
                        return;
                    }

                    if (!VehicleManager.CanAddMoreVehicles())
                    {
                        Answer("The world has as many vehicles as it allows.", denied: true);
                        return;
                    }

                    if (!EntityCgCar.FromBlock(world, pos, block, te, car, player))
                    {
                        Answer("It turns over, but it won't go.", denied: true);
                    }

                    return;
            }
        }
    }

    /// <summary>A failed hotwire can set the alarm off, which calls the dead in.</summary>
    internal static class CarAlarm
    {
        internal static void Sound(Vector3i pos, EntityPlayer player)
        {
            Vector3 at = pos.ToVector3() + Vector3.one * 0.5f;
            Manager.BroadcastPlay(at, "caralarm1_lp", 0f);
            GameManager.Instance.StartCoroutine(StopLater(at));
            GameManager.Instance.World.aiDirector?.NotifyNoise(player, at, "caralarm1_lp", 1f);
            GameEventManager.Current.HandleAction("cg_car_alarm", null, player, false, pos);
        }

        private static System.Collections.IEnumerator StopLater(Vector3 at)
        {
            yield return new WaitForSeconds(12f);
            Manager.BroadcastStop(at, "caralarm1_lp");
            Manager.BroadcastPlay(at, "caralarm1_dying", 0f);
        }
    }

    /// <summary>Client to server: an action on the car at a position.</summary>
    [Preserve]
    public class NetPackageCgCar : NetPackage
    {
        private Vector3i pos;
        private CarAction action;
        private int ticket;
        private int detail;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageCgCar Setup(Vector3i _pos, CarAction _action, int _ticket, int _detail)
        {
            detail = _detail;
            pos = _pos;
            action = _action;
            ticket = _ticket;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            pos = StreamUtils.ReadVector3i(_reader);
            action = (CarAction)_reader.ReadByte();
            ticket = _reader.ReadInt32();
            detail = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            StreamUtils.Write(_writer, pos);
            _writer.Write((byte)action);
            _writer.Write(ticket);
            _writer.Write(detail);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null && Sender != null && _world.GetEntity(Sender.entityId) is EntityPlayer player)
            {
                CarServer.Handle(player, pos, action, Sender, ticket, detail);
            }
        }

    }

    /// <summary>Server to client: what came of a car action, and anything it gave.</summary>
    [Preserve]
    public class NetPackageCgCarReply : NetPackage
    {
        private string text;
        private string item;
        private int count;
        private bool denied;
        private bool refund;
        private int ticket;
        private int detail;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgCarReply Setup(string _text, string _item, int _count, bool _denied, bool _refund, int _ticket, int _detail)
        {
            detail = _detail;
            ticket = _ticket;
            text = _text ?? "";
            item = _item ?? "";
            count = _count;
            denied = _denied;
            refund = _refund;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            text = _reader.ReadString();
            item = _reader.ReadString();
            count = _reader.ReadInt32();
            denied = _reader.ReadBoolean();
            refund = _reader.ReadBoolean();
            ticket = _reader.ReadInt32();
            detail = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            _writer.Write(text);
            _writer.Write(item);
            _writer.Write(count);
            _writer.Write(denied);
            _writer.Write(refund);
            _writer.Write(ticket);
            _writer.Write(detail);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            CarActions.Reply(text, item, count, denied, refund, ticket, detail);
        }

    }
}

namespace ContestedGround
{
    /// <summary>
    /// Debug and admin command for the car under the crosshair: list its commands, or run one
    /// as if picked from its radial menu (cgcar cgHotwire). Runs on the player's own client.
    /// </summary>
    [Preserve]
    public class ConsoleCmdCgCar : ConsoleCmdAbstract
    {
        public override bool IsExecuteOnClient => true;

        public override int DefaultPermissionLevel => 0;

        public override string[] getCommands() => new[] { "cgcar" };

        public override string getDescription() => "Contested Ground: show or use the commands of the car you are looking at.";

        public override string getHelp() =>
            "cgcar            - the state of the car you're looking at and its commands (* = available now)\n" +
            "cgcar <command>  - use one, as from its radial menu (e.g. cgcar TEFeatureCgFuel:cgSiphon)\n" +
            "cgcar enter | refuel - get in, or refuel from your pack, the salvaged car you drove away nearest you\n" +
            "cgcar kit        - with the creative or debug menu on: the tools and parts to fix a car\n" +
            "cgcar look [n]   - how the car you're looking at is dressed; with a number, try look n on it (on your screen only)";

        public override void Execute(System.Collections.Generic.List<string> args, CommandSenderInfo sender)
        {
            World world = GameManager.Instance.World;
            EntityPlayerLocal player = world?.GetPrimaryPlayer();
            if (player == null)
            {
                CommandUtil.Out("Only a player can do that.");
                return;
            }

            if (args.Count == 1 && args[0] == "kit")
            {
                if (!GameStats.GetBool(EnumGameStats.IsCreativeMenuEnabled) && !GamePrefs.GetBool(EnumGamePrefs.DebugMenuEnabled))
                {
                    CommandUtil.Out("cgcar kit needs the creative menu (cm) or the debug menu (dm) on.");
                    return;
                }

                foreach ((string item, int count) in new[] { (TEFeatureCgFuel.HoseItem, 1), (TEFeatureCgCar.WireTool, 1), (TEFeatureCgCar.Wrenches[0], 1),
                             (TEFeatureCgCar.RepairKit, 4), (TEFeatureCgCar.Battery, 1), (TEFeatureCgCar.Tyre, 4), (TEFeatureCgCar.DuctTape, 4) })
                {
                    CarActions.Give(player, item, count);
                }

                CommandUtil.Out("Gave a siphon hose, wire tool, wrench, 4 repair kits, a battery, 4 tyres and 4 duct tape.");
                return;
            }

            if (args.Count == 1 && (args[0] == "enter" || args[0] == "refuel"))
            {
                // the hold-E menu of a car you drive, for testing without it
                EntityVehicle near = null;
                foreach (Entity e in world.Entities.list)
                {
                    if (e is EntityCgCar v && (v.position - player.position).magnitude < 8f &&
                        (near == null || (v.position - player.position).sqrMagnitude < (near.position - player.position).sqrMagnitude))
                    {
                        near = v;
                    }
                }

                if (near == null)
                {
                    CommandUtil.Out("No salvaged car within 8 m.");
                }
                else if (player.AttachedToEntity != null)
                {
                    CommandUtil.Out("Get out of what you're in first.");
                }
                else
                {
                    // through the car's own hold-E commands, so its checks (a lock, a seat
                    // taken, gas to put in) apply as they do from the menu
                    string[] wanted = args[0] == "enter" ? new[] { "drive", "ride" } : new[] { "refuel" };
                    EntityActivationCommand? use = null;
                    near.HasEnabledActivationCommands(player);
                    foreach (string id in wanted)
                    {
                        foreach (EntityActivationCommand cmd in near.GetActivationCommands())
                        {
                            if (use == null && cmd.commandId == id && cmd.enabled && near.AllowActivationCommand(id, player))
                            {
                                use = cmd;
                            }
                        }
                    }

                    if (use == null)
                    {
                        CommandUtil.Out(args[0] == "enter" ? "You can't get in that car now (locked, or no seat free)." : "No gas cans, or the tank is full.");
                    }
                    else
                    {
                        near.ActivateEntityCommand(use.Value, player);
                        if (args[0] == "refuel")
                        {
                            CommandUtil.Out($"Fuel: {near.GetVehicle().GetFuelLevel():0}");
                        }
                    }
                }

                return;
            }

            if (!Voxel.Raycast(world, player.GetLookRay(), 8f, bHitTransparentBlocks: true, bHitNotCollidableBlocks: false) || !Voxel.voxelRayHitInfo.bHitValid)
            {
                CommandUtil.Out("Look at a car first.");
                return;
            }

            Vector3i pos = Voxel.voxelRayHitInfo.hit.blockPos;
            BlockValue bv = world.GetBlock(pos);
            if (bv.ischild)
            {
                pos = bv.Block.multiBlockPos.GetParentPos(pos, bv);
                bv = world.GetBlock(pos);
            }

            if (!(world.GetTileEntity(pos) is TileEntityComposite te) || (te.GetFeature<TEFeatureCgFuel>() == null && te.GetFeature<TEFeatureCgCar>() == null))
            {
                CommandUtil.Out($"{bv.Block.GetBlockName()} at {pos} isn't a car with gas or parts.");
                return;
            }

            if (args.Count == 0)
            {
                TEFeatureCgCar car = te.GetFeature<TEFeatureCgCar>();
                CommandUtil.Out($"{bv.Block.GetBlockName()} at {pos}");
                if (car != null)
                {
                    CommandUtil.Out(car.Report().Replace("[ff8866]", "").Replace("[66ff66]", "").Replace("[-]", ""));
                    Transform model = te.GetChunk()?.GetBlockEntity(pos)?.transform;
                    if (model != null)
                    {
                        var wheels = new System.Text.StringBuilder("Model wheels:");
                        for (int i = 0; i < 4; i++)
                        {
                            bool flat = model.Find("Wheel" + i + "Flat")?.gameObject.activeSelf == true;
                            wheels.Append(flat ? " flat" : " ok");
                        }

                        CommandUtil.Out(wheels.ToString());
                    }
                }
                else
                {
                    CommandUtil.Out($"Gas: {te.GetFeature<TEFeatureCgFuel>().Fuel}");
                }

                foreach (BlockActivationCommand cmd in bv.Block.GetBlockActivationCommands(world, bv, pos, player))
                {
                    CommandUtil.Out($"  {(cmd.enabled ? "*" : " ")} {cmd.text}");
                }

                return;
            }

            if (args[0] == "look")
            {
                TEFeatureCgCar car = te.GetFeature<TEFeatureCgCar>();
                Transform model = te.GetChunk()?.GetBlockEntity(pos)?.transform;
                if (car == null || model == null)
                {
                    CommandUtil.Out("That car has no model here.");
                    return;
                }

                int seed = car.LookSeed();
                if (args.Count > 1)
                {
                    if (!int.TryParse(args[1], out seed) || seed < 0)
                    {
                        CommandUtil.Out("cgcar look <number>: a whole number, 0 or more.");
                        return;
                    }

                    // only on this client's model, and only until the car is next refreshed:
                    // nothing is saved or sent, so anyone may try it
                    CarPaint.Apply(model, seed, false);
                }

                CommandUtil.Out(CarPaint.Describe(model, seed));
                return;
            }

            // only what the radial menu would offer right now: the console is open to every
            // player, and mustn't get round a lock or anything else that hides a command
            bool offered = false;
            foreach (BlockActivationCommand cmd in bv.Block.GetBlockActivationCommands(world, bv, pos, player))
            {
                offered |= cmd.enabled && cmd.text == args[0];
            }

            if (!offered)
            {
                CommandUtil.Out($"{args[0]} isn't on offer for this car now (see cgcar for the commands).");
                return;
            }

            if (!bv.Block.OnBlockActivated(args[0], world, pos, bv, player))
            {
                CommandUtil.Out($"{args[0]} did nothing (see cgcar for the commands).");
            }
        }
    }
}
