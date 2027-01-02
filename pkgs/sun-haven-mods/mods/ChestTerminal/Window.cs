using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using PSS;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;

namespace ChestTerminal
{
    // What a chest named Terminal shows in place of its own slots: everything in every chest.
    static class Window
    {
        internal const string RootName = "ChestTerminal";
        const string CraftingSwitch = "ChestCraftingExclusionButton";
        const int Columns = 7, Rows = 4, Cell = 32, PageSize = Columns * Rows;
        // Below the cells: the line of text, then three rows of buttons.
        const float Line = -54f, First = -69f;
        // Any table will do: its window has the search field, item pictures and switches a chest's window lacks.
        const int SomeTable = 10684;
        const string BoxHint = "Right click opens boxes (Shift: all), sets what to keep";
        const string Hint = "Click takes a stack, right click sets what to keep";
        // Red, as they move things; the rest is brown.
        static readonly string[] acts = { "Stash", "Donate", "Craft", "Sell", "Go", "Last", "Food" };
        static readonly Color ink = new Color(58f / 255f, 30f / 255f, 16f / 255f);
        static readonly Vector2 middle = new Vector2(0.5f, 0.5f);

        static FieldInfo chestUi, chestData, tableUi;
        static Chest chest;
        static Transform root;
        static SunHavenInputField search;
        static List<ItemImage> cells;
        static TextMeshProUGUI pageText, info;
        static Dictionary<string, Transform> buttons;
        static Toggle always;
        // What the pages list, fixed until something else is asked for: a slot that empties doesn't move the rest.
        static List<int> listed;
        static int page, chosen;
        // Null while browsing, else what would be sold or crafted, or what the bag holds.
        static Dictionary<int, int> offer;
        enum Doing { Selling, Crafting, Donating, Bag, Sold }
        static Doing doing;
        static System.Action<Transform, bool> heart;
        static HashSet<int> unticked;
        // Seen on a page: what opens into other things.
        static readonly Dictionary<int, ConsumableBag> boxes = new Dictionary<int, ConsumableBag>();

        internal static void Start()
        {
            chestUi = Parts.Need(AccessTools.DeclaredField(typeof(Chest), "ui"));
            chestData = Parts.Need(AccessTools.DeclaredField(typeof(Chest), "data"));
            tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
            chest = null;
            root = null;
        }

        internal static Chest Open { get { return root && root.gameObject.activeInHierarchy ? chest : null; } }

        static bool IsTerminal(Chest one)
        {
            var data = one.GetType() == typeof(Chest) ? (ChestData)chestData.GetValue(one) : null;
            return data != null && data.name != null && data.name.Trim(' ', '\u2063').ToLowerInvariant() == "terminal";
        }

        // After a chest opened or got another name.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look(Chest one)
        {
            var ui = one.GetType() == typeof(Chest) ? (GameObject)chestUi.GetValue(one) : null;
            // Named, or found in use by someone else.
            if (!ui || !ui.activeInHierarchy || !ReferenceEquals(ItemIcon.ExternalInventory, one.sellingInventory)) return;
            if (!IsTerminal(one))
            {
                Leave(one, ui.transform);
                return;
            }
            if (Open == one) return;
            Database.GetData(SomeTable, (ItemData item) => Plugin.Try(() =>
            {
                var table = item.useItem is Placeable ? ((Placeable)item.useItem).Decoration as CraftingTable : null;
                // The answer may come after the window closed.
                if (table && ui && ui.activeInHierarchy && IsTerminal(one)) Build(one, ui.transform, (CraftingUI)tableUi.GetValue(table));
            }), () => { });
        }

        // Sun Haven QoL Fixes puts it there a moment after the chest opens, over the page buttons.
        internal static void Tick()
        {
            if (!Open) return;
            var late = ((GameObject)chestUi.GetValue(chest)).transform.Find(CraftingSwitch);
            if (late && late.gameObject.activeSelf) late.gameObject.SetActive(false);
        }

        static void Own(Transform ui, bool shown)
        {
            foreach (var part in new[] { "ExternalInventory/Panel/Slots/EquipItems", "ButtonsPanel", "SortChestButton", CraftingSwitch })
            {
                var found = ui.Find(part);
                if (found) found.gameObject.SetActive(shown);
            }
        }

