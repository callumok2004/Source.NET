using Game.Mounts.Games;

using Source.Common.Filesystem;

using Steamworks;

namespace Game.Mounts;

public static class GameMounts
{
	public static GameMount? Active;

	public static readonly GameMount[] List = [
		new() { AppID = (AppId_t)220, Title = "Half-Life 2 & Episodes", Folder = "hl2", Retail = true, Bundled = true, ExtraFolders = ["episodic", "ep2", "lostcoast"] },
		new() { AppID = (AppId_t)240, Title = "Counter-Strike: Source", Folder = "cstrike", Retail = true, Bundled = true },
		new() { AppID = (AppId_t)440, Title = "Team Fortress 2", Folder = "tf", Retail = true },
		new() { AppID = (AppId_t)300, Title = "Day of Defeat: Source", Folder = "dod", Retail = true },
		new() { AppID = (AppId_t)320, Title = "Half-Life 2: Deathmatch", Folder = "hl2mp", Retail = true },
		new() { AppID = (AppId_t)280, Title = "Half-Life: Source", Folder = "hl1", Retail = true },
		new() { AppID = (AppId_t)360, Title = "Half-Life Deathmatch: Source", Folder = "hl1mp", Retail = true, ExtraFolders = ["hl1"] },
		new() { AppID = (AppId_t)22208, Title = "Zeno Clash (Model Pack)", Folder = "zeno_clash" },
		new() { AppID = (AppId_t)400, Title = "Portal", Folder = "portal", Retail = true },
		new() { AppID = (AppId_t)17530, Title = "D.I.P.R.I.P.", Folder = "diprip" },
		new() { AppID = (AppId_t)17500, Title = "Zombie Panic! Source", Folder = "zps", ExtraFolders = ["vpks"] },
		new() { AppID = (AppId_t)17570, Title = "Pirates, Vikings and Knights II", Folder = "pvkii" },
		new() { AppID = (AppId_t)17580, Title = "Dystopia", Folder = "dystopia" },
		new() { AppID = (AppId_t)17700, Title = "Insurgency (Source Mod)", Folder = "insurgency" },
		new() { AppID = (AppId_t)222880, Title = "Insurgency (Standalone)", Folder = "insurgency" },
		new() { AppID = (AppId_t)17510, Title = "Age of Chivalry", Folder = "ageofchivalry" },
		new() { AppID = (AppId_t)550, Title = "Left 4 Dead 2", Folder = "left4dead2", Retail = true, ExtraFolders = ["left4dead2_dlc1", "left4dead2_dlc2", "left4dead2_dlc3", "update"] },
		new() { AppID = (AppId_t)500, Title = "Left 4 Dead", Folder = "left4dead", Retail = true, ExtraFolders = ["left4dead_dlc3"] },
		new() { AppID = (AppId_t)620, Title = "Portal 2", Folder = "portal2", Retail = true, ExtraFolders = ["portal2_dlc1", "portal2_dlc2"] },
		new() { AppID = (AppId_t)630, Title = "Alien Swarm", Folder = "swarm", Retail = true },
		new() { AppID = (AppId_t)17710, Title = "Nuclear Dawn", Folder = "nucleardawn", Retail = true },
		new() { AppID = (AppId_t)70000, Title = "Dino D-Day", Folder = "dinodday", Retail = true },
		new() { AppID = (AppId_t)4465480, Title = "Counter-Strike: GO", Folder = "csgo", Retail = true },
		new() { AppID = (AppId_t)225600, Title = "Blade Symphony", Folder = "berimbau", Retail = true },
		Infra.Mount,
		new() { AppID = (AppId_t)265630, Title = "Fistful of Frags", Folder = "fof", Retail = true },
		new() { AppID = (AppId_t)221910, Title = "The Stanley Parable", Folder = "thestanleyparable" },
		new() { AppID = (AppId_t)1224600, Title = "G String Game", Folder = "gstringv2", Retail = true },
		new() { AppID = (AppId_t)1786950, Title = "Klaus Veen's Treason", Folder = "treason", Retail = true },
		new() { AppID = (AppId_t)1012110, Title = "Military Conflict: Vietnam", Folder = "vietnam", Retail = true, ExtraFolders = ["gmod"] },
		new() { AppID = (AppId_t)362890, Title = "Black Mesa", Folder = "bms", Retail = true },
	];

	public static BSPProfile FindBSPProfile(IFileSystem fileSystem, ReadOnlySpan<char> mapPath) {
		foreach (GameMount mount in List) {
			if (mount.BSP != BSPProfile.Default && fileSystem.FileExists(mapPath, mount.Folder))
				return mount.BSP;
		}

		return BSPProfile.Default;
	}

	public static GameMount? FindMapMount(IFileSystem fileSystem, ReadOnlySpan<char> mapPath) {
		foreach (GameMount mount in List) {
			if (fileSystem.FileExists(mapPath, mount.Folder))
				return mount;
		}

		return null;
	}
}
