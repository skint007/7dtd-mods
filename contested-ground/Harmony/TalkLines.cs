using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ContestedGround
{
    /// <summary>
    /// What an NPC says when talked to (server only), one text per statement of the cgTalk
    /// dialog: a greeting, then the news, the bases nearby, the war, themselves, or the outbreak,
    /// each written when the player picks it.
    /// Lines are templates filled in from what the server knows (the territory, NpcNews, the
    /// blood moon), coloured by the NPC's personality and faction. Their own story comes from
    /// their entity id, so the same NPC always tells the same one, a little more each time.
    /// Each player is told lines they haven't heard lately first.
    /// </summary>
    internal static class TalkLines
    {
        private const int HeardKeep = 60;
        // News older than this (game days) isn't news.
        private const int NewsDays = 3;
        // An attacked base counts as having held once it's gone this long without more damage.
        private const float HeldQuiet = 120f;

        // Player entity id -> keys of lines told to them lately, newest last.
        private static readonly Dictionary<int, List<string>> heard = new Dictionary<int, List<string>>();
        // (player, NPC) -> how many times the player asked the NPC about themselves.
        private static readonly Dictionary<(int, int), int> asked = new Dictionary<(int, int), int>();

        private sealed class Talk
        {
            internal EntityCgNpc Npc;
            internal EntityPlayer Player;
            internal Personality Personality;
            internal Faction Own;
            internal List<string> Heard;
        }

        /// <summary>What the NPC says as the player starts talking.</summary>
        internal static string Greeting(EntityCgNpc npc, EntityPlayer player) => Tell(npc, player, Greeting);

        /// <summary>The NPC's answer on a topic: 1 news, 2 bases, 3 war, 4 themselves, 5 the outbreak, 6 a cook's kitchen.</summary>
        internal static string Topic(EntityCgNpc npc, EntityPlayer player, int topic)
        {
            switch (topic)
            {
                case 1:
                    return Tell(npc, player, News);
                case 2:
                    return Tell(npc, player, Bases);
                case 3:
                    return Tell(npc, player, War);
                case 4:
                    return Tell(npc, player, Self);
                case 5:
                    return Tell(npc, player, Lore);
                case 6:
                    return Kitchen.Report(npc, player);
                default:
                    return "";
            }
        }

        private static string Tell(EntityCgNpc npc, EntityPlayer player, System.Func<Talk, string> write)
        {
            if (!heard.TryGetValue(player.entityId, out List<string> list))
            {
                heard[player.entityId] = list = new List<string>();
            }

            string text = write(new Talk { Npc = npc, Player = player, Personality = NpcVoices.PersonalityOf(npc), Own = npc.Faction, Heard = list });
            while (list.Count > HeardKeep)
            {
                list.RemoveAt(0);
            }

            return text;
        }

        internal static void Clear()
        {
            heard.Clear();
            asked.Clear();
        }

        // ---- Greeting ------------------------------------------------------------------------

        private static readonly Dictionary<Personality, string[]> Openers = new Dictionary<Personality, string[]>
        {
            [Personality.Veteran] = new[] { "Make it quick. I'm on watch.", "What do you need?", "Keep your voice down and your eyes up. What is it?" },
            [Personality.Tired] = new[] { "Yeah? Sorry. Long shift.", "Mm. What is it?", "If this is about the watch roster, it wasn't me." },
            [Personality.Bitter] = new[] { "Talk, if you have to.", "What now?", "You want something. Everyone does." },
            [Personality.Joker] = new[] { "Welcome! Mind the dead, they bite.", "Customer service. How can I not help you?", "If you're selling something, I'm out of dukes." },
            [Personality.Jumpy] = new[] { "Oh! You scared me. What is it?", "Keep it down. What do you want?", "Did you see anything out there? No? Okay. What is it?" },
            [Personality.Cheerful] = new[] { "Hey! Always good to see a friendly face.", "Well, hello! Pull up a crate.", "You look like you could use a chat." },
        };

        private static readonly string[] PrisonerOpeners =
        {
            "Are you here to get me out?",
            "Please tell me you're not one of them.",
            "Keep your voice down. They check on me.",
        };

        // A prisoner a contract freed (Escorts.cs), on the way out.
        private static readonly string[] FreedOpeners =
        {
            "Thank you. Let's go before they notice.",
            "I owe you. Keep going, I'm right behind you.",
            "I thought nobody was coming. Thank you.",
        };

        private static string Greeting(Talk t)
        {
            if (t.Npc.Role == NpcRole.Captive)
            {
                return Escorts.IsFree(t.Npc.entityId) ? Pick(t, "greet:freed", FreedOpeners) : Pick(t, "greet:prisoner", PrisonerOpeners);
            }

            string opener = Pick(t, "greet:" + t.Personality, Openers[t.Personality]);
            if (t.Own == null)
            {
                return opener + (Random.value < 0.4f ? " I don't take sides, so I don't care whose you are." : "");
            }

            Faction member = Standing.MemberOf(t.Player);
            Rank rank = Standing.RankWith(t.Player, t.Own);
            string remark = member == t.Own ? " You're one of ours. Good."
                : rank >= Rank.Friendly ? $" {t.Own.Name} {Verb(t.Own, "speaks", "speak")} well of you."
                : rank == Rank.Unfriendly ? " Folks here don't trust you much. Neither do I."
                : member != null && member.IsRivalOf(t.Own) ? $" You're with {member.Name}. Watch yourself here."
                : "";
            return opener + remark;
        }

        // ---- News ----------------------------------------------------------------------------

        private static readonly Dictionary<string, string> SpecialTails = new Dictionary<string, string>
        {
            ["Tank"] = "Those things soak up a whole magazine.",
            ["Spitter"] = "Keep away from the acid.",
            ["Snatcher"] = "They drag people off the walls, if you let them.",
            ["Jogger"] = "They're faster than you'd think. Much faster.",
        };

        private static readonly string[] Quiet =
        {
            "Quiet lately. I don't trust quiet.",
            "Nothing new. The dead walk, we shoot them.",
            "Not much. A few walkers on the road, nothing worth telling.",
        };

        private static readonly Dictionary<Personality, string> NewsTails = new Dictionary<Personality, string>
        {
            [Personality.Veteran] = "Keep your eyes open.",
            [Personality.Tired] = "That's all I know.",
            [Personality.Bitter] = "Not that anyone asks us.",
            [Personality.Joker] = "Other than that, lovely weather.",
            [Personality.Jumpy] = "I don't like any of it.",
            [Personality.Cheerful] = "Could be worse!",
        };

        private static string News(Talk t)
        {
            List<string> parts = new List<string>();
            string sky = Sky(t);
            if (sky != null)
            {
                parts.Add(sky);
            }

            // The biggest news there is, once the race is won (Ending.cs).
            if (Research.Over)
            {
                parts.Add(AfterCure(t));
            }

            // The newest news first; only the latest about each base.
            World world = GameManager.Instance.World;
            int today = GameUtils.WorldTimeToDays(world.worldTime);
            HashSet<int> told = new HashSet<int>();
            List<(string key, string text)> rumours = new List<(string, string)>();
            for (int i = NpcNews.Events.Count - 1; i >= 0 && rumours.Count < 8; i--)
            {
                NewsEvent e = NpcNews.Events[i];
                FactionBase b = FactionServer.Territory?.Find(e.BaseId);
                // The latest change about a base is news, not what it overtook. Specials apart.
                if (b == null || today - GameUtils.WorldTimeToDays(e.WorldTime) > NewsDays || !told.Add(e.Kind == NewsKind.Special ? -e.BaseId : e.BaseId))
                {
                    continue;
                }

                string text = Rumour(t, e, b);
                if (text != null)
                {
                    rumours.Add(("event:" + e.Id, text));
                }
            }

            // Two the player hasn't heard, newest first; if they've heard them all, the ones they
            // heard longest ago.
            List<(string key, string text)> fresh = rumours.Where(r => !t.Heard.Contains(r.key)).ToList();
            IEnumerable<(string key, string text)> tell = fresh.Count > 0 ? fresh : rumours.OrderBy(r => t.Heard.IndexOf(r.key));
            foreach ((string key, string text) in tell.Take(2).ToList())
            {
                parts.Add(text);
                Remember(t, key);
            }

            if (parts.Count == 0)
            {
                parts.Add(Pick(t, "quiet", Quiet));
            }

            if (Random.value < 0.5f && t.Npc.Role != NpcRole.Captive)
            {
                parts.Add(NewsTails[t.Personality]);
            }

            return string.Join(" ", parts);
        }

        // What the air says about the next blood moon, or null if it's days off.
        private static string Sky(Talk t)
        {
            switch (NpcNews.DaysToBloodMoon())
            {
                case -1:
                    return Pick(t, "sky:now", new[] { "It's a blood moon! Why are we standing here talking?", "Blood moon's on. Keep your back to a wall and your eyes open." });
                case 0:
                    return Pick(t, "sky:tonight", new[]
                    {
                        "Sky's going red tonight. The air gets thick before a blood moon, you can taste it. Find walls.",
                        "Blood moon tonight. You can smell it on the wind already.",
                        "Tonight the sky goes red. Get somewhere with walls before dark.",
                    });
                case 1:
                    return Pick(t, "sky:tomorrow", new[] { "Blood moon tomorrow night, by the look of the air.", "The air's turning. Tomorrow night, I'd say." });
                case 2:
                    return Pick(t, "sky:soon", new[] { "The air's getting heavy. A blood moon in a couple of days, maybe.", "Couple more days and the sky goes red. The air always tells you." });
                default:
                    return null;
            }
        }

        private static string Rumour(Talk t, NewsEvent e, FactionBase b)
        {
            // Names as they were: a player faction's slot may have been founded again since. Ours
            // only if it's still the same faction.
            string byName = e.ByName, fromName = e.FromName;
            bool byUs = t.Own != null && e.By == t.Own && byName == t.Own.Name;
            bool fromUs = t.Own != null && e.From == t.Own && fromName == t.Own.Name;
            string fort = Fort(b);
            string when = NpcNews.When(e.WorldTime);
            switch (e.Kind)
            {
                case NewsKind.Taken:
                    if (byName == null)
                    {
                        return null;
                    }

                    if (byUs)
                    {
                        return fromName != null ? $"We took {fort} from {fromName} {when}." : $"We claimed {fort} {when}. It had been standing empty.";
                    }

                    if (fromUs)
                    {
                        return $"{byName} took {fort} from us {when}.";
                    }

                    return fromName != null ? $"{byName} took {fort} from {fromName} {when}." : $"{byName} claimed {fort} {when}. It had been standing empty.";
                case NewsKind.Fell:
                    if (fromName == null)
                    {
                        return null;
                    }

                    string empty = b.Owner == null ? " Nobody holds it now." : "";
                    return fromUs ? $"We lost {fort} {when}.{empty}" : $"{fromName} lost {fort} {when}.{empty}";
                case NewsKind.Attacked:
                    if (fromName == null)
                    {
                        return null;
                    }

                    string by = byName != null ? $" by {byName}" : "";
                    // Still going while a raid is on, or a blood moon with fresh damage; held once
                    // it's been quiet a while; in between, no word on it.
                    string held = b.Owner != e.From || b.Owner?.Name != fromName ? ""
                        : b.RaidingFaction != null || (BloodMoon.Active && Time.time - e.At < HeldQuiet) ? " They're still at it."
                        : Time.time - e.At < HeldQuiet ? ""
                        : fromUs ? " We held." : " It held.";
                    return fromUs ? $"{Cap(fort)} got hit {when}{by}.{held}" : $"{Possessive(fromName)} {Bare(fort)} got hit {when}{by}.{held}";
                case NewsKind.Special:
                    string tail = e.Special != null && SpecialTails.TryGetValue(e.Special, out string s) ? " " + s : "";
                    return $"Somebody saw a {e.Special ?? "special"} near {fort} {when}.{tail}";
                default:
                    return null;
            }
        }

        // ---- Bases nearby --------------------------------------------------------------------

        private static string Bases(Talk t)
        {
            Territory territory = FactionServer.Territory;
            if (territory == null || territory.Bases.Count == 0)
            {
                return "No forts around here that I know of. Just the dead.";
            }

            Vector3 here = t.Npc.position;
            List<string> parts = new List<string>();
            foreach (FactionBase b in territory.Bases.OrderBy(b => b.DistanceTo(here)).Take(3))
            {
                // Each part in one of a few ways, so asking again doesn't get the same words.
                string holder = b.Owner == null ? Pick(t, "bases:empty", new[] { "Nobody holds it; anyone could claim it.", "It's standing empty. Anyone could claim it." })
                    : b.Owner == t.Own ? Pick(t, "bases:ours", new[] { "We hold it.", "It's ours." }) + " " + Strength(t, b)
                    : Pick(t, "bases:theirs", new[] { $"{b.Owner.Name} {Verb(b.Owner, "holds", "hold")} it.", $"{b.Owner.Name} {Verb(b.Owner, "has", "have")} it now." }) + " " + Strength(t, b);
                string raid = b.RaidingFaction != null ? $" {b.RaidingFaction.Name} {Verb(b.RaidingFaction, "is", "are")} hitting it right now." : "";
                string warn = b.Owner != null && t.Own != null && b.Owner.IsRivalOf(t.Own) && b.RaidingFaction == null ? " Stay clear of it." : "";
                string where = Where(here, b.Center);
                parts.Add(b.Contains(here, 10f)
                    ? Pick(t, "bases:here", new[] { $"This is {Fort(b)}.", $"You're standing in {Fort(b)}." }) + $" {holder}{raid}"
                    : Pick(t, "bases:there", new[] { $"{Cap(Fort(b))} is {where}.", $"{Cap(where)}, there's {Fort(b)}." }) + $" {holder}{raid}{warn}");
            }

            return string.Join(" ", parts);
        }

        private static string Strength(Talk t, FactionBase b) =>
            b.Strength >= 80f ? Pick(t, "strength:solid", new[] { "The walls are solid.", "Dug in tight." })
            : b.Strength >= 50f ? Pick(t, "strength:holding", new[] { "It's holding.", "Holding up all right." })
            : b.Strength >= 25f ? Pick(t, "strength:thin", new[] { "It's stretched thin.", "It's short on hands." })
            : Pick(t, "strength:low", new[] { "It's barely hanging on.", "One more push and it goes." });

        // ---- The war -------------------------------------------------------------------------

        private static readonly Dictionary<Personality, string[]> Takes = new Dictionary<Personality, string[]>
        {
            // Ahead, behind, in between.
            [Personality.Veteran] = new[] { "We're ahead. That's when people get careless.", "We're losing ground. We've lost ground before.", "Nobody's winning yet. Wars are long." },
            [Personality.Tired] = new[] { "Winning, they tell me. Same shifts either way.", "We're losing. I'm too tired to care.", "Back and forth. Mostly forth, into the mud." },
            [Personality.Bitter] = new[] { "We're winning, they say. Doesn't feel like it.", "We're losing, whatever the officers tell you.", "Doesn't matter who's winning. We still bleed." },
            [Personality.Joker] = new[] { "We're winning. Please clap.", "We're losing. On the bright side, fewer walls to patrol.", "Even. Like a coin toss, if the coin had teeth." },
            [Personality.Jumpy] = new[] { "We're ahead, but they'll come back. They always come back.", "We're losing. Every night I think they're coming.", "Too close to call. That's the worst kind." },
            [Personality.Cheerful] = new[] { "We're winning, I think!", "We've had worse days. Probably.", "Holding our own! That counts." },
        };

        private static string War(Talk t)
        {
            Territory territory = FactionServer.Territory;
            List<Faction> factions = Factions.Active.ToList();
            if (territory == null || factions.Count == 0)
            {
                return "War? Out here it's just us and the dead.";
            }

            Dictionary<Faction, int> held = factions.ToDictionary(f => f, f => territory.Bases.Count(b => b.Owner == f));
            int most = held.Values.Max();
            List<Faction> leaders = held.Where(kv => kv.Value == most).Select(kv => kv.Key).ToList();
            List<Faction> standing = held.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
            List<Faction> broken = held.Where(kv => kv.Value == 0).Select(kv => kv.Key).ToList();
            List<string> parts = new List<string>();

            string bases = $"{most} base{(most == 1 ? "" : "s")}";
            parts.Add(leaders.Count == 1
                ? Pick(t, "war:leader", new[] { $"{leaders[0].Name} {Verb(leaders[0], "holds", "hold")} the most ground: {bases}.", $"Nobody holds more than {leaders[0].Name}: {bases}." })
                : Pick(t, "war:level", new[] { $"{Names(leaders)} are level at {bases} each.", $"{Names(leaders)} have {bases} apiece. Nobody's ahead." }));
            int fewest = standing.Count > 0 ? standing.Min(f => held[f]) : 0;
            List<Faction> trailing = standing.Where(f => held[f] == fewest && fewest < most).ToList();
            if (trailing.Count > 0)
            {
                string verb = trailing.Count == 1 ? Verb(trailing[0], "is", "are") : "are";
                parts.Add(Pick(t, "war:trailing", new[] { $"{Names(trailing)} {verb} down to {fewest}.", $"{Names(trailing)} {verb} hanging on with {fewest}." }));
            }

            // A player faction with no base may never have had one: say no more than that.
            List<Faction> lost = broken.Where(f => !f.PlayerMade || NpcNews.Events.Any(e => e.From == f && e.FromName == f.Name)).ToList();
            List<Faction> starting = broken.Except(lost).ToList();
            if (lost.Count > 0)
            {
                parts.Add($"{Names(lost)} {(lost.Count == 1 ? Verb(lost[0], "has", "have") : "have")} lost every base. Their fighters are scattered.");
            }

            if (starting.Count > 0)
            {
                parts.Add($"{Names(starting)} {(starting.Count == 1 ? Verb(starting[0], "holds", "hold") : "hold")} no base right now.");
            }

            World world = GameManager.Instance.World;
            int today = GameUtils.WorldTimeToDays(world.worldTime);
            int changed = NpcNews.Events.Where(e => (e.Kind == NewsKind.Taken || e.Kind == NewsKind.Fell) && today - GameUtils.WorldTimeToDays(e.WorldTime) <= 1).Select(e => e.BaseId).Distinct().Count();
            parts.Add(changed > 1 ? Pick(t, "war:changed", new[] { $"{changed} bases have changed hands since yesterday.", $"Since yesterday, {changed} bases changed hands." })
                : changed == 1 ? Pick(t, "war:changed1", new[] { "One base changed hands since yesterday.", "Since yesterday, one base changed hands." })
                : Pick(t, "war:still", new[] { "The lines haven't moved in a while.", "Nothing's changed hands lately." }));

            Faction member = Standing.MemberOf(t.Player);
            if (member != null && member != t.Own && held.TryGetValue(member, out int theirs))
            {
                parts.Add($"Your lot hold {theirs}.");
            }

            if (t.Npc.Role == NpcRole.Captive)
            {
                parts.Add("Ask me again when I'm out of here.");
            }
            else if (t.Own == null)
            {
                parts.Add("Not my war. I just walk around it.");
            }
            else
            {
                int ours = held.TryGetValue(t.Own, out int n) ? n : 0;
                // Level with the leaders is neither ahead nor behind.
                int which = ours == most ? (leaders.Count == 1 ? 0 : 2) : ours == fewest || ours == 0 ? 1 : 2;
                parts.Add(Takes[t.Personality][which]);
            }

            return string.Join(" ", parts);
        }

        // ---- Themselves ----------------------------------------------------------------------

        private static readonly string[] MaleNames = { "Walt", "Danny", "Marcus", "Eli", "Owen", "Rafael", "Gus", "Theo", "Abe", "Luis", "Hector", "Sam", "Wes", "Cal", "Jonah", "Pete" };
        private static readonly string[] FemaleNames = { "Rosa", "June", "Tess", "Mara", "Ivy", "Nell", "Dee", "Carla", "Lena", "Pam", "Rita", "Joy", "Ana", "Faye", "Gwen", "Sadie" };

        private static readonly string[] Jobs =
        {
            "drove a school bus", "taught high school chemistry", "fixed cars for a living", "worked nights at a gas station",
            "was a nurse", "sold insurance", "farmed corn", "cooked at a diner", "worked construction", "delivered mail",
            "was a cop", "cut hair", "worked in the cafeteria at that lab, if you can believe it", "ran a hardware store",
            "drove a truck, coast to coast", "was in college, studying something useless",
        };

        private static readonly string[] Homes =
        {
            "a town up north that isn't there anymore", "the city, before it burned", "a farm out past the river",
            "a trailer park by the highway", "the coast", "right here, believe it or not",
        };

        private static readonly string[] FirstWeeks =
        {
            "hid in a grain silo for nine days", "walked out of the city on the train tracks", "lost my whole family the first night",
            "slept on a church roof for a week", "drove until the gas ran out, then walked", "got lucky, that's all it was",
        };

        private static readonly string[] Misses =
        {
            "Hot showers", "Cold beer", "My dog", "Music that isn't somebody humming", "Sleeping without a gun in my hand",
            "Fresh bread", "My sister's cooking", "Baseball on the radio",
        };

        private static readonly Dictionary<string, string[]> Reasons = new Dictionary<string, string[]>
        {
            ["whiteriver"] = new[] { "Whiteriver took me in when nobody else would.", "Whiteriver shares what it finds. That matters to me." },
            ["duke"] = new[] { "The Duke pays, and he doesn't ask questions.", "The Duke's rules are hard, but they're rules. Out here that's rare." },
            ["traders"] = new[] { "The Traders keep things moving. Somebody has to.", "I like a side that would rather trade than shoot." },
            ["bandits"] = new[] { "The Bandits don't pretend. You take what you can.", "Nobody else would have me, after what I did." },
            ["player"] = new[] { "This crew was started by people like you. I liked that.", "New flag, new people. Felt like a fresh start." },
            [Npcs.NeutralId] = new[] { "I don't do sides. Sides get you killed.", "I trade, I walk, I keep out of the war." },
        };

        private static readonly Dictionary<Personality, string[]> Quirks = new Dictionary<Personality, string[]>
        {
            [Personality.Veteran] = new[] { "I've been fighting since the first week. I'll be fighting at the end.", "I've buried more friends than I can name." },
            [Personality.Tired] = new[] { "I haven't slept right since the leak.", "Some days I just count the hours to my bunk." },
            [Personality.Bitter] = new[] { "Nobody's coming to save us. Remember that.", "I stopped expecting things to get better. Saves time." },
            [Personality.Joker] = new[] { "I keep everyone laughing. Somebody has to.", "If I stop joking, I start screaming. So, jokes." },
            [Personality.Jumpy] = new[] { "I don't sleep much. Every noise could be one of them.", "I count the exits wherever I go. Old habit. New habit." },
            [Personality.Cheerful] = new[] { "Somebody has to believe it gets better. Might as well be me.", "Every morning I wake up, that's a good morning." },
        };

        private static string Self(Talk t)
        {
            // The same NPC tells the same story: every pick comes from its entity id.
            System.Random rng = new System.Random(NpcVoices.Seed(t.Npc.entityId, 0x7a11));
            string name = (t.Npc.IsMale ? MaleNames : FemaleNames)[rng.Next(16)];
            string job = Jobs[rng.Next(Jobs.Length)];
            string home = Homes[rng.Next(Homes.Length)];
            string week = FirstWeeks[rng.Next(FirstWeeks.Length)];
            string miss = Misses[rng.Next(Misses.Length)];
            string[] reasons = Reasons[t.Own == null ? Npcs.NeutralId : t.Own.PlayerMade ? "player" : t.Own.Id];
            string reason = reasons[rng.Next(reasons.Length)];
            string[] quirks = Quirks[t.Personality];
            string quirk = quirks[rng.Next(quirks.Length)];

            if (t.Npc.Role == NpcRole.Captive)
            {
                return $"I'm {name}. They grabbed me on a supply run, and I've lost count of the days since. Before all this I {job}. Get me out and I'll owe you.";
            }

            // A little more each time the player asks.
            (int, int) key = (t.Player.entityId, t.Npc.entityId);
            asked.TryGetValue(key, out int times);
            asked[key] = times + 1;
            switch (times % 3)
            {
                case 0:
                    return $"Name's {name}. Before all this I {job}. I'm from {home}.";
                case 1:
                    return $"The first week, I {week}. What I miss most? {miss}.";
                default:
                    return $"{reason} {quirk}";
            }
        }

        // ---- The outbreak and the cure -------------------------------------------------------

        private static readonly string[] LoreLines =
        {
            "It came out of a research lab in the region. Something they were making to go in the air. Some say a weapon, some say a medicine.",
            "When the lab failed, the wind took it everywhere in a few days. Everyone breathed it in. You're carrying it too.",
            "It sleeps in the living. Once you die it takes over, unless your brain's gone. That's why we aim for the head.",
            "The red sky on a blood moon is the stuff thickening in the air. The dead go mad in it.",
            "Blood moons follow the wind, not the calendar. That's why nobody can say when the next one comes.",
            "When the cloud's heavy, the thing changes. That's where the tanks and spitters come from.",
            "The lab's people scattered after the leak. Every faction took in one of their scientists, or their notes.",
            "Word is a cure can be made. Every faction holds a piece of it, and none of them will share.",
        };

        // Pointers toward the story's places and people. Kept general: what's out there is for
        // the player to find.
        private static readonly string[] Hints =
        {
            "The lab's people didn't just vanish. They set up places out in the hills after the leak. Whatever they left behind, someone ought to find it.",
            "If you want to help with a cure, ask a quartermaster for work. They know more than they let on.",
            "The scientists want samples from the specials. The worst of them come out on blood moons.",
            "There are notes out there, from the people who ran. Read what you find. It adds up.",
        };

        private static readonly Dictionary<string, string> Wants = new Dictionary<string, string>
        {
            ["whiteriver"] = "If Whiteriver makes the cure, it goes out free. That's the deal.",
            ["duke"] = "If the Duke gets the cure, he'll hand it out to the loyal. Make sure you're loyal.",
            ["traders"] = "Whoever makes a cure, the Traders mean to sell it. Somebody has to pay for the work.",
            ["bandits"] = "A cure? If we get it, the others pay to see it. Or watch it burn.",
            ["player"] = "We'd decide for ourselves what to do with a cure. That's the point of us.",
            [Npcs.NeutralId] = "Every faction wants the cure for itself. I just want to breathe easy.",
        };

        private static readonly Dictionary<Personality, string> Beliefs = new Dictionary<Personality, string>
        {
            [Personality.Veteran] = "I'll believe in a cure when I see one work.",
            [Personality.Tired] = "A cure would be nice. So would a nap.",
            [Personality.Bitter] = "If you believe in that sort of thing.",
            [Personality.Joker] = "Cure for the dead, and maybe one for my knees.",
            [Personality.Jumpy] = "Every breath I take, I think about it.",
            [Personality.Cheerful] = "They'll do it. I know they will.",
        };

        private static string Lore(Talk t)
        {
            List<string> parts = new List<string> { Pick(t, "lore", LoreLines) };
            string news = Race(t);
            if (news != null)
            {
                parts.Add(news);
            }

            // The race is over: no more hints about helping make a cure.
            if (Research.Over)
            {
                return string.Join(" ", parts);
            }

            parts.Add(Random.value < 0.5f ? Pick(t, "hint", Hints) : Wants[t.Own == null ? Npcs.NeutralId : t.Own.PlayerMade ? "player" : t.Own.Id]);
            if (Random.value < 0.4f && t.Npc.Role != NpcRole.Captive)
            {
                parts.Add(Beliefs[t.Personality]);
            }

            return string.Join(" ", parts);
        }

        // What's true about the race for the cure (Research.cs) and the lab's broadcast (Story.cs).
        private static string Race(Talk t)
        {
            if (Research.Over)
            {
                return AfterCure(t);
            }

            // The last night of the race (Cure.cs).
            if (Research.Race.Maker is Faction maker)
            {
                FactionBase at = Research.Race.MakerBase;
                string where = at != null ? $" at {Fort(at)}" : "";
                return maker == t.Own ? Pick(t, "race:cure:ours", new[] { $"Tonight's the night. We're making the cure{where}. Every rival out there will come for it.", $"Our scientist is making the cure{where}. We hold until morning or it's all for nothing." })
                    : t.Own != null && maker.IsAllyOf(t.Own) ? $"{maker.Name} {Verb(maker, "is", "are")} making the cure{where} tonight. Good luck to them."
                    : Pick(t, "race:cure:theirs", new[] { $"{maker.Name} {Verb(maker, "is", "are")} making the cure{where}. If they hold till morning, it's theirs.", $"Word is {maker.Name} {Verb(maker, "has", "have")} everything for the cure. Tonight decides it." });
            }

            if (t.Own != null && Research.Finished(t.Own))
            {
                return Research.HasStrain(t.Own) ? "Our scientist's done the research. All that's left is making the cure, and that means one long night." : "Our scientist's done the research. They need the strain from ground zero to finish it.";
            }

            // Half the time, the broadcast: news to a player who hasn't heard it.
            if (Random.value < 0.5f)
            {
                return Story.StepOf(t.Player) == StoryStep.None
                    ? "There's a message going round from the lab itself, on the radio. Keep yours on."
                    : Pick(t, "race:broadcast", new[] { "You heard the broadcast too, then? Everyone's talking about it.", "That radio message from the lab. Some think it's a trap. I don't." });
            }

            if (t.Own != null && Research.HasScientist(t.Own))
            {
                // No base, no lab: the research waits.
                if (FactionServer.Territory?.Bases.Any(b => b.Owner == t.Own) != true)
                {
                    return "Our scientist's work is on hold. No base, no lab.";
                }

                float ours = Research.Get(t.Own) / Research.Goal;
                return ours >= 0.75f ? "Our scientist says the cure is close. Very close."
                    : ours >= 0.4f ? "Our scientist is getting somewhere with the cure. Slowly."
                    : "Our scientist has barely started on the cure. They need samples, and time.";
            }

            Faction ahead = Factions.Active.Where(Research.HasScientist).OrderByDescending(Research.Get).FirstOrDefault();
            return ahead != null && Research.Get(ahead) > 0f ? $"They say {ahead.Name} {Verb(ahead, "is", "are")} furthest along with the cure." : null;
        }

        // The world after the cure (Ending.cs), as people see it.
        private static string AfterCure(Talk t)
        {
            Faction ruler = Ending.Ruler;
            string who = ruler?.Name ?? Research.WinnerName;
            bool ours = ruler != null && ruler == t.Own;
            switch (Ending.Kind)
            {
                case EndingKind.Vote:
                    return ours ? "We made the cure. Now we decide what it's for. Have you voted?" : $"{who} made the cure. They're still arguing over what to do with it.";
                case EndingKind.Free:
                    return ours ? Pick(t, "end:free:ours", new[] { "We gave the cure away, to everyone. Folks are coming back to the settlements.", "The roads are ours to keep safe now. Fewer hordes out there every week." })
                        : Pick(t, "end:free", new[] { $"{who} gave the cure away free. Nobody turns any more. Strange to say it.", $"The roads are safer, with {who} patrols on them. The hordes are thinning out." });
                case EndingKind.Rule:
                    return ours ? Pick(t, "end:rule:ours", new[] { "The cure is for the loyal. Everyone else pays the toll on our roads.", "Our checkpoints keep order. Pay, and you pass." })
                        : Pick(t, "end:rule", new[] { $"{who} runs the roads now. Checkpoints everywhere, and a toll at each one.", $"Keep your dukes handy. {Possessive(who)} checkpoints don't take no for an answer." });
                case EndingKind.Markets:
                    return ours ? "The cure's for sale, and business is good. The traders have never been so stocked." : Pick(t, "end:markets", new[] { $"The traders sell the cure now. {who} made sure of that.", "Markets are back. Any trader will sell you a dose of the cure, if you can pay." });
                case EndingKind.Lost:
                    return ours ? "We burned the cure. Let them choke on it." : Pick(t, "end:lost", new[] { "The Bandits burned the cure. The air's getting worse, every blood moon.", "There was a cure. The Bandits burned it. We still turn when we die." });
                default:
                    return $"{who} finished the research for the cure, they say. What comes next is theirs.";
            }
        }

        // ---- Helpers -------------------------------------------------------------------------

        // One of the options the player hasn't heard from anyone lately, if any; else the one they
        // heard longest ago.
        private static string Pick(Talk t, string group, IList<string> options)
        {
            // All heard: the one heard longest ago.
            List<int> fresh = Enumerable.Range(0, options.Count).Where(i => !t.Heard.Contains(group + ":" + i)).ToList();
            int pick = fresh.Count > 0 ? fresh[Random.Range(0, fresh.Count)]
                : Enumerable.Range(0, options.Count).OrderBy(i => t.Heard.IndexOf(group + ":" + i)).First();
            Remember(t, group + ":" + pick);
            return options[pick];
        }

        private static void Remember(Talk t, string key)
        {
            t.Heard.Remove(key);
            t.Heard.Add(key);
        }

        private static readonly Dictionary<string, string> FortNames = new Dictionary<string, string>
        {
            ["cg_base_watchpost"] = "the watch post",
            ["cg_base_farmstead"] = "the farmstead",
            ["cg_base_truckstop"] = "the truck stop",
            ["cg_base_relay"] = "the relay station",
            ["cg_base_railyard"] = "the rail yard",
            ["cg_base_casino"] = "the casino",
            ["cg_base_relief"] = "the relief station",
            ["cg_base_mill"] = "the mill market",
            ["cg_base_scrapyard"] = "the salvage yard",
        };

        /// <summary>"the farmstead (base #2)".</summary>
        internal static string Fort(FactionBase b) => $"{(FortNames.TryGetValue(b.Prefab ?? "", out string name) ? name : "the fort")} (base #{b.Id})";

        // "farmstead (base #2)", for "Whiteriver's farmstead".
        private static string Bare(string fort) => fort.StartsWith("the ") ? fort.Substring(4) : fort;

        private static string Cap(string text) => text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;

        // "Whiteriver's", "Bandits'".
        private static string Possessive(string name) => name.EndsWith("s") ? name + "'" : name + "'s";

        // A faction named as a group ("Bandits", "Free Traders") takes a plural verb.
        private static string Verb(Faction faction, string singular, string plural) => faction.Name.EndsWith("s") ? plural : singular;

        private static string Names(List<Faction> factions)
        {
            List<string> names = factions.Select(f => f.Name).ToList();
            return names.Count <= 1 ? names.FirstOrDefault() ?? "" : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
        }

        // "about 400 m north-east", "a couple of km south".
        private static string Where(Vector3 from, Vector3 to)
        {
            float meters = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z));
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            float angle = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
            string direction = names[Mathf.RoundToInt((angle + 360f) % 360f / 45f) % 8];
            string distance = meters < 1000f ? $"about {Mathf.Max(50, Mathf.RoundToInt(meters / 50f) * 50)} m" : $"about {meters / 1000f:0.#} km";
            return $"{distance} {direction}";
        }
    }
}
