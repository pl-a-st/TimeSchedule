using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Выбор предшественников на общей таблице с поиском, фильтрацией и сортировкой.</summary>
    public sealed partial class TemplatePredecessorForm : UnifiedWindowForm
    {
        /// <summary>Подбирает начальный размер после загрузки пользовательской раскладки.</summary>
        /// <param name="e">Данные события первого показа.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            table?.FitInitialWindow(this);
        }

        /// <summary>Общий контрол сохраняет отметки независимо от фильтра.</summary>
        private TemplateTable table;
        /// <summary>Подтверждённые логические номера в исходном порядке.</summary>
        internal string Value => string.Join(",", table.CheckedItems.OrderBy(r => r.Number).Select(r => r.Number));

        /// <summary>Создаёт статический интерфейс без обращения к хранилищу.</summary>
        public TemplatePredecessorForm() { InitializeComponent(); }

        /// <summary>Заполняет доступные задачи, исключая редактируемые строки и их потомков.</summary>
        /// <param name="all">Логические задачи в исходном порядке.</param>
        /// <param name="selected">Ранее выбранные идентификаторы.</param>
        /// <param name="excluded">Недопустимые идентификаторы, в том числе потомки.</param>
        internal TemplatePredecessorForm(IEnumerable<TemplateTask> all, IEnumerable<long> selected, IEnumerable<long> excluded) : this()
        {
            var checkedIds = new HashSet<long>(selected);
            var excludedIds = new HashSet<long>(excluded);
            table = new TemplateTable { Dock = DockStyle.Fill };
            tableHost.Controls.Add(table);
            table.SetItems(all.Select((t, i) => new TemplateTableRow { Task = t, Number = i + 1, Checked = checkedIds.Contains(t.Id) })
                .Where(r => !excludedIds.Contains(r.Task.Id)));
        }
    }
}
