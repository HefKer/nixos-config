// The game's item database: hands out item data by id, some of it only later.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PSS
{
    public interface IDatabaseData { }

    public class Database : MonoBehaviour
    {
        public static Dictionary<int, object> items = new Dictionary<int, object>();
        public static HashSet<int> silent = new HashSet<int>();
        public static List<int> asked = new List<int>();
        public static void GetData<T>(int itemId, Action<T> onItemLoaded, Action onItemLoadFailed = null) where T : ScriptableObject, IDatabaseData
        {
            asked.Add(itemId);
            if (silent.Contains(itemId)) return;
            object item;
            if (items.TryGetValue(itemId, out item)) onItemLoaded((T)item);
            else onItemLoadFailed();
        }
    }
}
