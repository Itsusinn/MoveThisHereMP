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
    public class GameObject
    {
        public GameObject(string name = "") { }
        public T AddComponent<T>() where T : new() => new T();
    }
    public class MonoBehaviour
    {
        public GameObject gameObject = new();
    }
    public static class Object
    {
        public static void DontDestroyOnLoad(GameObject go) { }
        public static void Destroy(GameObject go) { }
    }
    public static class Debug
    {
        public static void Log(string message) { }
        public static void LogWarning(string message) => throw new Exception(message);
    }
}

class KScreen { public UnityEngine.GameObject gameObject = new(); }
class ConfirmDialogScreen : KScreen
{
    public static string LastTitle;
    public static string LastMessage;
    public void PopupConfirmDialog(string text, Action onConfirm, Action onCancel, string configurableText,
        Action onConfigurable, string title, string confirmText, string cancelText, object image)
    {
        LastTitle = title;
        LastMessage = text;
    }
}
class KScreenManager
{
    public static KScreenManager Instance = new();
    public KScreen StartScreen(UnityEngine.GameObject prefab, UnityEngine.GameObject parent)
        => new ConfirmDialogScreen();
}
class ScreenPrefabs
{
    public static ScreenPrefabs Instance = new();
    public ConfirmDialogScreen ConfirmDialogScreen = new();
}
class Global
{
    public static Global Instance = new();
    public UnityEngine.GameObject globalCanvas = new();
}
static class STRINGS
{
    public static class UI
    {
        public static class CONFIRMDIALOG { public static string OK = "OK"; }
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
