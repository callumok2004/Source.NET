namespace Source;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CopyClearAttribute : Attribute;

public interface ICopyClear<T> where T : class
{
	void CopyTo(T dest);
	void Clear();
}
