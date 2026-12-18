using Game.Mounts;

using Source;
using Source.Common;

namespace Game.Server;

public static class MountEntities
{
	static readonly Dictionary<ulong, (string Mount, IEntityFactory Factory)> Factories = [];

	public static void Link<T>(string mount, string className) where T : BaseEntity, new() => Factories[className.Hash()] = (mount, new CEntityFactory<T>());

	public static IServerNetworkable? Create(ReadOnlySpan<char> className) {
		if (Factories.Count == 0 || !Factories.TryGetValue(className.SliceNullTerminatedString().Hash(), out (string Mount, IEntityFactory Factory) entry) || entry.Mount != GameMounts.Active?.Folder)
			return null;

		return entry.Factory.Create(className);
	}
}
