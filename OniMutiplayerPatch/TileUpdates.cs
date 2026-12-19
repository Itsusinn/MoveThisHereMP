using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace OniMutiplayerPatch
{
    /// <summary>
    /// WorldUpdateBatcher can deliver the gas sampled between removing the old
    /// tile and finishing its replacement after BuildCompletePacket. 0.8.2
    /// protects foundations from solid updates only. Gas makes the new tile's
    /// SimCellOccupier destroy it. Actual removals have their own building packet.
    /// </summary>
    internal static class TileUpdates
    {
        internal static void Install(Harmony harmony, Assembly upstream)
        {
            var packet = upstream.GetType("ONI_Together.Networking.Packets.World.WorldUpdatePacket", true);
            var target = packet.GetMethod("OnDispatched", Type.EmptyTypes)
                ?? throw new MissingMethodException(packet.FullName, "OnDispatched");
            harmony.Patch(target, transpiler: new HarmonyMethod(typeof(TileUpdates), nameof(Transpile)));
        }

        // Redirect only this packet's write. Vanilla sim calls and other mods
        // still use the original ModifyCell without a per-cell Harmony hook.
        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var wrapper = typeof(TileUpdates).GetMethod(nameof(ApplyCell), BindingFlags.NonPublic | BindingFlags.Static);
            var signature = Array.ConvertAll(wrapper.GetParameters(), p => p.ParameterType);
            var original = typeof(SimMessages).GetMethod(nameof(SimMessages.ModifyCell), signature);
            bool found = false;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call && original != null && original.Equals(instruction.operand))
                {
                    instruction.operand = wrapper;
                    found = true;
                }
                yield return instruction;
            }
            if (!found)
                Debug.LogWarning("[OniMutiplayerPatch] WorldUpdatePacket.OnDispatched no longer calls SimMessages.ModifyCell");
        }

        internal static void ApplyCell(int cell, ushort element, float temperature, float mass, byte disease,
            int count, SimMessages.ReplaceType mode, bool displace, int callback)
        {
            if (MP.InSession && Grid.IsValidCell(cell) && mode == SimMessages.ReplaceType.Replace)
            {
                var tile = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
                if (tile != null && tile.GetComponent<BuildingComplete>()?.Def?.PrefabID == TileConfig.ID
                    && tile.GetComponent<SimCellOccupier>()?.doReplaceElement == true)
                    return;
            }
            SimMessages.ModifyCell(cell, element, temperature, mass, disease, count, mode, displace, callback);
        }
    }
}
