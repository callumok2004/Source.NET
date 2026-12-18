#if GAME_DLL
using Game.Server;
using Game.Shared;

namespace Game.Mounts.Entities;

[LinkEntityToClass("infra_person", Mount = "infra")]
public class InfraPerson : GenericActor;
#endif
