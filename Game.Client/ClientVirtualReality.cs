global using static Game.Client.ClientVirtualRealityGlobals;

using Source;
using Source.Common;
using Source.Common.Client;
using Source.Common.Commands;
using Source.Common.Engine;
using Source.Common.GUI;
using Source.Common.MaterialSystem;
using Source.Common.Mathematics;
using Source.Common.SourceVR;
using Source.Engine;

using System.Numerics;

using static Source.Common.Mathematics.MathLib;

namespace Game.Client;

public enum HeadtrackMovementMode
{
	ShootFace_MoveFace = 0,
	ShootFace_MoveTorso,
	ShootMouse_MoveFace,
	ShootBoundedMouse_LookFace_MoveFace,
	ShootBoundedMouse_LookFace_MoveMouse,

	ShootMoveLookMouseFace,
	ShootMoveMouse_LookFace,
	ShootMoveLookMouse,

	Last,

	NoOverride = Last
}

public static class ClientVirtualRealityGlobals
{
	public static readonly ClientVirtualReality g_ClientVirtualReality = new();
}

public class ClientVirtualReality : IClientVirtualReality
{
	const int BASE_WIDTH = 640;
	const int BASE_HEIGHT = 480;

	static readonly ConVar vr_activate_default = new("vr_activate_default", "0", FCvar.Archive, "If this is true the game will switch to VR mode once startup is complete.");

	static readonly ConVar vr_moveaim_mode = new("vr_moveaim_mode", "3", FCvar.Archive, "0=move+shoot from face. 1=move with torso. 2,3,4=shoot with face+mouse cursor. 5+ are probably not that useful.");
	static readonly ConVar vr_moveaim_mode_zoom = new("vr_moveaim_mode_zoom", "3", FCvar.Archive, "0=move+shoot from face. 1=move with torso. 2,3,4=shoot with face+mouse cursor. 5+ are probably not that useful.");

	static readonly ConVar vr_moveaim_reticle_yaw_limit = new("vr_moveaim_reticle_yaw_limit", "10", FCvar.Archive, "Beyond this number of degrees, the mouse drags the torso");
	static readonly ConVar vr_moveaim_reticle_pitch_limit = new("vr_moveaim_reticle_pitch_limit", "30", FCvar.Archive, "Beyond this number of degrees, the mouse clamps");
	static readonly ConVar vr_moveaim_reticle_yaw_limit_zoom = new("vr_moveaim_reticle_yaw_limit_zoom", "0", FCvar.Archive, "Beyond this number of degrees, the mouse drags the torso");
	static readonly ConVar vr_moveaim_reticle_pitch_limit_zoom = new("vr_moveaim_reticle_pitch_limit_zoom", "-1", FCvar.Archive, "Beyond this number of degrees, the mouse clamps");

	static readonly ConVar vr_aim_yaw_offset = new("vr_aim_yaw_offset", "90", 0, "This value is added to Yaw when returning the vehicle aim angles to Source.");

	static readonly ConVar vr_stereo_swap_eyes = new("vr_stereo_swap_eyes", "0", 0, "1=swap eyes.");

	static readonly ConVar vr_stereo_mono_set_eye = new("vr_stereo_mono_set_eye", "0", 0, "0=off, Set all eyes to 1=left, 2=right, 3=middle eye");

	static readonly ConVar vr_debug_remote_cam = new("vr_debug_remote_cam", "0");
	static readonly ConVar vr_debug_remote_cam_pos_x = new("vr_debug_remote_cam_pos_x", "150.0");
	static readonly ConVar vr_debug_remote_cam_pos_y = new("vr_debug_remote_cam_pos_y", "0.0");
	static readonly ConVar vr_debug_remote_cam_pos_z = new("vr_debug_remote_cam_pos_z", "0.0");
	static readonly ConVar vr_debug_remote_cam_target_x = new("vr_debug_remote_cam_target_x", "0.0");
	static readonly ConVar vr_debug_remote_cam_target_y = new("vr_debug_remote_cam_target_y", "0.0");
	static readonly ConVar vr_debug_remote_cam_target_z = new("vr_debug_remote_cam_target_z", "-50.0");

	static readonly ConVar vr_translation_limit = new("vr_translation_limit", "10.0", 0, "How far the in-game head will translate before being clamped.");

	static readonly ConVar vr_render_hud_in_world = new("vr_render_hud_in_world", "1");
	static readonly ConVar vr_hud_max_fov = new("vr_hud_max_fov", "60", FCvar.Archive, "Max FOV of the HUD");
	static readonly ConVar vr_hud_forward = new("vr_hud_forward", "500", FCvar.Archive, "Apparent distance of the HUD in inches");
	static readonly ConVar vr_hud_display_ratio = new("vr_hud_display_ratio", "0.95", FCvar.Archive);
	static readonly ConVar vr_hud_never_overlay = new("vr_hud_never_overlay", "0");

	static readonly ConVar vr_hud_axis_lock_to_world = new("vr_hud_axis_lock_to_world", "0", FCvar.Archive, "Bitfield - locks HUD axes to the world - 0=pitch, 1=yaw, 2=roll");

	static readonly ConVar vr_projection_znear_multiplier = new("vr_projection_znear_multiplier", "0.3", 0, "Allows moving the ZNear plane to deal with body clipping");

	static readonly ConVar vr_viewmodel_translate_with_head = new("vr_viewmodel_translate_with_head", "0", 0, "1=translate the viewmodel with the head motion.");

	static readonly ConVar vr_zoom_multiplier = new("vr_zoom_multiplier", "2.0", FCvar.Archive, "When zoomed, how big is the scope on your HUD?");
	static readonly ConVar vr_zoom_scope_scale = new("vr_zoom_scope_scale", "6.0", 0, "Something to do with the default scope HUD overlay size.");

	static readonly ConVar vr_viewmodel_offset_forward = new("vr_viewmodel_offset_forward", "-8", 0);
	static readonly ConVar vr_viewmodel_offset_forward_large = new("vr_viewmodel_offset_forward_large", "-15", 0);

