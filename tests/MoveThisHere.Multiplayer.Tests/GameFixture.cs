using System.Reflection;
using MoveThisHere;
using MoveThisHere.Multiplayer;
using ONI_Together.Networking.Packets.Architecture;
using ONI_Together.Networking.Packets.World;
using UnityEngine;

// These doubles model the game and transport boundaries. The tests call the
// production patch handlers and packet handlers without loading Unity.
// Since 2.6.0 a cell holds at most one hauling point, so the simulated peers
// key markers by cell rather than by (cell, name).
namespace UnityEngine
{
    public class Component { }
    public class MonoBehaviour : Component
    {
        public int NetId;
    }

    public static class Object
    {
        public static void DontDestroyOnLoad(GameObject go) { }
        public static T[] FindObjectsOfType<T>() => throw new InvalidOperationException("Unexpected scene scan");
    }

    public sealed class GameObject
    {
        public GameObject(string material, float temperature, HaulingPoint marker)
        {
            Material = material;
            Temperature = temperature;
            Marker = marker;
        }
        public GameObject(string name) : this(name, 0, null) { }
        public bool activeInHierarchy = true;
        public void AddComponent<T>() { }
        public string Material;
        public float Temperature;
        public PrimaryElement Primary = new();
        public Pickupable PickupableComponent;
        public Building BuildingComponent;
        public Constructable ConstructableComponent;
        public BuildingComplete CompleteComponent;
        public CancellableMove MoveOrder;
        public int NetId;
        public HaulingPoint Marker;
        public T GetComponent<T>() where T : class =>
            (Marker as T) ?? (PickupableComponent as T) ?? (Primary as T) ??
            (BuildingComponent as T) ?? (ConstructableComponent as T) ?? (CompleteComponent as T) ?? (MoveOrder as T);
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

public enum ObjectLayer { MovePlacer, Building, Replacement, NumLayers }
public sealed class CancellableMove { }
public sealed class Movable
{
    public bool CanMoveTo(int cell) => throw new NotSupportedException();
    public void MoveToLocation(int cell) => throw new NotSupportedException();
}

namespace STRINGS
{
    public static class UI
    {
        public static class TOOLTIPS
        {
            public const string HELP_BUILDLOCATION_OCCUPIED = "occupied";
            public const string HELP_BUILDLOCATION_INVALID_CELL = "invalid";
        }
    }
}

public enum Orientation { Neutral, Default, Rotated }
public record Tag(string Name)
{
    public override string ToString() => Name;
}

public sealed class PrimaryElement
{
    public Element Element;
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
public sealed class BuildingComplete : UnityEngine.Component
{
    public GameObject gameObject;
    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
}

public sealed class Game
{
    public static Game Instance = new();
    public static bool IsQuitting() => false;
}

public sealed class Storage
{
    public readonly List<GameObject> items = [];
    public void Remove(GameObject go, bool doDiseaseTransfer) => items.Remove(go);
    public void Store(GameObject go, bool hidePopups, bool blockEvents, bool doDiseaseTransfer, bool isDeserializing)
        => items.Add(go);
}

public readonly record struct Vector3(int Cell);

public static class Mathf
{
    public static float Max(float a, float b) => Math.Max(a, b);
    public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
}

public static class ElementLoader
{
    // The tests drive the prefab path; the element path is exercised in game.
    public static Element FindElementByName(string name) => null;
}

public sealed class Element
{
    public Tag tag;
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

    public static readonly bool[] Solid = new bool[4096];
    public static readonly GameObject[,] Objects = new GameObject[Solid.Length, (int)ObjectLayer.NumLayers];
    public static bool IsValidCell(int cell) => cell >= 0 && cell < Solid.Length;
    public static int PosToCell(HaulingPoint point)
    {
        point.Reads++;
        return point.Cell;
    }
    public static int PosToCell(TreeFilterable tree) => tree.Cell;
    public static int PosToCell(GameObject go) => go.GetComponent<HaulingPoint>().Cell;
    public static int PosToCell(Vector3 position) => position.Cell;
    public static Vector3 CellToPosCCC(int cell, SceneLayer layer) => default;
}

public sealed class BuildingDef(string prefabId)
{
    public string PrefabID = prefabId;
    public ObjectLayer ObjectLayer = ObjectLayer.MovePlacer;
    public static bool DeferBuildSpawn;
    public ObjectLayer ReplacementLayer = ObjectLayer.NumLayers;
    public bool Replaceable;

