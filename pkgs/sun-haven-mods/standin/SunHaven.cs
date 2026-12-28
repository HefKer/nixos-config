// The game's classes the mods touch, cut to what they read: names, visibility and order of events from patch 3.1.3b.
using System.Collections.Generic;
using PSS;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public enum Direction { North, South, East, West, Any }

namespace Wish
{
    public enum MinecartRide { Start, Finish, Constant }
    public enum WeaponType { Sword, Pickaxe, Axe, Hoe, WateringCan, Scythe, Crossbow, Spell, None }

    public class SingletonBehaviour<T> : MonoBehaviour where T : MonoBehaviour
    {
        public static T Instance { get; set; }
    }

    public class NotificationStack : SingletonBehaviour<NotificationStack>
    {
        public List<string> shown = new List<string>();
        public void SendNotification(string text, int id = 0, int amount = 0, bool unique = false, bool error = false) { shown.Add(text); }
    }

    public class GameManager : SingletonBehaviour<GameManager>
    {
        public static bool SceneTransitioning { get; set; }
    }

    public class Player : MonoBehaviour
    {
        public static Player Instance;
        public Direction facingDirection;
        public Cart MineCart { get; set; }
        public bool mounted;
        public void UnMount() { mounted = false; }
        public bool InMineCart { get { return MineCart != null; } }
        public List<string> pauses = new List<string>();
        public int cameraResets;
        public QuestList QuestList { get; set; }
        public Inventory Inventory { get; set; } = new Inventory();
        public UseItem UseItem { get; set; }
        public void SetPosition(Vector3 position, bool resetPlayerCamera = true)
        {
            transform.position = position;
            if (resetPlayerCamera) cameraResets++;
        }
    }

    public class UseItem : MonoBehaviour
    {
        protected Player player;
        public Player Player { get { return player; } }
        public void SetPlayer(Player p) { player = p; }
    }

    public class Weapon : UseItem
    {
        protected WeaponType _weaponType;
        public void SetType(WeaponType t) { _weaponType = t; }
        public virtual float AttackSpeed() { return 1.2f; }
    }

    public class Tool : Weapon { }
    public class Pickaxe : Tool { }
    public class Hoe : Tool { }
    public class Seeds : UseItem { }
    public class FishingRod : Tool { }
    public class Sword : Weapon { }

    public class WateringCan : Tool
    {
        private bool attemptingToFillUp;
        public void Fill(bool filling) { attemptingToFillUp = filling; }
        public override float AttackSpeed() { return attemptingToFillUp ? 0.375f : base.AttackSpeed(); }
    }

    public class ScenePortalSpot : MonoBehaviour
    {
        private string sceneToLoadString;
        public bool blocked, throws;
        public int used;
        public void LeadTo(string scene) { sceneToLoadString = scene; }
        private void OnTriggerEnter2D(Collider2D collider)
        {
            if (throws) throw new System.InvalidOperationException("portal");
            if (blocked || !collider || !Player.Instance.InMineCart) return;
            used++;
            GameManager.SceneTransitioning = true;
        }
    }

    public class Cart : MonoBehaviour
    {
        private ScenePortalSpot nextScenePortal;
        private ScenePortalSpot prevScenePortal;
        private bool _rolling;
        private bool _up = true;
        public static int currentRoom;
        public static string rewardRoom;
        public string rideTo;
        public bool stuck;
        public void StartRideNorth(string scene, int room) { currentRoom = room; StartRideNorth(scene); }
        public void StartRideNorth(string scene)
        {
            if (stuck) return;
            rideTo = scene;
            GameManager.SceneTransitioning = true;
        }
        public bool GoingNorth { get { return _up; } }
        public bool Rolling { get { return _rolling; } }
        public List<MinecartRide> rides = new List<MinecartRide>();
        public int exits;

        public void SetPortals(ScenePortalSpot next, ScenePortalSpot prev) { nextScenePortal = next; prevScenePortal = prev; }

        public void Ride(Vector2 from, Vector2 to, MinecartRide start)
        {
            if (_rolling) return;
            PutPlayerInMinecart();
            _up = to.y > from.y;
            _rolling = true;
            rides.Add(start);
        }

        public void ExitCart()
        {
            UnParentCart();
            var p = transform.position;
            Player.Instance.transform.position = new Vector3(p.x - 1.25f, p.y, p.z);
            exits++;
        }

