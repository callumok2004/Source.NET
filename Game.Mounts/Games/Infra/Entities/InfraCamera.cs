#if CLIENT_DLL || GAME_DLL
using Game.Shared;

using Source;
using Source.Common;
using Source.Common.Commands;

#if CLIENT_DLL
using Game.Client;
#else
using Game.Server;
#endif

namespace Game.Mounts.Entities;

[LinkEntityToClass("infra_camera", Mount = "infra")]
[NetworkName("CInfraCamera", Mount = "infra")]
public partial class InfraCamera : BaseCombatWeapon
{
	[NetworkTable]
	public static readonly new NetworkProp[] Props = [
	];

	static readonly ConVar sk_max_aa_batteries = new("sk_max_aa_batteries", "0", FCvar.Replicated);
	static readonly ConVar sk_max_d_batteries = new("sk_max_d_batteries", "0", FCvar.Replicated);

	const TimeUnit_t FireDelay = 0.8;
	const TimeUnit_t HeldFireDelay = 1.1;
	const int PictureCost = 4;
	const int DrainAmount = 1;
	const TimeUnit_t DrainFrequency = 3;

	bool Held;
	int SwapCharge;
	TimeUnit_t NextDrain;

	public override void Precache() {
		AmmoDef def = GetAmmoDef();
		if (def.Index("AABattery") == -1) {
			def.AddAmmoType("AABattery", DamageType.Direct, AmmoTracer.None, "", "", "sk_max_aa_batteries", 0, 0);
			def.AddAmmoType("DBattery", DamageType.Direct, AmmoTracer.None, "", "", "sk_max_d_batteries", 0, 0);
		}
		base.Precache();
	}

	public override bool Deploy() {
		NextDrain = gpGlobals.CurTime + DrainFrequency;
		return base.Deploy();
	}

	public override void PrimaryAttack() {
		if (iClip1 <= 0)
			return;

		NextPrimaryAttack = gpGlobals.CurTime + (Held ? HeldFireDelay : FireDelay);
		NextSecondaryAttack = gpGlobals.CurTime + FireDelay;
		iClip1 -= Math.Min(iClip1, PictureCost);

		SendWeaponAnim(Activity.ACT_VM_PRIMARYATTACK);
		WeaponSound(Shared.WeaponSound.Single);
		// todo: photograph infra_camera_target / corruption targets (Special1 sound, TLK_SUCCESSFUL_PHOTO)
	}

	public override void ItemPostFrame() {
		BasePlayer? owner = ToBasePlayer(GetOwner());
		if (owner != null) {
			if ((owner.Buttons & InButtons.Attack) == 0)
				Held = false;
			else if (NextPrimaryAttack > gpGlobals.CurTime)
				Held = true;
		}

#if GAME_DLL
		if (NextDrain <= gpGlobals.CurTime) {
			NextDrain = gpGlobals.CurTime + DrainFrequency;
			if (iClip1 > 0)
				iClip1 = Math.Max(0, iClip1 - DrainAmount);
		}
#endif

		base.ItemPostFrame();
	}

	public override bool Reload() {
		int charge = iClip1;
		if (!DefaultReload(GetMaxClip1(), GetMaxClip2(), Activity.ACT_VM_RELOAD))
			return false;

		SwapCharge = Math.Max(0, charge);
		WeaponSound(Shared.WeaponSound.Reload);
		return true;
	}

	public override void FinishReload() {
		base.FinishReload();

		BaseCombatCharacter? owner = GetOwner();
		if (owner == null || SwapCharge <= 0)
			return;

		int taken = Math.Min(SwapCharge, owner.GetAmmoCount(PrimaryAmmoType));
		owner.RemoveAmmo(taken, PrimaryAmmoType);
		iClip1 = iClip1 - SwapCharge + taken;
		SwapCharge = 0;
	}
}
#endif
