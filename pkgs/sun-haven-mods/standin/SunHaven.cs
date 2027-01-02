// The game's classes the mods touch, cut to what they read: names, visibility and order of events from patch 3.1.3b.
using System.Collections.Generic;
using System.Linq;
using PSS;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public enum Direction { North, South, East, West, Any }

public enum DecorationType { None, Crop, SellingPortal, FruitTrees, Forageables, Trees, AnimalFeeder, Hopper, AutoCollector }

namespace TMPro
{
    // The game's own copy of TextMeshPro's input field.
    public class SunHavenInputField : Selectable
    {
        public class OnChangeEvent : UnityEvent<string> { }
        public OnChangeEvent onValueChanged { get; set; } = new OnChangeEvent();
        string typed = "";
        public string text { get { return typed; } set { typed = value; onValueChanged.Invoke(value); } }
        public void SetTextWithoutNotify(string input) { typed = input; }
    }
}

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
        public List<string> icons = new List<string>();
        public void SendNotification(string text, int id = 0, int amount = 0, bool unique = false, bool error = false)
        {
            shown.Add(text);
            if (id != 0) icons.Add(id + "x" + amount);
        }
    }

    public class GameManager : SingletonBehaviour<GameManager>
    {
        public static bool SceneTransitioning { get; set; }
        public static bool Multiplayer { get; set; }
        public static bool Host { get; set; } = true;
        public float ground;
        public List<UnityEngine.Tilemaps.Tilemap> TileMaps { get; } = new List<UnityEngine.Tilemaps.Tilemap>();
        // Like the game, the highest tile there is, and 0 where there is none.
        public float Depth(Vector2 position, bool tileMapsOnly = false)
        {
            if (TileMaps.Count == 0) return ground;
            var at = TileMaps.Where(t => t.HasTile(new Vector3Int((int)position.x, (int)((position.y - t.transform.position.y) / 1.4142135f), 0))).ToList();
            return at.Count == 0 ? 0f : at.Min(t => t.transform.position.z);
        }
        // The crops a test puts down.
        public Dictionary<Vector3Int, Component> objects = new Dictionary<Vector3Int, Component>();
        public bool TryGetObjectSubTile<T>(Vector3Int position, out T value) where T : Component
        {
            Component found;
            value = objects.TryGetValue(position, out found) ? found as T : null;
            return value != null;
        }
        public bool HasObjectSubTile(Vector3Int position) { return objects.ContainsKey(position) || placed.Any(p => p.Position.Equals(position)); }
        // What was put down, and ground where nothing fits.
        public List<Decoration> placed = new List<Decoration>();
        public HashSet<Vector3Int> blocked = new HashSet<Vector3Int>();
        public void SetDecorationSubTile(Vector3Int position, int id, byte[] meta, bool sendPlaceEvent = false, bool saveDecoration = false, bool animation = true, bool ignoreDataLayerPlacement = false, bool canDestroyDecorations = false, byte variation = 0, System.Action<Decoration> onDecorationPlaced = null)
        {
            if (blocked.Contains(position)) return;
            var plant = new Crop { id = id, Position = position };
            plant._seedItem.id = id;
            placed.Add(plant);
            if (saveDecoration && GameSave.Instance && GameSave.Instance.CurrentWorld != null)
            {
                Dictionary<DecorationKey, DecorationPositionData> area;
                if (!GameSave.Instance.CurrentWorld.Decorations.TryGetValue(ScenePortalManager.ActiveSceneIndex, out area)) GameSave.Instance.CurrentWorld.Decorations[ScenePortalManager.ActiveSceneIndex] = area = new Dictionary<DecorationKey, DecorationPositionData>();
                area[new DecorationKey { X = (ushort)(1000 + area.Count) }] = new DecorationPositionData { id = id, sceneID = ScenePortalManager.ActiveSceneIndex, meta = meta };
            }
            if (onDecorationPlaced != null) onDecorationPlaced(plant);
        }
    }

    public class FloatRef { public float value; }
    public enum Button { Swing, Jump }
    public class PlayerInput
    {
        public static Button? down, held;
        public static float east, north;
        public static float GetAxis(string axis, bool ignoreAllowInput = false) { return axis == "Horizontal" ? east : north; }
        public static bool GetButton(Button button, bool ignoreAllowInput = false) { return down == button || held == button; }
        public static bool GetButtonDown(Button button, bool ignoreAllowInput = false) { return down == button; }
        public static bool AllowInput { get; set; } = true;
        public static bool AllowChangeActionBarItem { get; set; } = true;
    }

    public class EntityMovement : MonoBehaviour
    {
        private float _currentHeight, _currentJumpPower;
        private bool _jumping;
        public float JumpHeight { get { return _currentHeight; } }
        public void LateUpdate()
        {
            if (!_jumping) return;
            _currentHeight += _currentJumpPower * Time.deltaTime;
            _currentJumpPower -= Time.deltaTime * 24f;
        }
        public void Jump(float multiplier = 1f)
        {
            _currentJumpPower = _currentJumpPower != 0f ? Mathf.Lerp(_currentJumpPower, 7f * multiplier, 0.7f) : 7f * multiplier;
            _jumping = true;
        }
        public void StopJump() { _currentJumpPower = _currentHeight = 0f; _jumping = false; }
    }

    public class JumpZone : MonoBehaviour { }

    public class Player : MonoBehaviour
    {
        private EntityMovement _movement = new EntityMovement();
        private float _currentDepth;
        public void AddMoneyAndRegisterSource(int amount, int itemID, int itemAmount, MoneySource source, bool playAudio = true, bool showNotification = false) { GameSave.Coins += amount; }
        public void AddOrbsAndRegisterSource(int amount, int itemID, int itemAmount, MoneySource source, bool playAudio = true, bool showNotification = false) { GameSave.Orbs += amount; }
        public void AddTicketsAndRegisterSource(int amount, int itemID, int itemAmount, MoneySource source, bool playAudio = true, bool showNotification = false) { GameSave.Tickets += amount; }
        public HashSet<FloatRef> moveSpeedMultipliers = new HashSet<FloatRef>();
        public bool UniqueJump;
        public bool Teleporting;
        public bool Dying { get; set; }
        public bool Sleeping { get; set; }
        public bool InCombat { get; set; }
        public float Health { get; set; } = 100f;
        public float MaxHealth { get; set; } = 100f;
        public float MaxMana { get; set; } = 100f;
        public void Heal(float health) { Health = System.Math.Min(MaxHealth, Health + health); }
        public void AddMana(float mana) { Mana = System.Math.Min(MaxMana, Mana + mana); }
        public Dictionary<ProfessionType, float> learned = new Dictionary<ProfessionType, float>();
        public void AddEXP(ProfessionType type, float amount) { float had; learned.TryGetValue(type, out had); learned[type] = had + amount; }
        public Vector2 ExactPosition { get { return new Vector2(transform.position.x, transform.position.y / 1.4142135f + 0.375f); } }
        public bool Grounded { get; set; } = true;
        public bool InJumpZone { get; set; }
        public bool Petting { get { return false; } }
        public bool Pathing { get; set; }
        public int AirSkipsUsed { get; set; }
        public int MaxAirSkips { get; set; } = 1;
        public float Mana { get; set; }
        public void UseMana(float mana) { Mana -= mana; }
        public int dashes;
        public Rigidbody2D rigidbody = new Rigidbody2D();
        // Where a fall in a jump zone puts the player.
        private Vector2 lastJumpPos;
        public int falls;
        public void AirSkip(int manaCost)
        {
            _movement.Jump(0.75f);
            UseMana(manaCost);
            AirSkipsUsed++;
            dashes++;
        }
        // Jumping, dashing and landing. Less is higher.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void LateUpdate()
        {
            var ground = GameManager.Instance ? GameManager.Instance.Depth(transform.position) : 0f;
            var p = transform.position;
            var z = _currentDepth - _movement.JumpHeight;
            if (ground < z)
            {
                _movement.StopJump();
                Grounded = true;
                z = ground;
            }
            if (Grounded && InJumpZone && z > 0.3f)
            {
                falls++;
                p = new Vector3(lastJumpPos.x, lastJumpPos.y, 0f);
                ground = z = 0f;
            }
            if (Grounded)
            {
                _currentDepth = ground;
                AirSkipsUsed = 0;
            }
            transform.position = new Vector3(p.x, p.y, z);
            if (ground - 0.25f > z && AirSkipsUsed < MaxAirSkips + (GameSave.Exploration.GetNode("Exploration10a") ? 1 : 0) && PlayerInput.GetButtonDown(Button.Jump) && Mana >= 5f)
                AirSkip(5);
            if (Grounded && PlayerInput.GetButtonDown(Button.Jump))
            {
                _movement.Jump();
                Grounded = false;
            }
            _movement.LateUpdate();
        }
        public static Player Instance;
        public Direction facingDirection;
        public Cart MineCart { get; set; }
        public bool mounted;
        public void UnMount() { mounted = false; }
        public bool pause { get; set; }
        public float extra;
        public float GetStat(StatType stat) { return stat == StatType.ExtraForageableChance ? extra : 0f; }
        public bool InMineCart { get { return MineCart != null; } }
        public List<string> pauses = new List<string>();
        public int cameraResets;
        public QuestList QuestList { get; set; }
        public Inventory Inventory { get; set; } = new Inventory();
        public UseItem UseItem { get; set; }
        public int ItemIndex { get; private set; }
        public Item CurrentItem { get { return ItemIndex < Inventory.Items.Count ? Inventory.Items[ItemIndex].item : new NormalItem(0); } }
        public Transform Graphics { get { return transform; } }
        public Vector2 GraphicsPosition { get { return transform.position; } }
        public int slept;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void RequestSleep(Bed bed, bool isMarriageBed = false, MarriageOvernightCutscene marriageOvernightCutscene = null, bool isCutsceneComplete = false)
        {
            var node = new DialogueNode { dialogueText = new List<string> { "Sleep?" } };
            if (DayCycle.Instance.Time.Hour >= 18) node.responses = new Dictionary<int, Response> { { 0, new Response { responseText = () => "Yes", action = () => slept++ } } };
            DialogueController.Instance.PushDialogue(node);
        }
        // Callbacks inside each other, as in the game.
        public List<float> waits = new List<float>();
        void Later(float delay, System.Action then) { waits.Add(delay); then(); }
        public void Pickup(int item, int amount = 1, bool rollForExtra = false)
        {
            System.Action<int> shown = id => Later(0.13f, () =>
            {
                Inventory.held[item] = amount;
                Later(0.4f, () => pauses.Clear());
            });
            shown(item);
        }
        public void SetPosition(Vector3 position, bool resetPlayerCamera = true)
        {
            transform.position = position;
            if (resetPlayerCamera) cameraResets++;
        }
        public bool breaksArriving;
        // The game runs this in every area it loads.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Initialize()
        {
            if (breaksArriving) throw new System.InvalidOperationException("arriving");
            Inventory.RemoveAll(1250);
            Inventory.RemoveAll(1259);
        }
    }

    public class Bed : MonoBehaviour { }
    public class MarriageOvernightCutscene : MonoBehaviour { }

    public class UseItem : MonoBehaviour
    {
        protected Player player;
        public Player Player { get { return player; } }
        public void SetPlayer(Player p) { player = p; }
        public virtual void Consume(int slot) { }
        public virtual void SetItemData(ItemData itemData) { }
        public static Vector2 mouse;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected Vector2 GetOffset() { return mouse; }
    }

    public class Food : UseItem
    {
        public static bool breaks;
        private FoodData _foodItem;
        private SpriteRenderer _itemSpriteRenderer = new SpriteRenderer();
        public SpriteRenderer Picture { get { return _itemSpriteRenderer; } }
        public override void SetItemData(ItemData itemData) { _foodItem = (FoodData)itemData; }
        // Like the game: three waits, and what goes is whatever the player holds.
        private System.Collections.IEnumerator EatFoodRoutine(bool fromLocal = true)
        {
            PlayerInput.AllowChangeActionBarItem = false;
            yield return null;
            yield return null;
            try
            {
                if (breaks) throw new System.InvalidOperationException("eating");
                player.Heal(_foodItem.health);
                player.AddMana(_foodItem.mana);
                var eaten = GameSave.Instance.CurrentSave.characterData.FoodStats;
                int times;
                eaten.TryGetValue(_foodItem.id, out times);
                eaten[_foodItem.id] = times + 1;
            }
            finally
            {
                PlayerInput.AllowChangeActionBarItem = true;
                player.Inventory.RemoveItemAt(player.ItemIndex, 1);
            }
            yield return null;
            yield return null;
        }
    }

    public class ConsumableBag : UseItem
    {
        public int id, gives;
        public override void Consume(int slot)
        {
            // As the game's own: its bag is the open chest's while one is open.
            var bag = ItemIcon.PrimaryInventory ? ItemIcon.PrimaryInventory : Player.Instance.Inventory;
            bag.AddItem(new NormalItem(gives), 3, 0, true);
            bag.RemoveItemAt(slot, 1);
        }
    }

    public enum HitType { Normal, Projectile, Scythe }

    public class DamageSource : MonoBehaviour
    {
        protected HitType _hitType;
        public DamageSource(HitType hit) { _hitType = hit; }
    }

    public class Weapon : UseItem
    {
        // The game's scythe is a sword here too: only what it hits with tells them apart.
        protected WeaponType _weaponType = WeaponType.Sword;
        protected System.Collections.Generic.List<DamageSource> _damageSources = new System.Collections.Generic.List<DamageSource>();
        public void Hits(HitType hit) { _damageSources.Add(new DamageSource(hit)); }
        public virtual float AttackSpeed() { return 1.2f; }
        protected bool _attacking;
        public bool Attacking { get { return _attacking; } }
        public void Rest() { _attacking = false; }
        protected virtual bool Attack(Vector2 offset, bool ignoreCanAttack = false) { return _attacking = true; }
    }

    public class Tool : Weapon { protected virtual void Action(Vector2Int position) { } }
    public class Pickaxe : Tool
    {
        private float _power = 10f;
        private int _breakingPower = 2;
        protected Decoration _currentDecoration;
        public void Swing(Rock at)
        {
            _currentDecoration = at;
            Action(default(Vector2Int));
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected override void Action(Vector2Int position)
        {
            var rock = _currentDecoration as Rock;
            if (!rock) return;
            var rank = GameSave.Mining.GetNodeAmount("Mining8a");
            if (GameSave.Mining.GetNode("Mining8a") && Utilities.Chance(0.1f + 0.05f * rank))
                foreach (var other in Utilities.CircleCast<Rock>(rock.Center, 3f))
                    if (other && other != rock) other.Hit(_power * 0.1f, _breakingPower, false);
            rock.Hit(_power, _breakingPower, false);
        }
    }
    public class Axe : Tool { }
    public class Hoe : Tool { }
    public class Seeds : UseItem { public static UnityAction<int> onPlant; }
    // Its animations are steps a test takes: Lands, Pulled and Arrives.
    public class FishingRod : Tool
    {
        private Bobber _bobber;
        private bool _fishing, _startCastingLine, _canUseFishingRod = true, _collectingReward, wonMiniGame;
        private float _power, hitSweetSpot;
        private Vector2 offset;
        public int casts, cancels;
        public string extra;
        public List<string> caught = new List<string>();
        public Vector2 Thrown { get { return offset; } }
        public float Hard { get { return _power; } }
        public bool Starting { get { return _startCastingLine; } }
        public bool ReadyForFish { get; set; }
        public Fish CurrentFish { get; set; }
        public Fish TargetFish { get; set; }
        public bool Reeling { get; private set; }
        public FishingRod() { _bobber = new Bobber { FishingRod = this }; }
        public Bobber Float { get { return _bobber; } }
        public void Cast(float power)
        {
            Attack(GetOffset());
            StartCast();
            _power = power;
            _startCastingLine = false;
            CastLine();
        }
        public void Lands(Vector3 at)
        {
            _bobber.transform.position = at;
            offset = GetOffset();
            ReadyForFish = true;
        }
        private void StartCast()
        {
            _startCastingLine = true;
            _power = 0.33f;
            _fishing = false;
            offset = GetOffset();
        }
        private void CastLine()
        {
            casts++;
            ReadyForFish = Reeling = false;
            _fishing = true;
        }
        private void DisableFishingPowerSlider() { }
        private void ReelInFish()
        {
            ReadyForFish = false;
            Reeling = true;
            _fishing = !_fishing;
        }
        public void Pulled()
        {
            if (wonMiniGame && CurrentFish)
            {
                caught.Add(CurrentFish.fishData.id + (hitSweetSpot > 0f ? "!" : ""));
                CurrentFish.Catch();
                Object.Destroy(CurrentFish.gameObject);
                Object.scene.Remove(CurrentFish);
                _canUseFishingRod = false;
                _collectingReward = true;
            }
            CurrentFish = TargetFish = null;
            Reeling = _attacking = false;
        }
        public void Arrives()
        {
            DialogueController.Instance.PushDialogue(new DialogueNode { dialogueText = new List<string> { "You caught it!" } }, () =>
            {
                _canUseFishingRod = true;
                _collectingReward = false;
            });
        }
        public void CancelLine() { CancelFishingAnimation(); }
        protected void CancelFishingAnimation()
        {
            cancels++;
            CurrentFish = TargetFish = null;
            Reeling = _fishing = _startCastingLine = _attacking = false;
            ReadyForFish = true;
        }
    }
    public class Bobber : MonoBehaviour
    {
        public int bites;
        public FishingRod FishingRod { get; set; }
        public bool MiniGameInProgress { get; set; }
        public Bobber() { gameObject.AddComponent<CircleCollider2D>(); }
        public void Bite() { bites++; }
        public void ResetMiniGame() { MiniGameInProgress = false; }
    }
    public class Fish : AI
    {
        public FishData fishData;
        protected Bobber _targetBobber;
        public int homes, fled;
        public bool Caught { get; private set; }
        public void SetHomePosition() { homes++; }
        public void Catch() { Caught = true; }
        public void Flee()
        {
            fled++;
            if (_targetBobber && _targetBobber.FishingRod.TargetFish == this) _targetBobber.FishingRod.TargetFish = null;
            _targetBobber = null;
        }
        public void Nears(Bobber bobber) { TargetBobber(bobber.GetComponent<CircleCollider2D>(), bobber); }
        private void TargetBobber(Collider2D collider, Bobber bobber)
        {
            if (!collider) throw new System.InvalidOperationException("collider");
            _targetBobber = bobber;
            bobber.FishingRod.TargetFish = this;
        }
    }
    public class FishSpawnManager : SingletonBehaviour<FishSpawnManager>
    {
        public static bool CanSpawnFish = true;
        public Dictionary<string, FishData> known = new Dictionary<string, FishData>();
        public Fish SpawnFishLocal(string fishName, Vector3 position, ushort spawnerID)
        {
            if (!known.ContainsKey(fishName)) return null;
            var fish = new Fish { fishData = known[fishName] };
            fish.transform.position = position;
            Object.scene.Add(fish);
            return fish;
        }
    }
    public class FishData : ItemData { }
    public class FishLoot { public FishData fish; public float dropChance; }
    public class RandomFishArray { public FishLoot[] drops; }
    public class FishSpawner : MonoBehaviour
    {
        public RandomFishArray fish, fishSpring, fishSummer, fishFall, fishWinter;
        public bool hasSeasonalFish;
        public FishData GetFish() { return fish.drops[0].fish; }
    }
    public class Sword : Weapon { }

    public class WateringCanItem : Item
    {
        readonly int id;
        public int drawn;
        public WateringCanItem(int id, int water) { this.id = id; WaterAmount = water; }
        public virtual int WaterAmount { get; set; }
        public override int ID() { return id; }
        public override void GetToolTip(Tooltip tooltip, int amount, bool shop) { }
        public void UpdateItem() { drawn = WaterAmount; }
    }

    public class WateringCan : Tool
    {
        public static UnityAction<int> onWater;
        public static UnityAction onWateringCanEmpty;
        private bool attemptingToFillUp;
        public void Fill(bool filling) { attemptingToFillUp = filling; }
        public override float AttackSpeed() { return attemptingToFillUp ? 0.375f : base.AttackSpeed(); }
    }

    public class ScenePortalSpot : MonoBehaviour
    {
        // Called from outside, as the game engine does, so never inlined.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void Awake() { used = 0; }
        public override void Arrive() { Awake(); }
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

    public class Cart : Entity
    {
        private ScenePortalSpot nextScenePortal;
        private ScenePortalSpot prevScenePortal;
        private bool _rolling;
        private bool _up = true;
        public static int currentRoom;
        public static string rewardRoom;
        private bool _withergate;
        public void Leads(string where) { _withergate = where == "Withergate"; }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Interact(int interactType) { }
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

    public class QuestAsset : ScriptableObject
    {
        public QuestType questType;
        public bool repeatable;
        public List<SerializedItemDataAmount> removeItemsOnComplete2 = new List<SerializedItemDataAmount>();
        public int daysToDo;
        public List<SerializedItemDataAmount> choiceRewards2 = new List<SerializedItemDataAmount>(), guaranteeRewards2 = new List<SerializedItemDataAmount>();
        public bool hidden;
        public string questName = "";
        public string npcToTurnInTo = "Kitty";
        public string keyOverrideTurnInText = "", overrideTurnInText = "";
        public List<ItemCollectionQuestRequirement> itemRequirements = new List<ItemCollectionQuestRequirement>();
        public List<QuestProgressRequirement> questProgressRequirements = new List<QuestProgressRequirement>();
        public string endTex = "Thanks!";
        public QuestAsset nextQuest;
        public string LocalizedQuestName { get { return questName; } }
        public string questDescription = "", turnInMap = "";
        public Vector2 turnInLocation;
        public List<QuestKillRequirement> killRequirements = new List<QuestKillRequirement>();
    }

    public class QuestKillRequirement : QuestRequirement
    {
        public string enemy, keyEnemy;
        public int killAmount;
        public override bool CheckForCompletion(Quest quest, TextMeshProUGUI questProgressTMP) { return false; }
    }
    public class EnemyAI : AI { public string enemyName; }
    public enum ForageCollectType { Pickup, Breakable, Chest }
    public class ForageableInfo { public float respawnRate; public ForageCollectType collectionType; }
    public enum MapType { Normal, Farm, Mine, House, Forest, Dungeon }
    public class ForageableSaveData { public virtual bool active { get; set; } }
    public class Forageable : Decoration
    {
        protected ForageableSaveData data = new ForageableSaveData();
        public int broken;
        public ForageCollectType collectionType;
        public void Interact(int interactType)
        {
            data.active = false;
            Player.Instance.Pickup(itemData.id, 1, true);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Break()
        {
            broken++;
            data.active = false;
            Pickup.Spawn(Center, itemData.id, 2);
        }
        protected ItemData itemData;
        public InteractionInfo InteractionPoint { get { return new InteractionInfo { canInteract = data.active }; } }
        public Forageable Of(int id, bool there) { itemData = new ItemData { id = id }; data.active = there; return this; }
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
        public int maxSlots = 50;
        private Dictionary<int, int> currentAmounts = new Dictionary<int, int>();
        public virtual List<ItemAmount> RemoveItem(int id, int amount, int slot = 0)
        {
            // Like the game, looks at the slots and not at GetAmount.
            int has;
            var removed = new List<ItemAmount>();
            if (!held.TryGetValue(id, out has))
            {
                foreach (var full in Items.FindAll(i => i.id == id && i.amount > 0))
                {
                    var part = System.Math.Min(amount, full.amount);
                    if (part <= 0) break;
                    amount -= part;
                    removed.Add(new ItemAmount { item = full.item, amount = part });
                    if ((full.amount -= part) == 0) full.item = new NormalItem(full.id = 0);
                }
                currentAmounts.Remove(id);
                return removed;
            }
            var n = System.Math.Min(amount, has);
            held[id] = has - n;
            if (n > 0) removed.Add(new ItemAmount { item = new NormalItem(id), amount = n });
            return removed;
        }
        public virtual void RemoveAll(int id) { held.Remove(id); }
        public bool full;
        public bool CanAcceptFullItemStack(Item item, int amount) { return !full || item.ID() >= 60000 && item.ID() <= 60002; }
        // Like the game, what finds no slot drops at the player's feet.
        public virtual void AddItem(Item item, int amount, int slot, bool sendNotification, bool specialItem = true, bool superSecretCheck = true)
        {
            if (amount <= 0) return;
            var id = item.ID();
            currentAmounts.Remove(id);
            if (Items.Count == 0)
            {
                int has;
                held.TryGetValue(id, out has);
                held[id] = has + amount;
                return;
            }
            var place = Items.Find(i => i.id == id && i.amount > 0) ?? Items.Find(i => i.amount == 0);
            if (place == null)
            {
                Pickup.Spawn(0f, 0f, 0f, item, amount);
                return;
            }
            place.item = item;
            place.id = id;
            place.amount += amount;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public virtual void RemoveItemAt(int slot, int amount)
        {
            if (slot < 0 || slot >= Items.Count) return;
            currentAmounts.Remove(Items[slot].id);
            if ((Items[slot].amount -= amount) <= 0) Items[slot] = new SlotItemData(new NormalItem(0), 0, slot, Items[slot].slot);
        }
        public List<SlotItemData> Items { get; protected set; }
        public Inventory() { Items = new List<SlotItemData>(); }
        // Before its first load it has no slots at all.
        public Inventory Fresh()
        {
            Items = null;
            return this;
        }
        public int updates;
        public void SetSlots(params SlotItemData[] slots) { currentAmounts.Clear(); Items = new List<SlotItemData>(slots); }
        public void NeedToRecalculateAmounts(int id) { currentAmounts.Remove(id); }
        public void UpdateInventory() { updates++; }
        // Like the game, counts a slot once and remembers.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public int GetAmount(int id)
        {
            int n;
            if (held.TryGetValue(id, out n) || currentAmounts.TryGetValue(id, out n)) return n;
            for (var i = 0; i < System.Math.Min(maxSlots, Items.Count); i++) if (Items[i].id == id) n += Items[i].amount;
            return currentAmounts[id] = n;
        }
    }

    public class ItemData : ScriptableObject, IDatabaseData
    {
        public int id;
        public int hearts;
        public bool isGem;
        public Sprite icon;
        public UseItem useItem;
        public virtual Item GetItem() { return new NormalItem(id); }
        public virtual Item GenerateItem() { return new NormalItem(id); }
        public virtual Item GenerateItemFromShop() { return GenerateItem(); }
    }

    public enum StatIncrease { VerySmall = 0, Small = 1, Moderate = 2, Large = 3, Huge = 4, None = 999 }
    public enum StatType { Health, Mana, ExtraForageableChance = 50 }
    public struct Stat { public StatType statType; public float value; }
    public struct PermanentFoodStat { public StatIncrease increase; public StatType stat; }

    public class FoodData : ItemData
    {
        public PermanentFoodStat foodStat = new PermanentFoodStat { increase = StatIncrease.None };
        public List<Stat> maxStats;
        public bool isPotion;
        public int health, mana;
    }

    public abstract class Item
    {
        public abstract int ID();
        public virtual bool EquivalentItem(object obj) { return obj is Item && ((Item)obj).ID() == ID(); }
        public abstract void GetToolTip(Tooltip tooltip, int amount, bool shop);
        public virtual int SellPrice(int amount) { return (int)(ItemInfoDatabase.Instance.allItemSellInfos[ID()].sellPrice * amount); }
        public virtual int TicketSellPrice(int amount) { return (int)(ItemInfoDatabase.Instance.allItemSellInfos[ID()].ticketSellPrice * amount); }
        public virtual int OrbSellPrice(int amount) { return (int)(ItemInfoDatabase.Instance.allItemSellInfos[ID()].orbSellPrice * amount); }
    }

    public class Tooltip : MonoBehaviour
    {
        public static Tooltip Instance;
        public string description = "";
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void SetText(string name, string description, int lineHeight = 55) { this.description = description; }
    }

    // A picture of an item: under the mouse it fills in the tooltip.
    public class ItemImage : MonoBehaviour
    {
        private static ItemImage _currentHoveredIcon;
        public Item Item { get; private set; }
        public int Amount { get; private set; }
        public bool ShopItem { get; set; }
        public UnityAction onPointerDown;
        public bool CanHover { get; set; } = true;
        public bool disabled;
        public void SetDisabled(bool disabled) { this.disabled = disabled; }
        public void Initialize(Item item, bool setupExtra = true) { Item = item; }
        public void SetAmount(string text, int amount) { Amount = amount; }
        public virtual void Select()
        {
            if (_currentHoveredIcon || Item == null) return;
            Item.GetToolTip(Tooltip.Instance, Amount == 0 ? 1 : Amount, ShopItem);
            _currentHoveredIcon = this;
        }
        public virtual void Deselect() { if (_currentHoveredIcon == this) _currentHoveredIcon = null; }
    }

    public static class Settings { public static float DaySpeedMultiplier { get; set; } = 1f; public static bool DisableSeasonalPests { get; set; } public static bool DisableSeasonalCropEffects { get; set; } }
    public static class Utilities
    {
        public static bool Chance(float chance) { return chance >= 1f; }
        public static Item DeepCloneItem(this Item item) { return new NormalItem(item.ID()); }
        public static List<T> CircleCast<T>(Vector2 position, float radius)
        {
            return Object.FindObjectsOfType<Decoration>().Where(d => Vector2.Distance(d.Center, position) <= radius).Select(d => (T)(object)d).ToList();
        }
    }

    public class SlotItemData
    {
        public Item item;
        public int id, amount;
        public int slotNumber;
        public Slot slot;
        public SlotItemData() { }
        public SlotItemData(Item item, int amount, int slotNumber, Slot slot)
        {
            this.item = item;
            this.amount = amount;
            this.slotNumber = slotNumber;
            this.slot = slot;
            id = item.ID();
        }
    }

    public class NormalItem : Item
    {
        readonly int id;
        public NormalItem(int id) { this.id = id; }
        public override int ID() { return id; }
        public override void GetToolTip(Tooltip tooltip, int amount, bool shop) { tooltip.SetText("name", "item " + id); }
    }

    public class FoodItem : NormalItem { public FoodItem(int id) : base(id) { } public virtual bool Leftovers { get; set; } }
    public class FishItem : NormalItem { public FishItem(int id) : base(id) { } }
    public class CropItem : NormalItem { public CropItem(int id) : base(id) { } }

    public class Slot : MonoBehaviour
    {
        public Inventory inventory;
        public bool onlyAcceptSingleItem, onlyAcceptSpecificItem;
        public SerializedItemData serializedItemToAccept;
        public int numberOfItemToAccept;
        public bool ValidateItem(int id) { return true; }
    }

    public class Entity : MonoBehaviour
    {
        protected virtual void Awake() { }
        public override void Arrive() { Awake(); }
    }

    public class Decoration : Entity
    {
        // What a saved display holds. Bytes not in here can't be read.
        public static Dictionary<byte[], object> saved = new Dictionary<byte[], object>();
        public int id { get; set; }
        public Vector3 center;
        public byte[] meta { get; set; }
        public Vector3Int Position { get; set; }
        public bool settled;
        public virtual void OnPlaced() { settled = true; }
        public virtual void SaveMeta() { }
        public virtual void SendNewMeta(byte[] newMeta) { }
        public Vector3 RealCenter { get { return center; } }
        public Vector3 Center { get { return center; } }
        public virtual Vector2Int Size { get { return new Vector2Int(6, 6); } }
        public bool axeable = true;
        public virtual bool Axeable { get { return axeable; } }
        public static bool DeserializeMeta<T>(byte[] meta, ref T data) where T : new()
        {
            object found = null;
            var known = meta != null && (saved.TryGetValue(meta, out found) || ZeroFormatter.ZeroFormatterSerializer.written.TryGetValue(meta, out found));
            data = known ? (T)found : new T();
            return known;
        }
    }

    public class TreeSaveData { public virtual int stage { get; set; } public virtual bool fallen { get; set; } }

    public class Tree : Decoration
    {
        public TreeSaveData data = new TreeSaveData();
        public bool Dying { get; set; }
        protected bool FullyGrown { get { return data.stage == 7; } }
        public int silk;
        // Falling takes a while, and what it drops comes after that.
        public System.Action falling;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Die(float duration, Vector3 position, bool hitFromLocalPlayer = true)
        {
            if (silk != 0) Pickup.Spawn(center.x + 1f, center.y, center.z, silk);
            falling = () => SpawnDrops(new Vector3(center.x - 3f, center.y, center.z), false);
        }
        public int wood = 2002, bonus;
        public System.Action late;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected void SpawnDrops(Vector3 fallPosition, bool stumpDrop)
        {
            Pickup.Spawn(fallPosition.x + 0.7f, fallPosition.y, 0f, wood);
            if (bonus != 0) late = () => Pickup.Spawn(fallPosition.x, (fallPosition.y - 0.5f) * 1.4142135f, 0f, bonus);
        }
    }

    public class Wood : Decoration
    {
        protected ItemData _itemData;
        public void Holds(ItemData drop) { _itemData = drop; }
        public void Die() { HandleWoodDrop(false); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected virtual void HandleWoodDrop(bool homeIn) { Pickup.Spawn(center.x, center.y, center.z, _itemData.id, 1, homeIn); }
    }
    public class QuestWood : Wood
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected override void HandleWoodDrop(bool homeIn) { Pickup.Spawn(center.x, center.y, center.z, _itemData.id); }
    }
    public class ForageTree : Wood
    {
        public ItemData fruitItem;
        public ForageTreeSaveData data;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected override void HandleWoodDrop(bool homeIn) { }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Shake(bool fromLocalPlayer) { if (fromLocalPlayer) Pickup.Spawn(center.x, center.y, center.z, fruitItem.id, 1, false, 0.4f, Pickup.BounceAnimation.Fall, 1.1f, 125f); }
    }

    public class Rock : Decoration
    {
        protected float _health = 4f, _requiredPower;
        private float _currentHealth = 4f;
        protected ItemData _itemData;
        public bool Dying { get; set; }
        public void Holds(ItemData drop) { _itemData = drop; }
        public void Needs(float power) { _requiredPower = power; }
        public void Has(float health) { _currentHealth = health; }
        public float Health { get { return _currentHealth; } }
        public virtual void Hit(float damage, float power, bool crit, bool hitFromLocalPlayer = true, bool homeIn = false, float rustyKeyDropMultiplier = 1f, bool brokeUsingPickaxe = true)
        {
            if (Dying || power < _requiredPower) return;
            _currentHealth -= damage;
            if (_currentHealth <= 0f) Die();
        }
        public void Die()
        {
            Dying = true;
            HandleRockDrop(false, 1f, true);
        }
        public int bonus;
        public System.Action late;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected virtual void HandleRockDrop(bool homeIn, float rustyKeyDropMultiplier, bool brokeUsingPickaxe)
        {
            var at = center;
            if (_itemData == null) return;
            Pickup.Spawn(at.x, at.y, at.z, _itemData.id, 1, homeIn);
            if (bonus != 0) late = () => Pickup.Spawn(at.x, at.y, at.z, bonus);
        }
    }
    public class QuestRock : Rock
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected override void HandleRockDrop(bool homeIn, float rustyKeyDropMultiplier, bool brokeUsingPickaxe) { Pickup.Spawn(center.x, center.y, center.z, _itemData.id); }
    }
    public class ProgressRock : Rock
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected override void HandleRockDrop(bool homeIn, float rustyKeyDropMultiplier, bool brokeUsingPickaxe) { Pickup.Spawn(center.x, center.y, center.z, _itemData.id); }
    }

    public class Scarecrow : Decoration { public int range; }

    public enum FertilizerType { None, Earth1, Fire1, Water1, Earth2, Fire2, Water2, Sand, Magic1, Magic2, Slime }
    public enum ScareCrowEffect { None, Royal = 18, Fire = 19, Water = 20 }
    public enum FarmType { Normal = 0, Withergate = 1, Nelvari = 2, Any = 99 }
    public enum FarmingTileInfo { Blank, Farmable, Hoed, Watered }
    public class CropInfo
    {
        public int[] cropStages;
        public bool alwaysWatered, neverWatered, isFlower, manaInfusable;
        public FarmType farmType;
        public List<Season> seasons = new List<Season>();
    }
    public class ForageTreeSaveData { public virtual bool spot1 { get; set; } public virtual bool spot2 { get; set; } public virtual bool spot3 { get; set; } }
    public static class GreenhouseUtilities
    {
        public static bool TryGetGreenhouseSeason(string sceneName, out Season season)
        {
            season = Season.Winter;
            return sceneName == "GreenHouse_Winter";
        }
    }

    public class SeedData : ItemData { }
    public class CropSaveData
    {
        public virtual int dayPlanted { get; set; }
        public virtual int stage { get; set; }
        public virtual FertilizerType fertilizerType { get; set; }
        public virtual IList<ScareCrowEffect> scareCrowEffects { get; set; } = new List<ScareCrowEffect>();
        public virtual bool manaInfused { get; set; }
        public virtual bool stolen { get; set; }
        public virtual bool dead { get; set; }
        public virtual bool frozen { get; set; }
        public virtual bool onFire { get; set; }
        public virtual bool entangled { get; set; }
    }

    public class DamageInfo { public HitType hitType; }
    public class DamageHit { public bool hit; public float damageTaken; }

    public class Crop : Decoration
    {
        public SeedData _seedItem = new SeedData();
        public CropSaveData data = new CropSaveData();
        public bool grown;
        // Like the game, breaks before the crop has its seed.
        public bool again;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public DamageHit ReceiveDamage(DamageInfo damageInfo)
        {
            if (!grown) return new DamageHit();
            if (!again) TileManager.Instance.Farm(new Vector2Int(Position.x / 6, Position.y / 6));
            return new DamageHit { hit = true };
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Interact(int interactType) { if (!again) TileManager.Instance.Farm(new Vector2Int(Position.x / 6, Position.y / 6)); }
        public bool CheckGrowth { get { return _seedItem.id >= 0 && grown; } }
    }

    public class TileManager : SingletonBehaviour<TileManager>
    {
        public static FarmType farmType;
        public HashSet<Vector2Int> dry = new HashSet<Vector2Int>();
        public bool IsWaterable(Vector2Int position) { return dry.Contains(position); }
        public Dictionary<Vector2Int, FarmingTileInfo> farmingData = new Dictionary<Vector2Int, FarmingTileInfo>();
        FarmingTileInfo At(Vector2Int position) { FarmingTileInfo info; return soil.TryGetValue(position, out info) ? info : FarmingTileInfo.Blank; }
        public Dictionary<Vector2Int, FarmingTileInfo> soil { get { return farmingData; } }
        public bool IsWatered(Vector2Int position) { return At(position) == FarmingTileInfo.Watered; }
        public bool IsHoedOrWatered(Vector2Int position) { return At(position) >= FarmingTileInfo.Hoed; }
        public void Farm(Vector2Int position) { soil[position] = FarmingTileInfo.Farmable; }
        public void Hoe(Vector2Int position, short scene, bool sendEvent = true) { soil[position] = FarmingTileInfo.Hoed; }
        public bool Water(Vector2Int position, short scene, out int cropID)
        {
            cropID = 0;
            Crop crop;
            if (GameManager.Instance.TryGetObjectSubTile(new Vector3Int(position.x * 6, position.y * 6, 0), out crop))
            {
                cropID = crop.id;
                crop.data.onFire = false;
            }
            var was = !dry.Remove(position);
            soil[position] = FarmingTileInfo.Watered;
            return !was;
        }
        public bool Water(Vector2Int position, short scene) { soil[position] = FarmingTileInfo.Watered; return true; }
    }

    public class Placeable : UseItem
    {
        public Decoration _decoration;
        public Decoration Decoration { get { return _decoration; } }
    }

    public enum BundleType { Snaccoon, DynusAltar, Slime, MuseumBundle }
    public class Progress : ScriptableObject { public string progressID; }
    public class InteractionInfo { public List<string> interactionText; public bool canInteract = true; }

    public class Chest : Decoration
    {
        public Inventory sellingInventory;
        public string label = "Chest";
        public int saves;
        protected ChestData data;
        public void Title(string name) { data = new ChestData { name = name }; }
        private GameObject ui = new GameObject("UI");
        public GameObject Window { get { return ui; } }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public virtual void Interact(int interactType) { }
        public virtual InteractionInfo InteractionPoint { get { return new InteractionInfo { interactionText = new List<string> { label } }; } }
        public bool breaksSaving;
        public void UpdateChestForMultiplayer()
        {
            if (breaksSaving) throw new System.InvalidOperationException("save");
            saves++;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void SetChestNameAndUpdate(string newName) { data.name = newName; }
    }

    public class PortalData
    {
        public virtual Dictionary<ulong, ChestData> chests { get; set; } = new Dictionary<ulong, ChestData>();
        public virtual bool inUse { get; set; }
    }

    public static class LobbySettings { public static ulong MySharedID { get { return 0; } } }

    public class OneTimeChest : Decoration
    {
        protected ItemData requiredKey;
        protected bool opening;
        public int opened, refused;
        public bool breaksOpening;
        public OneTimeChest Takes(int key) { requiredKey = key == 0 ? null : new ItemData { id = key }; return this; }
        protected bool CanOpen
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            get { return !requiredKey || Player.Instance.Inventory.HasEnough(requiredKey.id, 1); }
        }
        public string Sign { get { return CanOpen ? "Open" : "Locked"; } }
        public void Open()
        {
            if (breaksOpening) throw new System.InvalidOperationException("chest");
            opening = true;
            opened++;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Interact(int interactType)
        {
            if (!CanOpen) { refused++; return; }
            Open();
            if (requiredKey) Player.Instance.Inventory.RemoveItem(requiredKey.id, 1);
        }
    }

    public class FarmSellingCrate : Decoration
    {
        protected Inventory sellingInventory = new Inventory();
        protected PortalData data = new PortalData();
        public Inventory Holds { get { return sellingInventory; } }
        public PortalData Data { get { return data; } }
        public int saves;
        public override void SaveMeta() { saves++; }
    }

    public class Hopper : Chest { public override void Interact(int interactType) { base.Interact(interactType); } }

    public static class ChestManager
    {
        public static HashSet<Inventory> inventories = new HashSet<Inventory>();
        public static Dictionary<Inventory, Chest> associatedChests = new Dictionary<Inventory, Chest>();
    }

    public class ItemAmount { public virtual Item item { get; set; } public virtual int amount { get; set; } }
    public class ItemCraftInfo { public virtual float craftTime { get; set; } public virtual Item item { get; set; } public virtual int amount { get; set; } public virtual IList<ItemAmount> input { get; set; } }
    public class RecipeList : ScriptableObject { public List<Recipe> craftingRecipes = new List<Recipe>(); }
    public class CraftingTableData { public virtual float timeStart { get; set; } public virtual IList<ItemCraftInfo> items { get; set; } = new List<ItemCraftInfo>(); public virtual IList<ItemAmount> completeItems { get; set; } = new List<ItemAmount>(); }
    public class Prefabs : SingletonBehaviour<Prefabs> { public ItemIcon ItemIcon = new ItemIcon(); public AudioClip questCompleteSound; }
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance;
        public void PlayAudio(AudioClip clip, float volume = 0.25f, float delay = 0f, float pitchMin = 1f, float pitchMax = 1f, bool immediately = false) { }
    }

    public class Pickup : MonoBehaviour
    {
        public enum BounceAnimation { Normal, Fish, Fall }
        public static List<string> ground = new List<string>();
        private Rigidbody2D rb = new Rigidbody2D();
        private Player player;
        public float waited;
        public Rigidbody2D Body { get { return rb; } }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void GoToPlayer(float delay = 0f) { waited = delay; }
        public System.Collections.IEnumerator Fly(Player to) { player = to; return goToPlayer(); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private System.Collections.IEnumerator goToPlayer()
        {
            for (var count = 1; count < 4; count++)
            {
                rb.velocity = new Vector2(2 + count, 0f);
                yield return null;
            }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void Spawn(float x, float y, float z, Item item, int amount = 1, bool homeIn = false, float homeInDelay = 0.4f, BounceAnimation bounceAnimation = BounceAnimation.Normal, float pickupTime = 0.3f, float spawnForce = 250f, bool localOnly = false)
        {
            ground.Add(item.ID() + "x" + amount);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void Spawn(Vector3 position, int id, int amount = 1, bool homeIn = false, float homeInDelay = 0.4f, BounceAnimation bounceAnimation = BounceAnimation.Normal, float pickupTime = 0.3f, float spawnForce = 250f, bool localOnly = false)
        {
            Spawn(position.x, position.y, position.z, id, amount, homeIn, homeInDelay, bounceAnimation, pickupTime, spawnForce, localOnly);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void Spawn(float x, float y, float z, int id, int amount = 1, bool homeIn = false, float homeInDelay = 0.4f, BounceAnimation bounceAnimation = BounceAnimation.Normal, float pickupTime = 0.3f, float spawnForce = 250f, bool localOnly = false)
        {
            ground.Add(id + "x" + amount + "@" + x + "," + y);
        }
    }

    public class CraftingUI : MonoBehaviour
    {
        public TextMeshProUGUI titleText = new TextMeshProUGUI();
        public SunHavenInputField sortByInput = new SunHavenInputField();
        public Slider screenProgressSlider = new Slider();
        public UnityEngine.UI.Button cancelButton = new UnityEngine.UI.Button();
        public List<ItemImage> craftingQueueImages = new List<ItemImage> { new ItemImage(), new ItemImage() };
        public Toggle sortUseNearbyChests = new Toggle { targetGraphic = new Image(), graphic = new Image() };
        public Transform craftingPane;
        // Beside this list, as in the game.
        public GameObject window;
        public float value;
        static Transform Part(string name, Transform parent, Component of = null)
        {
            var part = of == null ? new GameObject(name).transform : of.transform;
            part.gameObject.name = name;
            part.SetParent(parent, false);
            return part;
        }
        public CraftingUI()
        {
            window = new GameObject("UI");
            window.SetActive(false);
            var frame = Part("Offset", window.transform);
            Part("Background", frame);
            var note = Part("Filter", frame);
            Part("SearchInput", Part("Filter", note), sortByInput);
            Part("SortTitleTMP", note, new TextMeshProUGUI());
            Part("Tabs", frame);
            var panel = Part("ScrollPanel", frame);
            craftingPane = Part("Content", Part("Scroll View", panel, new ScrollRect()));
            Part("Title_Text", Part("Title", panel), titleText);
            Part("ExitButton (1)", frame, new UnityEngine.UI.Button());
            Part("ProgressStack", frame);
            screenProgressSlider.gameObject.name = "Bar";
            Vector2 at = new Vector2(0f, -35.5f);
            screenProgressSlider.transform.SetParent(new RectTransform(), false);
            ((RectTransform)screenProgressSlider.transform).anchoredPosition = at;
            sortUseNearbyChests.transform.SetParent(new RectTransform(), false);
            new TextMeshProUGUI().transform.SetParent(sortUseNearbyChests.transform, false);
        }
    }

    // Collects like the game: everything finished at once, an item every eighth of a second, each with its gold and skill bonuses.
    public class CraftingTable : Decoration
    {
        private string interactText = "Craft", interactTextKey;
        public void Title(string title) { interactText = interactTextKey = title; }
        public int refreshes, crafted;
        public void NeedsRefresh() { refreshes++; }
        private bool useNearbyChests = true;
        public void Nearby(bool on) { useNearbyChests = on; }
        public List<Inventory> allInventories
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            get
            {
                var list = new List<Inventory> { Player.Instance.Inventory };
                if (useNearbyChests) list.AddRange(ChestManager.inventories);
                return list;
            }
        }
        private CraftingUI craftingUI = new CraftingUI();
        private GameObject ui;
        private CraftingPanel _craftingPanelPrefab = new CraftingPanel();
        public CraftingTable() { ui = craftingUI.window; }
        public void Interact(int interactType) { UIHandler.Instance.OpenUI(ui, transform); OpenUI(); }
        public CraftingUI Ui { get { return craftingUI; } }
        public int fills;
        private List<Recipe> _craftingRecipes = new List<Recipe>();
        private List<Recipe> _saveCraftingRecipes;
        private Dictionary<Recipe, CraftingPanel> craftingPanels = new Dictionary<Recipe, CraftingPanel>();
        public Dictionary<Recipe, CraftingPanel> Rows { get { return craftingPanels; } }
        public List<Recipe> Known { get { return _craftingRecipes; } }
        public void Knows(List<Recipe> recipes) { _craftingRecipes = _saveCraftingRecipes = recipes; }
        public void Sort(List<Recipe> sorted) { _craftingRecipes = sorted; Initialize(false); }
        // A frame per recipe in the game, all at once here.
        public void Initialize(bool selectNavElement = true)
        {
            fills++;
            craftingPanels.Clear();
            for (var routine = InitializeCraftingPanelsRoutine(selectNavElement); routine.MoveNext();) { }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private System.Collections.IEnumerator InitializeCraftingPanelsRoutine(bool selectNavElement)
        {
            for (var i = 0; i < _craftingRecipes.Count; i++)
            {
                var recipe = _craftingRecipes[i];
                if (craftingUI.sortByInput.text != "" && recipe.name.IndexOf(craftingUI.sortByInput.text, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var panel = new CraftingPanel();
                panel.Initialize(this, recipe);
                yield return null;
                craftingPanels.Add(recipe, panel);
            }
        }
        public void Open() { OpenUI(); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        protected void OpenUI() { SetCraftingQueueImages(); Initialize(); }
        // One picture for equal crafts in a row, as in the game.
        private void SetCraftingQueueImages()
        {
            var n = 0;
            foreach (var image in craftingUI.craftingQueueImages) { image.Initialize(new NormalItem(0)); image.SetAmount("", 0); }
            foreach (var craft in craftingData.items)
            {
                if (n >= craftingUI.craftingQueueImages.Count) continue;
                var before = craftingUI.craftingQueueImages[System.Math.Max(0, n - 1)];
                if (before.Item.EquivalentItem(craft.item)) { before.SetAmount("", before.Amount + craft.amount); continue; }
                craftingUI.craftingQueueImages[n].Initialize(craft.item);
                craftingUI.craftingQueueImages[n++].SetAmount("", craft.amount);
            }
        }
        public bool CanCraft(Recipe recipe, int amount)
        {
            return recipe.Input.TrueForAll(i =>
            {
                var held = 0;
                foreach (var inventory in allInventories) held += inventory.GetAmount(i.id);
                return held >= recipe.ModifiedAmount(i.amount, i.id, 0, false) * amount;
            });
        }
        private float CraftSpeedMultiplier { get { return 1f; } }
        public bool breaksCrafting;
        private RecipeList recipeList;
        protected bool requireRelationship;
        private float queueTime;
        public void Asks(bool friend) { requireRelationship = friend; }
        public void FromList(RecipeList from) { recipeList = from; }
        public int clocks, sent;
        // Starts a clock per craft: not something a copy that was never started can do.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void SetupCraftingQueue()
        {
            if (transform.parent != null) throw new System.InvalidOperationException("clock on a copy");
            clocks++;
            queueTime = 0f;
            foreach (var craft in craftingData.items) queueTime += craft.craftTime;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public override void SendNewMeta(byte[] newMeta)
        {
            if (transform.parent != null) throw new System.InvalidOperationException("sent from a copy");
            sent++;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Craft(Recipe recipe, int amount = 1)
        {
            if (!CanCraft(recipe, amount)) return;
            if (breaksCrafting) throw new System.InvalidOperationException("craft");
            if (craftingData.items.Count == 0) queueTime = 0f;
            var now = DayCycle.Instance == null ? new System.DateTime(1, 1, 1) : DayCycle.Instance.Time;
            if (queueTime <= 0f) craftingData.timeStart = now.Minute + now.Hour * 60 + now.Day * 24 * 60 + now.Second / 60f + now.Year * 28 * 24 * 60;
            for (var n = 0; n < amount; n++)
            {
                var paid = new List<ItemAmount>();
                foreach (var i in recipe.Input)
                {
                    var left = i.amount;
                    foreach (var inventory in allInventories)
                    {
                        foreach (var removed in inventory.RemoveItem(i.id, left)) { left -= removed.amount; paid.Add(removed); }
                        if (left <= 0) break;
                    }
                }
                if (recipe.output2 != null) craftingData.items.Add(new ItemCraftInfo { item = new NormalItem(recipe.output2.id), amount = recipe.output2.amount, craftTime = recipe.GetHoursToCraft(CraftSpeedMultiplier) * Settings.DaySpeedMultiplier, input = paid });
            }
            crafted++;
            SetupCraftingQueue();
            SaveMeta();
            SendNewMeta(meta);
        }
        protected CraftingTableData craftingData = new CraftingTableData();
        protected bool opening;
        public bool Opening { get { return opening; } }
        public List<string> bubbles = new List<string>();
        public int gold, savedItems, collects, bonus;
        // The item whose collecting throws, before or after it dropped.
        public int breaksBefore, breaksAfter;
        public CraftingTableData Data { get { return craftingData; } }
        public void Finish(int item, int amount)
        {
            craftingData.completeItems.Add(new ItemAmount { item = new NormalItem(item), amount = amount });
            SetNotificationBubble(new NormalItem(item), amount);
        }
        public void Later(int item) { Drop(new NormalItem(item), 1); }
        public override void SaveMeta()
        {
            savedItems = craftingData.completeItems.Count;
            meta = ZeroFormatter.ZeroFormatterSerializer.Serialize(craftingData);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void SetNotificationBubble(Item item, int amount) { bubbles.Add(item.ID() + "x" + amount); }
        private void Drop(Item item, int amount) { Pickup.Spawn(transform.position.x + 0.5f, transform.position.y, transform.position.z, item, amount); }
        protected System.Collections.IEnumerator OpenRoutine()
        {
            opening = true;
            collects++;
            bubbles.Clear();
            var completeItems = new List<ItemAmount>(craftingData.completeItems);
            craftingData.completeItems.Clear();
            SaveMeta();
            foreach (var done in completeItems)
            {
                if (done.item.ID() == breaksBefore) throw new System.InvalidOperationException("before");
                Drop(done.item, done.amount);
                if (done.item.ID() == breaksAfter) throw new System.InvalidOperationException("after");
                gold += 5;
                if (bonus > 0) Drop(done.item, bonus);
                yield return null;
            }
            opening = false;
        }
    }

    // Bee boxes and the like: collected goods land at the player's feet, and some start over by themselves.
    public class CraftingMachine : Decoration
    {
        protected CraftingTableData craftingData = new CraftingTableData();
        protected bool opening;
        public bool Opening { get { return opening; } }
        public CraftingTableData Data { get { return craftingData; } }
        public int bubbles, saves, exp, started, collects, breaks;
        public void Finish(int item, int amount)
        {
            craftingData.completeItems.Add(new ItemAmount { item = new NormalItem(item), amount = amount });
            SetNotificationBubble(new NormalItem(item), amount);
        }
        public override void SaveMeta() { saves++; }
        public virtual void CheckCraftTime() { }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void SetNotificationBubble(Item item, int amount) { bubbles++; }
        protected System.Collections.IEnumerator OpenRoutine()
        {
            opening = true;
            collects++;
            exp += 15;
            var completeItems = new List<ItemAmount>(craftingData.completeItems);
            craftingData.completeItems.Clear();
            SaveMeta();
            foreach (var done in completeItems)
            {
                if (done.item.ID() == breaks) throw new System.InvalidOperationException("machine");
                Pickup.Spawn(Player.Instance.GraphicsPosition.x, Player.Instance.GraphicsPosition.y, Player.Instance.Graphics.position.z, done.item, done.amount);
                yield return null;
            }
            opening = false;
            started++;
        }
    }

    public class FishingNet : Decoration
    {
        protected CraftingTableData craftingData = new CraftingTableData();
        protected bool opening;
        public CraftingTableData Data { get { return craftingData; } }
        public int casts;
        public void Finish(int item, int amount)
        {
            craftingData.completeItems.Add(new ItemAmount { item = new NormalItem(item), amount = amount });
            SetNotificationBubble(new NormalItem(item), amount);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void SetNotificationBubble(Item item, int amount) { }
        protected System.Collections.IEnumerator OpenRoutine()
        {
            opening = true;
            var completeItems = new List<ItemAmount>(craftingData.completeItems);
            craftingData.completeItems.Clear();
            foreach (var done in completeItems)
            {
                Pickup.Spawn(Player.Instance.GraphicsPosition.x, Player.Instance.GraphicsPosition.y, Player.Instance.Graphics.position.z, done.item, done.amount);
                yield return null;
            }
            opening = false;
            casts++;
        }
    }

    public class HungryMonster : Chest
    {
        public Progress progressTokenWhenFull;
        public BundleType bundleType;
        public bool hasSetSeason;
        public Season setSeason;
        public int opened;
        public override void Interact(int interactType)
        {
            DialogueController.Instance.PushDialogue(new DialogueNode { dialogueText = new List<string> { "This big fella looks like it wants something." } }, () => opened++);
        }
        public int closed;
        public void EndInteract(int interactType) { closed++; }
    }

    public delegate string StringFunction();

    public class Response
    {
        public StringFunction responseText;
        public UnityAction action;
        public bool enabled = true;
    }

    public class DialogueNode
    {
        public List<string> dialogueText;
        public Dictionary<int, Response> responses;
    }

    // Shows one dialogue at a time; Pick answers it as the player does.
    public class DialogueController : MonoBehaviour
    {
        public static DialogueController Instance;
        public DialogueNode shown;
        public NPCAI bust;
        public bool DialogueOnGoing { get { return shown != null; } }
        public void SetDialogueBustVisuals(NPCAI npc) { bust = npc; }
        UnityAction after;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void PushDialogue(DialogueNode dialogue, UnityAction onComplete = null, bool animateOnComplete = true, bool ignoreDialogueOnGoing = false)
        {
            shown = dialogue;
            after = onComplete;
        }
        public string Options
        {
            get { return shown.responses == null ? "" : string.Join("|", new List<int>(new SortedDictionary<int, Response>(shown.responses).Keys).ConvertAll(k => shown.responses[k].responseText()).ToArray()); }
        }
        public void Pick(int option)
        {
            var action = shown.responses == null ? null : shown.responses[option].action;
            if (action != null) action();
            shown = null;
            if (after != null) after();
        }
    }

    public class Griffon : MonoBehaviour
    {
        const int Berry = 16500;
        public int flights;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Interact(int interactType)
        {
            DialogueController.Instance.PushDialogue(new DialogueNode
            {
                dialogueText = new List<string> { "a friendly gaze" },
                responses = new Dictionary<int, Response>
                {
                    { 1, new Response { responseText = () => "Fly", action = Fly, enabled = Player.Instance.Inventory.GetAmount(Berry) >= 1 } },
                    { 3, new Response { responseText = () => "Never mind" } },
                },
            });
        }
        void Fly()
        {
            Player.Instance.Inventory.RemoveItem(Berry, 1);
            flights++;
        }
    }

    public class ItemInfo { public ItemData item; public int amount = 1; }

    public class RepairSign : Entity
    {
        private Progress progressToken;
        private int price;
        private List<ItemInfo> requiredItems = new List<ItemInfo>();
        private string text, textKey;
        public bool building;
        private bool canUse = true;
        public void Usable(bool on) { canUse = on; }
        public int ended;
        public void Set(string progress, int gold, string says, params ItemInfo[] items)
        {
            progressToken = progress == null ? null : new Progress { progressID = progress };
            price = gold;
            text = textKey = says;
            requiredItems.AddRange(items);
        }
        public void Interact(int interactType)
        {
            var node = new DialogueNode { dialogueText = new List<string> { text } };
            var canRepair = CanRepair();
            if (!building) node.responses = new Dictionary<int, Response>
            {
                { 1, new Response { responseText = () => "Repair for " + price, action = UnlockBuilding, enabled = canRepair } },
                { 2, new Response { responseText = () => "Not right now.", action = () => EndInteract(0) } },
            };
            DialogueController.Instance.PushDialogue(node);
        }
        public void EndInteract(int interactType) { ended++; }
        public int repaired;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void UnlockBuilding()
        {
            if (CanRepair())
            {
                repaired++;
                foreach (var i in requiredItems) Player.Instance.Inventory.RemoveItem(i.item.id, i.amount);
            }
            EndInteract(0);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private bool CanRepair() { return requiredItems.TrueForAll(i => Player.Instance.Inventory.GetAmount(i.item.id) >= i.amount); }
    }

    public class ShopItemInfo2
    {
        public int id, price, orbs, tickets, amount = 1;
        public bool isLimited, hasRelationshipRequirement;
        public List<Progress> characterProgressIDs = new List<Progress>(), worldProgressIDs = new List<Progress>();
        public QuestAsset requiredQuest;
        public ItemData itemToUseAsCurrency;
    }
    public class MerchantTable : ScriptableObject { public List<ShopItemInfo2> startingItems2 = new List<ShopItemInfo2>(); }
    public class SaleManager : SingletonBehaviour<SaleManager> { public List<MerchantTable> merchantTables = new List<MerchantTable>(); }
    public class ShopLoot2 { }

    public class Shop : MonoBehaviour
    {
        public int sold;
        public void Buy(ShopItemInfo2 item, int amount) { BuyItem(item, amount); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void BuyItem(ShopItemInfo2 itemInfo, int amount = 1)
        {
            if (!Player.Instance.Inventory.HasEnough(itemInfo.itemToUseAsCurrency.id, itemInfo.price * amount)) return;
            Player.Instance.Inventory.RemoveItem(itemInfo.itemToUseAsCurrency.id, itemInfo.price * amount);
            sold += amount;
        }
        private void BuyItem(ShopLoot2 itemInfo) { }
    }

    public class BuyableItem : MonoBehaviour
    {
        public ItemData itemToUseAsCurrency;
        public ItemImage itemImage = new ItemImage();
        public TextMeshProUGUI qtyTMP = new TextMeshProUGUI { text = "" };
        public int coinsPrice, ticketsPrice, orbsPrice, Qty = 9999;
        public int shown;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void LateUpdate() { if (itemToUseAsCurrency) shown = Player.Instance.Inventory.GetAmount(itemToUseAsCurrency.id); }
    }

    public class CustomCurrencyMoneyUI : MonoBehaviour { [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] private void LateUpdate() { } }
    public class CommunityTokenMoneyUI : MonoBehaviour
    {
        public int shown;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void LateUpdate() { shown = Player.Instance.Inventory.GetAmount(18013); }
    }
    public class CarnivalShopMoneyUI : MonoBehaviour { [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] private void LateUpdate() { } }

    public class SerializedItemDataNamedAmount : SerializedItemData { public int amount = 1; public string name; }

    public class Recipe : ScriptableObject
    {
        public List<SerializedItemDataNamedAmount> input2 = new List<SerializedItemDataNamedAmount>();
        public SerializedItemDataNamedAmount output2;
        public bool isFood;
        public RecipeType recipeType;
        public virtual List<SerializedItemDataNamedAmount> Input { get { return input2; } }
        public int cheaper;
        public float hoursToCraft = 1f;
        public float GetHoursToCraft(float speedMultiplier) { return hoursToCraft * 60f / speedMultiplier; }
        public virtual int ModifiedAmount(int amount, int input, int output, bool isFood) { return amount - cheaper; }
    }

    public enum RecipeType { Normal, Anvil, Furnace, AdvancedFurnitureCrafter }
    public class SkillTomeRecipe : Recipe { }

    public class CraftingPanel : MonoBehaviour
    {
        public ItemImage input1Image = new ItemImage(), input2Image = new ItemImage(), input3Image = new ItemImage(), outputImage = new ItemImage();
        public UnityEngine.UI.Button buyButton = new UnityEngine.UI.Button(), buy5Button = new UnityEngine.UI.Button(), buy20Button = new UnityEngine.UI.Button();
        public TextMeshProUGUI buyButtonTMP = new TextMeshProUGUI { font = new TMP_FontAsset() }, buy5ButtonTMP = new TextMeshProUGUI(), buy20ButtonTMP = new TextMeshProUGUI(), outputTMP = new TextMeshProUGUI(), craftTimeTMP = new TextMeshProUGUI();
        public CraftingPanel()
        {
            var body = new RectTransform();
            body.gameObject.name = "Panel";
            body.SetParent(transform, false);
            foreach (var button in new[] { buyButton, buy5Button, buy20Button }) button.transform.SetParent(body, false);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Initialize(CraftingTable craftingTable, Recipe recipe, float speedMultiplier = 1f, System.Action onFinishedInitializing = null) { }
    }

    public class InventoryItemData
    {
        public virtual Item Item { get; set; }
        public virtual int Amount { get; set; }
    }

    public class ChestData
    {
        public virtual int x { get; set; }
        public virtual int y { get; set; }
        public virtual bool inUse { get; set; }
        public virtual int color { get; set; }
        public virtual string name { get; set; } = "";
        public virtual Dictionary<short, InventoryItemData> items { get; set; } = new Dictionary<short, InventoryItemData>();
    }

    public struct DecorationKey { public ushort X; }

    public class DecorationPositionData
    {
        public virtual ushort x { get; set; }
        public virtual ushort y { get; set; }
        public virtual int id { get; set; }
        public virtual short sceneID { get; set; }
        public virtual byte[] meta { get; set; }
    }

    public enum GoldType { Gold, Tickets, Orbs, AllThree }
    public enum MoneySource { ShippingPortal, Exploration }

    public class CurrencySource
    {
        public virtual GoldType goldType { get; set; }
        public virtual int currencyAmount { get; set; }
        public virtual int item { get; set; }
        public virtual int itemInStack { get; set; }
        public virtual MoneySource source { get; set; }
    }

    public class EndOfDayScreen : MonoBehaviour
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void ResetCurrencySources() { GameSave.Instance.CurrentWorld.currencySources.Clear(); }
    }

    public class WorldData
    {
        public virtual IList<CurrencySource> currencySources { get; set; }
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
        public void Initialize(Item item, int amount, Slot slot, int slotIndex) { this.item = item; this.amount = amount; }
        public void Initialize(SlotItemData slotItemData) { Initialize(slotItemData.item, slotItemData.amount, slotItemData.slot, 0); }
        public int amount;
        public void UpdateAmount(int amount) { this.amount = amount; }
        public Slot slot;
        public bool droppedItemThisFrame;
        public int pickedUp;
        public static Inventory ExternalInventory { get; set; }
        public static Inventory PrimaryInventory { get; set; }
        public void Click(UIMoveType type) { ClickIcon(type); }
        private void ClickIcon(UIMoveType uiMoveType) { pickedUp++; }
        public int moved;
        public void Quickmove() { MoveBetweenActionBar(); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void MoveBetweenActionBar() { moved++; }
        private static ItemIcon _currentHoveredIcon;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void SetupTooltip(bool overrideCurrentIcon = false)
        {
            item.GetToolTip(Tooltip.Instance, amount, false);
            _currentHoveredIcon = this;
        }
        public void Leave() { _currentHoveredIcon = null; }
    }

    public class MineGenerator2 : MonoBehaviour
    {
        public static MineGenerator2 Instance;
        public int tier;
        public string room = "";
        public bool canDropRustyKey = true;
        public string Tier { get { return tier + room; } }
        private float rustykeyAttempts;
        public int keys;
        // The game's rule without its dice: a key at the first chance.
        public void Mine()
        {
            if (!GameSave.Instance.GetProgressBoolCharacter("droppedRustyKey" + tier) && rustykeyAttempts >= 10f) SpawnRustyKey(default(Vector3));
            rustykeyAttempts++;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void SpawnRustyKey(Vector3 position)
        {
            keys++;
            GameSave.Instance.SetProgressBoolCharacter("droppedRustyKey" + tier, true);
        }
    }

    public class MineGate : MonoBehaviour
    {
        public int opened;
        public void Open() { opened++; }
    }

    // Unlocks like the game: the progress it sets opens the gate a second time.
    public class MineLock : Entity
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
        public int asked;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Interact(int interactType) { asked++; }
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

    public enum ItemType { Normal, Armor, Food, Fish, Crop, WateringCan, Animal, Pet, Tool }
    public enum ItemRarity { Common, Uncommon, Rare, Epic, Legendary }
    public class ItemSellInfo
    {
        public string name, keyName;
        public float sellPrice = 1f, orbSellPrice, ticketSellPrice;
        public int stackSize = 1;
        public bool isPotion, isForageable, isGem, isAnimalProduct, isFruit, isArtisanryItem;
        // True for what is no food as well.
        public bool isMeal = true;
        public DecorationType decorationType;
        public ItemType itemType;
        public ItemRarity rarity;
    }

    public class ItemInfoDatabase : SingletonBehaviour<ItemInfoDatabase>
    {
        public Dictionary<int, ItemSellInfo> allItemSellInfos = new Dictionary<int, ItemSellInfo>();
        public Dictionary<int, CropInfo> cropInfos = new Dictionary<int, CropInfo>();
        public Dictionary<int, ForageableInfo> forageableInfos = new Dictionary<int, ForageableInfo>();
    }

    public class LocalizeText
    {
        public static Dictionary<string, string> terms = new Dictionary<string, string>();
        public static string TranslateText(string key, string defaultText = "")
        {
            string known;
            if (!string.IsNullOrEmpty(key) && terms.TryGetValue(key, out known)) return known;
            return string.IsNullOrWhiteSpace(defaultText) ? key : defaultText;
        }
    }

    public class SceneSettings : ScriptableObject
    {
        public string sceneName, formalSceneName;
        public MapType mapType;
        public bool playerMap;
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
        public static short ActiveSceneIndex { get; set; }
        public List<string> went = new List<string>();
        public void ChangeScene(Vector2 location, string sceneToLoad, UnityAction onComplete = null, UnityAction onFade = null, UnityAction onLoad = null, SceneFadeType fadeType = SceneFadeType.Circle, float fadeMultiplier = 1f)
        {
            if (GameManager.SceneTransitioning) return;
            went.Add(sceneToLoad + " " + location.x + " " + location.y);
            ActiveSceneName = sceneToLoad;
            Player.Instance.transform.position = new Vector3(location.x, location.y, 0f);
        }
    }

    public enum SceneFadeType { None, Fade, Circle }

    public enum Season { Spring, Summer, Fall, Winter }

    public class DayCycle : SingletonBehaviour<DayCycle>
    {
        public static int Day { get; set; }
        public static int Weekday { get { return (Day - 1) % 7; } }
        public static int MonthDay { get { return (Day - 1) % 28 + 1; } }
        public Season Season { get; set; }
        public System.DateTime Time { get; set; } = new System.DateTime(1, 2, 1, 6, 0, 0);
        public bool IncrementTime { get; set; } = true;
    }

    public class Cutscene : MonoBehaviour
    {
        public static bool Active { get; set; }
        public static bool DelayedStart { get; set; }
        public static bool WithinMultipartCutscene { get; set; }
    }

    public class WiltMinesCutscene : Cutscene
    {
        private bool[] hasKeyType = new bool[3];
        public string Ask(int item, int keyType) { return CheckHasKey(1, "A key", item, keyType); }
        // Whether he lets the player in.
        public bool Give(int keyType)
        {
            if (!hasKeyType[keyType]) return false;
            DetermineMineSize(keyType);
            return true;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private string CheckHasKey(int cost, string optionText, int item, int keyType)
        {
            hasKeyType[keyType] = Player.Instance.Inventory.HasEnough(item, cost);
            if (!hasKeyType[keyType]) optionText = "<color=\"red\">" + optionText;
            return optionText;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private string DetermineMineSize(int keyType)
        {
            Player.Instance.Inventory.RemoveItem(1253 + keyType, 1);
            return "Small";
        }
    }

    public class GeraldMinesCutscene : Cutscene
    {
        private bool[] hasKeyType = new bool[3];
        public string Ask(int item, int keyType) { return CheckHasKey(1, "A ticket", item, keyType); }
        public void Give(int keyType) { DetermineMineSize(keyType); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private string CheckHasKey(int cost, string optionText, int item, int keyType)
        {
            hasKeyType[keyType] = Player.Instance.Inventory.HasEnough(item, cost);
            if (!hasKeyType[keyType]) optionText = "<color=\"red\">" + optionText;
            return optionText;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private string DetermineMineSize(int keyType)
        {
            Player.Instance.Inventory.RemoveItem(18019 - keyType, 1);
            return "Small";
        }
    }

    public class EncylopediaData { }

    public class Profession
    {
        public int level { get; set; }
        public Dictionary<string, int> nodes = new Dictionary<string, int>();
        public bool GetNode(string node, bool checkMultiplayer = true) { return nodes.ContainsKey(node); }
        public int GetNodeAmount(string node, int maxNodePoints = 3, bool checkMultiplayer = true) { int n; return nodes.TryGetValue(node, out n) ? n : 0; }
    }

    public class CharacterData
    {
        public virtual string characterName { get; set; }
        public Dictionary<ProfessionType, Profession> Professions { get; } = new Dictionary<ProfessionType, Profession>();
        public Dictionary<string, Dictionary<string, byte[]>> QuestData { get; } = new Dictionary<string, Dictionary<string, byte[]>>();
        public Dictionary<int, int> FoodStats { get; set; } = new Dictionary<int, int>();
        public Dictionary<short, EncylopediaData> Encylopdeia { get; } = new Dictionary<short, EncylopediaData>();
        public Dictionary<string, MailData> Mail { get; } = new Dictionary<string, MailData>();
        public Dictionary<string, float> Relationships { get; } = new Dictionary<string, float>();
    }

    public class GameSaveData
    {
        public virtual CharacterData characterData { get; set; } = new CharacterData();
        public virtual string fileName { get; set; }
    }

    public class GameSave : SingletonBehaviour<GameSave>
    {
        public static int Coins { get; set; }
        public static int Orbs { get; set; }
        public static int Tickets { get; set; }
        public static Profession Exploration { get; set; } = new Profession();
        public static Profession Farming { get; set; } = new Profession();
        public static Profession Mining { get; set; } = new Profession();
        public WorldData CurrentWorld { get; set; }
        public GameSaveData CurrentSave { get; set; }
        public Dictionary<Vector2Int, FarmingTileInfo> soil = new Dictionary<Vector2Int, FarmingTileInfo>();
        public FarmingTileInfo GetFarmingInfo(Vector2Int position, short sceneIndex) { FarmingTileInfo info; return soil.TryGetValue(position, out info) ? info : FarmingTileInfo.Blank; }
        public HashSet<string> progress = new HashSet<string>();
        public Dictionary<string, float> floats = new Dictionary<string, float>();
        public float GetProgressFloatCharacter(string progressID) { float n; return floats.TryGetValue(progressID, out n) ? n : 0f; }
        public bool GetProgressBoolCharacter(string progressID) { return progress.Contains(progressID); }
        public System.Action<KeyValuePair<string, bool>> onCharacter;
        public void SetProgressBoolCharacter(string progressID, bool value)
        {
            if (onCharacter != null) onCharacter(new KeyValuePair<string, bool>(progressID, value));
            if (value) progress.Add(progressID);
            else progress.Remove(progressID);
        }
        public Dictionary<string, string> texts = new Dictionary<string, string>();
        public string GetProgressStringCharacter(string progressID) { string t; return texts.TryGetValue(progressID, out t) ? t : null; }
        public HashSet<string> world = new HashSet<string>();
        public System.Action<string> onWorld;
        public bool GetProgressBoolWorld(string progressID) { return world.Contains(progressID); }
        public Dictionary<string, int> counts = new Dictionary<string, int>();
        public Dictionary<string, int> characterCounts = new Dictionary<string, int>();
        public int GetProgressIntCharacter(string progressID) { int n; return characterCounts.TryGetValue(progressID, out n) ? n : 0; }
        public int GetProgressIntWorld(string progressID) { int n; return counts.TryGetValue(progressID, out n) ? n : 0; }
        public void SetProgressIntWorld(string progressID, int value, bool fromLocal = true) { counts[progressID] = value; }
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
        public Dictionary<string, byte[]> progress = new Dictionary<string, byte[]>();
        public bool CheckForCompletion(QuestPanel questPanel)
        {
            return done && questAsset.itemRequirements.TrueForAll(r => r.CheckForCompletion(this, null))
                && questAsset.questProgressRequirements.TrueForAll(r => r.CheckForCompletion(this, null));
        }
        public void CompleteQuest(Player player, UnityAction onAccept)
        {
            QuestRewards.Instance.SetRewards(questAsset.choiceRewards2, questAsset.guaranteeRewards2, onAccept);
            QuestRewards.Instance.EnableRewardsPopup();
        }
        public float GetProgress(string progressCheck) { byte[] v; return progress.TryGetValue(progressCheck, out v) ? System.BitConverter.ToSingle(v, 0) : 0f; }
        // Like the game, breaks on a quest the save doesn't hold.
        public void SetProgress(string progressCheck, float value)
        {
            progress[progressCheck] = System.BitConverter.GetBytes(value);
            GameSave.Instance.CurrentSave.characterData.QuestData[questAsset.name][progressCheck] = System.BitConverter.GetBytes(value);
        }
    }

    public class QuestPanel : MonoBehaviour
    {
        public TextMeshProUGUI questNameTMP = new TextMeshProUGUI { font = new TMP_FontAsset() };
        public TextMeshProUGUI questProgress = new TextMeshProUGUI { text = "" };
    }

    public class QuestTrackingDescription : MonoBehaviour
    {
        public TextMeshProUGUI questName = new TextMeshProUGUI();
        public TextMeshProUGUI questDescription = new TextMeshProUGUI();
        public Image questImage = new Image();
        public QuestTrackingDescription()
        {
            questName.transform.SetParent(new RectTransform(), false);
            questDescription.transform.SetParent(new RectTransform(), false);
        }
    }

    public class HelpObjective : MonoBehaviour { }
    public class HelpNotification : SingletonBehaviour<HelpNotification>
    {
        private Dictionary<int, HelpObjective> callers = new Dictionary<int, HelpObjective>();
        public void SendNotification(string text, int notificationID) { callers[notificationID] = new HelpObjective(); }
        public void DisableNotification(int notificationID) { callers.Remove(notificationID); }
    }

    public class QuestTracker : SingletonBehaviour<QuestTracker> { }

    public class QuestNavigation : MonoBehaviour
    {
        public TextMeshProUGUI questName = new TextMeshProUGUI(), questCompletionCount = new TextMeshProUGUI();
    }

    public class QuestManager : SingletonBehaviour<QuestManager>
    {
        private Dictionary<string, QuestAsset> questDictionary = new Dictionary<string, QuestAsset>();
        public void Add(QuestAsset quest) { questDictionary[quest.name] = quest; }
        public QuestAsset GetQuest(string name) { QuestAsset q; return questDictionary.TryGetValue(name, out q) ? q : null; }
    }

    public enum BulletinBoardType { SunHaven, Barracks, Withergate, Nelvari, Brinestone, GreatCity }
    public class BulletinBoard : MonoBehaviour
    {
        private BulletinBoardType bulletinBoardType;
        public int shown;
        public BulletinBoard Of(BulletinBoardType type) { bulletinBoardType = type; return this; }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Initialize() { shown++; }
    }
    public class TaskPopup : MonoBehaviour
    {
        private QuestAsset quest;
        public TaskPopup Of(QuestAsset asked) { quest = asked; return this; }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void AcceptQuest() { Player.Instance.QuestList.StartQuest(quest); }
    }
    public class BulletinBoardManager : SingletonBehaviour<BulletinBoardManager>
    {
        public QuestAsset GetTask(int taskNum, BulletinBoardType boardType) { return QuestManager.Instance.GetQuest(GameSave.Instance.GetProgressStringCharacter(boardType + "Task" + taskNum)); }
        public QuestAsset GetBarracksTask() { return QuestManager.Instance.GetQuest(GameSave.Instance.GetProgressStringCharacter("barrackstask")); }
    }
    public enum ProfessionType { Combat, Farming, Fishing, Mining, Exploration }
    public class Skills : MonoBehaviour
    {
        public static Dictionary<ProfessionType, int> skillPointsUsed = new Dictionary<ProfessionType, int>();
        public static HashSet<ProfessionType> free = new HashSet<ProfessionType>();
        public static Dictionary<ProfessionType, int> levels = new Dictionary<ProfessionType, int>();
        public static bool AvailableSkillPoint(ProfessionType profession)
        {
            int level;
            return skillPointsUsed[profession] >= 0 && (free.Contains(profession) || levels.TryGetValue(profession, out level) && level > skillPointsUsed[profession]);
        }
        public static int NumberOfSkillPointsSpent(ProfessionType profession) { return skillPointsUsed[profession]; }
        public Dictionary<ProfessionType, SkillNode[]> _professionNodeDictionary = new Dictionary<ProfessionType, SkillNode[]>();
        private bool updatedOnce;
        public bool open;
        public void LevelUp(ProfessionType profession)
        {
            levels[profession]++;
            updatedOnce = false;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void LateUpdate()
        {
            if (updatedOnce && !open) return;
            foreach (var tree in _professionNodeDictionary) skillPointsUsed[tree.Key] = tree.Value.Where(n => n).Sum(n => n.NodeAmount);
            updatedOnce = true;
        }
    }

    public class SkillNode : MonoBehaviour
    {
        readonly string title, text, id;
        public SkillNode() { }
        public SkillNode(string id, string title, ProfessionType profession, int tier, int points, string text = "")
        {
            this.id = id;
            this.title = title;
            this.tier = tier;
            this.profession = profession;
            this.text = text;
            nodePoints = points;
            new TextMeshProUGUI { font = new TMP_FontAsset() }.transform.SetParent(transform, false);
        }
        public string nodeTitle { get { return title; } }
        public string nodeName { get { return id; } }
        public int tier { get; private set; }
        public int nodePoints { get; private set; }
        public ProfessionType profession { get; private set; }
        public int NodeAmount { get; private set; }
        public int tooltips;
        private bool Available { [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] get { return tier == 1 || Skills.NumberOfSkillPointsSpent(profession) >= 5 * (tier - 1); } }
        private string SkillDescription { [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] get { return text; } }
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
        {
            OnSubmit(eventData);
            UpdateToolTip();
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void OnSubmit(UnityEngine.EventSystems.BaseEventData eventData)
        {
            if (Skills.AvailableSkillPoint(profession) && Available && NodeAmount < nodePoints) NodeAmount++;
            UpdateToolTip();
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void UpdateToolTip()
        {
            tooltips++;
            Tooltip.Instance.SetText(title, SkillDescription);
        }
    }
    public class MailData { }

    public class QuestBundle
    {
        public QuestNavigation questNavigation;
        public QuestTrackingDescription questTrackingDescription = new QuestTrackingDescription();
        public Quest quest;
        public QuestPanel questPanel;
        public bool complete;
    }

    public class QuestRewards : SingletonBehaviour<QuestRewards>
    {
        public bool AcceptingRewards;
        private List<SerializedItemDataAmount> questChoiceRewards, questGuaranteedRewards;
        private UnityAction onAcceptRewards;
        public bool open;
        public List<string> given = new List<string>();
        public void SetRewards(List<SerializedItemDataAmount> questChoiceRewards, List<SerializedItemDataAmount> questGuaranteedRewards, UnityAction onAccept)
        {
            this.questChoiceRewards = questChoiceRewards;
            this.questGuaranteedRewards = questGuaranteedRewards;
            onAcceptRewards = onAccept;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void EnableRewardsPopup() { open = questChoiceRewards != null; }
        public void AcceptRewards()
        {
            foreach (var reward in questGuaranteedRewards) given.Add(reward.id + "x" + reward.amount);
            if (onAcceptRewards != null) onAcceptRewards();
        }
    }

    public interface IExternalUIHandler { }
    public class UIHandler : MonoBehaviour
    {
        public static UIHandler Instance;
        public static bool InventoryOpen { get; set; }
        public bool IsUIHidden { get; set; }
        public GameObject _inventoryUI = new GameObject("Inventory");
        private RectTransform _actionBar = new GameObject("ActionBar", typeof(RectTransform)).GetComponent<RectTransform>();
        public RectTransform Bar { get { return _actionBar; } }
        public void CloseInventory() { InventoryOpen = false; }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void OpenInventory(int majorPanel = 0, bool playAudio = true, bool forStableMode = false) { InventoryOpen = true; }
        public GameObject external;
        Transform home;
        // Nothing opens over an open window, and one put away goes back where it came from.
        public void OpenUI(GameObject ui, Transform parent, bool playAudio = true, bool animate = true, IExternalUIHandler externalUIHandler = null)
        {
            if (external != null) return;
            external = ui;
            home = parent;
            ui.transform.SetParent(null, false);
            ui.SetActive(true);
        }
        public void CloseExternalUI() { CloseExternalUI(external); }
        public void CloseExternalUI(GameObject ui, bool playAudio = true)
        {
            if (external == null || ui != external) return;
            external.transform.SetParent(home, false);
            external.SetActive(false);
            external = null;
        }
    }

    public class QuestList : MonoBehaviour
    {
        public List<QuestBundle> quests = new List<QuestBundle>();
        public Dictionary<string, QuestBundle> questLog { get; set; } = new Dictionary<string, QuestBundle>();
        private Transform questTrackingPanel = new RectTransform();
        private float yPosition;
        public RectTransform Tracked { get { return (RectTransform)questTrackingPanel; } }

        public QuestBundle Add(string name, Quest quest)
        {
            quest.name = name;
            var b = new QuestBundle { quest = quest, questPanel = new QuestPanel() };
            questLog[name] = b;
            quests.Add(b);
            return b;
        }

        // From a save or not, the game puts it in the save.
        public void StartQuest(QuestAsset questAsset, Dictionary<string, byte[]> meta = null, bool fromSave = false)
        {
            var b = Add(questAsset.name, new Quest { questAsset = questAsset, progress = meta ?? new Dictionary<string, byte[]>() });
            b.questNavigation = new QuestNavigation();
            b.questTrackingDescription.gameObject.SetActive(b.quest.GetProgress("tracking") > 0f);
            GameSave.Instance.CurrentSave.characterData.QuestData[questAsset.name] = meta;
            started.Add(fromSave);
        }

        public List<bool> started = new List<bool>();
        public int abandoned;
        public void AbandonQuest(string quest)
        {
            questLog.Remove(quest);
            abandoned++;
        }
        public void ReloadQuestList() { quests = new List<QuestBundle>(questLog.Values); }
        public bool QuestComplete(string quest) { return questLog.ContainsKey(quest) ? questLog[quest].complete : GameSave.Instance.GetProgressBoolCharacter(quest); }
        public bool HasQuest(string quest) { return questLog.ContainsKey(quest); }
        public Quest GetQuest(string quest) { return questLog[quest].quest; }

        public void Refresh()
        {
            SetSiblingIndexesForQuestsPanel();
            UpdateQuestVisualsAndText();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void SetSiblingIndexesForQuestsPanel() { yPosition = 0f; }

        private void UpdateQuestVisualsAndText(bool updateNPCQuestIcons = true)
        {
            foreach (var b in quests)
            {
                // The game breaks on a quest it doesn't know.
                if (QuestManager.Instance && QuestManager.Instance.GetQuest(b.quest.name).npcToTurnInTo == null) return;
                b.complete = b.quest.CheckForCompletion(b.questPanel);
            }
            yPosition = 40f * quests.Count;
            ResizeQuestTrackingPanel();
        }

        private void ResizeQuestTrackingPanel() { Tracked.sizeDelta = new Vector2(Tracked.sizeDelta.x, yPosition); }
    }

    public class AI : Entity
    {
        public string Scene { get; set; }
        public bool Active { get; set; } = true;
        public Direction FacingDirection { get; set; }
    }

    public class NPCAI : AI
    {
        public bool watchingPlayer;
        protected Direction previousFacingDirection;
        public void Talks()
        {
            if (!watchingPlayer) previousFacingDirection = FacingDirection;
            watchingPlayer = true;
            FacingDirection = Direction.South;
        }
        public string LocalizedActualNPCName { get; set; }
        private string _npcName;
        private bool _romanceable = true;
        private NPCGiftTable giftTable;
        public bool gaveGiftForDay, rejects, dating, married;
        public bool IsDatingPlayer() { return dating; }
        public bool IsMarriedToPlayer() { return married; }
        public string OriginalName { get { return _npcName; } }
        public string offers;
        protected string currentQuest { [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] get { return offers; } }
        public bool Romanceable { get { return _romanceable; } }
        public void Setup(string name, NPCGiftTable table, bool romanceable = true) { _npcName = name; giftTable = table; _romanceable = romanceable; }
        private bool CheckRejectGift() { return rejects; }
        public string GiftResponse(ItemData item, out bool response)
        {
            response = true;
            return "Oh, a gift!";
        }
        public List<int> gifts = new List<int>();
        public bool breaksGift;
        public void Gift(Item item)
        {
            if (breaksGift) throw new System.InvalidOperationException("gift");
            gifts.Add(item.ID());
            gaveGiftForDay = true;
        }
        public InteractionInfo InteractionPoint { [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] get { return new InteractionInfo { interactionText = new List<string> { LocalizedActualNPCName } }; } }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public virtual void Interact(int interactType) { if (interactType == 0 && talks) Talks(); }
        public bool talks;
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

    public class AnimalPositionData
    {
        public virtual ushort id { get; set; }
        public virtual byte hunger { get; set; } = 2;
        public bool Hungry { get { return hunger < 2; } }
        public virtual bool droppedItem { get; set; }
        public virtual bool temporary { get; set; }
        public virtual bool hasPetted { get; set; }
        public virtual float relationship { get; set; }
    }

    public class AnimalItem : NormalItem
    {
        public AnimalItem() : base(13000) { }
        public virtual AnimalPositionData animalData { get; set; } = new AnimalPositionData();
    }

    // Like the game: feeding takes one from the held slot, and either way what it gives lands at its feet.
    public class Animal : AI
    {
        public const int Food = 13201, Tag = 13202;
        public AnimalItem animalItem = new AnimalItem();
        public int animalCapacity = 2;
        public int product, fed, petted, shown;
        public bool breaks;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Interact(int interactType)
        {
            if (interactType != 0 || Player.Instance.CurrentItem.ID() == Tag) return;
            if (Player.Instance.CurrentItem.ID() == Food && animalItem.animalData.Hungry && !animalItem.animalData.temporary) FeedAnimal();
            else PetAnimal();
        }
        public void SetupAnimalCanvas() { shown++; }
        private void FeedAnimal()
        {
            if (breaks) throw new System.InvalidOperationException("animal");
            fed++;
            animalItem.animalData.hunger = 2;
            Player.Instance.Inventory.RemoveItemAt(Player.Instance.ItemIndex, 1);
            AttemptToDropItem();
        }
        private void PetAnimal()
        {
            if (breaks) throw new System.InvalidOperationException("animal");
            petted++;
            animalItem.animalData.hasPetted = true;
            AttemptToDropItem();
        }
        private void AttemptToDropItem()
        {
            if (animalItem.animalData.droppedItem) return;
            Pickup.Spawn(transform.position.x, transform.position.y, transform.position.z, product, 1);
            animalItem.animalData.droppedItem = true;
        }
    }

    public class NPCManager : SingletonBehaviour<NPCManager>
    {
        public Dictionary<AnimalPositionData, Animal> animals = new Dictionary<AnimalPositionData, Animal>();
        public Dictionary<string, NPCAI> npcs = new Dictionary<string, NPCAI>();
        public Dictionary<string, NPCAI> _npcs = new Dictionary<string, NPCAI>();
        public NPCAI GetRealNPC(string npcName) { NPCAI n; return _npcs.TryGetValue(npcName, out n) ? n : null; }
        public NPCAI GetRealNPCForQuest(string npcName) { NPCAI n; return npcs.TryGetValue(npcName, out n) ? n : null; }
    }

    public class NPCGiftTable : ScriptableObject
    {
        public Dictionary<int, int> tastes = new Dictionary<int, int>();
        public int birthDay;
        public Season birthMonth;
        public int GetGiftIncrease(int id, int originalHearts) { int v; return tastes.TryGetValue(id, out v) ? v : originalHearts; }
    }

    public class Inspectable : MonoBehaviour
    {
        public string inspectionText = "", keyInspectionText;
        public void Interact(int interactType) { }
    }

    public class MagazineInspectable : Inspectable { }

    public class Popup : MonoBehaviour { public string text, description; }

    public class RelationshipPanel : MonoBehaviour { public Image npcImage = new Image(); public TextMeshProUGUI npcNameTMP = new TextMeshProUGUI { font = new TMP_FontAsset() }; }

    public class Relationships : MonoBehaviour
    {
        private Dictionary<string, RelationshipPanel> relationshipPanels = new Dictionary<string, RelationshipPanel>();
        public RelationshipPanel Open(string npc)
        {
            if (!relationshipPanels.ContainsKey(npc)) relationshipPanels[npc] = new RelationshipPanel();
            SetupRelationshipPanel();
            return relationshipPanels[npc];
        }
        private void SetupRelationshipPanel() { }
    }
}

namespace I2.Loc
{
    public static class ScriptLocalization { public static string Quest_NotRightNow { get { return "Not right now."; } } }
}
