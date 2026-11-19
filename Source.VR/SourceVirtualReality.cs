using Source.Common;
using Source.Common.Bitmap;
using Source.Common.Commands;
using Source.Common.Formats.Keyvalues;
using Source.Common.MaterialSystem;
using Source.Common.Mathematics;
using Source.Common.SourceVR;
using Source.MaterialSystem;

using System.Numerics;

using Valve.VR;

namespace Source.VR;

public class SourceVirtualReality : ISourceVirtualReality
{
	public static SourceVirtualReality g_SourceVirtualReality = null!;

	const int BASE_WIDTH = 640;
	const int BASE_HEIGHT = 480;

	[ConCommand(helpText: "Sets the current HMD position as the zero point")]
	static void vr_reset_home_pos() => g_SourceVirtualReality.AcquireNewZeroPose();

	[ConCommand(helpText: "Reinitializes HMD tracking")]
	static void vr_track_reinit() {
		if (g_SourceVirtualReality.ResetTracking())
			Warning("Can't reset HMD tracker");
	}

	static readonly ConVar vr_distortion_enable = new("vr_distortion_enable", "1");

	bool Active;
	bool ShouldForceVRModeValue;
	bool UsingOffscreenRenderTargetValue;
	readonly TextureReference StereoGuiTexture = new();
	readonly TextureReference PredistortRT = new();
	readonly TextureReference PredistortRTDepth = new();
	readonly MaterialReference WarpMaterial = new();
	readonly MaterialReference HUDMaterial = new();
	readonly MaterialReference MirrorMaterial = new();
	readonly MaterialReference InWorldUIMaterial = new();
	readonly MaterialReference InWorldUIOpaqueMaterial = new();
	readonly MaterialReference BlackMaterial = new();

	CVRSystem? Hmd;

	bool HaveValidPose;
	Matrix4x4 ZeroFromHeadPose;

