namespace DarkFantasy.Core
{
    /// <summary>
    /// Which door the hero just left by: set by a door right before it loads the next scene and
    /// read once by the scene that loads, so he can come back out of the matching door.
    /// </summary>
    public static class SceneEntry
    {
        private static string _cameFrom;

        public static void Leaving(string sceneName) => _cameFrom = sceneName;

        /// <summary>True (once) when the hero came here through a door of the named scene.</summary>
        public static bool TakeArrivalFrom(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || _cameFrom != sceneName) return false;
            _cameFrom = null;
            return true;
        }
    }
}