        public void UnParentCart()
        {
            Player.Instance.MineCart = null;
            Player.Instance.pauses.Remove("cart");
            _rolling = false;
        }

        private void PutPlayerInMinecart()
        {
            Player.Instance.MineCart = this;
            Player.Instance.pauses.Add("cart");
        }
    }

    public enum QuestType
    {
        BulletinBoard = 0, SunHavenNorml = 1, SunHavenGNQ = 2, WitherGateGNQ = 3, NelVariGNQ = 4, WithergateNormal = 6,
        NelvariNormal = 7, BrinestoneGNQ = 8, BrinestoneNormal = 9, GreatCityGNQ = 10, GreatCityNormal = 11
    }

    public class QuestAsset : Object
    {
        public QuestType questType;
        public string questName = "";
        public string npcToTurnInTo = "Kitty";
        public string keyOverrideTurnInText = "", overrideTurnInText = "";
        public List<ItemCollectionQuestRequirement> itemRequirements = new List<ItemCollectionQuestRequirement>();
        public List<QuestProgressRequirement> questProgressRequirements = new List<QuestProgressRequirement>();
        public string endTex = "Thanks!";
        public QuestAsset nextQuest;
        public string LocalizedQuestName { get { return questName; } }
    }

    public class SerializedItemData { public int id; }
    public class SerializedItemDataAmount : SerializedItemData { public int amount = 1; }
    public class QuestProgress { public string progress; public float amount = 1f; }

    public abstract class QuestRequirement
    {
        public abstract bool CheckForCompletion(Quest quest, TextMeshProUGUI questProgressTMP);
    }

    public class ItemCollectionQuestRequirement : QuestRequirement
    {
        public List<SerializedItemDataAmount> items2 = new List<SerializedItemDataAmount>();
        public override bool CheckForCompletion(Quest quest, TextMeshProUGUI questProgressTMP)
        {
            return items2.TrueForAll(i => Player.Instance.Inventory.GetAmount(i.id) >= i.amount);
        }
    }

    public class QuestProgressRequirement : QuestRequirement
    {
        public string progressName = "", keyProgressName = "";
        public List<QuestProgress> questProgress = new List<QuestProgress>();
        public override bool CheckForCompletion(Quest quest, TextMeshProUGUI questProgressTMP)
        {
            return questProgress.TrueForAll(p => quest.GetProgress(p.progress) >= p.amount);
        }
    }

    public class Inventory : MonoBehaviour
    {
        protected Transform _inventoryPanel;
        public void SetPanel(Transform panel) { _inventoryPanel = panel; }
        public Dictionary<int, int> held = new Dictionary<int, int>();
        public static ItemIcon CurrentItemIcon { get; set; }
        public bool HasEnough(int id, int amount) { return GetAmount(id) >= amount; }
        public void RemoveItem(int id, int amount) { held[id] = GetAmount(id) - amount; }
        public int GetAmount(int id) { int n; return held.TryGetValue(id, out n) ? n : 0; }
    }

    public class ItemData : ScriptableObject, IDatabaseData
    {
        public int id;
        public UseItem useItem;
    }

    public abstract class Item { public abstract int ID(); }

    public class NormalItem : Item
    {
        readonly int id;
        public NormalItem(int id) { this.id = id; }
        public override int ID() { return id; }
    }

    public class Slot : MonoBehaviour
    {
        public Inventory inventory;
        public bool onlyAcceptSingleItem, onlyAcceptSpecificItem;
        public SerializedItemData serializedItemToAccept;
        public int numberOfItemToAccept;
    }

    public class Decoration : MonoBehaviour
    {
        // What a saved display holds. Bytes not in here can't be read.
        public static Dictionary<byte[], object> saved = new Dictionary<byte[], object>();
        public Vector3 center;
        public Vector3 RealCenter { get { return center; } }
        public static bool DeserializeMeta<T>(byte[] meta, ref T data) where T : new()
        {
            object found;
            if (meta != null && saved.TryGetValue(meta, out found)) data = (T)found;
            else data = new T();
            return meta != null && saved.ContainsKey(meta);
        }
    }

    public class Scarecrow : Decoration { public int range; }

    public class Placeable : UseItem
    {
        public Decoration _decoration;
        public Decoration Decoration { get { return _decoration; } }
    }

