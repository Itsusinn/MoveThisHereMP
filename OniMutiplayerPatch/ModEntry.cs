using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using KMod;
using UnityEngine;

namespace OniMutiplayerPatch
{
    public sealed class ModEntry : UserMod2
    {
        internal const string TargetVersion = "0.9.1-alpha";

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
                CompatibilityWarning.Show(version);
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

            Install("SingleSliderSideScreen.SetTarget", () => SideScreens.Install(harmony, upstream, typeof(SingleSliderSideScreen)));
            Install("IntSliderSideScreen.SetTarget", () => SideScreens.Install(harmony, upstream, typeof(IntSliderSideScreen)));
            Install("SingleCheckboxSideScreen.SetTarget", () => SideScreens.Install(harmony, upstream, typeof(SingleCheckboxSideScreen)));
        }

        internal static string VersionFromModInfo(string path)
        {
            try
            {
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (!line.StartsWith("version:", StringComparison.OrdinalIgnoreCase)) continue;
                    string value = line.Substring("version:".Length).Trim().Trim('"', '\'');
                    if (value.Length > 0) return value;
                }
            }
            catch (Exception) { }
            return null;
        }

        private static string UpstreamVersion(Assembly upstream)
        {
            // The Workshop package labels itself 0.9.1-alpha in mod_info.yaml while
            // its DLL was built before the version bump (0.9-alpha+<commit>).
            try
            {
                string location = upstream.Location;
                if (!string.IsNullOrEmpty(location))
                {
                    string version = VersionFromModInfo(Path.Combine(Path.GetDirectoryName(location), "mod_info.yaml"));
                    if (version != null) return version;
                }
            }
            catch (Exception) { }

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
