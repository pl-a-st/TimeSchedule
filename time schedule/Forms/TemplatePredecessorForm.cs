using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Выбор предшественников на общей таблице с независимым обзором выбранных задач.</summary>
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
        internal string Value => string.Join("; ", selection.SelectedItems.OrderBy(r => r.Number).Select(r => r.Number));
        /// <summary>Панель независимых отметок и фактических назначений.</summary>
        private PredecessorSelectionPanel<TemplateTableRow> selection;

        /// <summary>Создаёт статический интерфейс без обращения к хранилищу.</summary>
        public TemplatePredecessorForm() { InitializeComponent(); }

        /// <summary>Заполняет доступные задачи, исключая редактируемые строки и их потомков.</summary>
        /// <param name="all">Строки логических задач с рассчитанными реквизитами.</param>
        /// <param name="selected">Ранее выбранные идентификаторы.</param>
        /// <param name="excluded">Недопустимые идентификаторы, в том числе потомки.</param>
        /// <param name="project">Используется схема черновика реального проекта.</param>
        /// <param name="tree">Дерево для фильтра принадлежности задач.</param>
        internal TemplatePredecessorForm(IEnumerable<TemplateTableRow> all, IEnumerable<long> selected, IEnumerable<long> excluded, bool project, TreeProjects tree) : this()
        {
            var checkedIds = new HashSet<long>(selected);
            var excludedIds = new HashSet<long>(excluded);
            ClientSize = new System.Drawing.Size(ClientSize.Width, Math.Min(640, Screen.FromPoint(Control.MousePosition).WorkingArea.Height - 70));
            MinimumSize = new System.Drawing.Size(MinimumSize.Width, 480);
            table = new TemplateTable(project, "TaskTable.templatePredecessors." + project + ".layout.txt") { Dock = DockStyle.Fill, ProjectTree = tree };
            table.SetItems(all.Where(r => !excludedIds.Contains(r.Task.Id)).Select(r =>
            {
                var row = TemplateTable.CopySelectionRow(r); row.Checked = checkedIds.Contains(row.Task.Id); return row;
            }));
            selection = new PredecessorSelectionPanel<TemplateTableRow>(table,
                new TemplateTable(project, "TaskTable.templateSelectedPredecessors." + project + ".layout.txt"),
                r => r.Number, TemplateTable.CopySelectionRow);
            tableHost.Controls.Add(selection);
            instructions.Text = "«Добавить отмеченные» переносит все отмеченные задачи, в том числе скрытые.\r\n" +
                "В нижней таблице — назначенные задачи; отметьте ненужные и нажмите «Убрать отмеченные».";
            FormClosing += (s, e) => selection.PrepareToClose();
        }
    }
}