        internal static void Leave(Chest one, Transform ui)
        {
            var slots = ui.Find("ExternalInventory/Panel/Slots");
            var old = slots ? slots.Find(RootName) : null;
            if (!old) return;
            Object.Destroy(old.gameObject);
            old.gameObject.SetActive(false);
            Own(ui, true);
        }

        // The mod broke: the chest is a chest again.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Leave()
        {
            if (chest && root) Leave(chest, ((GameObject)chestUi.GetValue(chest)).transform);
            root = null;
        }

        static void Build(Chest one, Transform ui, CraftingUI like)
        {
            var slots = ui.Find("ExternalInventory/Panel/Slots");
            if (!slots) throw new System.MissingMemberException("the chest's window has no slots");
            Leave(one, ui);
            chest = one;
            var box = new GameObject(RootName, typeof(RectTransform));
            root = Vanilla.Place(box, slots, middle, new Vector2(0f, 0f), new Vector2(231f, 226f));
            Own(ui, false);
            var font = like.titleText;

            search = Object.Instantiate(like.sortByInput, root);
            Vanilla.Place(search.gameObject, root, middle, new Vector2(-32f, 98f), new Vector2(158f, 20f));
            search.SetTextWithoutNotify("");
            search.onValueChanged.AddListener(text => Plugin.Try(() => List(0)));
            pageText = Text("Page", new Vector2(85f, 98f), new Vector2(26f, 16f), font, 11f);
            pageText.alignment = TextAlignmentOptions.Center;

            cells = new List<ItemImage>();
            for (var i = 0; i < PageSize; i++)
            {
                var cell = Object.Instantiate(like.craftingQueueImages[0], root);
                Vanilla.Place(cell.gameObject, root, middle, new Vector2((i % Columns - (Columns - 1) / 2f) * Cell, 68f - i / Columns * Cell), new Vector2(Cell, Cell));
                // Its button that takes a craft out of the queue.
                foreach (var button in cell.GetComponentsInChildren<Button>(true)) button.gameObject.SetActive(false);
                cell.gameObject.SetActive(true);
                var place = i;
                cell.onPointerDown = () => Plugin.Try(() => Click(place, Input.GetMouseButtonUp(1)));
                cells.Add(cell);
            }

            info = Text("Info", new Vector2(-52f, Line), new Vector2(118f, 16f), font, 11f);
            buttons = new Dictionary<string, Transform>();
            Add("Back page", "<", new Vector2(63f, 98f), 16f, font, () => List(page - 1));
            Add("Next page", ">", new Vector2(106f, 98f), 16f, font, () => List(page + 1));
            Add("Less", "-", new Vector2(17f, Line), 14f, font, () => Change(-Step));
            Add("More", "+", new Vector2(33f, Line), 14f, font, () => Change(Step));
            Add("Never", "Never", new Vector2(58f, Line), 32f, font, () => Set(Keep.Never));
            Add("Auto", "Auto", new Vector2(93f, Line), 32f, font, () => Set(null));
            Add("Stash", "Stash", new Vector2(-84f, First), 52f, font, Stash);
            Add("Donate", "Donate", new Vector2(-28f, First), 52f, font, Donate);
            Add("Craft", "Craft", new Vector2(28f, First), 52f, font, Craft);
            Add("Sell", "Sell", new Vector2(84f, First), 52f, font, Sell);
            Add("Last", "Last museum items", new Vector2(-56f, First - 16.5f), 108f, font, Last);
            Add("Food", "Food to eat", new Vector2(56f, First - 16.5f), 108f, font, Food);
            // In place of the last three while a list waits for an answer.
            Add("Go", "", new Vector2(28f, First), 164f, font, () => { if (doing == Doing.Selling) Sell(); else if (doing == Doing.Donating) Donate(); else Craft(); });
            Add("Bag", "Keep in bag", new Vector2(80f, First - 33f), 64f, font, Bag);
            Add("Sold", "Sold", new Vector2(27f, First - 33f), 36f, font, Sold);
            always = Switches.Add("Always", "Always sell extras", like.sortUseNearbyChests, root, 11f, on => Plugin.SellToo.Value = on);
            always.GetComponent<RectTransform>().anchoredPosition = new Vector2(-104f, First - 33f);
            always.GetComponentsInChildren<TextMeshProUGUI>(true).First().color = ink;
            always.SetIsOnWithoutNotify(Plugin.SellToo.Value);
            always.gameObject.SetActive(!GameManager.Multiplayer);

            heart = Others.Find<System.Action<Transform, bool>>("ItemMarks.Plugin", "Heart");
            chosen = 0;
            offer = null;
            Moves.Forget();
            List(0);
        }