    public enum BundleType { Snaccoon, DynusAltar, Slime, MuseumBundle }
    public class Progress : ScriptableObject { public string progressID; }
    public class Chest : Decoration { public Inventory sellingInventory; }

    public class HungryMonster : Chest
    {
        public Progress progressTokenWhenFull;
        public BundleType bundleType;
    }

    public class InventoryItemData
    {
        public virtual Item Item { get; set; }
        public virtual int Amount { get; set; }
    }

    public class ChestData { public virtual Dictionary<short, InventoryItemData> items { get; set; } = new Dictionary<short, InventoryItemData>(); }

    public struct DecorationKey { public ushort X; }

    public class DecorationPositionData
    {
        public virtual int id { get; set; }
        public virtual byte[] meta { get; set; }
    }

    public class WorldData
    {
        public Dictionary<short, Dictionary<DecorationKey, DecorationPositionData>> Decorations { get; } = new Dictionary<short, Dictionary<DecorationKey, DecorationPositionData>>();
    }

    public class DecorationSpot { public int id; }
    public enum UIMoveType { Submit, Open, Quickmove }

    public class ItemIcon : MonoBehaviour
    {
        public Item item;
        public ItemData itemData;
        // Inlined, a patch on it would be skipped. The game's own is too long for that.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Initialize(Item item, int amount, Slot slot, int slotIndex) { this.item = item; }
        public Slot slot;
        public bool droppedItemThisFrame;
        public int pickedUp;
        public static Inventory ExternalInventory { get; set; }
        public void Click(UIMoveType type) { ClickIcon(type); }
        private void ClickIcon(UIMoveType uiMoveType) { pickedUp++; }
    }

    public class MineGenerator2 : MonoBehaviour
    {
        public static MineGenerator2 Instance;
        public int tier;
        public string room = "";
        public bool canDropRustyKey = true;
        public string Tier { get { return tier + room; } }
    }

    public class MineGate : MonoBehaviour
    {
        public int opened;
        public void Open() { opened++; }
    }

    // Unlocks like the game: the progress it sets opens the gate a second time.
    public class MineLock : MonoBehaviour
    {
        private int requiredKey;
        private MineGate mineGate;
        private bool kingsLostKey;
        private int requiredKeys = 1;
        public bool throws;
        public void Set(int key, MineGate gate, bool king = false)
        {
            requiredKey = key;
            mineGate = gate;
            kingsLostKey = king;
            GameSave.Instance.onWorld = p => mineGate.Open();
        }
        private void UnlockWithRustyKey() { Unlock(1250, 1, "minesUnlockTemp"); }
        private void UnlockWithActualKey() { Unlock(requiredKey, requiredKeys, "minesUnlock"); }
        private void Unlock(int key, int count, string progress)
        {
            if (throws || kingsLostKey) throw new System.InvalidOperationException("lock");
            mineGate.Open();
            Player.Instance.Inventory.RemoveItem(key, count);
            GameSave.Instance.SetProgressBoolWorld(progress + MineGenerator2.Instance.Tier, true);
        }
    }

    public class ItemSellInfo { public string name, keyName; }

    public class ItemInfoDatabase : SingletonBehaviour<ItemInfoDatabase>
    {
        public Dictionary<int, ItemSellInfo> allItemSellInfos = new Dictionary<int, ItemSellInfo>();
    }

    public class LocalizeText
    {
        public static string TranslateText(string key, string defaultText = "") { return defaultText; }
    }

    public class SceneSettings : ScriptableObject
    {
        public string sceneName, formalSceneName;
        public List<DecorationSpot> prePlacedDecorations, prePlacedDecorationsExtra, prePlacedDecorationsExtra2;
    }

    public class SceneSettingsManager : MonoBehaviour
    {
        public static SceneSettingsManager Instance { get; set; }
        public Dictionary<int, SceneSettings> sceneDictionary = new Dictionary<int, SceneSettings>();
        public Dictionary<string, SceneSettings> sceneNameDictionary = new Dictionary<string, SceneSettings>();
    }

    public class ScenePortalManager : SingletonBehaviour<ScenePortalManager>
    {
        public static string ActiveSceneName { get; set; }
    }

    public class DayCycle : SingletonBehaviour<DayCycle>
    {
        public static int Day { get; set; }
    }

