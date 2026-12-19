using System;
using System.Reflection;

namespace MoveThisHere.Multiplayer
{
	internal static class UpstreamPacketSender
	{
		internal static MethodInfo Resolve(Type packetType)
		{
			// Shared.IPacket can be embedded in more than one assembly. Use the
			// interface implemented by the actual packet, not the API's copy.
			var packet = packetType.GetInterface("ONI_Together.Networking.Packets.Architecture.IPacket");
			var sender = packetType.Assembly.GetType("ONI_Together.Networking.PacketSender");
			var send = packet == null || sender == null ? null :
				sender.GetMethod("SendToAllOtherPeers", BindingFlags.Public | BindingFlags.Static,
					null, new[] { packet }, null);
			if (send == null || send.IsGenericMethod || send.ReturnType != typeof(void)
				|| send.GetParameters()[0].ParameterType != packet)
				throw new MissingMethodException("PacketSender", "SendToAllOtherPeers(IPacket)");
			return send;
		}
	}
}