	static readonly ConVar vr_force_windowed = new("vr_force_windowed", "0", FCvar.Archive);

	public static readonly ConVar vr_first_person_uses_world_model = new("vr_first_person_uses_world_model", "1", 0, "Causes the third person model to be drawn instead of the view model");

	[ConCommand(helpText: "Cycle through the aim & move modes.")]
	static void vr_cycle_aim_move_mode() {
		int hmmCurrentMode = vr_moveaim_mode.GetInt();
		if (g_ClientVirtualReality.CurrentlyZoomed())
			hmmCurrentMode = vr_moveaim_mode_zoom.GetInt();

		hmmCurrentMode++;
		if (hmmCurrentMode >= (int)HeadtrackMovementMode.Last)
			hmmCurrentMode = 0;

		if (g_ClientVirtualReality.CurrentlyZoomed()) {
			vr_moveaim_mode_zoom.SetValue(hmmCurrentMode);
			Warning($"Headtrack mode (zoomed) {hmmCurrentMode}\n");
		}
		else {
			vr_moveaim_mode.SetValue(hmmCurrentMode);
			Warning($"Headtrack mode {hmmCurrentMode}\n");
		}
	}

	[ConCommand(helpText: "Switch to VR mode")]
	static void vr_activate() => g_ClientVirtualReality.Activate();

	[ConCommand(helpText: "Switch from VR mode to normal mode")]
	static void vr_deactivate() => g_ClientVirtualReality.Deactivate();

	[ConCommand(helpText: "Toggles VR mode")]
	static void vr_toggle() {
		if (g_pSourceVR != null) {
			if (g_pSourceVR.ShouldRunInVR())
				g_ClientVirtualReality.Deactivate();
			else
				g_ClientVirtualReality.Activate();
		}
		else
			Msg("VR Mode is not enabled.\n");
	}

	static bool IsOrthonormal(in Matrix4x4 mat, float tolerance) {
		float lenFwd = mat.GetForward().Length();
		float lenUp = mat.GetUp().Length();
		float lenLeft = mat.GetLeft().Length();
		float dotFwdUp = Vector3.Dot(mat.GetForward(), mat.GetUp());
		float dotUpLeft = Vector3.Dot(mat.GetUp(), mat.GetLeft());
		float dotLeftFwd = Vector3.Dot(mat.GetLeft(), mat.GetForward());
		if (MathF.Abs(lenFwd - 1.0f) > tolerance)
			return false;
		if (MathF.Abs(lenUp - 1.0f) > tolerance)
			return false;
		if (MathF.Abs(lenLeft - 1.0f) > tolerance)
			return false;
		if (MathF.Abs(dotFwdUp) > tolerance)
			return false;
		if (MathF.Abs(dotUpLeft) > tolerance)
			return false;
		if (MathF.Abs(dotLeftFwd) > tolerance)
			return false;
		return true;
	}

	static void CalcFovFromProjection(out float fov, in Matrix4x4 proj) {
		float xscale = proj[0, 0];
		Assert(proj[0, 1] == 0.0f);
		float xoffset = proj[0, 2];
		Assert(proj[0, 3] == 0.0f);
		Assert(proj[1, 0] == 0.0f);
		float yscale = proj[1, 1];
		float yoffset = proj[1, 2];
		Assert(proj[1, 3] == 0.0f);
		Assert(proj[3, 0] == 0.0f);
		Assert(proj[3, 1] == 0.0f);
		Assert(proj[3, 2] == -1.0f);
		Assert(proj[3, 3] == 0.0f);

		float fov_px = 2.0f * RAD2DEG(MathF.Atan(MathF.Abs((1.0f - xoffset) / xscale)));
		float fov_nx = 2.0f * RAD2DEG(MathF.Atan(MathF.Abs((-1.0f - xoffset) / xscale)));
		float fov_py = 2.0f * RAD2DEG(MathF.Atan(MathF.Abs((1.0f - yoffset) / yscale)));
		float fov_ny = 2.0f * RAD2DEG(MathF.Atan(MathF.Abs((-1.0f - yoffset) / yscale)));

		fov = MathF.Max(MathF.Max(fov_px, fov_nx), MathF.Max(fov_py, fov_ny));
	}

	static ReadOnlySpan<char> COM_GetModDirectory() => Path.GetFileName(engine.GetGameDirectory());

	HeadtrackMovementMode hmmMovementActual;

	Matrix4x4 WorldFromMidEye;

	float HudHorizontalFov;
	Matrix4x4 WorldFromHud;
	Matrix4x4 HudProjectionFromWorld;
	float HudHalfWidth;
	float HudHalfHeight;

	Matrix4x4 TorsoFromMideye;

	Matrix4x4 WorldFromMidEyeNoDebugCam;

	Matrix4x4 WorldFromWeapon;

	QAngle PlayerTorsoAngle;
	Vector3 PlayerTorsoOrigin;
	Vector3 PlayerLastMovement;

	QAngle PlayerViewAngle;
	Vector3 PlayerViewOrigin;

	float WorldZoomScale;

	QAngle OverrideTorsoAngle;
	QAngle OverrideTorsoOffset;
	bool OverrideTorsoAngleActive;

	int AlignTorsoAndViewToWeaponCountdown;

	bool MotionUpdated;

	uint LastMotionSample;

	bool NonVRWindowed;
	int NonVRWidth;
	int NonVRHeight;
	int NonVRSDLDisplayIndex;

	public ClientVirtualReality() {
		HudHorizontalFov = 0;
		HudHalfWidth = -1;
		HudHalfHeight = -1;

		NonVRWidth = -1;
		NonVRHeight = -1;
		NonVRWindowed = false;

		PlayerTorsoOrigin = default;
		PlayerTorsoAngle = default;
		WorldFromWeapon = Matrix4x4.Identity;
		WorldFromMidEye = Matrix4x4.Identity;

		OverrideTorsoAngleActive = false;
		OverrideTorsoOffset = default;

		PlayerTorsoAngle = new(0.0f, 0.0f, 0.0f);

		WorldZoomScale = 1.0f;
		hmmMovementActual = HeadtrackMovementMode.ShootFace_MoveFace;
		AlignTorsoAndViewToWeaponCountdown = 0;

		LastMotionSample = 0;
		MotionUpdated = false;

		NonVRSDLDisplayIndex = 0;
	}

