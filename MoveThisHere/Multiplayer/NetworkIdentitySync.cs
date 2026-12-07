using System;
using System.Reflection;
using HarmonyLib;
using ONI_Together_API.Networking;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together's NetworkIdentity is internal to its assembly and its NetId is
	/// a public field on that internal type, so resolve it by name instead of
	/// referencing it. The API only offers lookup; overriding goes through the
	/// component's own OverrideNetId, which also fixes the registry.
	/// </summary>
	internal sealed class NetworkIdentitySync : IItemNetIds
	{
		private const string TypeName = "ONI_Together.Networking.Components.NetworkIdentity";

		private static bool reported;

		private readonly Type identityType;
		private readonly FieldInfo netIdField;
		private readonly MethodInfo overrideMethod;

		private NetworkIdentitySync(Type identityType, FieldInfo netIdField, MethodInfo overrideMethod)
		{
			this.identityType = identityType;
			this.netIdField = netIdField;
			this.overrideMethod = overrideMethod;
		}

		internal static IItemNetIds TryCreate()
		{
			try
			{
				var type = AccessTools.TypeByName(TypeName);
				if (type == null) return Disable("network identity type not found");

				var field = type.GetField("NetId", BindingFlags.Public | BindingFlags.Instance);
				if (field == null) return Disable("NetId field not found");

				var method = type.GetMethod("OverrideNetId", new[] { typeof(int) });
				if (method == null) return Disable("OverrideNetId method not found");

				return new NetworkIdentitySync(type, field, method);
			}
			catch (Exception e)
			{
				return Disable(e.Message);
			}
		}

		private static IItemNetIds Disable(string reason)
		{
			Fail(reason);
			return null;
		}

		/// <summary>
		/// Upstream drift is loud (an error, not a warning) but still a fallback:
		/// throwing here would take the whole mod, and with it the game, down.
		/// </summary>
		private static void Fail(string reason)
		{
			if (reported) return;
			reported = true;
			Debug.LogError("[MoveThisHere/MP] item NetId sync disabled: " + reason);
		}

		public int Get(GameObject go)
		{
			if (go == null) return 0;
			try
			{
				var component = go.GetComponent(identityType);
				return component == null ? 0 : (int)netIdField.GetValue(component);
			}
			catch (Exception e)
			{
				Fail("read failed: " + e.Message);
				return 0;
			}
		}

		public bool Set(GameObject go, int netId)
		{
			if (go == null || netId == 0) return false;

			try
			{
				var component = go.GetComponent(identityType) ?? go.AddComponent(identityType);
				if (component == null) return false;
				if ((int)netIdField.GetValue(component) == netId) return true;

				overrideMethod.Invoke(component, new object[] { netId });
				return true;
			}
			catch (Exception e)
			{
				Fail("override failed: " + e.Message);
				return false;
			}
		}

		public GameObject Find(int netId)
		{
			if (netId == 0) return null;
			return NetworkIdentityRegistryAPI.TryGet(netId, out var go) ? go : null;
		}
	}
}
