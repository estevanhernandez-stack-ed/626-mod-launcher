namespace ModManager.App.Text;

/// <summary>A Lazy that can be dropped and built again. Loc holds its ResourceLoader in one, so a language switch can make
/// the next lookup build a loader in the new language (L8a).</summary>
internal sealed class Resettable<T>(Func<T> create)
{
    private Lazy<T> _lazy = new(create);

    public T Value => Volatile.Read(ref _lazy).Value;

    public void Reset() => Volatile.Write(ref _lazy, new Lazy<T>(create));
}