	public bool Init() => true;

	public void Shutdown() { }

	public void DrawMainMenu() {
		ITexture? texture = materials.FindTexture("_rt_gui", null, false);
		Assert(texture != null);
		if (texture == null)
			return;

		using MatRenderContextPtr renderContext = new(materials);
		int viewActualWidth = texture.GetActualWidth();
		int viewActualHeight = texture.GetActualHeight();

		surface.GetScreenSize(out int viewWidth, out int viewHeight);

		renderContext.ClearBuffers(false, true, true);

		renderContext.PushRenderTargetAndViewport(texture, null, 0, 0, viewActualWidth, viewActualHeight);
		renderContext.OverrideAlphaWriteEnable(true, true);

		renderContext.ClearColor4ub(0, 0, 0, 0);
		renderContext.ClearBuffers(true, false);

		IPanel? root = enginevgui.GetPanel(VGuiPanelType.ClientDll);
		root?.SetSize(viewWidth, viewHeight);
		root = enginevgui.GetPanel(VGuiPanelType.ClientDllTools);
		root?.SetSize(viewWidth, viewHeight);

		render.VGui_Paint(PaintMode.UIPanels | PaintMode.Cursor);

		renderContext.OverrideAlphaWriteEnable(false, true);
		renderContext.PopRenderTargetAndViewport();
		renderContext.Flush();

		g_pSourceVR!.GetViewportBounds(VREye.Left, out int leftX, out int leftY, out int leftW, out int leftH);
		g_pSourceVR.GetViewportBounds(VREye.Right, out int rightX, out int rightY, out _, out _);

		ViewSetup[] viewEye = new ViewSetup[(int)StereoEye.Max];
		viewEye[(int)StereoEye.Mono].ZNear = 0.1f;
		viewEye[(int)StereoEye.Mono].ZFar = 10000.0f;
		viewEye[(int)StereoEye.Mono].Angles = default;
		viewEye[(int)StereoEye.Mono].Origin = default;
		viewEye[(int)StereoEye.Mono].X = viewEye[(int)StereoEye.Mono].UnscaledX = leftX;
		viewEye[(int)StereoEye.Mono].Y = viewEye[(int)StereoEye.Mono].UnscaledY = leftY;
		viewEye[(int)StereoEye.Mono].Width = viewEye[(int)StereoEye.Mono].UnscaledWidth = leftW;
		viewEye[(int)StereoEye.Mono].Height = viewEye[(int)StereoEye.Mono].UnscaledHeight = leftH;

		viewEye[(int)StereoEye.Left] = viewEye[(int)StereoEye.Right] = viewEye[(int)StereoEye.Mono];
		viewEye[(int)StereoEye.Left].StereoEye = StereoEye.Left;
		viewEye[(int)StereoEye.Right].X = rightX;
		viewEye[(int)StereoEye.Right].Y = rightY;
		viewEye[(int)StereoEye.Right].StereoEye = StereoEye.Right;

		ProcessCurrentTrackingState(0);
		OverrideView(ref viewEye[(int)StereoEye.Mono], out _, out _, HeadtrackMovementMode.NoOverride);
		g_ClientVirtualReality.OverrideStereoView(ref viewEye[(int)StereoEye.Mono], ref viewEye[(int)StereoEye.Left], ref viewEye[(int)StereoEye.Right]);

		for (int nView = (int)StereoEye.Left; nView <= (int)StereoEye.Right; nView++) {
			ITexture? color = g_pSourceVR.GetRenderTarget((VREye)(nView - 1), WhichRenderTarget.Color);
			ITexture? depth = g_pSourceVR.GetRenderTarget((VREye)(nView - 1), WhichRenderTarget.Depth);
			render.Push3DView(in viewEye[nView], ClearFlags.ClearDepth | ClearFlags.ClearColor, color, view.GetFrustum(), depth);
			RenderHUDQuad(false, false);
			render.PopView(view.GetFrustum());

			PostProcessFrame((StereoEye)nView);

			OverlayHUDQuadWithUndistort(in viewEye[nView], true, true, false);
		}
	}