    public class Cutscene : MonoBehaviour
    {
        public static bool Active { get; set; }
    }

    public class GameSave : SingletonBehaviour<GameSave>
    {
        public WorldData CurrentWorld { get; set; }
        public HashSet<string> progress = new HashSet<string>();
        public bool GetProgressBoolCharacter(string progressID) { return progress.Contains(progressID); }
        public HashSet<string> world = new HashSet<string>();
        public System.Action<string> onWorld;
        public bool GetProgressBoolWorld(string progressID) { return world.Contains(progressID); }
        public void SetProgressBoolWorld(string progressID, bool value)
        {
            world.Add(progressID);
            if (onWorld != null) onWorld(progressID);
        }
    }

    public class Quest
    {
        public string name;
        public QuestAsset questAsset;
        public bool done = true;
        public Dictionary<string, float> progress = new Dictionary<string, float>();
        public bool CheckForCompletion(QuestPanel questPanel)
        {
            return done && questAsset.itemRequirements.TrueForAll(r => r.CheckForCompletion(this, null))
                && questAsset.questProgressRequirements.TrueForAll(r => r.CheckForCompletion(this, null));
        }
        public float GetProgress(string progressCheck) { float v; return progress.TryGetValue(progressCheck, out v) ? v : 0f; }
    }

    public class QuestPanel : MonoBehaviour
    {
        public TextMeshProUGUI questNameTMP = new TextMeshProUGUI { font = new TMP_FontAsset() };
    }

    public class QuestTrackingDescription : MonoBehaviour
    {
        public TextMeshProUGUI questName = new TextMeshProUGUI();
        public TextMeshProUGUI questDescription = new TextMeshProUGUI();
        public QuestTrackingDescription() { questName.transform.SetParent(new RectTransform(), false); }
    }

    public class QuestTracker : SingletonBehaviour<QuestTracker> { }

    public class QuestBundle
    {
        public QuestTrackingDescription questTrackingDescription = new QuestTrackingDescription();
        public Quest quest;
        public QuestPanel questPanel;
        public bool complete;
    }

    public class QuestRewards : SingletonBehaviour<QuestRewards>
    {
        public bool AcceptingRewards;
    }

    public class UIHandler : MonoBehaviour
    {
        public static UIHandler Instance;
        public static bool InventoryOpen { get; set; }
        public bool IsUIHidden { get; set; }
        public void CloseInventory() { InventoryOpen = false; }
    }

    public class QuestList : MonoBehaviour
    {
        public List<QuestBundle> quests = new List<QuestBundle>();
        public Dictionary<string, QuestBundle> questLog { get; set; } = new Dictionary<string, QuestBundle>();

        public QuestBundle Add(string name, Quest quest)
        {
            quest.name = name;
            var b = new QuestBundle { quest = quest, questPanel = new QuestPanel() };
            questLog[name] = b;
            quests.Add(b);
            return b;
        }

        public bool HasQuest(string quest) { return questLog.ContainsKey(quest); }
        public Quest GetQuest(string quest) { return questLog[quest].quest; }

        public void Refresh() { UpdateQuestVisualsAndText(); }

        private void UpdateQuestVisualsAndText(bool updateNPCQuestIcons = true)
        {
            foreach (var b in quests) b.complete = b.quest.CheckForCompletion(b.questPanel);
        }
    }

    public class AI : MonoBehaviour
    {
        public string Scene { get; set; }
    }

    public class NPCAI : AI
    {
        public string LocalizedActualNPCName { get; set; }
        public string ready;
        public List<string> completed = new List<string>();
        public bool throws, menuOpenOnComplete;
        public void QuestReadyToTurnIn(string quest, UnityAction onQuestTurnIn = null) { ready = quest; }
        public void CompleteQuest()
        {
            if (throws) throw new System.InvalidOperationException("npc");
            menuOpenOnComplete = UIHandler.InventoryOpen;
            completed.Add(ready);
        }
    }

    public class NPCManager : SingletonBehaviour<NPCManager>
    {
        public Dictionary<string, NPCAI> npcs = new Dictionary<string, NPCAI>();
        public NPCAI GetRealNPCForQuest(string npcName) { NPCAI n; return npcs.TryGetValue(npcName, out n) ? n : null; }
    }
}