        static TextMeshProUGUI Text(string name, Vector2 at, Vector2 size, TMP_Text like, float fontSize)
        {
            var text = Vanilla.Label(name, root, middle, at, size, like, fontSize);
            text.color = ink;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            Vanilla.Cut(text);
            return text;
        }

        static void Add(string name, string label, Vector2 at, float width, TMP_Text like, System.Action click)
        {
            var button = Vanilla.Button(name, root, middle, at, new Vector2(width, 16f), like, 11f, () => Plugin.Try(click), !acts.Contains(name));
            button.Find("Label").GetComponent<TextMeshProUGUI>().text = label;
            buttons[name] = button;
        }

        static void Label(string button, string text) { buttons[button].Find("Label").GetComponent<TextMeshProUGUI>().text = text; }

        static int Step { get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 50 : 5; } }

        // Counts anew and shows a page.
        static void List(int at)
        {
            var from = offer ?? Stock.All();
            var words = (search.text ?? "").Trim();
            var known = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos;
            listed = from.Keys.Where(known.ContainsKey).Where(i => words == "" || Moves.Name(i).IndexOf(words, System.StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(i => offer != null && doing == Doing.Crafting ? -Recipes.Bites(i) : 0).ThenBy(i => i).ToList();
            page = System.Math.Max(0, System.Math.Min(at, (listed.Count - 1) / PageSize));
            Fill();
        }

        static void Fill()
        {
            var from = offer ?? Stock.All();
            for (var i = 0; i < PageSize; i++)
            {
                var at = page * PageSize + i;
                int amount;
                var id = at < listed.Count ? listed[at] : 0;
                from.TryGetValue(id, out amount);
                Show(cells[i], id, amount);
            }
            pageText.text = page + 1 + "/" + ((listed.Count - 1) / PageSize + 1);
            Tell(null);
            var asking = offer != null;
            Label("Stash", asking ? "Back" : "Stash");
            foreach (var name in new[] { "Donate", "Craft", "Sell" }) buttons[name].gameObject.SetActive(!asking && !GameManager.Multiplayer);
            buttons["Last"].gameObject.SetActive(!asking && !GameManager.Multiplayer);
            buttons["Food"].gameObject.SetActive(!asking);
            buttons["Bag"].gameObject.SetActive(!asking);
            buttons["Sold"].gameObject.SetActive(!asking && !GameManager.Multiplayer);
            buttons["Go"].gameObject.SetActive(asking && doing != Doing.Bag && doing != Doing.Sold);
            if (asking && doing == Doing.Selling) Label("Go", "Sell (" + Worth() + ")");
            if (asking && doing == Doing.Crafting) Label("Go", "Craft these");
            if (asking && doing == Doing.Donating) Label("Go", "Give these to the museum");
        }

        static void Show(ItemImage cell, int id, int amount)
        {
            // Else the tooltip of what was there stays up.
            cell.Deselect();
            cell.CanHover = id != 0;
            cell.name = id.ToString();
            cell.SetDisabled(id != 0 && (offer == null ? amount == 0 : unticked.Contains(id)));
            cell.Initialize(new NormalItem(0));
            if (heart != null) heart(cell.transform, id != 0 && Recipes.Bites(id) > 0);
            cell.SetAmount(id == 0 ? "" : amount.ToString(), amount);
            if (id == 0) return;
            Database.GetData(id, (ItemData item) => Plugin.Try(() =>
            {
                if (!cell || cell.name != id.ToString()) return;
                cell.Initialize(item.GetItem());
                if (item.useItem is ConsumableBag)
                {
                    boxes[id] = (ConsumableBag)item.useItem;
                    if (chosen == 0 && offer == null && info.text == Hint) info.text = BoxHint;
                }
                cell.SetAmount(amount.ToString(), amount);
            }), () => { });
        }

        static string Worth()
        {
            // As each item counts its own price, with the skills that raise it.
            int gold = 0, tickets = 0, orbs = 0;
            foreach (var one in offer.Where(o => !unticked.Contains(o.Key)))
            {
                var item = Moves.Sample(one.Key);
                gold += item.SellPrice(one.Value);
                tickets += item.TicketSellPrice(one.Value);
                orbs += item.OrbSellPrice(one.Value);
            }
            var worth = Moves.Price(gold, tickets, orbs);
            return worth == "" ? "nothing" : worth;
        }

        // The line about the item picked with a right click, else what just happened, else the hint.
        static void Tell(string news)
        {
            var sellable = chosen != 0 && Keep.CanSell(chosen) && !(offer != null && doing == Doing.Bag);
            foreach (var name in new[] { "Less", "More", "Never", "Auto" }) buttons[name].gameObject.SetActive(news == null && sellable);
            info.GetComponent<RectTransform>().sizeDelta = new Vector2(news == null && sellable ? 118f : 222f, 16f);
            info.GetComponent<RectTransform>().anchoredPosition = new Vector2(news == null && sellable ? -52f : 0f, Line);
            if (news != null) info.text = news;
            else if (chosen == 0) info.text = offer == null ? (listed.Skip(page * PageSize).Take(PageSize).Any(boxes.ContainsKey) ? BoxHint : Hint) : doing == Doing.Sold ? "Sold today. Point at one to see why" : doing == Doing.Bag ? "Click what Stash should leave in your bag" : doing == Doing.Crafting ? "Click what not to craft" : doing == Doing.Donating ? "Click what not to give" : "Click what should stay";
            else if (!sellable) info.text = Moves.Name(chosen) + ": never sold from here";
            else
            {
                var keep = Keep.Amount(chosen);
                info.text = Moves.Name(chosen) + ": " + (keep == Keep.Never ? "never sell" : "keep " + keep + (Keep.ByHand(chosen) ? "" : " (auto)"));
            }
        }

        static void Click(int place, bool right)
        {
            var at = page * PageSize + place;
            if (at >= listed.Count) return;
            var id = listed[at];
            ConsumableBag box;
            if (right && offer == null && boxes.TryGetValue(id, out box) && box)
            {
                chosen = 0;
                var opened = Moves.Unbox(chest, id, box, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? int.MaxValue : 1);
                List(page);
                Tell(opened > 0 ? "Opened " + opened + " " + Moves.Name(id) : "No room in your bag");
                return;
            }
            if (right && !(offer != null && doing == Doing.Bag))
            {
                chosen = chosen == id ? 0 : id;
                Tell(null);
                return;
            }
            chosen = 0;
            if (offer != null && doing == Doing.Sold)
            {
                Tell(Moves.Name(id) + ": " + offer[id] + " over the " + Keep.Amount(id) + " to keep");
                return;
            }
            if (offer != null)
            {
                if (!unticked.Remove(id)) unticked.Add(id);
                if (doing == Doing.Bag) Keep.StayInBag(id, unticked.Contains(id));
                Fill();
                return;
            }
            var got = Moves.Take(chest, id, Slots.Stack(id));
            Fill();
            Tell(got > 0 ? "Took " + got + " " + Moves.Name(id) : "No room in your bag");
        }

        static void Change(int by)
        {
            var now = Keep.Amount(chosen);
            Set(System.Math.Max(0, (now == Keep.Never ? 0 : now) + by));
        }

        static void Set(int? amount)
        {
            Keep.Set(chosen, amount);
            if (offer == null || doing == Doing.Sold) Tell(null);
            else if (doing == Doing.Selling) Offer();
            else if (doing == Doing.Donating) OfferGifts();
            else OfferCrafts();
        }

        static void Stash()
        {
            chosen = 0;
            if (offer != null)
            {
                offer = null;
                List(0);
                return;
            }
            var moved = Moves.Stash(chest);
            if (Moves.Sells) Moves.Sell(chest, Plugin.SellToo.Value ? Moves.Overstock() : Moves.ForGoals(), moved);
            Done(moved, "Nothing to put away");
        }

        static void Done(Moved moved, string nothing)
        {
            var lines = Moves.Tell(moved);
            List(page);
            // The notifications have it in full; what was sold matters more here.
            Tell(lines.LastOrDefault() ?? nothing);
        }

        static void Offer()
        {
            offer = Moves.Overstock();
            if (unticked == null) unticked = new HashSet<int>();
            List(page);
        }

        static void Sell()
        {
            chosen = 0;
            if (!Moves.Sells)
            {
                Tell("Place a shipping portal on one of your farms");
                return;
            }
            if (offer == null)
            {
                doing = Doing.Selling;
                unticked = new HashSet<int>();
                page = 0;
                Offer();
                if (offer.Count > 0) return;
                offer = null;
                List(0);
                Tell(Keep.Ready ? WorthMore.Makes.Count > 0 ? "What is over is better crafted" : "Nothing over what to keep" : "Still counting, try again in a moment");
                return;
            }
            var moved = new Moved();
            Moves.Sell(chest, offer.Where(o => !unticked.Contains(o.Key)).ToDictionary(o => o.Key, o => o.Value), moved);
            offer = null;
            Done(moved, "Nothing sold");
        }

        static void OfferGifts()
        {
            int last;
            offer = Museum.Offer(out last) ?? new Dictionary<int, int>();
            List(page);
        }

        static void Donate()
        {
            chosen = 0;
            if (offer == null)
            {
                int last;
                var gifts = Museum.Offer(out last);
                if (gifts == null || gifts.Count == 0)
                {
                    List(page);
                    Tell(gifts == null ? "Visit the museum first" : last > 0 ? "Only last items are left: take them along, below" : "Nothing the museum still needs");
                    return;
                }
                doing = Doing.Donating;
                unticked = new HashSet<int>();
                offer = gifts;
                List(0);
                return;
            }
            var moved = new Moved();
            Museum.Donate(chest, unticked, moved);
            offer = null;
            Done(moved, "Nothing given");
        }

        // What only the player can give, into the bag.
        static void Last()
        {
            chosen = 0;
            var moved = new Moved();
            var known = Museum.Fetch(chest, moved);
            Done(moved, known ? "You have no display's last item" : "Visit the museum first");
        }

        static void Food()
        {
            chosen = 0;
            var moved = new Moved();
            var more = Moves.PackFood(chest, moved);
            Done(moved, more > 0 ? "No room in your bag" : "You carry all there is to eat");
            if (more > 0 && moved.Packed.Count > 0) Tell("Packed. " + more + " more kind" + (more == 1 ? "" : "s") + " once these are eaten");
        }

        static List<string> OfferCrafts()
        {
            List<string> elsewhere;
            offer = Moves.Craftable(out elsewhere);
            List(page);
            return elsewhere;
        }

        static void Craft()
        {
            chosen = 0;
            if (offer == null)
            {
                doing = Doing.Crafting;
                unticked = new HashSet<int>();
                page = 0;
                var elsewhere = OfferCrafts();
                if (offer.Count > 0) return;
                offer = null;
                List(0);
                Tell(!Keep.Ready ? "Still counting, try again in a moment" : elsewhere.Count > 0 ? "Not here, but at: " + string.Join(", ", elsewhere.ToArray()) : "Nothing new to eat or worth more crafted");
                return;
            }
            var moved = new Moved();
            Moves.Craft(offer.Keys.Where(o => !unticked.Contains(o)).ToList(), moved);
            offer = null;
            Done(moved, "Nothing crafted: not enough mana, or its chest is closed to crafting");
        }

        // What went to the portal today; right click keeps more of it from now on.
        static void Sold()
        {
            chosen = 0;
            var sold = Moves.SoldToday();
            if (sold.Count == 0)
            {
                Tell("Nothing sold today");
                return;
            }
            doing = Doing.Sold;
            unticked = new HashSet<int>();
            offer = new Dictionary<int, int>(sold);
            List(0);
        }

        static void Bag()
        {
            chosen = 0;
            doing = Doing.Bag;
            unticked = new HashSet<int>(Keep.InBag);
            offer = Moves.InBag(chest);
            List(0);
        }

        // Quick move on a bag item: into the chests that hold it or take it. True when this window is the one open.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool PutAway(ItemIcon icon)
        {
            if (!Open || !icon.slot || !ReferenceEquals(icon.slot.inventory, ItemIcon.PrimaryInventory)) return false;
            var id = icon.item.ID();
            var moved = new Moved();
            Moves.Forget();
            Moves.StashAll(chest, id, moved);
            Moves.Forget();
            offer = null;
            Done(moved, "No chest has a place for " + Moves.Name(id));
            return true;
        }
    }
}