	public bool OverrideView(ref ViewSetup viewMiddle, out Vector3 viewModelOrigin, out QAngle viewModelAngles, HeadtrackMovementMode hmmMovementOverride) {
		viewModelOrigin = default;
		viewModelAngles = default;
		if (!UseVR())
			return false;

		if (hmmMovementOverride == HeadtrackMovementMode.NoOverride) {
			if (CurrentlyZoomed())
				hmmMovementActual = (HeadtrackMovementMode)vr_moveaim_mode_zoom.GetInt();
			else
				hmmMovementActual = (HeadtrackMovementMode)vr_moveaim_mode.GetInt();
		}
		else
			hmmMovementActual = hmmMovementOverride;

		QAngle originalMiddleAngles = viewMiddle.Angles;
		Vector3 originalMiddleOrigin = viewMiddle.Origin;

		PlayerTorsoOrigin = viewMiddle.Origin;

		QAngle torsoAngles = PlayerTorsoAngle;

		Matrix4x4 worldFromTorso = default;
		worldFromTorso.SetupMatrixOrgAngles(in PlayerTorsoOrigin, in torsoAngles);

		float limit = vr_translation_limit.GetFloat();
		Matrix4x4 matMideyeZeroFromMideyeCurrent = g_pSourceVR!.GetMideyePose();
		Vector3 viewTranslation = matMideyeZeroFromMideyeCurrent.GetTranslation();
		if (viewTranslation.LengthSquared() > limit * limit) {
			viewTranslation = Vector3.Normalize(viewTranslation);
			viewTranslation *= limit;
			matMideyeZeroFromMideyeCurrent.SetTranslation(in viewTranslation);
		}

		switch (hmmMovementActual) {
			case HeadtrackMovementMode.ShootFace_MoveFace:
			case HeadtrackMovementMode.ShootFace_MoveTorso:
				TorsoFromMideye = matMideyeZeroFromMideyeCurrent;
				MatrixMultiply(in worldFromTorso, in matMideyeZeroFromMideyeCurrent, out WorldFromMidEye);
				WorldFromWeapon = WorldFromMidEye;
				break;

			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveFace:
			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveMouse:
			case HeadtrackMovementMode.ShootMouse_MoveFace:
			case HeadtrackMovementMode.ShootMoveMouse_LookFace:
				TorsoFromMideye = matMideyeZeroFromMideyeCurrent;
				MatrixMultiply(in worldFromTorso, in matMideyeZeroFromMideyeCurrent, out WorldFromMidEye);
				WorldFromWeapon.SetupMatrixOrgAngles(in originalMiddleOrigin, in originalMiddleAngles);
				break;

			case HeadtrackMovementMode.ShootMoveLookMouse:
				PlayerTorsoAngle = originalMiddleAngles;

				worldFromTorso.SetupMatrixOrgAngles(in PlayerTorsoOrigin, in originalMiddleAngles);

				TorsoFromMideye = Matrix4x4.Identity;
				WorldFromMidEye = worldFromTorso;
				WorldFromWeapon = worldFromTorso;
				break;

			case HeadtrackMovementMode.ShootMoveLookMouseFace:
				MatrixMultiply(in worldFromTorso, in matMideyeZeroFromMideyeCurrent, out worldFromTorso);

				TorsoFromMideye = matMideyeZeroFromMideyeCurrent;
				WorldFromWeapon = worldFromTorso;
				WorldFromMidEye = worldFromTorso;
				break;

			default: Assert(false); break;
		}

		viewMiddle.Origin = WorldFromMidEye.GetTranslation();
		VectorAngles(WorldFromMidEye.GetForward(), WorldFromMidEye.GetUp(), out viewMiddle.Angles);

		viewModelAngles = viewMiddle.Angles;
		if (vr_viewmodel_translate_with_head.GetBool())
			viewModelOrigin = viewMiddle.Origin;
		else
			viewModelOrigin = originalMiddleOrigin;

		WorldFromMidEyeNoDebugCam = WorldFromMidEye;
		if (vr_debug_remote_cam.GetBool()) {
			Vector3 offset = new(vr_debug_remote_cam_pos_x.GetFloat(), vr_debug_remote_cam_pos_y.GetFloat(), vr_debug_remote_cam_pos_z.GetFloat());
			Vector3 lookat = new(vr_debug_remote_cam_target_x.GetFloat(), vr_debug_remote_cam_target_y.GetFloat(), vr_debug_remote_cam_target_z.GetFloat());
			viewMiddle.Origin += offset;
			Vector3 viewDir = lookat - offset;
			VectorAngles(viewDir, WorldFromMidEye.GetUp(), out viewMiddle.Angles);

			WorldFromMidEye.SetupMatrixOrgAngles(in viewMiddle.Origin, in viewMiddle.Angles);

			TorsoFromMideye = Matrix4x4.Identity;
		}

		viewMiddle.ZNear *= vr_projection_znear_multiplier.GetFloat();

		return true;
	}

	public bool OverrideWeaponHudAimVectors(out Vector3 aimOrigin, out Vector3 aimDirection) {
		aimOrigin = default;
		aimDirection = default;
		if (!UseVR())
			return false;

		aimOrigin = WorldFromWeapon.GetTranslation();
		aimDirection = WorldFromWeapon.GetForward();

		return true;
	}

