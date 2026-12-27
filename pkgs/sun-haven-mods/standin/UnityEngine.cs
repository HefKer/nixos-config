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

    public class Object
    {
        public static implicit operator bool(Object o) { return !ReferenceEquals(o, null); }
    }

    public class Component : Object
    {
        readonly Transform own = new Transform(true);
        public Dictionary<Type, object> components = new Dictionary<Type, object>();
        public Component() { }
        internal Component(bool isTransform) { }
        public Transform transform { get { return own; } }
        public T GetComponent<T>() { object c; return components.TryGetValue(typeof(T), out c) ? (T)c : default(T); }
    }

    public class Transform : Object
    {
        internal Transform(bool _) { }
        public Vector3 position { get; set; }
    }

    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public class Collider2D : Behaviour { }
    public class GameObject : Object { }

    public enum LogType { Error, Assert, Warning, Log, Exception }

    public static class Application
    {
        public static bool isEditor { get { return false; } }
        public static string unityVersion { get { return "2022.3.62f2"; } }
    }
}
