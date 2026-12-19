namespace DarkFantasy.Core
{
    /// <summary>
    /// Something that can briefly dodge projectiles, such as a rolling player. While evading,
    /// bullets fly straight through it instead of stopping.
    /// </summary>
    public interface IEvasive
    {
        bool IsEvading { get; }
    }
}
