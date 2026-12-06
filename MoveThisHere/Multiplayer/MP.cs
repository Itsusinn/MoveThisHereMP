using System;
using ONI_Together_API;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Thin, null-safe wrapper around the ONI Together API.
	///
	/// Every member degrades to "single player" when ONI Together is not
	/// installed/enabled or when the API surface moved between builds - the mod
	/// must keep working in plain single player, so nothing here may throw.
	/// </summary>
	internal static class MP
	{
		private static bool _present;

		/// <summary>ONI Together is installed and enabled.</summary>
		public static bool Present
		{
			get
			{
				// MP_Mod_Info caches the type lookup itself, so re-checking is cheap.
				// Only cache a positive result: a "not yet" answer taken too early
				// must not stick for the rest of the session.
				if (_present) return true;
				try { _present = MP_Mod_Info.MultiplayerModPresent; }
				catch (Exception) { _present = false; }
				return _present;
			}
		}

		/// <summary>We are host or client in an active multiplayer session.</summary>
		public static bool InSession
		{
			get
			{
				if (!Present) return false;
				try { return SessionInfoAPI.InSession; }
				catch (Exception) { return false; }
			}
		}

		public static bool IsHost
		{
			get
			{
				if (!InSession) return false;
				try { return SessionInfoAPI.IsHost; }
				catch (Exception) { return false; }
			}
		}

		public static bool IsClient
		{
			get
			{
				if (!InSession) return false;
				try { return SessionInfoAPI.IsClient; }
				catch (Exception) { return false; }
			}
		}

		/// <summary>
		/// The single authority switch. Client means "in a session but not the host",
		/// which is what every removal and settings path has always assumed.
		/// </summary>
		public static SessionRole Role
		{
			get
			{
				if (!InSession) return SessionRole.Solo;
				if (IsHost) return SessionRole.Host;
				// Neither side confirmed (API drift): keep the old client fallback so items
				// never drop twice, but say so once instead of failing silently.
				if (!IsClient && !_warnedUnknownRole)
				{
					_warnedUnknownRole = true;
					UnityEngine.Debug.LogWarning("[MoveThisHere/MP] session reports neither host nor client; treating this peer as a client");
				}
				return SessionRole.Client;
			}
		}

		private static bool _warnedUnknownRole;

		public static ulong LocalId
		{
			get
			{
				if (!InSession) return 0UL;
				try { return SessionInfoAPI.LocalUserID; }
				catch (Exception) { return 0UL; }
			}
		}

		/// <summary>
		/// Set while we are writing values that arrived from the network, so the
		/// change notifications do not bounce straight back out again.
		/// </summary>
		public static bool Applying { get; set; }
	}
}