    public GameObject Build(int cell, Orientation orientation, object scene, IList<Tag> elements,
        float temperature, string facade, bool playsound, float time)
    {
        BuildingDef_HaulingPointMaterial_Patch.Prefix(this, ref elements, ref temperature);
        var marker = PrefabID == HaulingPointConfig.Id ? new HaulingPoint(cell, "Marker") { isSpawned = !DeferBuildSpawn } : null;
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
    public static readonly BuildingDef Tile = new("Tile")
    {
        ObjectLayer = ObjectLayer.Building, ReplacementLayer = ObjectLayer.Replacement, Replaceable = true
    };
    public static BuildingDef GetBuildingDef(string prefabId)
        => prefabId == HaulingPointConfig.Id ? HaulingPoint : prefabId == Drywall.PrefabID ? Drywall :
            prefabId == Tile.PrefabID ? Tile : null;
    public static GameObject GetPrefab(Tag tag) => new(tag.Name, 293.15f, null);
}

public sealed class GameClock
{
    public static readonly GameClock Instance = new();
    public float GetTime() => 0f;
}

public sealed class UserNameable(string name) : MonoBehaviour
{
    public string savedName = name;
    public HaulingPoint Point;
    public bool IsSpawned;
    public Action OnSet;
    public static readonly List<string> GenericSends = [];
    public T GetComponent<T>() where T : class => Point as T;

    // Mirrors the game: UserNameable.OnSpawn fills an empty saved name with the
    // localized title. HaulingPoint.OnSpawn then numbers it (in session) or keeps
    // the localized title (solo).
    public void Spawn(string localizedTitle)
    {
        IsSpawned = true;
        if (string.IsNullOrEmpty(savedName)) SetName(localizedTitle);
    }

    public void SetName(string newName)
    {
        savedName = newName;
        OnSet?.Invoke();
        // ONI Together 0.9.1's UserNameable postfix sends UserNameableChangePacket
        // to all other peers when the component has spawned.
        if (MP.InSession && IsSpawned) GenericSends.Add(newName);
    }
}

public sealed class TreeFilterable(HaulingPoint point, int cell) : MonoBehaviour
{
    public int Cell = cell;
    private readonly HashSet<Tag> tags = [];
    public T GetComponent<T>() where T : class => point as T;
    public HashSet<Tag> GetTags() => tags;
    public void UpdateFilters(HashSet<Tag> next)
    {
        tags.Clear();
        tags.UnionWith(next);
    }
    public void AddTagToFilter(Tag tag) => tags.Add(tag);
    public void RemoveTagFromFilter(Tag tag) => tags.Remove(tag);
}

public sealed class KSelectable;

public sealed class SelectTool
{
    public static SelectTool Instance;
    public KSelectable selected;
    public int Selections;
    public Action OnReselect;

    public void Select(KSelectable selectable, bool param)
    {
        selected = selectable;
        Selections++;
        if (selectable != null) OnReselect?.Invoke();
    }
}

namespace MoveThisHere
{
    public static class HaulingPointConfig
    {
        public const string Id = "HaulingPoint";
    }

    public sealed class HaulingPoint
    {
        public const string LocalizedTitle = "Hauling Point";
        public int Reads;
        public bool Destroyed;
        internal bool removed;
        private readonly GameObject go;
        public int Cell;
        public float Capacity;
        public bool WillSelfDestruct;
        public bool willSpill;
        public bool allowManualPumpingStationFetching;
        public bool isSpawned;
        public bool loadedFromSave;
        private UserNameable userNameable;
        private TreeFilterable tree;
        public readonly DeconstructableHaulingPoint Removal = new();
        public readonly Storage StorageData = new();
        public readonly KSelectable Selectable = new();

        public HaulingPoint(int cell, string name, float capacity = 100f)
        {
            Cell = cell;
            Capacity = capacity;
            go = new GameObject("HaulingPoint", 293.15f, this);
            userNameable = new UserNameable(name) { Point = this, NetId = cell };
        }

        public GameObject gameObject
        {
            get
            {
                Reads++;
                if (Destroyed) throw new InvalidOperationException("Destroyed Unity object");
                return go;
            }
        }
        internal GameObject RawGameObject => go;
        public static bool operator ==(HaulingPoint a, HaulingPoint b) =>
            ReferenceEquals(a, b) || (a is null && b.Destroyed) || (b is null && a.Destroyed);
        public static bool operator !=(HaulingPoint a, HaulingPoint b) => !(a == b);
        public override bool Equals(object obj) => ReferenceEquals(this, obj);
        public override int GetHashCode() => base.GetHashCode();
        public TreeFilterable Tree => tree ??= new TreeFilterable(this, Cell) { NetId = Cell };
        public bool Removing
        {
            get => removed;
            set
            {
                if (value && HaulingPointIndex.Current != null)
                    HaulingPointIndex.Current.Unregister(this);
                removed = value;
            }
        }
        public float GetSliderValue(int index) => Capacity;
        public (float, bool, bool, bool) Settings =>
            (Capacity, WillSelfDestruct, willSpill, allowManualPumpingStationFetching);

        public T GetComponent<T>() where T : class
        {
            Reads++;
            if (Destroyed) throw new InvalidOperationException("Destroyed Unity object");
            return (userNameable as T) ?? (Removal as T) ?? (StorageData as T) ?? (Selectable as T) ?? (Tree as T);
        }

