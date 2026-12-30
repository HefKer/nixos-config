// Compiled into each mod: what our other mods offer, found by name so none needs another.
using System;
using System.Linq;

namespace Shared
{
    internal static class Others
    {
        // Null without that mod. Look it up once, after every mod has loaded.
        internal static T Find<T>(string plugin, string method) where T : class
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(plugin, false)).FirstOrDefault(t => t != null);
            var found = type == null ? null : type.GetMethod(method);
            return found == null ? null : (T)(object)Delegate.CreateDelegate(typeof(T), found);
        }
    }
}
