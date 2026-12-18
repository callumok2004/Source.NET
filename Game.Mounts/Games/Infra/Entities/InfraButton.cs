#if GAME_DLL
using Game.Server;
using Game.Shared;

using Source;
using Source.Common;

namespace Game.Mounts.Entities;

[LinkEntityToClass("infra_button", Mount = "infra")]
public class InfraButton : BaseDoor
{
	public static readonly new DataMap DataDesc = new(typeof(InfraButton), BaseDoor.DataDesc, [
		DEFINE<InfraButton>.INPUTFUNC(FieldType.Void, "Press", nameof(InputPress), (INPUTFUNCPTR)((self, data) => ((InfraButton)self).InputPress(data))),

		DEFINE<InfraButton>.OUTPUT(nameof(OnStartPressing), "OnStartPressing", eventFuncs),
		DEFINE<InfraButton>.OUTPUT(nameof(OnStopPressing), "OnStopPressing", eventFuncs),
		DEFINE<InfraButton>.OUTPUT(nameof(OnPressed), "OnPressed", eventFuncs),
		DEFINE<InfraButton>.OUTPUT(nameof(OnDamaged), "OnDamaged", eventFuncs),
	]);
	public override DataMap? GetDataDescMap() => DataDesc;

	public OutputEvent OnStartPressing = new();
	public OutputEvent OnStopPressing = new();
	public OutputEvent OnPressed = new();
	public OutputEvent OnDamaged = new();

	public override void Use(BaseEntity? activator, BaseEntity? caller, UseType useType, float value) => Press(activator);

	public void InputPress(InputData inputdata) => Press(inputdata.Activator);

	void Press(BaseEntity? activator) {
		DevMsg($"infra_button '{GetEntityName()}' pressed\n");
		OnPressed.FireOutput(activator, this);
	}
}
#endif
