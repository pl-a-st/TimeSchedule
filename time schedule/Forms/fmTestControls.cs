using System;
using System.Windows.Forms;
using System.Linq;

namespace time_schedule
{
    /// <summary>Проверяет стандартные и существующие специализированные контролы без рабочих данных.</summary>
    public partial class fmTestControls : StyledWindowForm
    {
        /// <summary>Испытывает общий механизм компоновки до его распространения на рабочие окна.</summary>
        internal override bool UseUnifiedInputLayout { get { return true; } }

        /// <summary>Создаёт образцы контролов из редактируемого Designer.</summary>
        public fmTestControls()
        {
            InitializeComponent();
        }

        /// <summary>Наполняет образцы только в запущенном окне, не в конструкторе Designer.</summary>
        /// <param name="e">Данные события жизненного цикла формы.</param>
        protected override void OnLoad(EventArgs e)
        {
            treeSample.Nodes.Add(new TreeNode("Проект", new[] { new TreeNode("Задача 1"), new TreeNode("Задача 2") }));
            treeSample.Nodes[0].Nodes.AddRange(Enumerable.Range(3, 18).Select(i => new TreeNode("Задача " + i)).ToArray());
            treeSample.Nodes[0].Nodes.Add(new TreeNode("Длинное название для проверки горизонтальной прокрутки") { ToolTipText = "Встроенная подсказка TreeView" });
            treeSample.ExpandAll();
            listView.Items.AddRange(Enumerable.Range(1, 24).Select(i => new ListViewItem(new[] { "Образец " + i, "Состояние " + i })
            { ToolTipText = "Встроенная подсказка ListView: образец " + i }).ToArray());
            for (int i = 1; i <= 24; i++) gridSample.Rows.Add("Образец " + i, i % 2 == 0);
            lstChecked.SetItemChecked(0, true);
            lstChecked.SetItemCheckState(1, CheckState.Indeterminate);
            calendar.SetDate(new DateTime(2026, 11, 28));
            base.OnLoad(e);
            cmbList.SelectedIndex = 0;
        }

        /// <summary>Запускает существующий индикатор неопределённого прогресса после показа окна.</summary>
        /// <param name="e">Данные события жизненного цикла формы.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            marquee.StartAnimation();
        }

        /// <summary>Переключает тему только в текущем испытательном процессе.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void ThemeClick(object sender, EventArgs e)
        {
            ThemeManager.SetTheme(ThemeManager.Current == ThemeKind.Light ? ThemeKind.Dark : ThemeKind.Light);
            lblEvent.Text = "Тема: " + ThemeManager.Current;
        }

        /// <summary>Открывает проверку компоновки с тем же общим механизмом оформления.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void LayoutClick(object sender, EventArgs e)
        {
            using (var form = new fmTestLayout()) form.ShowDialog(this);
        }

        /// <summary>Проверяет возврат результата модального окна.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void DialogClick(object sender, EventArgs e)
        {
            using (var form = new fmTestDialog()) lblEvent.Text = "Диалог: " + form.ShowDialog(this);
        }

        /// <summary>Завершает изолированный испытательный сеанс.</summary>
        private void CloseClick(object sender, EventArgs e) { Close(); }

        /// <summary>Переключает доступность образцов без блокировки навигации.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void DisableChanged(object sender, EventArgs e)
        {
            grpInput.Enabled = grpChoice.Enabled = grpData.Enabled = !chkDisable.Checked;
            txtSearch.Enabled = !chkDisable.Checked;
        }

        /// <summary>Показывает источник стандартного события без изменения значения контрола.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void SampleChanged(object sender, EventArgs e)
        {
            var control = sender as Control;
            var item = sender as ToolStripItem;
            lblEvent.Text = "Событие: " + (control != null ? control.Name : item != null ? item.Name : "неизвестный источник");
        }

        /// <summary>Проверяет событие LinkClicked без обращения к сети.</summary>
        private void LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            linkSample.LinkVisited = true;
            SampleChanged(sender, e);
        }
        /// <summary>Проверяет событие ItemCheck до изменения флажка.</summary>
        private void ItemChecked(object sender, ItemCheckEventArgs e) { SampleChanged(sender, e); }
        /// <summary>Проверяет уведомление календаря об изменении даты.</summary>
        private void DateChanged(object sender, DateRangeEventArgs e) { SampleChanged(sender, e); }
        /// <summary>Проверяет уведомление о выборе узла.</summary>
        private void TreeSelected(object sender, TreeViewEventArgs e) { SampleChanged(sender, e); }
        /// <summary>Проверяет завершение изменения значения ячейки.</summary>
        private void GridChanged(object sender, DataGridViewCellEventArgs e) { SampleChanged(sender, e); }
        /// <summary>Отображает значение регулятора в индикаторе.</summary>
        private void TrackChanged(object sender, EventArgs e)
        {
            if (sender is TrackBar regulator) progress.Value = regulator.Value;
            SampleChanged(sender, e);
        }
    }
}
