using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OniMutiplayerPatch
{
    /// <summary>
    /// ONI Together 0.8.1/0.8.2 sends synchronously from a TryBuild postfix, even
    /// after an early return. The game passes its actual result to PostProcessBuild
    /// for queued, instant and replacement builds. Keep it through all postfixes.
    /// </summary>
    internal static class BuildOrders
    {
        [ThreadStatic] private static Attempt current;
        private static Type packet;
        private static FieldInfo cell, prefab, layer, orientation;

        internal sealed class Attempt
        {
            internal BuildTool Tool;
            internal BuildingDef Def;
            internal int Cell;
            internal Orientation Orientation;
            internal bool Placed;
        }

        internal static void Install(Harmony harmony, Assembly upstream)
        {
            packet = upstream.GetType("ONI_Together.Networking.Packets.Tools.Build.BuildPacket", true);
            cell = Field<int>(packet, "Cell");
            prefab = Field<string>(packet, "PrefabID");
            layer = Field<ObjectLayer>(packet, "ObjectLayer");
            orientation = Field<Orientation>(packet, "Orientation");

            // Use the interface implemented by this packet, even if another mod
            // ships its own copy of IPacket.
            var contract = packet.GetInterface("ONI_Together.Networking.Packets.Architecture.IPacket")
                ?? throw new TypeLoadException("BuildPacket.IPacket");
            var sender = upstream.GetType("ONI_Together.Networking.PacketSender", true);
            var send = sender.GetMethod("SendToAllOtherPeers", BindingFlags.Public | BindingFlags.Static,
                null, new[] { contract }, null);
            if (send == null || send.ReturnType != typeof(void) || send.GetParameters()[0].ParameterType != contract)
                throw new MissingMethodException(sender.FullName, "SendToAllOtherPeers(IPacket)");

            Field<BuildingDef>(typeof(BuildTool), "def");
            var build = ToolMethod("TryBuild", typeof(int));
            var result = ToolMethod("PostProcessBuild", typeof(bool), typeof(Vector3), typeof(GameObject));

            // Start tracking last. The other hooks do nothing without an attempt.
            harmony.Patch(result, prefix: new HarmonyMethod(typeof(BuildOrders), nameof(RecordResult)));
            harmony.Patch(send, prefix: new HarmonyMethod(typeof(BuildOrders), nameof(BeforeSend)));
            harmony.Patch(build, prefix: new HarmonyMethod(typeof(BuildOrders), nameof(Begin)),
                finalizer: new HarmonyMethod(typeof(BuildOrders), nameof(End)));
        }

        private static FieldInfo Field<T>(Type owner, string name)
        {
            var field = owner.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field?.FieldType != typeof(T)) throw new MissingFieldException(owner.FullName, name);
            return field;
        }

        private static MethodInfo ToolMethod(string name, params Type[] args)
        {
            var method = typeof(BuildTool).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic
                | BindingFlags.Public | BindingFlags.ExactBinding, null, args, null);
            if (method == null || method.ReturnType != typeof(void))
                throw new MissingMethodException(nameof(BuildTool), name);
            return method;
        }

        internal static void Begin(BuildTool __instance, int __0, BuildingDef ___def, out Attempt __state)
        {
            __state = current;
            current = null;
            if (!MP.InSession || __instance == null || ___def == null) return;
            current = new Attempt
            {
                Tool = __instance, Cell = __0, Def = ___def, Orientation = __instance.GetBuildingOrientation
            };
        }

        internal static void End(Attempt __state) => current = __state;

        internal static void RecordResult(BuildTool __instance, Vector3 __1, GameObject __2)
        {
            if (current != null && current.Tool == __instance && __2 != null && Grid.PosToCell(__1) == current.Cell)
                current.Placed = true;
        }

        internal static bool BeforeSend(object __0)
        {
            var attempt = current;
            if (attempt == null || attempt.Placed || __0?.GetType() != packet) return true;
            try
            {
                return (int)cell.GetValue(__0) != attempt.Cell
                    || (string)prefab.GetValue(__0) != attempt.Def.PrefabID
                    || (ObjectLayer)layer.GetValue(__0) != attempt.Def.ObjectLayer
                    || (Orientation)orientation.GetValue(__0) != attempt.Orientation;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OniMutiplayerPatch] could not read BuildPacket, forwarding: " + e);
                return true;
            }
        }
    }
}
