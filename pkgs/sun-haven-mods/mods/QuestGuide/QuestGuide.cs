using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace QuestGuide
{
    // What the player does next for a quest, and the places it can be done.
    public class Stop
    {
        public Func<Spot, string> Todo;
        public List<Spot> Spots;
        public Stop(List<Spot> spots, Func<Spot, string> todo) { Spots = spots; Todo = todo; }
        public Stop(List<Spot> spots, string todo) : this(spots, at => todo) { }
        // Nothing to point at.
        public Stop(string todo) : this(new List<Spot>(), todo) { }
    }

    [BepInPlugin(Id, Name, "1.0.0")]
    public partial class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.questguide";
        public const string Name = "Quest Guide";
        public const string ButtonName = "QuestGuide";

        const string Guiding = "guiding to quests";
        const string Mining = "telling which floor to mine";
        const int MostFloors = 3;
        // Guided to when another mod named the place; no quest is called this.
        const string Elsewhere = "\n";
        const float Arrived = 3f;

        static Func<string, string> whom;
        static bool lookedForWhom;
        static Parts parts;
        static Places places;
        static FieldInfo leadsTo, lies;

        // The quest the arrow is on, and the next chapter of its story.
        static string guided, follow;
        static Stop lead;
        // A round: what is still open of it, as text, person, area, x and y.
        static Func<List<string[]>> tour;
        static ConfigEntry<bool> floors;
        static FieldInfo withergate;
        static Func<Dictionary<int, int>> missing;
        static bool lookedForMissing;
        static string leadTitle;
        // Led to where this comes from, until the bag holds so many. 0 when to a place.
        static int fetched, fetchedUntil;
        static string title, todo, way;
        static Vector2? target;
        static float nextLook;
        static int helpBars;
        static FieldInfo help;
        static Dictionary<string, string> sceneNames;

        static Card card;

        // What the screen shows, for the tests.
        public static string Shown { get { return guided == null ? null : todo + " | " + way; } }
        public static Vector2? Target { get { return target; } }

        void Awake()
        {
            parts = new Parts(Name, Logger);
            lookedForWhom = false;
            guided = null;
            sceneNames = null;
            card = null;
            walked = null;
            tour = null;
            lookedForMissing = false;
            parts.Start(Guiding, () =>
            {
                using (var file = new StreamReader(typeof(Plugin).Assembly.GetManifestResourceStream("places.txt")))
                    places = Places.Read(file);
                help = Parts.Need(AccessTools.DeclaredField(typeof(HelpNotification), "callers"));
                leadsTo = Parts.Need(AccessTools.DeclaredField(typeof(ScenePortalSpot), "sceneToLoadString"));
                lies = Parts.Need(AccessTools.DeclaredField(typeof(Forageable), "itemData"));
                new Harmony(Id).Patch(
                    Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")),
                    postfix: Parts.Patch(typeof(Plugin), "AfterLogUpdate"));
            });
            floors = Config.Bind("Mines", "Say which floor", true, "Stepping into the mine cart says which of the floors open to you have most of the ores your quests, the museum and better gear still miss.");
            parts.Start(Mining, () =>
            {
                withergate = Parts.Need(AccessTools.DeclaredField(typeof(Cart), "_withergate"));
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Cart), "Interact")), postfix: Parts.Patch(typeof(Plugin), "AfterCart"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Guiding) + ", " + parts.State(Mining, floors.Value));
        }

        void Update()
        {
            parts.Tell();
            if (parts.Off(Guiding) || guided == null && card == null) return;
            try
            {
                if (guided != null && Time.unscaledTime >= nextLook)
                {
                    nextLook = Time.unscaledTime + 0.5f;
                    Look();
                    var bars = SingletonBehaviour<HelpNotification>.Instance;
                    helpBars = bars ? ((ICollection)help.GetValue(bars)).Count : 0;
                }
                Draw();
            }
            catch (Exception e)
            {
                parts.TurnOff(Guiding, e);
                if (card != null) card.Remove();
            }
        }

        static void AfterCart(Cart __instance, int interactType)
        {
            if (interactType != 0 || !floors.Value || parts.Off(Mining)) return;
            try { TellFloors(__instance); }
            catch (Exception e) { parts.TurnOff(Mining, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void TellFloors(Cart cart)
        {
            // Another mine, with ores of its own.
            if ((bool)withergate.GetValue(cart)) return;
            if (!lookedForMissing) missing = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "Missing");
            lookedForMissing = true;
            if (missing == null) return;
            foreach (var line in Mines.Plan(missing(), ItemName).Take(MostFloors)) SingletonBehaviour<NotificationStack>.Instance.SendNotification(line);
        }

        // For Item Marks: the open floor with most of an ore or gem, 0 for none.
        public static int MineFloor(int item)
        {
            if (parts.Off(Mining)) return 0;
            try { return Mines.Richest(item); }
            catch (Exception e) { parts.TurnOff(Mining, e); }
            return 0;
        }

        // The game refreshes its quest log here twice a second or so.
        static void AfterLogUpdate(QuestList __instance)
        {
            if (parts.Off(Guiding)) return;
            try { ShowButtons(__instance); }
            catch (Exception e) { parts.TurnOff(Guiding, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowButtons(QuestList log)
        {
            foreach (var bundle in log.quests)
            {
                if (!bundle.questPanel) continue;
                var button = bundle.questPanel.transform.Find(ButtonName);
                var show = bundle.quest.name == guided || Next(bundle.quest) != null;
                if (show && !button) button = AddButton(bundle.questPanel, bundle.quest.name);
                if (!button) continue;
                if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
                button.Find("Label").GetComponent<TextMeshProUGUI>().text = bundle.quest.name == guided ? "Stop" : "Guide me";
            }
        }

        static Transform AddButton(QuestPanel panel, string quest)
        {
            // Under the "Turn in to" line, in the panel's to-do column, right of Hand In Anywhere's button.
            return Vanilla.Button(ButtonName, panel.transform, new Vector2(0f, 0.5f), new Vector2(248f, -36f), new Vector2(60f, 18f), panel.questProgress, 13f, () => Click(quest), true);
        }

        static void Click(string quest)
        {
            if (parts.Off(Guiding)) return;
            try { Toggle(quest); }
            catch (Exception e) { parts.TurnOff(Guiding, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Toggle(string quest)
        {
            if (guided == quest)
            {
                guided = null;
                ShowButtons(Player.Instance.QuestList);
                return;
            }
            guided = quest;
            Look();
            if (UIHandler.InventoryOpen) UIHandler.Instance.CloseInventory();
        }

        // For our other mods, which look these up by name: to an NPC, or without one to a spot in an area, until the player is there.
        // The same title again stops it. False when it can't be shown.
        public static bool Lead(string heading, string what, string npc, string scene, float x, float y)
        {
            return LeadTo(heading, 0, 0, () => new Stop(new List<Spot> { npc != null ? new Spot { Npc = npc } : new Spot { Scene = scene.ToLowerInvariant(), X = x, Y = y, Exact = true } }, what));
        }

        // For the Crafting Book: to where an item comes from, until the bag has that many more. False when that isn't known.
        public static bool Fetch(int item, int more)
        {
            if (parts.Off(Guiding) || !Player.Instance) return false;
            var until = Held(item) + more;
            return LeadTo(ItemName(item) + ": " + more + " more", item, until, () => Source("", item, until, 1));
        }

        // For our other mods: to the nearest of several places, and on to the next as each leaves the list, until it is empty.
        // The same title again stops it. False when it can't be shown, or there is nothing.
        public static bool Tour(string heading, Func<List<string[]>> stops)
        {
            if (parts.Off(Guiding)) return false;
            if (Leading() != heading && stops().Count == 0) return false;
            return LeadTo(heading, 0, 0, () => Round(stops()), stops);
        }

        // For Farm Rounds: the areas that can be walked to from here, in small letters.
        public static HashSet<string> OnFoot()
        {
            if (parts.Off(Guiding) || !Player.Instance || string.IsNullOrEmpty(ScenePortalManager.ActiveSceneName)) return new HashSet<string>();
            var at = Player.Instance.transform.position;
            return new HashSet<string>(places.Walk(ScenePortalManager.ActiveSceneName.ToLowerInvariant(), at.x, at.y, Unlocked).Reached);
        }

        // For Farm Rounds: the waters in those areas, as area, x, y and what bites there in each season.
        public static List<string[]> Waters()
        {
            var reached = OnFoot();
            return reached.Count == 0 ? new List<string[]>() : places.Waters.FindAll(w => reached.Contains(w[1])).ConvertAll(w => w.Skip(1).ToArray());
        }

        static Stop Round(List<string[]> stops)
        {
            return Any(stops.ConvertAll(s => new Stop(new List<Spot> { s[1] != "" ? new Spot { Npc = s[1] } : new Spot { Scene = s[2].ToLowerInvariant(), X = Coordinate(s[3]), Y = Coordinate(s[4]), Exact = true } }, s[0])));
        }

        static float Coordinate(string text) { return float.Parse(text, System.Globalization.CultureInfo.InvariantCulture); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool LeadTo(string heading, int item, int until, Func<Stop> where, Func<List<string[]>> stops = null)
        {
            if (parts.Off(Guiding)) return false;
            if (Leading() == heading)
            {
                guided = null;
                return true;
            }
            if (!Player.Instance || !AnyCard(Player.Instance.QuestList)) return false;
            var stop = where();
            if (stop == null) return false;
            lead = stop;
            tour = stops;
            fetched = item;
            fetchedUntil = until;
            leadTitle = heading;
            guided = Elsewhere;
            nextLook = 0f;
            Look();
            if (UIHandler.InventoryOpen) UIHandler.Instance.CloseInventory();
            return true;
        }

        // For What To Do: to what a quest in the log needs next, or stop it. False when there is no place to show.
        public static bool Guide(string quest)
        {
            if (parts.Off(Guiding) || !Player.Instance || !Player.Instance.QuestList.HasQuest(quest)) return false;
            if (guided != quest && Next(Player.Instance.QuestList.GetQuest(quest)) == null) return false;
            Click(quest);
            return true;
        }

        // Track Anything says whom one of its quests is about.
        static string Whom(string quest)
        {
            if (!lookedForWhom) whom = Others.Find<Func<string, string>>("TrackAnything.Plugin", "Whom");
            lookedForWhom = true;
            return whom == null ? null : whom(quest);
        }

        public static string Leading() { return guided == Elsewhere ? leadTitle : null; }

        // The guide's own card is a copy of one of these.
        static QuestTrackingDescription AnyCard(QuestList log)
        {
            foreach (var quest in log.questLog.Values)
                if (quest.questTrackingDescription) return quest.questTrackingDescription;
            return null;
        }

        // What is left of a quest, in the game's own order: its items and steps, then where it ends. Null when no place is known.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Stop Next(Quest quest)
        {
            var asset = quest.questAsset;
            var meet = places.Meet(quest.name);
            if (meet.Count > 0)
            {
                var tomorrow = DayCycle.Day < quest.GetProgress("start") + 1f;
                return new Stop(meet, at => "Meet at " + Clock(at.Hours) + (tomorrow ? ", from tomorrow" : ""));
            }

            var missing = false;
            string lacks = null;
            var stops = new List<Stop>();
            foreach (var need in asset.itemRequirements)
            {
                if (need.CheckForCompletion(quest, null)) continue;
                missing = true;
                foreach (var item in need.items2)
                {
                    if (Player.Instance.Inventory.GetAmount(item.id) >= item.amount) continue;
                    // Gold, orbs and tickets come from everywhere.
                    var from = item.id >= 60000 && item.id <= 60002 ? null : Source(quest.name, item.id, item.amount, 1);
                    if (from == null) lacks = lacks ?? ItemName(item.id);
                    else stops.Add(from);
                }
            }
            foreach (var foe in asset.killRequirements)
            {
                var left = foe.killAmount - (int)(SingletonBehaviour<GameSave>.Instance.GetProgressFloatCharacter(foe.enemy + "killed") - quest.GetProgress(foe.enemy));
                if (left <= 0) continue;
                missing = true;
                var at = places.Foe(foe.enemy);
                if (at.Count > 0) stops.Add(new Stop(at, "Defeat " + left + " more: " + LocalizeText.TranslateText(foe.keyEnemy, foe.enemy) + Nearby(foe.enemy)));
            }
            if (stops.Count > 0) return Any(stops);
            // The quest itself can say where it ends, as Track Anything's do.
            var own = new List<Spot>();
            if (!string.IsNullOrWhiteSpace(asset.turnInMap))
                own.Add(new Spot { Scene = asset.turnInMap.ToLowerInvariant(), X = asset.turnInLocation.x, Y = asset.turnInLocation.y, Exact = true });
            var person = Whom(quest.name);
            if (person != null) own.Insert(0, new Spot { Npc = person });
            if (lacks != null && own.Count > 0) return new Stop(own, "Still lacking " + lacks);

            string open = null;
            foreach (var need in asset.questProgressRequirements)
            {
                if (need.CheckForCompletion(quest, null)) continue;
                var what = LocalizeText.TranslateText(need.keyProgressName, need.progressName);
                open = open ?? what;
                foreach (var step in need.questProgress)
                {
                    if (quest.GetProgress(step.progress) >= step.amount) continue;
                    var at = places.Step(quest.name, step.progress, part => quest.GetProgress(part) >= 1f);
                    if (at.Count > 0) stops.Add(new Stop(at, what));
                }
            }
            if (stops.Count > 0) return Any(stops);

            var end = places.End(quest.name);
            if (end.Count == 0) end = own;
            // Story cutscenes end their quest themselves, whether or not its step was ever ticked.
            if (open != null) return missing || end.Count == 0 ? null : new Stop(end, open);
            if (missing || !quest.CheckForCompletion(null)) return null;

            var npc = asset.npcToTurnInTo;
            var talk = string.IsNullOrWhiteSpace(npc) ? null : new Stop(new List<Spot> { new Spot { Npc = npc } }, "Talk to " + NpcName(npc));
            if (talk != null && Find(talk.Spots[0]).Count == 0) talk = null;
            if (talk != null && (end.Count == 0 || !string.IsNullOrWhiteSpace(asset.endTex))) return talk;
            if (end.Count == 0) return null;
            var where = LocalizeText.TranslateText(asset.keyOverrideTurnInText, asset.overrideTurnInText);
            return new Stop(end, string.IsNullOrWhiteSpace(where) ? "Go there to finish" : where);
        }

        // Several things to do, in no order: the nearest is pointed at. One without a place is told only when none has one.
        static Stop Any(List<Stop> stops)
        {
            if (stops.Count == 1) return stops[0];
            var of = new Dictionary<Spot, Stop>();
            foreach (var stop in stops)
                foreach (var spot in stop.Spots)
                    if (!of.ContainsKey(spot)) of[spot] = stop;
            return of.Count == 0 ? stops[0] : new Stop(new List<Spot>(of.Keys), at => (of.ContainsKey(at) ? of[at] : stops[0]).Todo(at));
        }

        // An NPC's spot is wherever the NPC is now.
        static List<Spot> Find(Spot spot)
        {
            if (spot.Npc == null) return new List<Spot> { spot };
            var npc = SingletonBehaviour<NPCManager>.Instance.GetRealNPCForQuest(spot.Npc);
            // Far left is where the game parks an NPC who isn't out.
            if (!npc || string.IsNullOrEmpty(npc.Scene) || npc.transform.position.x <= -1000f) return places.Npc(spot.Npc);
            var at = npc.transform.position;
            return new List<Spot> { new Spot { Scene = npc.Scene.ToLowerInvariant(), X = at.x, Y = at.y, Exact = true } };
        }

        // What the player sees around them of something that is only known to be somewhere here.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<Spot> Around(Spot spot)
        {
            var there = new List<Vector3>();
            if (spot.Lies > 0)
            {
                foreach (var plant in Present.All<Forageable>())
                {
                    var item = (ItemData)lies.GetValue(plant);
                    if (item && item.id == spot.Lies && plant.InteractionPoint.canInteract) there.Add(plant.transform.position);
                }
                foreach (var tree in Present.All<ForageTree>())
                    if (tree.fruitItem && tree.fruitItem.id == spot.Lies && tree.data != null && (tree.data.spot1 || tree.data.spot2 || tree.data.spot3)) there.Add(tree.transform.position);
            }
            else if (spot.From != null)
                foreach (var enemy in Present.All<EnemyAI>())
                    if (enemy.enemyName == spot.From) there.Add(enemy.transform.position);
            return there.Count == 0 ? new List<Spot> { spot } : there.ConvertAll(p => new Spot { Scene = spot.Scene, X = p.x, Y = p.y, Exact = true });
        }

        static int Alive(string foe) { return Present.All<EnemyAI>().Count(e => e.enemyName == foe); }

        static string Nearby(string foe)
        {
            var near = Alive(foe);
            return near == 0 ? "" : ", " + near + " nearby";
        }

        // Once this area has none of a monster left, another one in reach is better: new ones take a while.
        static List<Spot> Hunted(List<Spot> spots, string here, Trip open)
        {
            float steps;
            if (!spots.Any(s => s.Scene != null && s.Scene != here && open.To(s, out steps) != null)) return spots;
            return spots.FindAll(s => s.From == null || s.Lies > 0 || s.Exact || s.Scene != here || Alive(s.From) > 0);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            target = null;
            way = "";
            if (!Player.Instance || string.IsNullOrEmpty(ScenePortalManager.ActiveSceneName)) return;
            if (guided == Elsewhere)
            {
                title = leadTitle;
                follow = null;
                if (fetched > 0)
                {
                    if (Held(fetched) >= fetchedUntil)
                    {
                        guided = null;
                        return;
                    }
                    lead = Source("", fetched, fetchedUntil, 1) ?? lead;
                }
                if (tour != null)
                {
                    var left = tour();
                    if (left.Count == 0)
                    {
                        guided = null;
                        SingletonBehaviour<NotificationStack>.Instance.SendNotification(leadTitle + ": all done");
                        return;
                    }
                    lead = Round(left);
                }
                Point(lead);
                if (tour == null && fetched == 0 && way == "" && target.HasValue && Steps(target.Value) < Arrived) guided = null;
                return;
            }
            var log = Player.Instance.QuestList;
            if (!log.HasQuest(guided))
            {
                // The next chapter of the same story, when there is one.
                guided = follow != null && log.HasQuest(follow) ? follow : null;
                if (guided == null) return;
            }
            var quest = log.GetQuest(guided);
            follow = quest.questAsset.nextQuest ? quest.questAsset.nextQuest.name : null;
            title = quest.questAsset.LocalizedQuestName;
            var stop = Next(quest);
            if (stop == null)
            {
                todo = "No place to point at for this step";
                return;
            }
            Point(stop);
        }

        static void Point(Stop stop)
        {
            var here = ScenePortalManager.ActiveSceneName.ToLowerInvariant();
            var p = Player.Instance.transform.position;
            var open = places.Walk(here, p.x, p.y, Unlocked);
            Spot best = null;
            Arrival by = null;
            var least = float.MaxValue;
            todo = stop.Todo(stop.Spots.Count > 0 ? stop.Spots[0] : null);
            if (stop.Spots.Count == 0) return;
            foreach (var known in Hunted(stop.Spots, here, open))
                foreach (var found in Find(known))
                    foreach (var spot in !found.Exact && found.Scene == here ? Around(found) : new List<Spot> { found })
                    {
                        float steps;
                        var end = open.To(spot, out steps);
                        if (best != null && steps >= least) continue;
                        best = spot;
                        by = end;
                        least = steps;
                        todo = stop.Todo(known);
                    }
            if (best == null)
            {
                way = "Not around right now";
                return;
            }
            if (by == null)
            {
                // A locked door says itself what it takes.
                float steps;
                by = places.Walk(here, p.x, p.y, l => true).To(best, out steps);
            }
            if (by == null)
            {
                way = SceneName(best.Scene) + ", no way there on foot";
                return;
            }
            if (by.First == null)
            {
                if (best.Exact) target = new Vector2(best.X, best.Y);
                else way = "Somewhere around here";
                return;
            }
            way = SceneName(best.Scene) + (by.Maps > 1 ? ", through " + SceneName(by.First.To) : "");
            target = Door(by.First);
        }

        // The door itself, where the game shows it: some move with what is built.
        static Vector2? Door(Exit exit)
        {
            Vector2? nearest = null;
            var least = float.MaxValue;
            foreach (var portal in Present.All<ScenePortalSpot>())
            {
                if (!string.Equals((string)leadsTo.GetValue(portal), exit.To, StringComparison.OrdinalIgnoreCase)) continue;
                var at = new Vector2(portal.transform.position.x, portal.transform.position.y);
                var off = Vector2.Distance(at, new Vector2(exit.X, exit.Y));
                if (off >= least) continue;
                nearest = at;
                least = off;
            }
            return nearest;
        }

        static Vector2 FromPlayer(Vector2 at)
        {
            var p = Player.Instance.transform.position;
            return new Vector2(at.x - p.x, (at.y - p.y) / Arrival.Tilt);
        }

        static float Steps(Vector2 at)
        {
            var d = FromPlayer(at);
            return (float)Math.Sqrt(d.x * d.x + d.y * d.y);
        }

        static bool Unlocked(string progress)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            return save.GetProgressBoolCharacter(progress) || save.GetProgressBoolWorld(progress);
        }

        // "10-12,17-19" as the player reads the clock.
        static string Clock(string hours)
        {
            return hours.Replace("-", ":00-").Replace(",", ":00 or ") + ":00";
        }

        static string ItemName(int id)
        {
            ItemSellInfo item;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item)
                ? LocalizeText.TranslateText(item.keyName, item.name)
                : "the item";
        }

        static string NpcName(string name)
        {
            var npc = SingletonBehaviour<NPCManager>.Instance.GetRealNPCForQuest(name);
            return npc ? npc.LocalizedActualNPCName : name;
        }

        static string SceneName(string scene)
        {
            if (sceneNames == null)
            {
                sceneNames = new Dictionary<string, string>();
                foreach (var known in SceneSettingsManager.Instance.sceneNameDictionary)
                    if (known.Value && !string.IsNullOrWhiteSpace(known.Value.formalSceneName))
                        sceneNames[known.Key.ToLowerInvariant()] = known.Value.formalSceneName;
            }
            string name;
            return sceneNames.TryGetValue(scene, out name) ? name : "the next area";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Draw()
        {
            var tracker = SingletonBehaviour<QuestTracker>.Instance;
            var log = Player.Instance ? Player.Instance.QuestList : null;
            if (card != null && (card.Gone || card.Quest != guided))
            {
                card.Remove();
                card = null;
            }
            if (guided == null || !tracker || !log || guided != Elsewhere && !log.HasQuest(guided)) return;
            if (card == null)
            {
                var tracked = guided == Elsewhere ? AnyCard(log) : log.questLog[guided].questTrackingDescription;
                if (!tracked) return;
                card = new Card(guided, tracked, tracker.transform.parent);
            }
            var show = !UIHandler.InventoryOpen && !UIHandler.Instance.IsUIHidden && !Cutscene.Active && !GameManager.SceneTransitioning;
            card.Show(show);
            if (!show) return;
            card.Below(helpBars);

            var body = todo + (way == "" ? "" : "\n" + way);
            float? angle = null;
            if (target.HasValue)
            {
                var d = FromPlayer(target.Value);
                angle = (float)(Math.Atan2(d.y, d.x) * 180.0 / Math.PI);
                body += "\n<color=#FFD666>" + Math.Round(Steps(target.Value)) + " steps</color>";
            }
            card.Set(title, body, angle);
        }
    }
}
