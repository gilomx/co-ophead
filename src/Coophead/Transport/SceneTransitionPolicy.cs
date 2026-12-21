namespace Coophead.Transport
{
    internal static class SceneTransitionPolicy
    {
        public static bool SupportsCoordinatedScene(string sceneName)
        {
            return !string.IsNullOrEmpty(sceneName) &&
                (sceneName.StartsWith("scene_level_") ||
                    sceneName.StartsWith("scene_map_"));
        }

        public static bool HasMatchingContext(SceneCommand command,
            bool hasContext, SessionContext context)
        {
            if (command.SceneName == "scene_title" ||
                command.SceneName == "scene_slot_select")
                return true;
            if (!hasContext)
                return false;
            if (!command.IsCoordinatedTransition)
                return true;
            return context.LoadTransitionId == command.Sequence &&
                (command.SceneName != SlimeFightPolicy.SceneName ||
                    context.Difficulty == command.Difficulty);
        }
    }
}
