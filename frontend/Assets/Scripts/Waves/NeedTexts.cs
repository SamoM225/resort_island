namespace ResortIsland.Waves
{
    public static class NeedTexts
    {
        public const string WorkerHelp = "Oh, someone's here to help!";

        public static string DisplayName(string needId)
        {
            if (string.IsNullOrEmpty(needId))
                return string.Empty;

            return char.ToUpperInvariant(needId[0]) + needId.Substring(1);
        }

        public static string QueueGrowingToast(string needName) => $"{needName}: queue growing";

        public static string CatchingUpToast(string needName) => $"{needName}: catching up";

        public static string QueueWarning(string needName) => $"{needName} Queue Growing";

        public static string GuestQuote(string needName) => $"Waiting for {needName.ToLowerInvariant()} takes a bit too long.";
    }
}