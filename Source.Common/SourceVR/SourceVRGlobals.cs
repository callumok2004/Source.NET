namespace Source.Common.SourceVR;

public static class SourceVRGlobals
{
	public static ISourceVirtualReality? g_pSourceVR;
	public static bool UseVR() => g_pSourceVR != null && g_pSourceVR.ShouldRunInVR();

	public static bool ShouldForceVRActive() => g_pSourceVR != null && g_pSourceVR.ShouldForceVRMode();
}
