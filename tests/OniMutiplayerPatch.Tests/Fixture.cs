using System.Reflection;
using UnityEngine;

namespace HarmonyLib
{
    public class CodeInstruction(System.Reflection.Emit.OpCode code, object value)
    {
        public System.Reflection.Emit.OpCode opcode = code;
        public object operand = value;
    }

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
        internal BuildingComplete Building;
        internal SimCellOccupier Occupier;
        public T GetComponent<T>() where T : class => Building as T ?? Occupier as T;
    }
    public record struct Vector3(int Cell);
    public static class Debug
    {
        public static void Log(string message) { }
        public static void LogWarning(string message) => throw new Exception(message);
    }
}

class Grid
{
    public static readonly GameObject[,] Objects = new GameObject[2, 3];
    public static bool IsValidCell(int cell) => cell >= 0 && cell < 2;
    public static int PosToCell(Vector3 pos) => pos.Cell;
}
class TileConfig { public const string ID = "Tile"; }
class SimCellOccupier { public bool doReplaceElement = true; }
class BuildingComplete { public BuildingDef Def = new(); }
class SimMessages
{
    public enum ReplaceType { Replace, Other }
    public static int Calls;
    public static void ModifyCell(int cell, ushort element, float temperature, float mass, byte disease,
        int count, ReplaceType mode, bool displace, int callback) => Calls++;
}
enum Orientation { Neutral, R90 }
enum ObjectLayer { Building, Wire, FoundationTile }
class BuildingDef { public string PrefabID = "Tile"; public ObjectLayer ObjectLayer = ObjectLayer.Building; }
class BuildTool
{
    public BuildingDef def = new();
    public Orientation GetBuildingOrientation => Orientation.Neutral;
    private void TryBuild(int cell) { }
    private void PostProcessBuild(bool instant, Vector3 pos, GameObject built) { }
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
    static class PacketSender { public static void SendToAllOtherPeers(Packets.Architecture.IPacket packet) { } }
    namespace Packets.Architecture { interface IPacket { } }
    namespace Packets.Tools.Build
    {
        class BuildPacket : Architecture.IPacket
        {
            public int Cell = 17;
            public string PrefabID = "Tile";
            public Orientation Orientation = Orientation.Neutral;
            public ObjectLayer ObjectLayer = ObjectLayer.Building;
        }
    }
    namespace Packets.World
    {
        static class WorldUpdatePacket { public static void OnDispatched() { } }
    }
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
