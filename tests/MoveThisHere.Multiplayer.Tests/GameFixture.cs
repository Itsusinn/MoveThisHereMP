using System.Reflection;
using MoveThisHere;
using MoveThisHere.Multiplayer;
using ONI_Together.Networking.Packets.Architecture;
using UnityEngine;

// These doubles model the game and transport boundaries. The tests call the
// production patch handlers and packet handlers without loading Unity.
namespace UnityEngine
{
    public class Component { }

    public static class Object
    {
        public static HaulingPoint[] Points = [];
        public static T[] FindObjectsOfType<T>() => Points.Cast<T>().ToArray();
    }

    public sealed class GameObject(string material, float temperature, HaulingPoint marker)
    {
        public string Material = material;
        public float Temperature = temperature;
        public PrimaryElement Primary = new();
        public Pickupable PickupableComponent;
        public Building BuildingComponent;
        public Constructable ConstructableComponent;
        public BuildingComplete CompleteComponent;
        public int NetId;
        public T GetComponent<T>() where T : class =>
            (marker as T) ?? (PickupableComponent as T) ?? (Primary as T) ??
            (BuildingComponent as T) ?? (ConstructableComponent as T) ?? (CompleteComponent as T);
        public Tag PrefabID() => new(Material);
        public void SetActive(bool active) { }
    }

    public static class Debug
    {
        public static void Log(string message) => Console.WriteLine(message);
        public static void LogWarning(string message) => throw new InvalidOperationException(message);
    }

    public static class Time
    {
        public static float unscaledTime = 1f;
        public static int frameCount = 1;
    }
}

public enum ObjectLayer { MovePlacer, Building, NumLayers }
public enum Orientation { Default, Rotated }
public record Tag(string Name)
{
    public override string ToString() => Name;
}

public sealed class PrimaryElement
{
    public float Mass;
    public float Temperature;
}

public sealed class Pickupable
{
    public Storage storage;
}

public sealed class Building : UnityEngine.Component
{
    public BuildingDef Def;
}

public sealed class Constructable : UnityEngine.Component { }
public sealed class BuildingComplete : UnityEngine.Component { }

public sealed class Storage
{
    public readonly List<GameObject> items = [];
    public void Remove(GameObject go, bool doDiseaseTransfer) => items.Remove(go);
    public void Store(GameObject go, bool hidePopups, bool blockEvents, bool doDiseaseTransfer, bool isDeserializing)
        => items.Add(go);
}

public struct Vector3
{
}

public static class Mathf
{
    public static float Max(float a, float b) => Math.Max(a, b);
}

public static class ElementLoader
{
    // The tests drive the prefab path; the element path is exercised in game.
    public static Element FindElementByName(string name) => null;
}

public sealed class Element
{
    public Substance substance;
}

public sealed class Substance
{
    public GameObject SpawnResource(Vector3 position, float mass, float temperature, byte diseaseIdx,
        int diseaseCount, bool preventMerge, bool forceTemperature, bool manualActivation) => null;
}

public static class Util
{
    public static GameObject KInstantiate(GameObject prefab, Vector3 position)
        => new(prefab.Material, prefab.Temperature, null);
    public static void KDestroyGameObject(GameObject go) { }
}

public static class TagManager
{
    public static Tag Create(string name) => new(name);
}

public static class Grid
{
    public enum SceneLayer { Ore }

    public static readonly bool[] Solid = new bool[16];
    public static readonly GameObject[,] Objects = new GameObject[Solid.Length, (int)ObjectLayer.NumLayers];
    public static bool IsValidCell(int cell) => cell >= 0 && cell < Solid.Length;
    public static int PosToCell(HaulingPoint point) => point.Cell;
    public static Vector3 CellToPosCCC(int cell, SceneLayer layer) => default;
}

public sealed class BuildTool
{
    public BuildingDef Def = Assets.HaulingPoint;
}

public sealed class BuildingDef(string prefabId)
{
    public string PrefabID = prefabId;
    public ObjectLayer ObjectLayer = ObjectLayer.MovePlacer;
    public ObjectLayer ReplacementLayer = ObjectLayer.NumLayers;

    public GameObject Build(int cell, Orientation orientation, object scene, IList<Tag> elements,
        float temperature, string facade, bool playsound, float time)
    {
        BuildingDef_HaulingPointMaterial_Patch.Prefix(this, ref elements, ref temperature);
        var marker = PrefabID == HaulingPointConfig.Id ? new HaulingPoint(cell, "Marker") : null;
        var building = new GameObject(elements[0].Name, temperature, marker)
        {
            BuildingComponent = new Building { Def = this },
        };
        if (marker == null) building.CompleteComponent = new BuildingComplete();
        Grid.Objects[cell, (int)ObjectLayer] = building;
        return building;
    }
}

