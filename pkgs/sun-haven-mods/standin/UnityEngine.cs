// What the mods and BepInEx use of Unity. The game's own UnityEngine.dll forwards these types to its modules.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1f, 1f, 1f); } }
    }

    public class Object
    {
        public static implicit operator bool(Object o) { return !ReferenceEquals(o, null); }
    }

    public class GameObject : Object
    {
        public string name;
        public bool activeSelf { get; private set; }
        public Dictionary<Type, object> components = new Dictionary<Type, object>();
        public Transform transform { get { return (Transform)components[typeof(Transform)]; } }

        public GameObject(string name, params Type[] types)
        {
            this.name = name;
            activeSelf = true;
            Add(typeof(RectTransform));
            foreach (var t in types) if (t != typeof(RectTransform)) Add(t);
        }

        object Add(Type type)
        {
            var c = (Component)Activator.CreateInstance(type);
            c.gameObject = this;
            for (var t = type; t != typeof(Component); t = t.BaseType) components[t] = c;
            return c;
        }

        public void SetActive(bool on) { activeSelf = on; }
        public T GetComponent<T>() { object c; return components.TryGetValue(typeof(T), out c) ? (T)c : default(T); }
    }

    public class Component : Object
    {
        GameObject owner;
        public GameObject gameObject
        {
            get { return owner ?? (owner = new GameObject(GetType().Name)); }
            internal set { owner = value; }
        }
        public Transform transform { get { return gameObject.transform; } }
        public Dictionary<Type, object> components { get { return gameObject.components; } }
        public T GetComponent<T>() { return gameObject.GetComponent<T>(); }
    }

    public class Transform : Component
    {
        readonly List<Transform> children = new List<Transform>();
        public Vector3 position { get; set; }
        public void SetParent(Transform parent, bool worldPositionStays) { parent.children.Add(this); }
        public Transform Find(string name) { return children.Find(c => c.gameObject.name == name); }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 pivot { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; }
    }

    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public class Collider2D : Behaviour { }

    public enum LogType { Error, Assert, Warning, Log, Exception }

    public static class Application
    {
        public static bool isEditor { get { return false; } }
        public static string unityVersion { get { return "2022.3.62f2"; } }
    }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction();

    public class UnityEvent
    {
        UnityAction actions;
        public void AddListener(UnityAction a) { actions += a; }
        public void Invoke() { if (actions != null) actions(); }
    }
}
