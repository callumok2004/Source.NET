using CommunityToolkit.HighPerformance;

using Game.Mounts;

using Source.Common.Filesystem;
using Source.Common.Formats.Keyvalues;
using Source.Common.GarrysMod;
using Source.Common.Steam;

using Steamworks;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Source.Filesystem.GarrysMod;

public class GameDepotSystem : GameDepot.System
{
	readonly List<IGameDepotSystem.Information> Games = [];
	readonly Dictionary<UtlSymId_t, int> GamesNameLUT = [];

	void MountGame(ref IGameDepotSystem.Information game) {
		if (game.Mounted || !game.Installed) return;
		Msg($"Mounting game '{game.Title}' ({game.Folder}, {(uint)game.AppID})\n");
		SteamApps.GetAppInstallDir(game.AppID, out string dir, MAX_PATH);
		foreach (string extra in game.ExtraFolders)
			MountContentDir(Path.Combine(dir, extra), game.Folder);
		MountContentDir(Path.Combine(dir, game.Folder), game.Folder);
		game.Mounted = true;
	}

	void UnmountGame(ref IGameDepotSystem.Information game) {
		if (!game.Mounted) return;
		SteamApps.GetAppInstallDir(game.AppID, out string dir, MAX_PATH);
		foreach (string extra in game.ExtraFolders)
			UnmountContentDir(Path.Combine(dir, extra), game.Folder);
		UnmountContentDir(Path.Combine(dir, game.Folder), game.Folder);
		game.Mounted = false;
	}

	static string FallbackVPK(string folder) => Path.Combine(AppContext.BaseDirectory, "sourceengine", $"content_{folder}_dir.vpk");

	static void MountFallback(ref IGameDepotSystem.Information game) {
		string vpk = FallbackVPK(game.Folder);
		if (!File.Exists(vpk)) return;
		Msg($"Mounting game '{game.Title}' as fallback ({game.Folder}, {(uint)game.AppID})\n");
		g_FullFileSystem.AddSearchPath(vpk, "GAME", groupName: PathGroupName.GameContent);
		g_FullFileSystem.AddSearchPath(vpk, game.Folder, groupName: PathGroupName.GameContent);
		g_FullFileSystem.MarkPathIDByRequestOnly(game.Folder, true);
	}

	static void UnmountFallback(ref IGameDepotSystem.Information game) {
		string vpk = FallbackVPK(game.Folder);
		if (!File.Exists(vpk)) return;
		g_FullFileSystem.RemoveSearchPath(vpk, "GAME");
		g_FullFileSystem.RemoveSearchPath(vpk, game.Folder);
	}

	static void MountContentDir(string absDir, ReadOnlySpan<char> mountID) {
		if (!Directory.Exists(absDir)) return;
		foreach (string vpk in Directory.EnumerateFiles(absDir, "*_dir.vpk")) {
			g_FullFileSystem.AddSearchPath(vpk, "GAME", groupName: PathGroupName.GameContent);
			g_FullFileSystem.AddSearchPath(vpk, mountID, groupName: PathGroupName.GameContent);
		}
		g_FullFileSystem.AddSearchPath(absDir, "GAME", groupName: PathGroupName.GameContent);
		g_FullFileSystem.AddSearchPath(absDir, mountID, groupName: PathGroupName.GameContent);
	}

	static void UnmountContentDir(string absDir, ReadOnlySpan<char> mountID) {
		if (!Directory.Exists(absDir)) return;
		foreach (string vpk in Directory.EnumerateFiles(absDir, "*_dir.vpk")) {
			g_FullFileSystem.RemoveSearchPath(vpk, "GAME");
			g_FullFileSystem.RemoveSearchPath(vpk, mountID);
		}
		g_FullFileSystem.RemoveSearchPath(absDir, "GAME");
		g_FullFileSystem.RemoveSearchPath(absDir, mountID);
	}


	public void Clear() {
		Games.Clear();
		GamesNameLUT.Clear();
	}

	public List<IGameDepotSystem.Information> GetList() => Games;

