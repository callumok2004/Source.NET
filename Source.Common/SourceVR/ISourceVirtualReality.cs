using Source.Common.MaterialSystem;

using System.Numerics;

namespace Source.Common.SourceVR;

public struct VRRect
{
	public int X;
	public int Y;
	public int Width;
	public int Height;
}

public enum VREye
{
	Left = 0,
	Right
}

public enum WhichRenderTarget
{
	Color = 0,
	Depth
}

public interface ISourceVirtualReality
{
	public const string SOURCE_VIRTUAL_REALITY_INTERFACE_VERSION = "SourceVirtualReality001";

	bool Init();
	void Shutdown();

	bool ShouldRunInVR();
	bool IsHmdConnected();
	void GetViewportBounds(VREye eye, out int x, out int y, out int width, out int height);
	bool DoDistortionProcessing(VREye eye);
	bool CompositeHud(VREye eye, ReadOnlySpan<float> ndcHudBounds, bool doUndistort, bool blackout, bool translucent);

	Matrix4x4 GetMideyePose();
	bool SampleTrackingState(float playerGameFov, float predictionSeconds);

	bool GetDisplayBounds(out VRRect rect);
	bool GetEyeProjectionMatrix(out Matrix4x4 result, VREye eye, float zNear, float zFar, float fovScale);
	Matrix4x4 GetMidEyeFromEye(VREye eye);
	uint GetVRModeAdapter();

	bool WillDriftInYaw();

	void CreateRenderTargets(IMaterialSystem materialSystem);
	void ShutdownRenderTargets();
	ITexture? GetRenderTarget(VREye eye, WhichRenderTarget which);
	void GetRenderTargetFrameBufferDimensions(out int width, out int height);

	bool Activate();
	void Deactivate();

	bool ShouldForceVRMode();
	void SetShouldForceVRMode();
}