public static class DebugHandler
{
    public static bool InstantBuildMode;
}

public static class Assets
{
    public static readonly BuildingDef HaulingPoint = new(HaulingPointConfig.Id);
    public static readonly BuildingDef Drywall = new("Drywall") { ObjectLayer = ObjectLayer.Building };
    public static BuildingDef GetBuildingDef(string prefabId)
        => prefabId == HaulingPointConfig.Id ? HaulingPoint : prefabId == Drywall.PrefabID ? Drywall : null;
    public static GameObject GetPrefab(Tag tag) => new(tag.Name, 293.15f, null);
}

public sealed class GameClock
{
    public static readonly GameClock Instance = new();
    public float GetTime() => 0f;
}

public sealed class UserNameable(string name)
{
    public string savedName = name;
    public T GetComponent<T>() where T : class => null;
    public void SetName(string newName) => savedName = newName;
}

public sealed class KSelectable;

public sealed class SelectTool
{
    public static SelectTool Instance;
    public KSelectable selected;
    public int Selections;

    public void Select(KSelectable selectable, bool param)
    {
        selected = selectable;
        Selections++;
    }
}

namespace MoveThisHere
{
    public static class HaulingPointConfig
    {
        public const string Id = "HaulingPoint";
    }

    public sealed class HaulingPoint(int cell, string name, float capacity = 100f)
    {
        private readonly UserNameable userNameable = new(name);
        public readonly DeconstructableHaulingPoint Removal = new();
        public readonly Storage StorageData = new();
        public int Cell = cell;
        public float Capacity = capacity;

        public T GetComponent<T>() where T : class => (userNameable as T) ?? (Removal as T) ?? (StorageData as T);

        internal void WriteNetworkState(HaulingPointStatePacket packet) => packet.Capacity = Capacity;

        internal void ApplyNetworkState(float value, bool selfDestruct, bool spill, bool allowBottle)
            => Capacity = value;
    }

    public sealed class DeconstructableHaulingPoint
    {
        public int Deletions;
        public void HostDeconstructAndBroadcast() => Deletions++;
        public void RemoteDelete() => Deletions++;
    }
}

namespace MoveThisHere.Multiplayer
{
    internal static class MP
    {
        public static bool InSession = true;
        public static bool Applying;
        public static ulong LocalId;
        public static bool IsHost => LocalId == 1;
        public static SessionRole Role => !InSession ? SessionRole.Solo : IsHost ? SessionRole.Host : SessionRole.Client;

        public static void UsePeer(ulong id, params HaulingPoint[] points)
        {
            LocalId = id;
            UnityEngine.Object.Points = points;
        }
    }
}

namespace ONI_Together.Networking
{
    public enum PacketSendMode { Reliable }
}

namespace ONI_Together.Networking.Packets.Architecture
{
    public interface IPacket
    {
        void Serialize(BinaryWriter writer);
        void Deserialize(BinaryReader reader);
        void OnDispatched();
    }
}

namespace ONI_Together_API.Networking
{
    using ONI_Together.Networking;

    public static class PacketSenderAPI
    {
        public static readonly Queue<(ulong Recipient, IPacket Packet)> Pending = new();

        public static void SendToHost(IPacket packet, PacketSendMode mode) => Pending.Enqueue((1, packet));

        public static void SendToAllClients(IPacket packet, PacketSendMode mode)
            => SendToAllExcluding(packet, [], mode);

        public static void SendToAllExcluding(IPacket packet, HashSet<ulong> excluded, PacketSendMode mode)
        {
            foreach (ulong client in new ulong[] { 2, 3 })
            {
                if (!excluded.Contains(client)) Pending.Enqueue((client, packet));
            }
        }
    }
}

namespace HarmonyLib
{
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type type, string methodName, params Type[] argumentTypes) { }
    }
    public sealed class HarmonyMethod
    {
        public HarmonyMethod(MethodInfo method) => ArgumentNullException.ThrowIfNull(method);
        public HarmonyMethod(Type type, string name) : this(type.GetMethod(name)) { }
    }

    public sealed class Harmony
    {
        public void Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod finalizer = null)
            => throw new NotSupportedException("The fixture calls the patch handlers directly.");
    }

    public static class AccessTools
    {
        public static Type TypeByName(string name) => typeof(AccessTools).Assembly.GetType(name);

        public static MethodInfo Method(Type type, string name, Type[] parameters = null)
            => parameters == null ? type.GetMethod(name) : type.GetMethod(name, parameters);
    }

    public sealed class Traverse(object instance, FieldInfo field = null)
    {
        public static Traverse Create(object instance) => new(instance);
        public Traverse Field(string name) => new(instance, instance.GetType().GetField(name));
        public T GetValue<T>() => (T)field.GetValue(instance);
    }
}