	public void MarkGameAsMounted(ReadOnlySpan<char> folder) {
		Span<IGameDepotSystem.Information> games = Games.AsSpan();
		for (int i = 0; i < games.Length; i++) {
			ref IGameDepotSystem.Information game = ref games[i];
			if (folder.SequenceEqual(game.Folder)) {
				game.Mounted = true;
				break;
			}
		}

		Save();
	}

	public void MountAsMapFix(AppId_t appID) {
		// todo
		// This almost certainly is a per-map-latch thing im guessing for specific maps needing content
	}

	public void MountCurrentGame(ReadOnlySpan<char> game) { } // todo
	public void Refresh() {
		UnmountAll();
		Clear();
		LoadGameList();
		LoadMountPrefs();

		Span<IGameDepotSystem.Information> games = Games.AsSpan();
		for (int i = 0; i < games.Length; i++) {
			ref IGameDepotSystem.Information game = ref games[i];
			if (game.Enabled)
				MountGame(ref game);
		}

		for (int i = 0; i < games.Length; i++) {
			ref IGameDepotSystem.Information game = ref games[i];
			if (!game.Mounted && game.Bundled)
				MountFallback(ref game);
		}
	}

	private void LoadMountPrefs() {
		KeyValues gamedepotsystem = new("gamedepotsystem");
		if (!gamedepotsystem.LoadFromFile(g_FullFileSystem, "cfg/mountdepots.txt", "DEFAULT_WRITE_PATH")) {
			Save();
			return;
		}

		Span<IGameDepotSystem.Information> games = Games.AsSpan();
		for (int i = 0; i < games.Length; i++)
			games[i].Enabled = false;

		foreach (KeyValues enabledGame in gamedepotsystem) {
			for (int i = 0; i < games.Length; i++) {
				ref IGameDepotSystem.Information game = ref games[i];
				if (strcmp(game.Folder, enabledGame.Name) == 0 && enabledGame.GetBool())
					game.Enabled = true;
			}
		}
	}

	private void LoadGameList() {
#if SWDS

#else
		Games.Clear();

		foreach (GameMount game in GameMounts.List) {
			bool owned = SteamApps.BIsSubscribedApp(game.AppID);
			bool installed = owned && SteamApps.BIsAppInstalled(game.AppID) && SteamApps.GetAppInstallDir(game.AppID, out string dir, MAX_PATH) != 0 && dir.Length != 0;
			Games.Add(new IGameDepotSystem.Information {
				AppID = game.AppID,
				Title = game.Title,
				Folder = game.Folder,
				Enabled = game.Mount,
				Retail = game.Retail,
				Bundled = game.Bundled,
				ExtraFolders = [.. game.ExtraFolders],
				Owned = owned,
				Installed = installed
			});

			GamesNameLUT[game.Folder.Hash()] = Games.Count - 1;
		}
#endif
	}

	private void UnmountAll() {
		Span<IGameDepotSystem.Information> games = Games.AsSpan();
		for (int i = 0; i < games.Length; i++) {
			ref IGameDepotSystem.Information game = ref games[i];
			if (game.Mounted)
				UnmountGame(ref game);
			else if (game.Bundled)
				UnmountFallback(ref game);
		}
	}

	public void Save() {
		KeyValues gamedepotsystem = new("gamedepotsystem");

		Span<IGameDepotSystem.Information> games = Games.AsSpan();
		for (int i = 0; i < games.Length; i++) {
			ref IGameDepotSystem.Information game = ref games[i];
			if (game.Enabled)
				gamedepotsystem.SetInt(game.Folder, 1);
		}

		if (!gamedepotsystem.WriteToFile(g_FullFileSystem, "cfg/mountdepots.txt", "DEFAULT_WRITE_PATH"))
			Warning("Could not save cfg/mountdepots.txt!\n");
	}

	public void SetMount(AppId_t appID, bool shouldMount) {
		Span<IGameDepotSystem.Information> games = Games.AsSpan();
		for (int i = 0; i < games.Length; i++) {
			ref IGameDepotSystem.Information game = ref games[i];
			if (game.AppID != appID)
				continue;

			game.Enabled = shouldMount;
			if (shouldMount)
				MountGame(ref game);
			else
				UnmountGame(ref game);

			break;
		}

		Save();
	}
}
