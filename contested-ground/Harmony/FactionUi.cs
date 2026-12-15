using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Client-side text for the faction screen and HUD, from what the client knows: the local
    /// player's cvars (standing, membership, contract, hunt) and the bases the server sent.
    /// </summary>
    internal static class FactionInfo
    {
        internal const string WindowGroup = "cgFactions";

        private static float openAt = -1f;

        /// <summary>Opens the faction screen as a tab of the inventory menu.</summary>
        internal static void Open()
        {
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player != null)
            {
                XUiC_WindowSelector.OpenSelectorAndWindow(player, WindowGroup);
            }
        }

        /// <summary>Opens the faction screen once the quartermaster dialog has closed.</summary>
        internal static void OpenSoon() => openAt = Time.time + 0.3f;

        internal static void Update()
        {
            if (openAt >= 0f && Time.time >= openAt)
            {
                openAt = -1f;
                Open();
            }
        }

        internal static string RankColor(Rank rank) => rank switch
        {
            Rank.Hostile => "E04040",
            Rank.Unfriendly => "E09040",
            Rank.Neutral => "C8C8C8",
            Rank.Friendly => "60C860",
            _ => "60B0FF",
        };

        /// <summary>A "RRGGBB" color as the "r,g,b,a" XUi expects.</summary>
        internal static string XuiColor(string hex)
        {
            int rgb = int.Parse(hex, NumberStyles.HexNumber);
            return $"{(rgb >> 16) & 255},{(rgb >> 8) & 255},{rgb & 255},255";
        }

        internal static string Colored(string text, string hex) => $"[{hex}]{text}[-]";

        internal static string Name(Faction faction) => faction != null ? Colored(faction.Name, faction.Color) : "nobody";

        /// <summary>"Whiteriver's", "Free Traders'", in the faction's color.</summary>
        internal static string Possessive(Faction faction) => faction != null ? Colored(Story.Possessive(faction.Name), faction.Color) : "nobody's";

        internal static string BaseName(BaseView b) => b.Owner != null ? $"{Colored(b.Owner.Name, b.Owner.Color)} base #{b.Id}" : $"Fallen base #{b.Id}";

        internal static string Distance(float meters) => meters < 1000f ? $"{meters:0} m" : $"{meters / 1000f:0.0} km";

        /// <summary>Compass direction from one point to another, like "NE".</summary>
        internal static string Direction(Vector3 from, Vector3 to)
        {
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            float angle = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
            return names[Mathf.RoundToInt((angle + 360f) % 360f / 45f) % 8];
        }

        internal static string Where(Vector3 from, Vector3 to) => $"{Distance(Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z)))} {Direction(from, to)}";

        internal static BaseView? FindBase(int id)
        {
            foreach (BaseView b in ClientTerritory.Bases)
            {
                if (b.Id == id)
                {
                    return b;
                }
            }

            return null;
        }

        internal static BaseView? Nearest(Vector3 pos)
        {
            BaseView? best = null;
            float bestDistance = float.MaxValue;
            foreach (BaseView b in ClientTerritory.Bases)
            {
                float distance = (b.Center - pos).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = b;
                }
            }

            return best;
        }

        /// <summary>The player's contract in a slot: what to do, and where. False if there's none.</summary>
        internal static bool Contract(EntityPlayer player, out string title, out string job, out string reward, ContractSlot slot = ContractSlot.Regular)
        {
            ContractType type = Contracts.TypeOf(player, slot);
            Faction giver = Contracts.GiverOf(player, slot);
            BaseView? target = FindBase(Contracts.BaseOf(player, slot));
            title = job = reward = "";
            if (Contracts.IsPoiJob(type) && giver != null)
            {
                // Its place is a story POI, which the journal marks.
                Contracts.PoiContractText(type, giver, out title, out job, out reward);
                title = $"{title} for {Name(giver)}";
                return true;
            }

            if (type == ContractType.None || giver == null || !target.HasValue)
            {
                return false;
            }

            ContractText(type, giver, target.Value, player.position, out title, out job, out reward);
            title = $"{title} for {Name(giver)}";
            return true;
        }

        /// <summary>
        /// Describes a contract, held or on offer: its type as the title, the job with where the
        /// target base is from <paramref name="from"/>, and the reward.
        /// </summary>
        internal static void ContractText(ContractType type, Faction giver, BaseView b, Vector3 from, out string title, out string job, out string reward)
        {
            string where = $"{BaseName(b)}, {Where(from, b.Center)}";
            int pay = Contracts.Pay(type);
            switch (type)
            {
                case ContractType.Assassinate:
                    title = "Assassination";
                    job = $"Kill the officer at {where}.";
                    reward = $"{pay} standing with {Name(giver)}, and the base loses 30 strength.";
                    break;
                case ContractType.Rescue:
                    title = "Rescue";
                    job = $"Free the {Name(giver)} prisoner held at {where}. Clear the guards near them first.";
                    reward = $"{pay} standing with {Name(giver)}.";
                    break;
                case ContractType.Rob:
                    title = "Robbery";
                    job = $"Take anything from the supply chest at {where}. If it's empty, there's a strongbox in it.";
                    reward = $"{pay} standing with {Name(giver)}.";
                    break;
                case ContractType.Sabotage:
                    title = "Sabotage";
                    job = $"Destroy the marked generator at {where}.";
                    reward = $"{pay} standing with {Name(giver)}, and the base loses {Contracts.SabotageStrength:0} strength.";
                    break;
                case ContractType.Intel:
                    title = "Intel";
                    job = $"Scout {where} from within 45 m for 20 seconds.";
                    reward = $"{pay} standing with {Name(giver)}, and the base loses 15 strength.";
                    break;
                case ContractType.RescueScientist:
                    title = "Rescue a scientist";
                    job = $"Free the scientist held at {where}. Clear the guards near them first.";
                    reward = giver.PlayerMade && !(ClientResearch.Of(giver)?.Scientist ?? false)
                        ? $"{pay} standing with {Name(giver)}, and they work for {Name(giver)}: its cure research starts."
                        : $"{pay} standing with {Name(giver)}, and {Settings.ScientistRescueResearch:0.#} research.";
                    break;
                case ContractType.Researcher:
                    title = "Bring back a researcher";
                    job = $"Free the researcher held at {where} and bring them to {Possessive(giver)} scientist alive.";
                    reward = $"{pay} standing with {Name(giver)}, and {Settings.ResearcherResearch:0.#} research.";
                    break;
                case ContractType.StealResearch:
                    title = "Steal research";
                    job = $"Take the research data from beside {Possessive(b.Owner)} scientist at {where}.";
                    reward = giver == BanditJobs.Bandits
                        ? $"{pay} standing with {Name(giver)}. {Name(b.Owner)} loses up to {Settings.StealResearch:0.#} research."
                        : $"{pay} standing with {Name(giver)}, and up to {Settings.StealResearch:0.#} of {Possessive(b.Owner)} research.";
                    break;
                default:
                    title = "Sabotage a lab";
                    job = $"Wreck the lab equipment beside {Possessive(b.Owner)} scientist at {where}.";
                    reward = $"{pay} standing with {Name(giver)}, and {Name(b.Owner)} loses {Settings.LabSabotageResearch:0.#} research.";
                    break;
            }

            // Work for the Bandits costs standing with everyone they fight, so say so.
            if (giver == BanditJobs.Bandits)
            {
                reward += $" Everyone else drops {Mathf.RoundToInt(pay * Factions.RivalShare)}.";
            }
        }

        /// <summary>
        /// How to get on with the Bandits, for the faction screen: shown until the player is
        /// Friendly with them or one of them.
        /// </summary>
        internal static string BanditPath(EntityPlayer player)
        {
            Faction bandits = BanditJobs.Bandits;
            if (bandits == null || Standing.MemberOf(player) == bandits || Standing.RankWith(player, bandits) >= Rank.Friendly)
            {
                return "";
            }

            int low = Contracts.BanditJobStanding, high = Contracts.Pay(ContractType.Rescue);
            string drop = $"{Colored("The Bandits", bandits.Color)} deal with anyone at their dead drops: the mailbox in every trader's yard. "
                + $"Job notes from loot and traders work too. Each job pays {low} to {high} with them and costs {Mathf.RoundToInt(low * Factions.RivalShare)} to {Mathf.RoundToInt(high * Factions.RivalShare)} with everyone else.";
            // A broken faction has no quartermaster to talk to.
            if (Broken(bandits))
            {
                return drop;
            }

            return Standing.RankWith(player, bandits) < Rank.Neutral
                ? drop + " From Neutral, their quartermaster gives you work too."
                : drop + $" Their quartermaster gives you work too, and you can join at Friendly ({Factions.JoinStanding}).";
        }

        /// <summary>A short line about where the player is: the base they're in, or whose land it is.</summary>
        internal static string Territory(EntityPlayer player)
        {
            BaseView? at = ClientTerritory.At(player.position);
            if (at.HasValue)
            {
                BaseView b = at.Value;
                string state = b.Raider != null ? $", {Colored("under attack by " + b.Raider.Name, "E04040")}" : "";
                return b.Owner != null
                    ? $"{BaseName(b)}: strength {b.Strength:0}{state}. You're {RankText(player, b.Owner)}."
                    : $"{BaseName(b)}: open to claim{state}.";
            }

            BaseView? nearest = Nearest(player.position);
            if (nearest.HasValue && nearest.Value.Owner is Faction owner && (nearest.Value.Center - player.position).magnitude <= 900f)
            {
                return $"{Name(owner)} territory. You're {RankText(player, owner)}.";
            }

            return "";
        }

        /// <summary>
        /// Whether a faction holds no base, from the bases the server sent: it sends no fighters
        /// and gives no contracts until it holds one again.
        /// </summary>
        internal static bool Broken(Faction faction) => ClientTerritory.Bases.Count > 0 && !ClientTerritory.Bases.Any(b => b.Owner == faction);

        /// <summary>
        /// A faction's cure research for the faction screen, from the copy the server sent:
        /// "Cure 42%", on hold while it has no base, or no scientist yet.
        /// </summary>
        internal static string ResearchText(Faction faction)
        {
            ResearchView? view = ClientResearch.Of(faction);
            if (!view.HasValue)
            {
                return "";
            }

            if (ClientResearch.Winner == faction)
            {
                // What it did with the cure (Ending.cs).
                EndingKind ending = ClientResearch.Ending.Kind;
                return ending == EndingKind.Lost ? Colored("Cure burned", "E04040")
                    : ending == EndingKind.Vote ? Colored("Cure made: voting", "FFD040")
                    : ending != EndingKind.None ? Colored("Cure made: " + Ending.Title(ending), "FFD040")
                    : Colored("Cure finished", "FFD040");
            }

            if (ClientResearch.Cure.Faction == faction)
            {
                return Colored(ClientResearch.Cure.Night ? "Making the cure tonight!" : "Making the cure tonight", "FF6060");
            }

            if (ClientResearch.WinnerName == null && view.Value.Value >= Research.Goal)
            {
                return Colored(view.Value.Strain ? "Research done: make the cure" : "Research done: needs the strain", "FFD040");
            }

            if (!view.Value.Scientist)
            {
                return Colored("No scientist", "A0A0A0");
            }

            string value = $"Cure {Mathf.FloorToInt(view.Value.Value)}%";
            return Broken(faction) ? Colored(value + " (on hold)", "E09040") : Colored(value, "80D0FF");
        }

        internal static string RankText(EntityPlayer player, Faction faction)
        {
            int standing = Standing.Get(player, faction);
            Rank rank = Factions.RankOf(standing);
            return Colored($"{rank} ({standing:+0;-0;0})", RankColor(rank));
        }
    }

    /// <summary>
    /// The faction screen (Config/XUi_InGame/windows.xml, window cgFactionsWindow): standing
    /// with each faction in play, FactionRows at a time, the player's contract, and every base,
    /// nearest first, a page of BaseRows at a time. Bindings are named by row: f0name is the
    /// first faction's name on the page shown, b3name the fourth base.
    /// </summary>
    [Preserve]
    public class XUiC_CgFactionsWindow : XUiController
    {
        private const int BaseRows = 15;
        private const int FactionRows = 4;
        private static readonly string[] OwnBindings = { "membership", "hascontract", "nocontract", "contracttitle", "contractjob", "contractreward", "hasstory", "storytitle", "storyjob", "storyreward", "here", "hunted", "banditpath", "basepaging", "basepage", "factionpaging", "factionpage" };
        private float nextRefresh;
        private readonly List<BaseView> sortedBases = new List<BaseView>();
        private int basePage;
        private XUiC_SimpleButton prevPage;
        private XUiC_SimpleButton nextPage;
        // The factions in play: player factions come and go.
        private readonly List<Faction> factions = new List<Faction>();
        private int factionPage;
        private XUiC_SimpleButton prevFactions;
        private XUiC_SimpleButton nextFactions;

        private int BasePages => Mathf.Max(1, (sortedBases.Count + BaseRows - 1) / BaseRows);

        private int FactionPages => Mathf.Max(1, (factions.Count + FactionRows - 1) / FactionRows);

        public override void Init()
        {
            base.Init();
            if (GetChildById("btnAbandon") is XUiC_SimpleButton abandon)
            {
                abandon.OnPressed += (_sender, _button) =>
                {
                    Requests.Send(RequestType.AbandonContract);
                    nextRefresh = Time.time + 0.5f;
                };
            }

            if (GetChildById("btnAbandonStory") is XUiC_SimpleButton abandonStory)
            {
                abandonStory.OnPressed += (_sender, _button) =>
                {
                    Requests.Send(RequestType.AbandonContract, (int)ContractSlot.Story);
                    nextRefresh = Time.time + 0.5f;
                };
            }

            prevPage = GetChildById("btnPrevPage") as XUiC_SimpleButton;
            if (prevPage != null)
            {
                prevPage.OnPressed += (_sender, _button) => TurnPage(-1);
            }

            nextPage = GetChildById("btnNextPage") as XUiC_SimpleButton;
            if (nextPage != null)
            {
                nextPage.OnPressed += (_sender, _button) => TurnPage(1);
            }

            prevFactions = GetChildById("btnPrevFactions") as XUiC_SimpleButton;
            if (prevFactions != null)
            {
                prevFactions.OnPressed += (_sender, _button) => TurnFactionPage(-1);
            }

            nextFactions = GetChildById("btnNextFactions") as XUiC_SimpleButton;
            if (nextFactions != null)
            {
                nextFactions.OnPressed += (_sender, _button) => TurnFactionPage(1);
            }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            basePage = 0;
            factionPage = 0;
            Refresh();
        }

        private void TurnPage(int by)
        {
            basePage += by;
            Refresh();
        }

        private void TurnFactionPage(int by)
        {
            factionPage += by;
            Refresh();
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (Time.time >= nextRefresh)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.time + 1f;
            EntityPlayer player = xui?.playerUI?.entityPlayer;
            sortedBases.Clear();
            if (player != null)
            {
                sortedBases.AddRange(ClientTerritory.Bases.OrderBy(b => (b.Center - player.position).sqrMagnitude));
            }

            // Bases can fall or be added while the window is open: stay on the same page
            // number, or the last one if the list got shorter.
            basePage = Mathf.Clamp(basePage, 0, BasePages - 1);
            if (prevPage != null)
            {
                prevPage.Enabled = basePage > 0;
            }

            if (nextPage != null)
            {
                nextPage.Enabled = basePage < BasePages - 1;
            }

            factions.Clear();
            factions.AddRange(Factions.Active);
            factionPage = Mathf.Clamp(factionPage, 0, FactionPages - 1);
            if (prevFactions != null)
            {
                prevFactions.Enabled = factionPage > 0;
            }

            if (nextFactions != null)
            {
                nextFactions.Enabled = factionPage < FactionPages - 1;
            }

            RefreshBindings();
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            bool row = bindingName.Length >= 3 && (bindingName[0] == 'f' || bindingName[0] == 'b') && char.IsDigit(bindingName[1]);
            EntityPlayer player = xui?.playerUI?.entityPlayer;
            if (player == null)
            {
                // The game wires each binding to the first controller that answers for it when
                // the UI loads, before there's a player. Answer for ours anyway, or they're
                // left unwired and stay blank.
                if (!row && System.Array.IndexOf(OwnBindings, bindingName) < 0)
                {
                    return base.GetBindingValueInternal(ref value, bindingName);
                }

                value = bindingName.EndsWith("visible") || bindingName == "hascontract" || bindingName == "hasstory" || bindingName == "nocontract" || bindingName.EndsWith("paging") ? "false"
                    : bindingName.EndsWith("color") ? "255,255,255,255"
                    : bindingName.EndsWith("fill") ? "0"
                    : "";
                return true;
            }

            if (row)
            {
                int digits = char.IsDigit(bindingName[2]) ? 2 : 1;
                int index = int.Parse(bindingName.Substring(1, digits));
                string field = bindingName.Substring(1 + digits);
                value = bindingName[0] == 'f' ? FactionField(player, index, field) : BaseField(player, index, field);
                return true;
            }

            switch (bindingName)
            {
                case "membership":
                    Faction member = Standing.MemberOf(player);
                    value = member != null ? $"Member of {FactionInfo.Name(member)}" : "Not a member of any faction";
                    return true;
                case "hascontract":
                    value = FactionInfo.Contract(player, out _, out _, out _).ToString();
                    return true;
                case "nocontract":
                    value = (!FactionInfo.Contract(player, out _, out _, out _) && !FactionInfo.Contract(player, out _, out _, out _, ContractSlot.Story)).ToString();
                    return true;
                case "hasstory":
                    value = FactionInfo.Contract(player, out _, out _, out _, ContractSlot.Story).ToString();
                    return true;
                case "storytitle":
                    FactionInfo.Contract(player, out value, out _, out _, ContractSlot.Story);
                    value = value.Length > 0 ? "Story: " + value : "";
                    return true;
                case "storyjob":
                    FactionInfo.Contract(player, out _, out value, out _, ContractSlot.Story);
                    return true;
                case "storyreward":
                    FactionInfo.Contract(player, out _, out _, out string storyReward, ContractSlot.Story);
                    value = storyReward.Length > 0 ? "Reward: " + storyReward : "";
                    return true;
                case "contracttitle":
                    FactionInfo.Contract(player, out value, out _, out _);
                    return true;
                case "contractjob":
                    FactionInfo.Contract(player, out _, out value, out _);
                    return true;
                case "contractreward":
                    FactionInfo.Contract(player, out _, out _, out string reward);
                    value = reward.Length > 0 ? "Reward: " + reward : "";
                    return true;
                case "here":
                    value = FactionInfo.Territory(player);
                    if (value.Length == 0)
                    {
                        value = "You're in no faction's territory.";
                    }

                    return true;
                case "hunted":
                    Faction hunter = Factions.ByIndex(Mathf.RoundToInt(player.Buffs.GetCustomVar(NpcSpawner.HuntedCVar)));
                    value = hunter != null ? FactionInfo.Colored($"{hunter.Name} hunters are tracking you.", "E04040") : "";
                    return true;
                case "banditpath":
                    value = FactionInfo.BanditPath(player);
                    return true;
                case "basepaging":
                    value = (BasePages > 1).ToString();
                    return true;
                case "basepage":
                    value = $"Page {basePage + 1} of {BasePages}";
                    return true;
                case "factionpaging":
                    value = (FactionPages > 1).ToString();
                    return true;
                case "factionpage":
                    value = $"Page {factionPage + 1} of {FactionPages}";
                    return true;
                default:
                    return base.GetBindingValueInternal(ref value, bindingName);
            }
        }

        private string FactionField(EntityPlayer player, int index, string field)
        {
            int at = factionPage * FactionRows + index;
            Faction faction = index < FactionRows && at < factions.Count ? factions[at] : null;
            if (faction == null)
            {
                return field == "visible" ? "false" : "";
            }

            int standing = Standing.Get(player, faction);
            Rank rank = Factions.RankOf(standing);
            switch (field)
            {
                case "visible":
                    return "true";
                case "name":
                    string tag = FactionInfo.Broken(faction) ? "  [E09040](broken)[-]" : "";
                    return Standing.MemberOf(player) == faction ? $"{faction.Name}  [FFD040](member)[-]{tag}" : faction.Name + tag;
                case "color":
                    return FactionInfo.XuiColor(faction.Color);
                case "rank":
                    return $"{rank}  {standing:+0;-0;0}";
                case "rankcolor":
                    return FactionInfo.XuiColor(FactionInfo.RankColor(rank));
                case "fill":
                    return ((standing - Factions.MinStanding) / (float)(Factions.MaxStanding - Factions.MinStanding)).ToString(CultureInfo.InvariantCulture);
                case "relations":
                    string Names(IEnumerable<string> ids)
                    {
                        List<string> names = ids.Select(Factions.ById).Where(f => f != null && f.Active).Select(FactionInfo.Name).ToList();
                        return names.Count > 0 ? string.Join(", ", names) : "none";
                    }

                    return $"Allies: {Names(faction.Allies)}.  Rivals: {Names(faction.Rivals)}.";
                case "research":
                    return FactionInfo.ResearchText(faction);
                case "info":
                    if (FactionInfo.Broken(faction))
                    {
                        string leave = Standing.MemberOf(player) == faction ? " You can leave at no cost." : "";
                        // Dead drops and job notes don't need a base.
                        string broken = faction == BanditJobs.Bandits
                            ? "No bases left: no fighters until it takes one back. Its dead drops still have jobs."
                            : faction.PlayerMade
                            ? $"No base: no fighters or contracts until a member holds a fallen base for {Claims.ClaimSeconds:0} seconds."
                            : "No bases left: no fighters or contracts until it takes one back.";
                        return FactionInfo.Colored(broken, "E09040") + leave;
                    }

                    int bases = ClientTerritory.Bases.Count(b => b.Owner == faction);
                    return $"{bases} base{(bases == 1 ? "" : "s")}.  {Status(player, faction, rank)}";
                default:
                    return "";
            }
        }

        // What the player's rank means at that faction's bases.
        private static string Status(EntityPlayer player, Faction faction, Rank rank)
        {
            if (rank == Rank.Hostile)
            {
                return "Won't talk to you, shoots on sight, and may send hunters after you.";
            }

            if (Standing.MemberOf(player) == faction)
            {
                return "You're a member.";
            }

            if (Standing.ShotOnSight(player, faction))
            {
                return $"Shoots members of its rivals on sight until you're Friendly ({Factions.JoinStanding}).";
            }

            return rank >= Rank.Friendly ? "You can join at a quartermaster." : $"Join at Friendly ({Factions.JoinStanding}).";
        }

        private string BaseField(EntityPlayer player, int index, string field)
        {
            int at = basePage * BaseRows + index;
            bool exists = index < BaseRows && at < sortedBases.Count;
            if (field == "visible")
            {
                return exists.ToString();
            }

            if (!exists)
            {
                return "";
            }

            BaseView b = sortedBases[at];
            switch (field)
            {
                case "name":
                    return $"{FactionInfo.BaseName(b)}, tier {b.Tier}";
                case "where":
                    return FactionInfo.Where(player.position, b.Center);
                case "state":
                    if (b.Raider != null)
                    {
                        return FactionInfo.Colored("Under attack by " + b.Raider.Name, "E04040");
                    }

                    return b.Owner != null ? $"Strength {b.Strength:0}" : "Open to claim";
                case "fill":
                    return (b.Strength / Territory.MaxStrength).ToString(CultureInfo.InvariantCulture);
                case "color":
                    return FactionInfo.XuiColor(b.Owner?.Color ?? "A0A0A0");
                default:
                    return "";
            }
        }
    }

    /// <summary>
    /// The HUD lines in the top left (window cgHud): the base or territory the player is in,
    /// their contract, and whether they're being hunted.
    /// </summary>
    [Preserve]
    public class XUiC_CgHud : XUiController
    {
        private float nextRefresh;
        private string territory = "";
        private string contract = "";
        private string hunted = "";

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (Time.time < nextRefresh)
            {
                return;
            }

            nextRefresh = Time.time + 0.5f;
            EntityPlayer player = xui?.playerUI?.entityPlayer;
            if (player == null)
            {
                return;
            }

            string newTerritory = FactionInfo.Territory(player);
            // The quest journal and tracker show the contract once the server has sent it.
            string newContract = !ContractJournal.Shown(ContractSlot.Regular) && FactionInfo.Contract(player, out string title, out string job, out _) ? $"{title}: {job}"
                : !ContractJournal.Shown(ContractSlot.Story) && FactionInfo.Contract(player, out title, out job, out _, ContractSlot.Story) ? $"{title}: {job}" : "";
            Faction hunter = Factions.ByIndex(Mathf.RoundToInt(player.Buffs.GetCustomVar(NpcSpawner.HuntedCVar)));
            string newHunted = hunter != null ? FactionInfo.Colored($"{hunter.Name} hunters are tracking you!{NearestOf(player, hunter)}", "E04040") : "";
            if (newTerritory != territory || newContract != contract || newHunted != hunted)
            {
                territory = newTerritory;
                contract = newContract;
                hunted = newHunted;
                RefreshBindings();
            }
        }

        // " Nearest: 60 m NW" for the closest NPC of a faction within 300 m, or "".
        private static string NearestOf(EntityPlayer player, Faction faction)
        {
            EntityCgNpc nearest = null;
            float best = 300f * 300f;
            foreach (Entity entity in player.world.Entities.list)
            {
                if (entity is EntityCgNpc npc && npc.IsAlive() && npc.Faction == faction && (npc.position - player.position).sqrMagnitude < best)
                {
                    best = (npc.position - player.position).sqrMagnitude;
                    nearest = npc;
                }
            }

            return nearest != null ? $" Nearest: {FactionInfo.Where(player.position, nearest.position)}" : "";
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "territory":
                    value = territory;
                    return true;
                case "contract":
                    value = contract;
                    return true;
                case "hunted":
                    value = hunted;
                    return true;
                default:
                    return base.GetBindingValueInternal(ref value, bindingName);
            }
        }
    }

    /// <summary>Client command: opens the faction screen.</summary>
    [Preserve]
    public class ConsoleCmdFactions : ConsoleCmdAbstract
    {
        public override bool IsExecuteOnClient => true;

        public override int DefaultPermissionLevel => 1000;

        public override string[] getCommands() => new[] { "factions" };

        public override string getDescription() => "Contested Ground: open the faction screen.";

        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            if (GameManager.IsDedicatedServer)
            {
                CommandUtil.Out("Run this in the game, not on the server.");
                return;
            }

            FactionInfo.OpenSoon();
        }
    }
}
