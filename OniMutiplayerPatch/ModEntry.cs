using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KMod;
using UnityEngine;

namespace OniMutiplayerPatch
{
    public sealed class ModEntry : UserMod2
    {
        private const string TargetVersion = "0.8.2-alpha";

        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<Mod> mods)
        {
            base.OnAllModsLoaded(harmony, mods);
            var upstream = Array.Find(AppDomain.CurrentDomain.GetAssemblies(),
                assembly => assembly.GetName().Name == "ONI_Together");
            Initialize(harmony, upstream);
        }

        internal static void Initialize(Harmony harmony, Assembly upstream)
        {
            if (upstream == null) return;
            var version = UpstreamVersion(upstream);
            if (version != TargetVersion)
            {
                Debug.Log("[OniMutiplayerPatch] ONI Together " + version +
                    " is not supported (requires " + TargetVersion + "); patch inactive");
                return;
            }

            try
            {
                MP.Bind(upstream);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OniMutiplayerPatch] MultiplayerSession.InActiveSession unavailable: " + e);
                return;
            }

            Install("BuildTool.TryBuild", () => BuildOrders.Install(harmony, upstream));
            Install("WorldUpdatePacket.OnDispatched", () => TileUpdates.Install(harmony, upstream));
            Install("SingleSliderSideScreen.SetTarget", () => SideScreens.Install(harmony, upstream, typeof(SingleSliderSideScreen)));
            Install("IntSliderSideScreen.SetTarget", () => SideScreens.Install(harmony, upstream, typeof(IntSliderSideScreen)));
            Install("SingleCheckboxSideScreen.SetTarget", () => SideScreens.Install(harmony, upstream, typeof(SingleCheckboxSideScreen)));
        }

        private static string UpstreamVersion(Assembly upstream)
        {
            var info = upstream.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (string.IsNullOrEmpty(info)) return "unknown";
            int metadata = info.IndexOf('+');
            return metadata >= 0 ? info.Substring(0, metadata) : info;
        }

        private static void Install(string target, System.Action patch)
        {
            try
            {
                patch();
                Debug.Log("[OniMutiplayerPatch] " + target + " installed");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OniMutiplayerPatch] skipped " + target + ": " + e);
            }
        }
    }

    internal static class MP
    {
        private static Func<bool> active;

        internal static void Bind(Assembly upstream)
        {
            var session = upstream.GetType("ONI_Together.Networking.MultiplayerSession", true);
            var getter = session.GetProperty("InActiveSession", BindingFlags.Public | BindingFlags.Static)?.GetMethod
                ?? throw new MissingMemberException(session.FullName, "InActiveSession");
            active = (Func<bool>)getter.CreateDelegate(typeof(Func<bool>));
        }

        internal static bool InSession
        {
            get
            {
                try { return active?.Invoke() == true; }
                catch (Exception e)
                {
                    active = null;
                    Debug.LogWarning("[OniMutiplayerPatch] session check failed, disabling fixes: " + e);
                    return false;
                }
            }
        }
    }
}