	public bool OverrideStereoView(ref ViewSetup viewMiddle, ref ViewSetup viewLeft, ref ViewSetup viewRight) {
		if (!UseVR())
			return false;

		Matrix4x4 matOffsetLeft = g_pSourceVR!.GetMidEyeFromEye(VREye.Left);
		Matrix4x4 matOffsetRight = g_pSourceVR.GetMidEyeFromEye(VREye.Right);

		MatrixMultiply(in WorldFromMidEye, in matOffsetLeft, out Matrix4x4 worldFromLeftEye);
		MatrixMultiply(in WorldFromMidEye, in matOffsetRight, out Matrix4x4 worldFromRightEye);

		Assert(IsOrthonormal(in worldFromLeftEye, 0.001f));
		Assert(IsOrthonormal(in worldFromRightEye, 0.001f));

		MatrixAngles(worldFromLeftEye.As3x4(), out viewLeft.Angles, out viewLeft.Origin);
		MatrixAngles(worldFromRightEye.As3x4(), out viewRight.Angles, out viewRight.Origin);

		float headtrackFovScale = WorldZoomScale;
		viewLeft.ViewToProjectionOverride = true;
		viewRight.ViewToProjectionOverride = true;
		g_pSourceVR.GetEyeProjectionMatrix(out viewLeft.ViewToProjection, VREye.Left, viewMiddle.ZNear, viewMiddle.ZFar, 1.0f / headtrackFovScale);
		g_pSourceVR.GetEyeProjectionMatrix(out viewRight.ViewToProjection, VREye.Right, viewMiddle.ZNear, viewMiddle.ZFar, 1.0f / headtrackFovScale);

		viewMiddle.ViewToProjectionOverride = true;
		for (int i = 0; i < 4; i++)
			for (int j = 0; j < 4; j++)
				viewMiddle.ViewToProjection[i, j] = (viewLeft.ViewToProjection[i, j] + viewRight.ViewToProjection[i, j]) * 0.5f;

		switch (vr_stereo_mono_set_eye.GetInt()) {
			case 0:
				break;
			case 1:
				viewMiddle = viewLeft;
				viewRight = viewLeft;
				viewRight.StereoEye = StereoEye.Right;
				break;
			case 2:
				viewMiddle = viewRight;
				viewLeft = viewRight;
				viewLeft.StereoEye = StereoEye.Left;
				break;
			case 3:
				viewRight = viewMiddle;
				viewLeft = viewMiddle;
				viewLeft.StereoEye = StereoEye.Left;
				viewRight.StereoEye = StereoEye.Right;
				break;
		}

		CalcFovFromProjection(out viewLeft.FOV, in viewLeft.ViewToProjection);
		CalcFovFromProjection(out viewRight.FOV, in viewRight.ViewToProjection);
		CalcFovFromProjection(out viewMiddle.FOV, in viewMiddle.ViewToProjection);

		if (HudHorizontalFov == 0.0f) {
			HudHorizontalFov = viewLeft.FOV * vr_hud_display_ratio.GetFloat();
			if (HudHorizontalFov > vr_hud_max_fov.GetFloat())
				HudHorizontalFov = vr_hud_max_fov.GetFloat();
		}

		PlayerViewAngle = viewMiddle.Angles;
		PlayerViewOrigin = viewMiddle.Origin;

		const float aspectRatio = 4.0f / 3.0f;
		float hfov = HudHorizontalFov;
		float vfov = HudHorizontalFov / aspectRatio;

		float hudForward = vr_hud_forward.GetFloat();
		HudHalfWidth = MathF.Tan(DEG2RAD(hfov * 0.5f)) * hudForward * WorldZoomScale;
		HudHalfHeight = MathF.Tan(DEG2RAD(vfov * 0.5f)) * hudForward * WorldZoomScale;

		QAngle hudAngles = default;
		switch (hmmMovementActual) {
			case HeadtrackMovementMode.ShootFace_MoveTorso:
				hudAngles = PlayerTorsoAngle;
				break;
			case HeadtrackMovementMode.ShootFace_MoveFace:
			case HeadtrackMovementMode.ShootMouse_MoveFace:
			case HeadtrackMovementMode.ShootMoveMouse_LookFace:
			case HeadtrackMovementMode.ShootMoveLookMouse:
			case HeadtrackMovementMode.ShootMoveLookMouseFace:
			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveFace:
			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveMouse:
				hudAngles = PlayerViewAngle;
				break;
			default: Assert(false); break;
		}

		int vrHudAxisLockToWorld = vr_hud_axis_lock_to_world.GetInt();
		if ((vrHudAxisLockToWorld & (1 << ROLL)) != 0)
			hudAngles[ROLL] = 0.0f;
		if ((vrHudAxisLockToWorld & (1 << PITCH)) != 0)
			hudAngles[PITCH] = 0.0f;
		if ((vrHudAxisLockToWorld & (1 << YAW)) != 0) {
			MatrixAngles(WorldFromWeapon.As3x4(), out QAngle aimAngles);
			hudAngles[YAW] = aimAngles[YAW];
		}
		WorldFromHud.SetupMatrixOrgAngles(in PlayerViewOrigin, in hudAngles);

		Matrix4x4 worldFromHudView = Matrix4x4.Identity;
		worldFromHudView.SetForward(-WorldFromHud.GetLeft());
		worldFromHudView.SetLeft(WorldFromHud.GetUp());
		worldFromHudView.SetUp(-WorldFromHud.GetForward());
		worldFromHudView.SetTranslation(in PlayerViewOrigin);

		Matrix4x4 hudProjection = Matrix4x4.Identity;
		hudProjection[0, 0] = hudForward / HudHalfWidth;
		hudProjection[1, 1] = hudForward / HudHalfHeight;
		hudProjection[3, 2] = -1.0f;

		MatrixInverseTR(in worldFromHudView, out Matrix4x4 hudViewFromWorld);
		MatrixMultiply(in hudProjection, in hudViewFromWorld, out HudProjectionFromWorld);

		return true;
	}

