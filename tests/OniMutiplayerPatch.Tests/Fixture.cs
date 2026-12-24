using System.Reflection;
using UnityEngine;

namespace HarmonyLib
{
    public class HarmonyMethod
    {
        public HarmonyMethod(Type owner, string name)
        {
            if (owner.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic) == null)
                throw new MissingMethodException(owner.Name, name);
        }
    }

    public class Harmony
    {
        public readonly List<MethodInfo> Targets = new();
        public void Patch(MethodInfo target, HarmonyMethod prefix = null, HarmonyMethod finalizer = null,
            HarmonyMethod transpiler = null)
            => Targets.Add(target);
    }
}

namespace KMod
{
    public class Mod { }
    public class UserMod2
    {
        public virtual void OnAllModsLoaded(HarmonyLib.Harmony harmony, IReadOnlyList<Mod> mods) { }
    }
}

namespace UnityEngine
{
    public class GameObject { }
    public static class Debug
    {
        public static void Log(string message) { }
        public static void LogWarning(string message) => throw new Exception(message);
    }
}

class KSlider { public event Action onReleaseHandle; public void Release() => onReleaseHandle?.Invoke(); }
class KInputField { public event Action onEndEdit; public void Edit() => onEndEdit?.Invoke(); }
class KToggle { public event Action<bool> onValueChanged; public void Toggle() => onValueChanged?.Invoke(true); }
class SliderSet { public KSlider valueSlider = new(); public KInputField numberInput = new(); }
class SingleSliderSideScreen
{
    public List<SliderSet> sliderSets = new() { new() };
    public void SetTarget(GameObject obj) { }
}
class IntSliderSideScreen
{
    public List<SliderSet> sliderSets = new() { new() };
    public void SetTarget(GameObject obj) { }
}
class SingleCheckboxSideScreen
{
    public KToggle toggle = new();
    public void SetTarget(GameObject obj) { }
}

namespace ONI_Together.Networking
{
    static class MultiplayerSession { public static bool InActiveSession { get; set; } }
}

// Reproduce the upstream pattern of capturing a different target each time.
namespace ONI_Together.Patches.World.SideScreen
{
    static class SingleSliderSideScreen_SetTarget_Patch
    {
        public static void Postfix(SliderSet set, Action send)
        {
            set.valueSlider.onReleaseHandle += () => send();
            set.numberInput.onEndEdit += () => send();
        }
    }
    static class IntSliderSideScreen_SetTarget_Patch
    {
        public static void Postfix(SliderSet set, Action send)
        {
            set.valueSlider.onReleaseHandle += () => send();
            set.numberInput.onEndEdit += () => send();
        }
    }
    static class SingleCheckboxSideScreen_SetTarget_Patch
    {
        public static void Postfix(KToggle toggle, Action send) => toggle.onValueChanged += _ => send();
    }
}
