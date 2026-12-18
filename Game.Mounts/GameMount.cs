using Steamworks;

using System.Numerics;

namespace Game.Mounts;

public class GameMount
{
	public required AppId_t AppID { get; init; }
	public required string Title { get; init; }
	public required string Folder { get; init; }
	public bool Mount { get; init; }
	public bool Retail { get; init; }
	public bool Bundled { get; init; }
	public string[] ExtraFolders { get; init; } = [];
	public BSPProfile BSP { get; init; } = BSPProfile.Default;
	public Vector3? PlayerView { get; init; }
	public Vector3? PlayerHullMax { get; init; }
}
