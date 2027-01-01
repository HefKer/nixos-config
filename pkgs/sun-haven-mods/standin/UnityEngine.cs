// What the mods and BepInEx use of Unity. The game's own UnityEngine.dll forwards these types to its modules.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static implicit operator Vector2(Vector3 v) { return new Vector2(v.x, v.y); }
        public static float Distance(Vector2 a, Vector2 b) { return (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y)); }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    public struct Vector2Int
    {
        public int x { get; set; }
        public int y { get; set; }
        public Vector2Int(int x, int y) : this() { this.x = x; this.y = y; }
    }

    public struct Vector3Int
    {
        public int x { get; set; }
        public int y { get; set; }
        public int z { get; set; }
        public Vector3Int(int x, int y, int z) : this() { this.x = x; this.y = y; this.z = z; }
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1f, 1f, 1f); } }
    }

    public class Object
    {
        public static Scene scene = new Scene();
        // No longer in the scene, though not destroyed.
        public bool left;
        // What the game's own Awake is for what it puts there.
        public virtual void Arrive() { }
        public virtual string name { get; set; }
        public HideFlags hideFlags { get; set; }
        public bool destroyed;
        public static implicit operator bool(Object o) { return !ReferenceEquals(o, null) && !o.destroyed; }
        public static void DestroyImmediate(Object o) { o.destroyed = true; }
        public static void Destroy(Object o) { o.destroyed = true; }
        public static void Destroy(Object o, float delay) { o.destroyed = true; }
        public static T Instantiate<T>(T original, Transform parent) where T : Object
        {
            if (original is GameObject) return (T)(Object)Copy((GameObject)(Object)original, parent);
            var copy = (T)System.Activator.CreateInstance(original.GetType());
            ((Component)(Object)copy).transform.SetParent(parent, false);
            return copy;
        }
        // Everything in it anew, which is enough for windows that are only looked at.
        static GameObject Copy(GameObject original, Transform parent)
        {
            var copy = new GameObject(original.name + "(Clone)");
            foreach (var c in new HashSet<object>(original.components.Values)) if (!(c is Transform)) copy.Add(c.GetType());
            copy.SetActive(original.activeSelf);
            foreach (var child in original.transform.children) Copy(child.gameObject, copy.transform).name = child.gameObject.name;
            copy.transform.SetParent(parent, false);
            return copy;
        }
        // Each one costs the game a look at everything there is.
        public static int searches;
        public static T[] FindObjectsOfType<T>() where T : Object { searches++; return scene.FindAll(o => o is T && o).ConvertAll(o => (T)o).ToArray(); }
        public static T[] FindObjectsOfType<T>(bool includeInactive) where T : Object { return FindObjectsOfType<T>(); }
    }

    public class Scene : List<Object>
    {
        public new void Add(Object o)
        {
            base.Add(o);
            o.left = false;
            o.Arrive();
        }
        public new void AddRange(IEnumerable<Object> some) { foreach (var o in some) Add(o); }
        public new bool Remove(Object o)
        {
            o.left = true;
            return base.Remove(o);
        }
        public new void Clear()
        {
            foreach (var o in this) o.left = true;
            base.Clear();
        }
    }

    public enum HideFlags { None = 0, HideAndDontSave = 61 }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject { return System.Activator.CreateInstance<T>(); } }

    public class GameObject : Object
    {
        public bool activeSelf { get; private set; }
        public int layer { get; set; }
        public Dictionary<Type, object> components = new Dictionary<Type, object>();
        public Transform transform { get { return (Transform)components[typeof(Transform)]; } }

        public GameObject(string name, params Type[] types)
        {
            this.name = name;
            activeSelf = true;
            Add(typeof(RectTransform));
            foreach (var t in types) if (t != typeof(RectTransform)) Add(t);
        }

        internal object Add(Type type)
        {
            var c = (Component)Activator.CreateInstance(type);
            c.gameObject = this;
            for (var t = type; t != typeof(Component); t = t.BaseType) components[t] = c;
            return c;
        }

        public T AddComponent<T>() where T : Component { return (T)Add(typeof(T)); }
        public void SetActive(bool on) { activeSelf = on; }
        public bool activeInHierarchy { get { return activeSelf && !components.Values.Any(c => ((Object)c).left) && (transform.parent == null || transform.parent.gameObject.activeInHierarchy); } }
        public T GetComponent<T>() { object c; return components.TryGetValue(typeof(T), out c) ? (T)c : default(T); }
    }

    public class Component : Object
    {
        GameObject owner;
        public override string name { get { return gameObject.name; } set { gameObject.name = value; } }
        public GameObject gameObject
        {
            get
            {
                if (owner != null) return owner;
                owner = new GameObject(GetType().Name);
                for (var t = GetType(); t != typeof(Component); t = t.BaseType) owner.components[t] = this;
                return owner;
            }
            internal set { owner = value; }
        }
        public Transform transform { get { return gameObject.transform; } }
        public Dictionary<Type, object> components { get { return gameObject.components; } }
        public T GetComponent<T>() { return gameObject.GetComponent<T>(); }
        public Component GetComponent(string type) { return (Component)components.Where(c => c.Key.Name == type).Select(c => c.Value).FirstOrDefault(); }
        public T GetComponentInParent<T>()
        {
            for (var at = transform; at != null; at = at.parent) if (at.GetComponent<T>() != null) return at.GetComponent<T>();
            return default(T);
        }
        public T[] GetComponentsInChildren<T>(bool includeInactive)
        {
            var found = new List<T>();
            var own = GetComponent<T>();
            if (own != null) found.Add(own);
            foreach (var child in transform.children) found.AddRange(child.GetComponentsInChildren<T>(includeInactive));
            return found.ToArray();
        }
    }

    public class Transform : Component
    {
        public int childCount { get { return children.Count; } }
        public Transform GetChild(int index) { return children[index]; }
        public int GetSiblingIndex() { return parent == null ? 0 : parent.children.IndexOf(this); }
        internal readonly List<Transform> children = new List<Transform>();
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; }
        public Transform parent { get; private set; }
        public void SetParent(Transform parent, bool worldPositionStays)
        {
            if (this.parent != null) this.parent.children.Remove(this);
            this.parent = parent;
            if (parent != null) parent.children.Add(this);
        }
        public Transform Find(string name)
        {
            var at = name.IndexOf('/');
            var child = children.Find(c => !c.gameObject.destroyed && c.gameObject.name == (at < 0 ? name : name.Substring(0, at)));
            return at < 0 || child == null ? child : child.Find(name.Substring(at + 1));
        }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 pivot { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; }
        public Vector2 offsetMin { get; set; }
        public Vector2 offsetMax { get; set; }
    }

    public class Behaviour : Component { public bool enabled { get; set; } = true; }
    public class AudioClip : Object { }
    public class MonoBehaviour : Behaviour { }
    public struct LayerMask
    {
        public int value { get; set; }
        public static implicit operator int(LayerMask mask) { return mask.value; }
        public static implicit operator LayerMask(int value) { return new LayerMask { value = value }; }
    }

    public struct Bounds
    {
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
        public Bounds(Vector3 center, Vector3 size) : this() { this.center = center; this.size = size; }
        public float SqrDistance(Vector3 p)
        {
            var x = Math.Max(0f, Math.Abs(p.x - center.x) - size.x / 2f);
            var y = Math.Max(0f, Math.Abs(p.y - center.y) - size.y / 2f);
            var z = Math.Max(0f, Math.Abs(p.z - center.z) - size.z / 2f);
            return x * x + y * y + z * z;
        }
    }

    public struct ContactFilter2D
    {
        public bool useTriggers, useLayerMask;
        public LayerMask layerMask;
    }

    // Something solid, all the way north and south.
    public class Wall { public float from, to; public int layer; }

    public static class Physics2D
    {
        public static List<Wall> walls = new List<Wall>();
        internal static int Hits(float from, float to, ContactFilter2D filter) { return walls.Count(w => w.from < to && w.to > from && (!filter.useLayerMask || (filter.layerMask & 1 << w.layer) != 0)); }
        public static int OverlapPoint(Vector2 point, ContactFilter2D contactFilter, Collider2D[] results) { return Hits(point.x, point.x, contactFilter); }
    }

    public class CircleCollider2D : Collider2D { }
    public class Collider2D : Behaviour
    {
        public Vector3 size = new Vector3(0.6f, 0.4f, 0f);
        // What it is part of, when that is its own object here.
        public Component of;
        Vector3 At { get { return (of ?? this).transform.position; } }
        public Bounds bounds { get { return new Bounds(At, size); } }
        public LayerMask excludeLayers { get; set; }
        public int OverlapCollider(ContactFilter2D contactFilter, Collider2D[] results) { return Physics2D.Hits(At.x - size.x / 2f, At.x + size.x / 2f, contactFilter); }
    }
    public class Rigidbody2D : Component { public Vector2 velocity { get; set; } }

    public enum KeyCode { None = 0, H = 104, RightShift = 303, LeftShift = 304 }

    public class Camera : MonoBehaviour
    {
        public static Camera main { get; set; }
    }

    public static class Input
    {
        public static bool shift, right;
        public static bool GetMouseButtonUp(int button) { return button == 1 && right; }
        public static bool GetKey(KeyCode key) { return shift; }
        public static KeyCode down;
        public static bool GetKeyDown(KeyCode key) { return key != KeyCode.None && key == down; }
    }

    public static class Time { public static float time { get; set; }
        public static float unscaledTime { get; set; } public static float deltaTime { get; set; } public static float fixedDeltaTime { get { return 0.02f; } } }
    public static class Mathf
    {
        public static int FloorToInt(float value) { return (int)Math.Floor(value); }
        public static float Max(float a, float b) { return System.Math.Max(a, b); }
        public static float Min(float a, float b) { return System.Math.Min(a, b); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        public static int RoundToInt(float f) { return (int)System.Math.Round(f); }
    }
    public enum FilterMode { Point, Bilinear }
    public enum TextureWrapMode { Repeat, Clamp }

    public class Texture : Object
    {
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }
    }

    public class Texture2D : Texture
    {
        public readonly Color[,] pixels;
        public static Texture2D last;
        public Texture2D(int width, int height) { pixels = new Color[width, height]; last = this; }
        public void SetPixel(int x, int y, Color color) { pixels[x, y] = color; }
        public void Apply() { }
    }

    public struct Rect
    {
        public float x { get; set; }
        public float y { get; set; }
        public float width { get; set; }
        public float height { get; set; }
        public Rect(float x, float y, float width, float height) : this() { this.x = x; this.y = y; this.width = width; this.height = height; }
    }

    public class Sprite : Object
    {
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit) { return new Sprite(); }
        public Vector4 border;
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit, uint extrude, SpriteMeshType meshType, Vector4 border) { return new Sprite { border = border }; }
    }

    public enum SpriteMeshType { FullRect, Tight }
    public enum SpriteDrawMode { Simple, Sliced, Tiled }

    public class Renderer : Component { public bool enabled { get; set; } = true; public int sortingOrder { get; set; } }

    public class SpriteRenderer : Renderer
    {
        public Sprite sprite { get; set; }
        public SpriteDrawMode drawMode { get; set; }
        public Vector2 size { get; set; }
    }

    public class CanvasGroup : Behaviour
    {
        public bool interactable { get; set; }
        public bool blocksRaycasts { get; set; }
        public bool ignoreParentGroups { get; set; }
    }

    public class Material : Object { }

    public enum LogType { Error, Assert, Warning, Log, Exception }

    public static class Application
    {
        public static bool isEditor { get { return false; } }
        public static string unityVersion { get { return "2022.3.62f2"; } }
        public static string persistentDataPath { get; set; }
    }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public delegate void UnityAction<T0>(T0 arg0);

    public class UnityEvent<T0>
    {
        UnityAction<T0> actions;
        public void AddListener(UnityAction<T0> a) { actions += a; }
        public void Invoke(T0 arg0) { if (actions != null) actions(arg0); }
    }

    public class UnityEvent
    {
        UnityAction actions;
        public void AddListener(UnityAction a) { actions += a; }
        public void RemoveAllListeners() { actions = null; }
        public void Invoke() { if (actions != null) actions(); }
    }
}

namespace UnityEngine.Tilemaps
{
    public class Tilemap : MonoBehaviour
    {
        public HashSet<Vector3Int> tiles = new HashSet<Vector3Int>();
        public bool HasTile(Vector3Int position) { return tiles.Contains(position); }
    }
}
