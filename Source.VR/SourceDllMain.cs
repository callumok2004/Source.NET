global using static Source.VR.SourceDllMain;

using Source.Common.Filesystem;
using Source.Common.MaterialSystem;
using Source.Common.ShaderAPI;

namespace Source.VR;

[EngineComponent]
public static class SourceDllMain
{
	[Dependency] public static IFileSystem g_pFullFileSystem { get; set; } = null!;
	[Dependency] public static IMaterialSystem materials { get; set; } = null!;
	[Dependency] public static IShaderAPI shaderAPI { get; set; } = null!;
}