	public bool OverridePlayerMotion(float inputSampleFrametime, in QAngle oldAngles, in QAngle curAngles, in Vector3 curMotion, out QAngle newAngles, out Vector3 newMotion) {
		newAngles = curAngles;
		newMotion = curMotion;

		if (!UseVR())
			return false;

		MotionUpdated = true;

		Matrix4x4 worldFromTorso = default;

		Vector3 weaponOrigin = WorldFromWeapon.GetTranslation();

		switch (hmmMovementActual) {
			case HeadtrackMovementMode.ShootFace_MoveFace:
			case HeadtrackMovementMode.ShootFace_MoveTorso: {
					Matrix4x4 worldFromOldWeapon = default, worldFromCurWeapon = default;
					worldFromOldWeapon.SetupMatrixAngles(in oldAngles);
					worldFromCurWeapon.SetupMatrixAngles(in curAngles);

					if (!OverrideTorsoAngleActive) {
						PlayerTorsoAngle[YAW] += curAngles[YAW] - oldAngles[YAW];
						PlayerTorsoAngle[ROLL] = 0.0f;
						PlayerTorsoAngle[PITCH] = 0.0f;
					}

					worldFromTorso.SetupMatrixAngles(in PlayerTorsoAngle);

					MatrixMultiply(in worldFromTorso, in TorsoFromMideye, out WorldFromWeapon);

					MatrixAngles(WorldFromWeapon.As3x4(), out newAngles);

					WorldFromWeapon.SetTranslation(in weaponOrigin);
				}
				break;
			case HeadtrackMovementMode.ShootMoveLookMouseFace:
			case HeadtrackMovementMode.ShootMoveMouse_LookFace:
			case HeadtrackMovementMode.ShootMoveLookMouse: {
					newAngles = curAngles;
					newMotion = curMotion;

					if (!OverrideTorsoAngleActive && hmmMovementActual != HeadtrackMovementMode.ShootMoveLookMouseFace) {
						PlayerTorsoAngle[YAW] = curAngles[YAW];
						PlayerTorsoAngle[ROLL] = 0.0f;
						PlayerTorsoAngle[PITCH] = 0.0f;
					}

					WorldFromWeapon.SetupMatrixOrgAngles(in weaponOrigin, in newAngles);
					worldFromTorso.SetupMatrixAngles(in PlayerTorsoAngle);
				}
				break;
			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveFace:
			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveMouse: {
					newAngles = curAngles;
					newMotion = curMotion;

					float reticleYawLimit = vr_moveaim_reticle_yaw_limit.GetFloat();
					float reticlePitchLimit = vr_moveaim_reticle_pitch_limit.GetFloat();

					if (CurrentlyZoomed()) {
						reticleYawLimit = vr_moveaim_reticle_yaw_limit_zoom.GetFloat() * WorldZoomScale;
						reticlePitchLimit = vr_moveaim_reticle_pitch_limit_zoom.GetFloat() * WorldZoomScale;
						if (reticleYawLimit > 180.0f)
							reticleYawLimit = 180.0f;
						if (reticlePitchLimit > 180.0f)
							reticlePitchLimit = 180.0f;
					}

					if (reticlePitchLimit >= 0.0f)
						newAngles[PITCH] = Math.Clamp(curAngles[PITCH], PlayerViewAngle[PITCH] - reticlePitchLimit, PlayerViewAngle[PITCH] + reticlePitchLimit);

					if (reticleYawLimit >= 0.0f) {
						float viewToWeaponYaw = AngleDiff(curAngles[YAW], PlayerViewAngle[YAW]);
						float weaponYawMovement = AngleDiff(curAngles[YAW], oldAngles[YAW]);
						if (viewToWeaponYaw > reticleYawLimit) {
							if (weaponYawMovement > 0.0f)
								PlayerTorsoAngle[YAW] += weaponYawMovement;
						}
						else if (viewToWeaponYaw < -reticleYawLimit) {
							if (weaponYawMovement < 0.0f)
								PlayerTorsoAngle[YAW] += weaponYawMovement;
						}
					}

					WorldFromWeapon.SetupMatrixOrgAngles(in weaponOrigin, in newAngles);
					worldFromTorso.SetupMatrixAngles(in PlayerTorsoAngle);
				}
				break;
			case HeadtrackMovementMode.ShootMouse_MoveFace: {
					newAngles[PITCH] = Math.Clamp(newAngles[PITCH], PlayerViewAngle[PITCH] - 15.0f, PlayerViewAngle[PITCH] + 15.0f);

					float diff = AngleDiff(newAngles[YAW], PlayerViewAngle[YAW]);

					if (diff > 15.0f) {
						newAngles[YAW] = AngleNormalize(PlayerViewAngle[YAW] + 15.0f);
						if (!OverrideTorsoAngleActive)
							PlayerTorsoAngle[YAW] += diff - 15.0f;
					}
					else if (diff < -15.0f) {
						newAngles[YAW] = AngleNormalize(PlayerViewAngle[YAW] - 15.0f);
						if (!OverrideTorsoAngleActive)
							PlayerTorsoAngle[YAW] += diff + 15.0f;
					}
					else
						PlayerTorsoAngle[YAW] += AngleDiff(curAngles[YAW], oldAngles[YAW]) / 2.0f;

					WorldFromWeapon.SetupMatrixOrgAngles(in weaponOrigin, in newAngles);
					worldFromTorso.SetupMatrixAngles(in PlayerTorsoAngle);
				}
				break;
			default: Assert(false); break;
		}

		switch (hmmMovementActual) {
			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveFace: {
					MatrixInverseTR(in WorldFromMidEye, out Matrix4x4 mideyeFromWorld);
					MatrixMultiply(in mideyeFromWorld, in WorldFromWeapon, out Matrix4x4 newMidEyeFromWeapon);
					newMidEyeFromWeapon.SetTranslation(new Vector3(0.0f, 0.0f, 0.0f));
					newMotion = newMidEyeFromWeapon.VMul4x3(in curMotion);
				}
				break;
			case HeadtrackMovementMode.ShootFace_MoveTorso: {
					MatrixInverseTR(in worldFromTorso, out Matrix4x4 torsoFromWorld);
					MatrixMultiply(in torsoFromWorld, in WorldFromWeapon, out Matrix4x4 newTorsoFromWeapon);
					newTorsoFromWeapon.SetTranslation(new Vector3(0.0f, 0.0f, 0.0f));
					newMotion = newTorsoFromWeapon.VMul4x3(in curMotion);
				}
				break;
			case HeadtrackMovementMode.ShootBoundedMouse_LookFace_MoveMouse:
			case HeadtrackMovementMode.ShootMoveLookMouseFace:
			case HeadtrackMovementMode.ShootFace_MoveFace:
			case HeadtrackMovementMode.ShootMouse_MoveFace:
			case HeadtrackMovementMode.ShootMoveMouse_LookFace:
			case HeadtrackMovementMode.ShootMoveLookMouse:
				newMotion = curMotion;
				break;
			default: Assert(false); break;
		}

		if (AlignTorsoAndViewToWeaponCountdown > 0) {
			AlignTorsoAndViewToWeaponCountdown--;

			MatrixAngles(TorsoFromMideye.As3x4(), out QAngle torsoFromHeadAngles);

			MatrixAngles(WorldFromWeapon.As3x4(), out QAngle weaponAngles);
			PlayerTorsoAngle[YAW] = weaponAngles[YAW] - torsoFromHeadAngles[YAW];
			NormalizeAngles(ref PlayerTorsoAngle);
		}

		PlayerLastMovement = newMotion;

		return true;
	}

	public bool CurrentlyZoomed() => WorldZoomScale != 1.0f;

	public void OverrideTorsoTransform(in Vector3 position, in QAngle angles) {
		if (AlignTorsoAndViewToWeaponCountdown > 0) {
			AlignTorsoAndViewToWeaponCountdown--;

			MatrixAngles(TorsoFromMideye.As3x4(), out QAngle torsoFromHeadAngles);

			OverrideTorsoOffset[YAW] = -torsoFromHeadAngles[YAW];
		}

		OverrideTorsoAngleActive = true;
		OverrideTorsoAngle = angles + OverrideTorsoOffset;

		OverrideTorsoAngle[PITCH] = 0;
		OverrideTorsoAngle[ROLL] = 0;

		NormalizeAngles(ref OverrideTorsoAngle);

		PlayerTorsoAngle = OverrideTorsoAngle;
	}

	public void CancelTorsoTransformOverride() => OverrideTorsoAngleActive = false;

