using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace time_schedule
{
    public partial class fmSelectTask : StyledWindowForm
    {
        /// <summary>Устанавливает порядок Tab и клавиши Enter/Esc для выбора задачи и отмены.</summary>
        public fmSelectTask()
        {
            InitializeComponent();
            tBxTargetTask.TabIndex = 0;
            lBxTasks.TabIndex = 1;
            btnSelectTask.TabIndex = 2;
            bTnCacel.TabIndex = 3;
            AcceptButton = btnSelectTask;
            CancelButton = bTnCacel;
        }
        /// <summary>
        /// Выравнивает поле поиска, список задач и кнопки с сохранением
        /// одинаковых боковых отступов после применения темы.
        /// </summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            Control content = lBxTasks.Parent;
            Control search = ThemeControlStyler.GetVisualControl(tBxTargetTask);

            if (content == null || search == null ||
                search.Parent != content ||
                btnSelectTask.Parent != content ||
                bTnCacel.Parent != content)
                return;

            int margin = lBxTasks.Left;
            int gap = Math.Max(6, margin * 2 / 3);

            int buttonLeft = content.ClientSize.Width
                - margin - btnSelectTask.Width;

            int listWidth = buttonLeft - gap - lBxTasks.Left;
            if (listWidth <= 0) return;

            btnSelectTask.Left = buttonLeft;
            bTnCacel.Left = buttonLeft;

            lBxTasks.Width = listWidth;

            search.SetBounds(
                lBxTasks.Left,
                search.Top,
                listWidth,
                search.Height);
        }
        private void btnSelectTask_Click(object sender, EventArgs e)
        {
            if (lBxTasks.SelectedIndex == -1)
            {
                ThemedMessageBox.Show("Не выбрана задача.");
                return;
            }
            foreach (Task task in Program.ListTasksAllPersonToSave.Tasks)
            {
                if (task.Number == Convert.ToInt32(lBxTasks.SelectedItem.ToString().Split('\t')[0]))
                {
                    Program.Task=task;
                    break;
                }
            }
            this.Close();
        }

        private void fmSelectTask_Load(object sender, EventArgs e)
        {
            this.TopMost = true;
            Program.Task = new Task();
            LoadLBxTasks();
        }
        private void LoadLBxTasks()
        {
            lBxTasks.Items.Clear();
            foreach (Task task in Program.ListTasksAllPersonToSave.Tasks)
            {
                lBxTasks.Items.Add(task.Number.ToString() + "\t" + task.Name);
            }
        }
        private void LoadLBxTasks(string targetTaskName)
        {
            lBxTasks.Items.Clear();
            foreach (Task task in Program.ListTasksAllPersonToSave.Tasks)
            {
                if (task.Name.ToUpper().Contains(targetTaskName.ToUpper()) ||
                    task.Number.ToString().Contains(targetTaskName))
                    lBxTasks.Items.Add(task.Number.ToString() + "\t" + task.Name);
            }
        }

        private void tBxTargetTask_TextChanged(object sender, EventArgs e)
        {
            LoadLBxTasks(tBxTargetTask.Text);
        }

        private void bTnCacel_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