        internal bool ApplyNetworkState(float value, bool selfDestruct, bool spill, bool allowBottle)
        {
            if (!MP.Applying) throw new InvalidOperationException("Network write outside MP.Applying");
            value = float.IsNaN(value) ? Capacity : Math.Clamp(value, 0f, 20000f);
            var next = (value, selfDestruct, spill, allowBottle);
            if (Settings == next) return false;
            (Capacity, WillSelfDestruct, willSpill, allowManualPumpingStationFetching) = next;
            return true;
        }

        internal void ApplySyncedCapacity(float value)
        {
            value = Math.Clamp(value, 0f, 20000f);
            if (value > 100f) value = (float)Math.Round((decimal)value);
            Capacity = value;
        }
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

        private static readonly Dictionary<ulong, (Game Game, HaulingPoint[] Points)> peers = new();

        public static void UsePeer(ulong id, params HaulingPoint[] points)
        {
            LocalId = id;
            if (peers.TryGetValue(id, out var peer) && peer.Points.SequenceEqual(points))
            {
                Game.Instance = peer.Game;
                return;
            }
            Game.Instance = new Game();
            peers[id] = (Game.Instance, points);
            foreach (var point in points)
            {
                if (HaulingPointIndex.Current.TryAt(point.Cell, out _))
                {
                    // A peer's array is the authoritative set of markers it holds.
                    if (!HaulingPointIndex.Current.TryAt(point.Cell, out var existing) || existing != point)
                        HaulingPointIndex.Current.Unregister(existing);
                }
                HaulingPointIndex.Current.RegisterIfFree(point);
            }
        }
    }
}

namespace ONI_Together.Networking
{
    public enum PacketSendMode { Reliable }

    public static class Extensions
    {
        public static int GetNetId(this MonoBehaviour behaviour) => behaviour.NetId;
    }

    public static class PacketSender
    {
        public static void SendToHost(IPacket packet, PacketSendMode mode) => throw new NotSupportedException();
        public static void SendToAllClients(IPacket packet, PacketSendMode mode) => throw new NotSupportedException();
        public static void SendToHost(object packet, PacketSendMode mode) => throw new NotSupportedException();
        public static void SendToAllClients(IPacket packet) => throw new NotSupportedException();
        public static void SendToAllOtherPeers(object packet) => throw new NotSupportedException();
        public static void SendToAllOtherPeers(IPacket packet) => throw new NotSupportedException();
    }
}

namespace ONI_Together.Networking.Packets.World
{
    public enum BuildingConfigType : byte { Float, String = 4 }
    public class BuildingConfigPacket(int cell, int id, string tag, bool add = true) : IPacket
    {
        public int Cell = cell;
        public int NetId = id;
        public int ConfigHash = (add ? "StorageFilterAdd" : "StorageFilterRemove").GetHashCode();
        public BuildingConfigType ConfigType = BuildingConfigType.String;
        public string StringValue = tag;
        public void OnDispatched() => throw new NotSupportedException();
        public void Serialize(BinaryWriter writer) => throw new NotSupportedException();
        public void Deserialize(BinaryReader reader) => throw new NotSupportedException();
    }
}

namespace ONI_Together.Networking.Packets.World.Buildings
{
    public class UserNameableChangePacket(int netId, string newName) : IPacket
    {
        public int NetId = netId;
        public string NewName = newName;
        public void OnDispatched() => throw new NotSupportedException();
        public void Serialize(BinaryWriter writer) => throw new NotSupportedException();
        public void Deserialize(BinaryReader reader) => throw new NotSupportedException();
    }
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

        public static Action OnSend;
        public static void SendToHost(IPacket packet, PacketSendMode mode)
        {
            Pending.Enqueue((1, packet));
            OnSend?.Invoke();
        }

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
        public readonly MethodInfo Method;
        public HarmonyMethod(MethodInfo method) => Method = method ?? throw new ArgumentNullException(nameof(method));
        public HarmonyMethod(Type type, string name) : this(type.GetMethod(name)) { }
    }

    public sealed class Harmony
    {
        public readonly Dictionary<MethodBase, (MethodInfo Prefix, MethodInfo Postfix, MethodInfo Finalizer)> Patches = [];
        public void Patch(MethodBase original, HarmonyMethod prefix = null,
            HarmonyMethod postfix = null, HarmonyMethod finalizer = null)
            => Patches.Add(original, (prefix?.Method, postfix?.Method, finalizer?.Method));
    }

    public static class AccessTools
    {
        public static Type TypeByName(string name) => typeof(AccessTools).Assembly.GetType(name);

        public static MethodInfo Method(Type type, string name, Type[] parameters = null)
            => parameters == null ? type.GetMethod(name) : type.GetMethod(name,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static,
                null, parameters, null);
    }

    public sealed class Traverse(object instance, FieldInfo field = null)
    {
        public static Traverse Create(object instance) => new(instance);
        public Traverse Field(string name) => new(instance, instance.GetType().GetField(name));
        public T GetValue<T>() => (T)field.GetValue(instance);
    }
}
