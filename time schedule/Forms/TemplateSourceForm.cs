using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Выбор задач исходного проекта на общей таблице.</summary>
    public sealed partial class TemplateSourceForm : UnifiedWindowForm
    {
        /// <summary>Подбирает начальный размер после загрузки пользовательской раскладки.</summary>
        /// <param name="e">Данные события первого показа.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            table?.FitInitialWindow(this);
        }

        /// <summary>Выбранные исходные задачи без изменения хранилища.</summary>
        internal List<Task> SelectedTasks => table.CheckedItems.Select(r => r.Original).ToList();
        /// <summary>Общий табличный контрол.</summary>
        private TaskTableControl table;

        /// <summary>Создаёт интерфейс без доступа к данным.</summary>
        public TemplateSourceForm() { InitializeComponent(); }

        /// <summary>Заполняет таблицу независимым набором исходных задач.</summary>
        /// <param name="matched">Задачи ветви для включения в шаблон.</param>
        /// <param name="path">Путь выбранной ветви.</param>
        /// <param name="tree">Справочник проектов.</param>
        /// <param name="allTasks">Полный снимок проекта для фильтра предшественников.</param>
        internal TemplateSourceForm(List<Task> matched, string path, TreeProjects tree, IEnumerable<Task> allTasks) : this()
        {
            table = new TaskTableControl { Dock = DockStyle.Fill, ProjectTree = tree };
            table.Configure(false, false); tableHost.Controls.Add(table);
            table.PredecessorFilterSource = () => allTasks.Select(TaskTableRow.FromTask);
            Action fill = () => table.SetItems(matched.Where(t => children.Checked ||
                TaskProjectPaths.Parse(TaskProjectPaths.Format(t.GetTreeProjects())).Any(p =>
                    TaskProjectPaths.Parse(path).Any(q => p.SequenceEqual(q))))
                .Select(t => { var row = TaskTableRow.FromTask(t); row.Checked = true; return row; }));
            children.CheckedChanged += (sender, args) => fill();
            fill();
        }
    }
}