	public bool CanOverlayHudQuad() {
		bool canOverlay = true;

		canOverlay = canOverlay && vr_render_hud_in_world.GetBool();
		canOverlay = canOverlay && (!vr_hud_never_overlay.GetBool());
		canOverlay = canOverlay && (vr_hud_axis_lock_to_world.GetInt() == 0);
		canOverlay = canOverlay && (hmmMovementActual != HeadtrackMovementMode.ShootFace_MoveTorso);

		return canOverlay;
	}

	public void GetHUDBounds(out Vector3 viewer, out Vector3 ul, out Vector3 ur, out Vector3 ll, out Vector3 lr) {
		Vector3 halfWidth = WorldFromHud.GetLeft() * -HudHalfWidth;
		Vector3 halfHeight = WorldFromHud.GetUp() * HudHalfHeight;
		Vector3 hudOrigin = PlayerViewOrigin + WorldFromHud.GetForward() * vr_hud_forward.GetFloat();

		viewer = PlayerViewOrigin;
		ul = hudOrigin - halfWidth + halfHeight;
		ur = hudOrigin + halfWidth + halfHeight;
		ll = hudOrigin - halfWidth - halfHeight;
		lr = hudOrigin + halfWidth - halfHeight;
	}

	public void RenderHUDQuad(bool blackout, bool translucent) {
		if (CanOverlayHudQuad())
			return;

		GetHUDBounds(out Vector3 head, out Vector3 ul, out Vector3 ur, out Vector3 ll, out Vector3 lr);

		using MatRenderContextPtr renderContext = new(materials);

		{
			IMaterial? mymat;
			if (translucent)
				mymat = materials.FindMaterial("vgui/inworldui", MaterialDefines.TEXTURE_GROUP_VGUI);
			else
				mymat = materials.FindMaterial("vgui/inworldui_opaque", MaterialDefines.TEXTURE_GROUP_VGUI);
			Assert(!mymat!.IsErrorMaterial());

			IMesh mesh = renderContext.GetDynamicMesh(true, null, null, mymat)!;

			MeshBuilder meshBuilder = new();
			meshBuilder.Begin(mesh, MaterialPrimitiveType.TriangleStrip, 2);

			meshBuilder.Position3fv(lr);
			meshBuilder.TexCoord2f(0, 1, 1);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(ll);
			meshBuilder.TexCoord2f(0, 0, 1);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(ur);
			meshBuilder.TexCoord2f(0, 1, 0);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(ul);
			meshBuilder.TexCoord2f(0, 0, 0);
			meshBuilder.AdvanceVertex();

			meshBuilder.End();
			mesh.Draw();
		}

		if (blackout) {
			Vector3 bul = 2 * head - lr;
			Vector3 bur = 2 * head - ll;
			Vector3 bll = 2 * head - ur;
			Vector3 blr = 2 * head - ul;

			IMaterial? mymat = materials.FindMaterial("vgui/black", MaterialDefines.TEXTURE_GROUP_VGUI);
			IMesh mesh = renderContext.GetDynamicMesh(true, null, null, mymat)!;

			MeshBuilder meshBuilder = new();
			meshBuilder.Begin(mesh, MaterialPrimitiveType.TriangleStrip, 8);

			meshBuilder.Position3fv(lr);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(blr);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(ll);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(bll);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(ul);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(bul);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(ur);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(bur);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(lr);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(blr);
			meshBuilder.AdvanceVertex();

			meshBuilder.End();
			mesh.Draw();

			meshBuilder.Begin(mesh, MaterialPrimitiveType.TriangleStrip, 2);

			meshBuilder.Position3fv(bur);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(bul);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(blr);
			meshBuilder.AdvanceVertex();

			meshBuilder.Position3fv(bll);
			meshBuilder.AdvanceVertex();

			meshBuilder.End();
			mesh.Draw();
		}
	}

	public float GetZoomedModeMagnification() => WorldZoomScale * vr_zoom_scope_scale.GetFloat();

	public bool ProcessCurrentTrackingState(float gameFOV) {
		WorldZoomScale = 1.0f;
		if (gameFOV != 0.0f) {
			gameFOV *= 1.0f / vr_zoom_multiplier.GetFloat();
			gameFOV = MathF.Min(gameFOV, 170.0f);

			float wantedGameTanfov = MathF.Tan(DEG2RAD(gameFOV * 0.5f));
			float overlayActualPhysicalTanfov = MathF.Tan(DEG2RAD(HudHorizontalFov * 0.5f));
			WorldZoomScale = wantedGameTanfov / overlayActualPhysicalTanfov;
		}

		return g_pSourceVR!.SampleTrackingState(gameFOV, 0.0f);
	}

	public ref readonly Matrix4x4 GetHudProjectionFromWorld() => ref HudProjectionFromWorld;

	public void GetTorsoRelativeAim(out Vector3 position, out QAngle angles) {
		MatrixAngles(TorsoFromMideye.As3x4(), out angles, out position);
		angles.Y += vr_aim_yaw_offset.GetFloat();
	}

	public float GetHUDDistance() => vr_hud_forward.GetFloat();

	public bool ShouldRenderHUDInWorld() => UseVR() && vr_render_hud_in_world.GetBool();

	public ref readonly Matrix4x4 GetWorldFromMidEye() => ref WorldFromMidEyeNoDebugCam;

	public void OverrideViewModelTransform(ref Vector3 vmorigin, ref QAngle vmangles, bool useLargeOverride) {
		AngleVectors(in vmangles, out Vector3 forward, out _, out _);

		float fwd = useLargeOverride ? vr_viewmodel_offset_forward_large.GetFloat() : vr_viewmodel_offset_forward.GetFloat();

		vmorigin += forward * fwd;
		MatrixAngles(WorldFromWeapon.As3x4(), out vmangles);
	}

	public void AlignTorsoAndViewToWeapon() {
		if (!UseVR())
			return;

		if (g_pSourceVR!.WillDriftInYaw())
			AlignTorsoAndViewToWeaponCountdown = 2;
	}

