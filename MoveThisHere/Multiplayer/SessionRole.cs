namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Which side of the authority model this peer is on. Branch on this
	/// (via <see cref="MP.Role"/>) instead of re-deriving it from InSession and
	/// IsHost, so every path agrees on who drops items and who only asks.
	/// </summary>
	internal enum SessionRole
	{
		/// <summary>No session (single player, or ONI Together absent): act locally, exactly like the original mod.</summary>
		Solo,
		/// <summary>Owns world changes: commits edits and removals, then broadcasts them.</summary>
		Host,
		/// <summary>Sends requests to the host and applies the host's broadcasts.</summary>
		Client,
	}
}
