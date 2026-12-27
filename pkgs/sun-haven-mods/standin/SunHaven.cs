// The game's classes the mods touch, cut to what they read: names, visibility and order of events from patch 3.1.3b.
using System.Collections.Generic;
using UnityEngine;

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
        public bool InMineCart { get { return MineCart != null; } }
        public List<string> pauses = new List<string>();
        public int cameraResets;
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
        public bool blocked, throws;
        public int used;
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
}
