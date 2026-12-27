// Compiled into each mod's test: starts the real plugin under the real BepInEx, settings included.
using System;
using System.IO;
using BepInEx;
using HarmonyLib;

static class Testing
{
    static int failed;

    internal static void Is(object got, object want, string what)
    {
        if (Equals(got, want)) return;
        failed++;
        Console.WriteLine("FAIL " + what + ": got " + got + ", want " + want);
    }

    internal static void Near(float got, float want, string what)
    {
        Is(Math.Abs(got - want) < 0.001f, true, what + " (" + got + ", want " + want + ")");
    }

    // Like a new launch of the game.
    internal static T Launch<T>(string id, string settings = "") where T : BaseUnityPlugin, new()
    {
        Harmony.UnpatchID(id);
        var dir = Path.Combine(Directory.GetCurrentDirectory(), "config");
        Directory.CreateDirectory(dir);
        Set("ConfigPath", dir);
        Set("BepInExConfigPath", Path.Combine(dir, "BepInEx.cfg"));
        File.WriteAllText(Path.Combine(dir, id + ".cfg"), settings);
        var plugin = new T();
        Call(plugin, "Awake");
        return plugin;
    }

    static void Set(string path, string value)
    {
        AccessTools.Property(typeof(Paths), path).GetSetMethod(true).Invoke(null, new object[] { value });
    }

    internal static void Call(object on, string method)
    {
        AccessTools.Method(on.GetType(), method).Invoke(on, null);
    }

    internal static int Done()
    {
        Console.WriteLine(failed == 0 ? "all passed" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
