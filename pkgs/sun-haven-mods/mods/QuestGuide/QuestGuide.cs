using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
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
    }

    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.questguide";
        public const string Name = "Quest Guide";
        public const string ButtonName = "QuestGuide";

        const string Guiding = "guiding to quests";
        // The game's ground is tilted: a step north is this much longer than one east.
        const float Tilt = 1.4142135f;

        static Parts parts;
        static Places places;
        static FieldInfo leadsTo;

        // The quest the arrow is on, and the next chapter of its story.
        static string guided, follow;
        static string title, todo, way;
        static Vector2? target;
        static float nextLook;
        static Dictionary<string, string> sceneNames;

        Texture2D arrow;
        GUIStyle style;

        // What the screen shows, for the tests.
        public static string Shown { get { return guided == null ? null : todo + " | " + way; } }
        public static Vector2? Target { get { return target; } }

        void Awake()
        {
            parts = new Parts(Name, Logger);
            guided = null;
            sceneNames = null;
            parts.Start(Guiding, () =>
            {
                using (var file = new StreamReader(typeof(Plugin).Assembly.GetManifestResourceStream("places.txt")))
                    places = Places.Read(file);
                leadsTo = Parts.Need(AccessTools.DeclaredField(typeof(ScenePortalSpot), "sceneToLoadString"));
                new Harmony(Id).Patch(
                    Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")),
                    postfix: Parts.Patch(typeof(Plugin), "AfterLogUpdate"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Guiding));
        }

        void Update()
        {
            parts.Tell();
            if (guided == null || parts.Off(Guiding) || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.25f;
            try { Look(); }
            catch (Exception e) { parts.TurnOff(Guiding, e); }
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
            var box = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            // Under the "Turn in to" line, in the panel's to-do column, right of Hand In Anywhere's button.
            Place(box, panel.transform, new Vector2(248f, -36f), new Vector2(0f, 0.5f));
            box.GetComponent<Image>().color = new Color(0.2f, 0.36f, 0.56f);
            box.GetComponent<Button>().onClick.AddListener(() => Click(quest));

            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            Place(label, box.transform, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f));
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = panel.questNameTMP.font;
            text.fontSize = 13f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return box.transform;
        }

        static void Place(GameObject what, Transform parent, Vector2 at, Vector2 anchor)
        {
            var rect = what.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = at;
            rect.sizeDelta = new Vector2(60f, 18f);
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
            foreach (var need in asset.itemRequirements)
            {
                if (need.CheckForCompletion(quest, null)) continue;
                missing = true;
                foreach (var item in need.items2)
                {
                    if (Player.Instance.Inventory.GetAmount(item.id) >= item.amount) continue;
                    var from = places.Item(quest.name, item.id);
                    if (from.Count > 0) return new Stop(from, at => "Get " + ItemName(item.id) + (at.Npc == null ? "" : " from " + NpcName(at.Npc)));
                }
            }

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
                    if (at.Count > 0) return new Stop(at, what);
                }
            }

            var end = places.End(quest.name);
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

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            target = null;
            way = "";
            if (!Player.Instance || string.IsNullOrEmpty(ScenePortalManager.ActiveSceneName)) return;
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
            var open = places.Walk(here, Unlocked);
            // A locked door says itself what it takes.
            var any = places.Walk(here, l => true);
            Spot best = null;
            Hop bestHop = null;
            todo = stop.Todo(stop.Spots[0]);
            foreach (var known in stop.Spots)
                foreach (var spot in Find(known))
                {
                    Hop hop;
                    if (!open.TryGetValue(spot.Scene, out hop)) any.TryGetValue(spot.Scene, out hop);
                    if (best != null && !Closer(spot, hop, best, bestHop)) continue;
                    best = spot;
                    bestHop = hop;
                    todo = stop.Todo(known);
                }
            if (best == null)
            {
                way = "Not around right now";
                return;
            }
            if (bestHop == null)
            {
                way = SceneName(best.Scene) + ", no way there on foot";
                return;
            }
            if (bestHop.Count == 0)
            {
                if (best.Exact) target = new Vector2(best.X, best.Y);
                else way = "Somewhere around here";
                return;
            }
            way = SceneName(best.Scene) + (bestHop.Count > 1 ? ", through " + SceneName(bestHop.First) : "");
            target = PortalTo(bestHop.First);
        }

        static bool Closer(Spot a, Hop aHop, Spot b, Hop bHop)
        {
            if (aHop == null || bHop == null) return aHop != null;
            if (aHop.Count != bHop.Count) return aHop.Count < bHop.Count;
            return aHop.Count == 0 && a.Exact && (!b.Exact || Steps(new Vector2(a.X, a.Y)) < Steps(new Vector2(b.X, b.Y)));
        }

        static Vector2? PortalTo(string scene)
        {
            Vector2? nearest = null;
            foreach (var portal in UnityEngine.Object.FindObjectsOfType<ScenePortalSpot>())
            {
                if (!string.Equals((string)leadsTo.GetValue(portal), scene, StringComparison.OrdinalIgnoreCase)) continue;
                var at = new Vector2(portal.transform.position.x, portal.transform.position.y);
                if (nearest == null || Steps(at) < Steps(nearest.Value)) nearest = at;
            }
            return nearest;
        }

        static Vector2 FromPlayer(Vector2 at)
        {
            var p = Player.Instance.transform.position;
            return new Vector2(at.x - p.x, (at.y - p.y) / Tilt);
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

        void OnGUI()
        {
            if (guided == null || parts.Off(Guiding)) return;
            try { Draw(); }
            catch (Exception e) { parts.TurnOff(Guiding, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Draw()
        {
            if (!Player.Instance || UIHandler.InventoryOpen || UIHandler.Instance.IsUIHidden || Cutscene.Active || GameManager.SceneTransitioning) return;
            if (!arrow) arrow = DrawArrow(64);
            var scale = Math.Max(1f, Screen.height / 1080f);
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, richText = true };
            style.fontSize = (int)(18f * scale);

            var middle = Screen.width / 2f;
            // EasyNav draws its own arrow above this.
            var top = 150f * scale;
            var line = way;
            if (target.HasValue)
            {
                var d = FromPlayer(target.Value);
                var center = new Vector2(middle, top + 24f * scale);
                var upright = GUI.matrix;
                // The screen's angles run clockwise.
                GUIUtility.RotateAroundPivot(-(float)(Math.Atan2(d.y, d.x) * 180.0 / Math.PI), center);
                GUI.DrawTexture(new Rect(center.x - 24f * scale, center.y - 24f * scale, 48f * scale, 48f * scale), arrow);
                GUI.matrix = upright;
                line += (line == "" ? "" : ", ") + Math.Round(Steps(target.Value)) + " steps";
            }
            var text = "<b>" + title + "</b>\n" + todo + "\n" + line;
            var area = new Rect(middle - 350f * scale, top + 52f * scale, 700f * scale, 90f * scale);
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), text, style);
            GUI.color = Color.white;
            GUI.Label(area, text, style);
        }

        // Points right: gold with a dark rim, so it shows on snow and at night.
        static Texture2D DrawArrow(int size)
        {
            var picture = new Texture2D(size, size);
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var u = x / (size - 1f);
                    var v = Math.Abs(y / (size - 1f) - 0.5f) * 2f;
                    // How far inside the arrow head, whose back edge is notched.
                    var inside = Math.Min(1f - u - v, u - 0.35f * (1f - v));
                    picture.SetPixel(x, y, inside < 0f ? new Color(0f, 0f, 0f, 0f) : inside < 0.09f ? new Color(0.15f, 0.1f, 0f) : new Color(1f, 0.82f, 0.25f));
                }
            picture.Apply();
            return picture;
        }
    }
}
