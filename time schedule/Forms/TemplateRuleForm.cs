using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Редактор правила размещения задачи.</summary>
    public sealed partial class TemplateRuleForm : UnifiedWindowForm
    {
        /// <summary>Подтверждённое значение правила размещения.</summary>
        internal string Value { get; private set; }

        /// <summary>Создаёт интерфейс без модели для Designer.</summary>
        public TemplateRuleForm() { InitializeComponent(); }

        /// <summary>Заполняет правило, не изменяя исходную задачу.</summary>
        internal TemplateRuleForm(TemplateTask task, TemplateDirection direction, bool boundaryKnown) : this()
        {
            var opposite = direction == TemplateDirection.FromStart ? TemplatePlacement.BeforeFinish : TemplatePlacement.AfterStart;
            for (int i = 0; i < TemplateTable.Placements.Length; i++)
                if (boundaryKnown || i != (int)opposite || i == (int)task.Placement) choices.Items.Add(TemplateTable.Placements[i]);
            choices.SelectedItem = TemplateTable.Placements[(int)task.Placement];
            hint.Text = direction == TemplateDirection.FromStart ?
                "Автоматически — от начала проекта или окончания предшественника.\r\nПосле начала — начало задачи относительно начала проекта.\r\nДо окончания — после определения даты завершения." :
                "Автоматически — от окончания проекта или начала последователя.\r\nДо окончания — окончание задачи относительно завершения проекта.\r\nПосле начала — после определения даты начала.";
            ok.Click += (s, e) => { Value = choices.SelectedItem as string; DialogResult = DialogResult.OK; Close(); };
        }
    }
}