	public void PostProcessFrame(StereoEye eye) {
		if (!UseVR())
			return;

		g_pSourceVR!.DoDistortionProcessing(eye == StereoEye.Left ? VREye.Left : VREye.Right);
	}

	public void OverlayHUDQuadWithUndistort(in ViewSetup eyeView, bool doUndistort, bool blackout, bool translucent) {
		if (!UseVR())
			return;

		if (!CanOverlayHudQuad())
			return;

		GetHUDBounds(out _, out Vector3 vUL, out Vector3 vUR, out Vector3 vLL, out Vector3 vLR);

		render.GetMatricesForView(in eyeView, out _, out _, out Matrix4x4 worldToProjection, out _);

		worldToProjection.V3Mul(in vUL, out Vector3 pUL);
		worldToProjection.V3Mul(in vUR, out Vector3 pUR);
		worldToProjection.V3Mul(in vLL, out Vector3 pLL);
		worldToProjection.V3Mul(in vLR, out Vector3 pLR);

		Span<float> ndcHudBounds = [
			MathF.Min(MathF.Min(pUL.X, pUR.X), MathF.Min(pLL.X, pLR.X)),
			MathF.Min(MathF.Min(pUL.Y, pUR.Y), MathF.Min(pLL.Y, pLR.Y)),
			MathF.Max(MathF.Max(pUL.X, pUR.X), MathF.Max(pLL.X, pLR.X)),
			MathF.Max(MathF.Max(pUL.Y, pUR.Y), MathF.Max(pLL.Y, pLR.Y)),
		];
		VREye sourceVrEye = (eyeView.StereoEye == StereoEye.Left) ? VREye.Left : VREye.Right;

		g_pSourceVR!.CompositeHud(sourceVrEye, ndcHudBounds, doUndistort, blackout, translucent);
	}

	public void Activate() {
		if (g_pSourceVR == null)
			return;

		if (!ShouldForceVRActive()) {
			if (materials.GetCurrentConfigForVideoCard().VRModeAdapter == uint.MaxValue) {
				Warning("Enable VR mode in the video options before trying to use it.\n");
				return;
			}

			uint vrModeAdapter = g_pSourceVR.GetVRModeAdapter();
			if (vrModeAdapter == uint.MaxValue) {
				Warning("Unable to get VRMode adapter from OpenVR. VR mode cannot be enabled. Try restarting and then enabling VR again.\n");
				return;
			}

			if (materials.GetCurrentConfigForVideoCard().VRModeAdapter != vrModeAdapter) {
				Warning($"VR Mode expects adapter {vrModeAdapter} which is different from {materials.GetCurrentConfigForVideoCard().VRModeAdapter} which we are currently using. Try restarting and enabling VR mode again.\n");
				engine.ExecuteClientCmd("mat_enable_vrmode 0\n");
				return;
			}
		}

		if (UseVR())
			return;

		NonVRWindowed = materials.GetCurrentConfigForVideoCard().Windowed();
		surface.GetScreenSize(out NonVRWidth, out NonVRHeight);
		ConVarRef sdl_displayindex = new("sdl_displayindex");
		NonVRSDLDisplayIndex = sdl_displayindex.GetInt();

		if (!g_pSourceVR.Activate())
			return;

		engine.ExecuteClientCmd("mat_reset_rendertargets\n");

		engine.ExecuteClientCmd($"exec sourcevr_{COM_GetModDirectory()}.cfg\n");

		surface.SetSoftwareCursor(true);

#if !WIN32
		ConVarRef m_rawinput = new("m_rawinput");
		NonVRRawInput = m_rawinput.GetBool();
		m_rawinput.SetValue(1);

		ConVarRef mat_vsync = new("mat_vsync");
		mat_vsync.SetValue(0);
#endif

		surface.ForceScreenSizeOverride(true, BASE_WIDTH, BASE_HEIGHT);

		g_pSourceVR.GetViewportBounds(VREye.Left, out _, out _, out int viewportWidth, out int viewportHeight);
		surface.SetFullscreenViewportAndRenderTarget(0, 0, viewportWidth, viewportHeight, g_pSourceVR.GetRenderTarget(VREye.Left, WhichRenderTarget.Color));

		VGui.SetVRMode(true);

		if (!ShouldForceVRActive()) {
			if (g_pSourceVR.GetDisplayBounds(out VRRect rect))
				engine.ClientCmd_Unrestricted($"mat_setvideomode {rect.Width} {rect.Height} {(vr_force_windowed.GetBool() ? 1 : 0)}\n");
		}
	}

#if !WIN32
	bool NonVRRawInput;
#endif

	public void Deactivate() {
		if (!UseVR())
			return;

		g_pSourceVR!.Deactivate();

		surface.ForceScreenSizeOverride(false, 0, 0);
		materials.GetRenderContext().Viewport(0, 0, NonVRWidth, NonVRHeight);
		surface.SetFullscreenViewportAndRenderTarget(0, 0, NonVRWidth, NonVRHeight, null);

		ConVarRef cl_software_cursor = new("cl_software_cursor");
		surface.SetSoftwareCursor(cl_software_cursor.GetBool());

		ConVarRef sdl_displayindex = new("sdl_displayindex");
		sdl_displayindex.SetValue(NonVRSDLDisplayIndex);

#if !WIN32
		ConVarRef m_rawinput = new("m_rawinput");
		m_rawinput.SetValue(NonVRRawInput);
#endif

		IPanel? root = enginevgui.GetPanel(VGuiPanelType.ClientDll);
		root?.SetSize(NonVRWidth, NonVRHeight);
		root = enginevgui.GetPanel(VGuiPanelType.ClientDllTools);
		root?.SetSize(NonVRWidth, NonVRHeight);

		surface.GetScreenSize(out _, out _);

		engine.ExecuteClientCmd("mat_reset_rendertargets\n");

		engine.ClientCmd_Unrestricted($"mat_setvideomode {NonVRWidth} {NonVRHeight} {(NonVRWindowed ? 1 : 0)}\n");
	}

	public void StartupComplete() {
		if (vr_activate_default.GetBool() || ShouldForceVRActive())
			Activate();
	}
}
