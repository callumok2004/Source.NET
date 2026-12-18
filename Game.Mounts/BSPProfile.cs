using Source.Common.Formats.BSP;

namespace Game.Mounts;

public class BSPProfile
{
	public static readonly BSPProfile Default = new();

	public virtual int MinVersion => BSPFileCommon.MINBSPVERSION;
	public virtual int MaxVersion => BSPFileCommon.BSPVERSION;
	public virtual bool UseV21StaticProps(int bspVersion) => bspVersion == 21;
	public virtual BSPMPrimitive[]? ReadPrimitives(ReadOnlySpan<byte> lump) => null;
	public virtual BSPDWorldLight[]? ReadWorldLights(ReadOnlySpan<byte> lump) => null;
	public bool IsValidVersion(int version) => version >= MinVersion && version <= MaxVersion;
}