	readonly TrackedDevicePose_t[] RenderPoses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
	readonly TrackedDevicePose_t[] GamePoses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];

	public SourceVirtualReality() {
		g_SourceVirtualReality = this;

		Active = false;
		ShouldForceVRModeValue = false;
		UsingOffscreenRenderTargetValue = false;
		Hmd = null;
		HaveValidPose = false;
	}

	public bool Init() {
		MathLib.Init(IMaterialSystem.GAMMA, IMaterialSystem.TEXGAMMA, 0.0f, (int)IMaterialSystem.OVERBRIGHT);
		return true;
	}

	public void Shutdown() {
		if (Hmd != null)
			OpenVR.Shutdown();
	}

	public bool ShouldRunInVR() => Active && Hmd != null;

	public bool IsHmdConnected() => EnsureOpenVRInited();

	public bool GetDisplayBounds(out VRRect rect) {
		rect = default;
		return false;
	}

	public void CreateRenderTargets(IMaterialSystem materialSystem) {
		if (Hmd == null || !Active)
			return;

		StereoGuiTexture.Init(materials.CreateNamedRenderTargetTextureEx2("_rt_gui", BASE_WIDTH, BASE_HEIGHT, RenderTargetSizeMode.Offscreen, materials.GetBackBufferFormat(), MaterialRenderTargetDepth.Shared, TextureFlags.ClampS | TextureFlags.ClampT, CreateRenderTargetFlags.HDR));

		KeyValues keyValues = new("UnlitGeneric");
		keyValues.SetString("$basetexture", "_rt_gui");
		keyValues.SetInt("$translucent", 1);
		keyValues.SetInt("$ignorez", 1);
		keyValues.SetInt("$nofog", 1);
		keyValues.SetInt("$no_fullbright", 1);
		keyValues.SetInt("$nocull", 1);
		HUDMaterial.Init("__vr_hud", "Other", keyValues);

		if (UsingOffscreenRenderTarget()) {
			uint width = 0, height = 0;
			Hmd.GetRecommendedRenderTargetSize(ref width, ref height);

			PredistortRT.Init(materialSystem.CreateNamedRenderTargetTextureEx2("_rt_vr_predistort", (int)width, (int)height, RenderTargetSizeMode.Literal, ImageFormat.RGBA8888, MaterialRenderTargetDepth.Separate, TextureFlags.RenderTarget | TextureFlags.NoMip, 0));
			PredistortRTDepth.Init(materialSystem.CreateNamedRenderTargetTextureEx2("_rt_vr_predistort_depth", (int)width, (int)height, RenderTargetSizeMode.Literal, ImageFormat.NV_DST24, MaterialRenderTargetDepth.None, TextureFlags.ClampS | TextureFlags.ClampT | TextureFlags.NoMip, 0));

			KeyValues mirrorKeyValues = new("UnlitGeneric");
			mirrorKeyValues.SetString("$basetexture", "_rt_vr_predistort");
			mirrorKeyValues.SetInt("$ignorez", 1);
			mirrorKeyValues.SetInt("$nofog", 1);
			mirrorKeyValues.SetInt("$no_fullbright", 1);
			mirrorKeyValues.SetInt("$nocull", 1);
			MirrorMaterial.Init("__vr_mirror", "Other", mirrorKeyValues);
		}
	}

	void MirrorEye() {
		ITexture? texture = PredistortRT.Get();
		IMaterial? mirrorMaterial = MirrorMaterial.Get();
		if (texture == null || mirrorMaterial == null)
			return;

		using MatRenderContextPtr renderContext = new(materials);
		renderContext.PushRenderTargetAndViewport(null);
		renderContext.GetRenderTargetDimensions(out int screenWidth, out int screenHeight);

		int textureWidth = texture.GetActualWidth();
		int textureHeight = texture.GetActualHeight();
		float scale = MathF.Min((float)screenWidth / textureWidth, (float)screenHeight / textureHeight);
		int destWidth = (int)(textureWidth * scale);
		int destHeight = (int)(textureHeight * scale);
		int destX = (screenWidth - destWidth) / 2;
		int destY = (screenHeight - destHeight) / 2;

		renderContext.ClearColor4ub(0, 0, 0, 255);
		renderContext.ClearBuffers(true, false);
		renderContext.DrawScreenSpaceRectangle(mirrorMaterial, destX, destY, destWidth, destHeight, 0, 0, textureWidth - 1, textureHeight - 1, textureWidth, textureHeight);
		renderContext.PopRenderTargetAndViewport();
	}

	public void ShutdownRenderTargets() {
		StereoGuiTexture.Shutdown();
		PredistortRT.Shutdown();
		PredistortRTDepth.Shutdown();
	}

	public void GetRenderTargetFrameBufferDimensions(out int width, out int height) {
		if (Hmd != null && UsingOffscreenRenderTarget()) {
			uint w = 0, h = 0;
			Hmd.GetRecommendedRenderTargetSize(ref w, ref h);
			width = (int)w;
			height = (int)h;
		}
		else
			width = height = 0;
	}

	public ITexture? GetRenderTarget(VREye eye, WhichRenderTarget which) {
		if (!vr_distortion_enable.GetBool())
			return null;

		if (!Active || Hmd == null)
			return null;

		if (!UsingOffscreenRenderTarget())
			return null;

		return which switch {
			WhichRenderTarget.Color => PredistortRT.Get(),
			WhichRenderTarget.Depth => PredistortRTDepth.Get(),
			_ => null,
		};
	}

	static EVREye SourceEyeToHmdEye(VREye eye) {
		if (eye == VREye.Left)
			return EVREye.Eye_Left;
		else
			return EVREye.Eye_Right;
	}

	public void GetViewportBounds(VREye eye, out int x, out int y, out int width, out int height) {
		x = y = 0;
		if (Hmd == null || !Active) {
			width = 0;
			height = 0;
			return;
		}

		ITexture? predistortRT = PredistortRT.Get();
		if (predistortRT != null && vr_distortion_enable.GetBool()) {
			x = 0;
			y = 0;
			width = predistortRT.GetActualWidth();
			height = predistortRT.GetActualHeight();
		}
		else {
			uint ux = 0, uy = 0, w = 0, h = 0;
			OpenVR.ExtendedDisplay.GetEyeOutputViewport(SourceEyeToHmdEye(eye), ref ux, ref uy, ref w, ref h);
			x = (int)ux;
			y = (int)uy;
			width = (int)w;
			height = (int)h;
		}
	}

	public Matrix4x4 GetMideyePose() => ZeroFromHeadPose;

	static void ComposeProjectionTransform(float left, float right, float top, float bottom, float zNear, float zFar, float fovScale, out Matrix4x4 proj) {
		if (fovScale != 1.0f && fovScale > 0.0f) {
			float fovScaleAdjusted = MathF.Tan(MathF.Atan(top) / fovScale) / top;
			right *= fovScaleAdjusted;
			left *= fovScaleAdjusted;
			top *= fovScaleAdjusted;
			bottom *= fovScaleAdjusted;
		}

		float idx = 1.0f / (right - left);
		float idy = 1.0f / (bottom - top);
		float idz = 1.0f / (zFar - zNear);
		float sx = right + left;
		float sy = bottom + top;

		proj = new(2 * idx, 0, sx * idx, 0, 0, 2 * idy, sy * idy, 0, 0, 0, -zFar * idz, -zFar * zNear * idz, 0, 0, -1.0f, 0);
	}

	public bool GetEyeProjectionMatrix(out Matrix4x4 result, VREye eye, float zNear, float zFar, float fovScale) {
		result = default;
		if (Hmd == null || !Active)
			return false;

		float left = 0, right = 0, top = 0, bottom = 0;
		Hmd.GetProjectionRaw(SourceEyeToHmdEye(eye), ref left, ref right, ref top, ref bottom);

		ComposeProjectionTransform(left, right, top, bottom, zNear, zFar, fovScale, out result);
		return true;
	}

	public Matrix4x4 GetMidEyeFromEye(VREye eye) {
		if (Hmd != null) {
			HmdMatrix34_t matMidEyeFromEye = Hmd.GetEyeToHeadTransform(SourceEyeToHmdEye(eye));
			return OpenVRToSourceCoordinateSystem(VMatrixFrom34(in matMidEyeFromEye));
		}
		else
			return Matrix4x4.Identity;
	}

	public uint GetVRModeAdapter() {
		if (EnsureOpenVRInited()) {
			Assert(Hmd != null);
			return (uint)Hmd!.GetD3D9AdapterIndex();
		}
		else
			return uint.MaxValue;
	}

	public bool WillDriftInYaw() {
		if (Hmd != null) {
			ETrackedPropertyError error = default;
			return Hmd.GetBoolTrackedDeviceProperty(OpenVR.k_unTrackedDeviceIndex_Hmd, ETrackedDeviceProperty.Prop_WillDriftInYaw_Bool, ref error);
		}
		else
			return false;
	}

	public void AcquireNewZeroPose() {
		if (Hmd != null)
			OpenVR.Chaperone.ResetZeroPose(ETrackingUniverseOrigin.TrackingUniverseSeated);
	}

	public bool SampleTrackingState(float playerGameFov, float predictionSeconds) {
		if (Hmd == null || !Active)
			return false;

		for (int i = 0; i < PendingSubmit.Length; i++) {
			if (PendingSubmit[i]) {
				PendingSubmit[i] = false;
				SubmitEye((VREye)i);
			}
		}

		if (Hmd.IsTrackedDeviceConnected(OpenVR.k_unTrackedDeviceIndex_Hmd)) {
			OpenVR.Compositor.WaitGetPoses(RenderPoses, GamePoses);

			HaveValidPose = RenderPoses[OpenVR.k_unTrackedDeviceIndex_Hmd].bPoseIsValid;
		}
		else
			HaveValidPose = false;

		if (!HaveValidPose)
			return false;

		ZeroFromHeadPose = OpenVRToSourceCoordinateSystem(VMatrixFrom34(in RenderPoses[OpenVR.k_unTrackedDeviceIndex_Hmd].mDeviceToAbsoluteTracking));

		return true;
	}

	public bool DoDistortionProcessing(VREye eye) {
		if (!ShouldRunInVR())
			return false;
		if (!vr_distortion_enable.GetBool())
			return false;

		PendingSubmit[(int)eye] = true;
		return true;
	}

	public bool CompositeHud(VREye eye, ReadOnlySpan<float> ndcHudBounds, bool doUndistort, bool blackout, bool translucent) {
		if (!ShouldRunInVR())
			return false;

		ITexture? target = PredistortRT.Get();
		if (target == null)
			return false;

		IMaterial hudMaterial = HUDMaterial.Get()!;
		hudMaterial.SetMaterialVarFlag(MaterialVarFlags.Translucent, !blackout && translucent);

		int width = target.GetActualWidth();
		int height = target.GetActualHeight();

		int x0 = (int)((ndcHudBounds[0] * 0.5f + 0.5f) * width);
		int x1 = (int)((ndcHudBounds[2] * 0.5f + 0.5f) * width);
		int y0 = (int)((0.5f - ndcHudBounds[3] * 0.5f) * height);
		int y1 = (int)((0.5f - ndcHudBounds[1] * 0.5f) * height);

		using MatRenderContextPtr renderContext = new(materials);

		renderContext.PushRenderTargetAndViewport(target);

		if (blackout)
			renderContext.DrawScreenSpaceRectangle(BlackMaterial.Get(),0, 0, width, height, 0, 0, 1, 1, 2, 2);

		ITexture? gui = StereoGuiTexture.Get();
		int guiWidth = gui?.GetActualWidth() ?? BASE_WIDTH;
		int guiHeight = gui?.GetActualHeight() ?? BASE_HEIGHT;
		renderContext.DrawScreenSpaceRectangle(hudMaterial, x0, y0, x1 - x0, y1 - y0, 0, 0, guiWidth - 1, guiHeight - 1, guiWidth, guiHeight);

		renderContext.PopRenderTargetAndViewport();

		if (!PendingSubmit[(int)eye])
			return true;

		PendingSubmit[(int)eye] = false;
		return SubmitEye(eye);
	}

	readonly bool[] PendingSubmit = new bool[2];

	bool SubmitEye(VREye eye) {
		ITexture? texture = PredistortRT.Get();
		if (texture == null)
			return false;

		uint glTexture = shaderAPI.GetGLTexture(((ITextureInternal)texture).GetTextureHandle(0));

		bool submitted = true;
		using (MatRenderContextPtr renderContext = new(materials)) {
			ICallQueue? callQueue = renderContext.GetCallQueue();
			if (callQueue != null)
				callQueue.QueueCall(static s => s.VR.SubmitTexture(s.Eye, s.Texture), (VR: this, Eye: eye, Texture: glTexture));
			else
				submitted = SubmitTexture(eye, glTexture);
		}

		if (eye == VREye.Left)
			MirrorEye();

		return submitted;
	}

	bool SubmitTexture(VREye eye, uint glTexture) {
		OpenGL.Gl46.glFlush();

		Texture_t vrTexture = new() {
			handle = (nint)glTexture,
			eType = ETextureType.OpenGL,
			eColorSpace = EColorSpace.Auto
		};
		VRTextureBounds_t bounds = new() { uMin = 0, uMax = 1, vMin = 1, vMax = 0 };
		return OpenVR.Compositor.Submit(SourceEyeToHmdEye(eye), ref vrTexture, ref bounds, EVRSubmitFlags.Submit_Default) == EVRCompositorError.None;
	}

	bool EnsureOpenVRInited() {
		if (Hmd != null)
			return true;

		return StartTracker();
	}

	bool StartTracker() {
		Assert(Hmd == null);

		EVRInitError err = EVRInitError.None;
		Hmd = OpenVR.Init(ref err, EVRApplicationType.VRApplication_Scene);
		if (err != EVRInitError.None) {
			Hmd = null;
			Msg($"Unable to initialize HMD tracker. Error code {(int)err}\n");
			return false;
		}

		OpenVR.Compositor.SetTrackingSpace(ETrackingUniverseOrigin.TrackingUniverseSeated);
		OpenVR.Chaperone.ResetZeroPose(ETrackingUniverseOrigin.TrackingUniverseSeated);

		HaveValidPose = false;
		ZeroFromHeadPose = Matrix4x4.Identity;

		return true;
	}

	void StopTracker() {
		if (Hmd != null) {
			OpenVR.Shutdown();
			Hmd = null;
		}
	}

	public bool ResetTracking() {
		StopTracker();
		return StartTracker();
	}

	public bool Activate() {
		if (!ResetTracking())
			return false;

		Active = true;
		UsingOffscreenRenderTargetValue = true;

		WarpMaterial.Init("dev/warp", "Other");


		InWorldUIMaterial.Init("vgui/inworldui", "Other");
		InWorldUIOpaqueMaterial.Init("vgui/inworldui_opaque", "Other");
		BlackMaterial.Init("vgui/black", "Other");

		return true;
	}

	public void Deactivate() {
		Active = false;
		ShouldForceVRModeValue = false;

		WarpMaterial.Shutdown();
		HUDMaterial.Shutdown();
		MirrorMaterial.Shutdown();
		InWorldUIMaterial.Shutdown();
		InWorldUIOpaqueMaterial.Shutdown();
		BlackMaterial.Shutdown();
	}

	public bool ShouldForceVRMode() => ShouldForceVRModeValue;

	public void SetShouldForceVRMode() => ShouldForceVRModeValue = true;

	bool UsingOffscreenRenderTarget() => UsingOffscreenRenderTargetValue;

	public CVRSystem? GetHmd() => Hmd;

	static Matrix4x4 OpenVRToSourceCoordinateSystem(in Matrix4x4 v) {
		const float inchesPerMeter = 39.3700787f;

		return new(
			v.M33, v.M31, -v.M32, -v.M34 * inchesPerMeter,
			v.M13, v.M11, -v.M12, -v.M14 * inchesPerMeter,
			-v.M23, -v.M21, v.M22, v.M24 * inchesPerMeter,
			-v.M43, -v.M41, v.M42, v.M44);
	}

	static Matrix4x4 VMatrixFrom34(in HmdMatrix34_t v) => new(v.m0, v.m1, v.m2, v.m3, v.m4, v.m5, v.m6, v.m7, v.m8, v.m9, v.m10, v.m11, 0, 0, 0, 1);
}
