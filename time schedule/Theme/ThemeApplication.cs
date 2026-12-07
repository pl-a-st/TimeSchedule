namespace time_schedule
{
    /// <summary>Разрешает оформление в запущенном приложении, не активируя его в Designer.</summary>
    internal static class ThemeApplication
    {
        /// <summary>Признак запуска единой системы оформления.</summary>
        private static bool started;

        /// <summary>Признак запуска приложения из точки входа, отсутствующий в Designer.</summary>
        internal static bool IsStarted { get { return started; } }

        /// <summary>Разрешает оформление; жизненным циклом своих контролов управляют сами окна.</summary>
        internal static void Start()
        {
            started = true;
        }
    }
}
