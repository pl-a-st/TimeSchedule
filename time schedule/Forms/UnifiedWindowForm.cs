namespace time_schedule
{
    /// <summary>Базовая форма новых окон с автоматическим применением единого пула контролов TimeSchedule.</summary>
    /// <remarks>До переноса существующих окон StyledWindowForm сохраняет прежний режим оформления.</remarks>
    public class UnifiedWindowForm : StyledWindowForm
    {
        /// <summary>Создаёт пустую форму, доступную для наследования и редактирования в Windows Forms Designer.</summary>
        public UnifiedWindowForm() { }

        /// <summary>Включает единый механизм оформления после запуска приложения без дополнительных действий наследуемой формы.</summary>
        internal sealed override bool UseUnifiedInputLayout { get { return true; } }
    }
}
