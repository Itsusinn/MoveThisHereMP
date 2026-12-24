using System;
using UnityEngine;

namespace OniMutiplayerPatch
{
    /// <summary>
    /// Shows a modal warning when ONI Together is present but incompatible.
    /// ONI mods load before the main menu UI exists, so defer until the
    /// frontend canvas and screen prefabs are ready.
    /// </summary>
    internal static class CompatibilityWarning
    {
        private const string Title = "OniMutiplayerPatch";
        private static bool showing;

        internal static void Show(string version)
        {
            if (showing) return;
            string message = "ONI Together " + version + " is not supported (requires " +
                ModEntry.TargetVersion + "). OniMutiplayerPatch is inactive.";
            try
            {
                if (TryShowNow(message)) return;
                showing = true;
                var host = new GameObject("OniMutiplayerPatch_Warning");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<CompatibilityWarningBehaviour>().Message = message;
            }
            catch (Exception e)
            {
                showing = false;
                Debug.LogWarning("[OniMutiplayerPatch] could not schedule compatibility warning: " + e);
            }
        }

        private static bool TryShowNow(string message)
        {
            try
            {
                var manager = KScreenManager.Instance;
                var prefabs = ScreenPrefabs.Instance;
                var global = Global.Instance;
                if (manager == null || prefabs == null || prefabs.ConfirmDialogScreen == null ||
                    global == null || global.globalCanvas == null) return false;

                var dialog = manager.StartScreen(prefabs.ConfirmDialogScreen.gameObject, global.globalCanvas)
                    as ConfirmDialogScreen;
                if (dialog == null) return false;
                dialog.PopupConfirmDialog(message, null, null, null, null, Title,
                    STRINGS.UI.CONFIRMDIALOG.OK, null, null);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OniMutiplayerPatch] could not show compatibility warning: " + e);
                return false;
            }
        }

        internal sealed class CompatibilityWarningBehaviour : MonoBehaviour
        {
            internal string Message;

            private void Update()
            {
                if (string.IsNullOrEmpty(Message) || !TryShowNow(Message)) return;
                showing = false;
                Message = null;
                UnityEngine.Object.Destroy(gameObject);
            }
        }
    }
}
