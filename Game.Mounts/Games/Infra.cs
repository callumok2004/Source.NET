using Source.Common.Formats.BSP;

using Steamworks;

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Game.Mounts.Games;

public static class Infra
{
	struct DPrimitive
	{
		public byte Type;
		public uint FirstIndex;
		public uint IndexCount;
		public ushort FirstVert;
		public ushort VertCount;
	}

	struct DWorldLight
	{
		public Vector3 Origin;
		public Vector3 Intensity;
		public Vector3 Normal;
		public Vector3 ShadowCastOffset;
		public int Cluster;
		public EmitType Type;
		public int Style;
		public float StopDot;
		public float StopDot2;
		public float Exponent;
		public float Radius;
		public float ConstantAttn;
		public float LinearAttn;
		public float QuadraticAttn;
		public DWorldLightFlags Flags;
		public int TexInfo;
		public int Owner;
	}

	class Map : BSPProfile
	{
		public override int MaxVersion => 22;
		public override bool UseV21StaticProps(int bspVersion) => true;

		public override BSPMPrimitive[]? ReadPrimitives(ReadOnlySpan<byte> lump) {
			if (lump.Length % Unsafe.SizeOf<DPrimitive>() != 0)
				return null;

			ReadOnlySpan<DPrimitive> inPrims = MemoryMarshal.Cast<byte, DPrimitive>(lump);
			BSPMPrimitive[] outPrims = new BSPMPrimitive[inPrims.Length];
			for (int i = 0; i < inPrims.Length; i++) {
				ref readonly DPrimitive inPrim = ref inPrims[i];
				ref BSPMPrimitive outPrim = ref outPrims[i];
				outPrim.Type = (BSPPrimType)inPrim.Type;
				outPrim.FirstIndex = (int)inPrim.FirstIndex;
				outPrim.IndexCount = (int)inPrim.IndexCount;
				outPrim.FirstVert = inPrim.FirstVert;
				outPrim.VertCount = inPrim.VertCount;
			}

			return outPrims;
		}

		public override BSPDWorldLight[]? ReadWorldLights(ReadOnlySpan<byte> lump) {
			if (lump.Length % Unsafe.SizeOf<DWorldLight>() != 0)
				return null;

			ReadOnlySpan<DWorldLight> inLights = MemoryMarshal.Cast<byte, DWorldLight>(lump);
			BSPDWorldLight[] outLights = new BSPDWorldLight[inLights.Length];
			for (int i = 0; i < inLights.Length; i++) {
				ref readonly DWorldLight inLight = ref inLights[i];
				ref BSPDWorldLight outLight = ref outLights[i];
				outLight.Origin = inLight.Origin;
				outLight.Intensity = inLight.Intensity;
				outLight.Normal = inLight.Normal;
				outLight.Cluster = inLight.Cluster;
				outLight.Type = inLight.Type;
				outLight.Style = inLight.Style;
				outLight.StopDot = inLight.StopDot;
				outLight.StopDot2 = inLight.StopDot2;
				outLight.Exponent = inLight.Exponent;
				outLight.Radius = inLight.Radius;
				outLight.ConstantAttn = inLight.ConstantAttn;
				outLight.LinearAttn = inLight.LinearAttn;
				outLight.QuadraticAttn = inLight.QuadraticAttn;
				outLight.Flags = inLight.Flags;
				outLight.TexInfo = inLight.TexInfo;
				outLight.Owner = inLight.Owner;
			}

			return outLights;
		}
	}

	public static readonly GameMount Mount = new() { AppID = (AppId_t)251110, Title = "INFRA", Folder = "infra", Retail = true, BSP = new Map(), PlayerView = new(0, 0, 60), PlayerHullMax = new(16, 16, 60) };
}
