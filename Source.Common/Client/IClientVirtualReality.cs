namespace Source.Common.Client;

public interface IClientVirtualReality
{
	public const string CLIENTVIRTUALREALITY_INTERFACE_VERSION = "ClientVirtualReality001";

	bool Init();
	void Shutdown();

	void DrawMainMenu();
}
