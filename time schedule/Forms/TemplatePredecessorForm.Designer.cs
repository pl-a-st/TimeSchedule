using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class TemplatePredecessorForm
    {
        /// <summary>Компоненты тематического оформления формы.</summary>
        private System.ComponentModel.IContainer components;
        /// <summary>Штатные расширенные свойства дизайна.</summary>
        private ThemeControlAppearance themeControlAppearance;

        /// <summary>Освобождает компоненты оформления вместе с формой.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null) components.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Элемент компоновки body.</summary>
        private Panel body;
        /// <summary>Элемент компоновки tableHost.</summary>
        private Panel tableHost;
        /// <summary>Пояснение порядка выбора и поиска предшественников.</summary>
        private Label instructions;
        /// <summary>Элемент компоновки bottom.</summary>
        private Panel bottom;
        /// <summary>Элемент компоновки ok.</summary>
        private Button ok;
        /// <summary>Элемент компоновки cancel.</summary>
        private Button cancel;

        /// <summary>Статическая компоновка, доступная в Windows Forms Designer.</summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.themeControlAppearance = new ThemeControlAppearance(this.components);
            this.SuspendLayout();
            this.body = new Panel();
            this.tableHost = new Panel();
            this.instructions = new Label();
            this.bottom = new Panel();
            this.ok = new Button();
            this.cancel = new Button();
            this.body.Name = "body";
            this.body.Dock = DockStyle.Fill;
            this.body.Padding = new Padding(10, 6, 10, 6);
            this.tableHost.Name = "tableHost";
            this.tableHost.Dock = DockStyle.Fill;
            this.instructions.Name = "instructions";
            this.instructions.Dock = DockStyle.Top;
            this.instructions.Height = 62;
            this.instructions.Text = "Отметьте предшественников. Задача начнётся после завершения всех выбранных задач.\r\n" +
                "Для поиска и фильтрации используйте поля над столбцами. Скрытые отметки сохраняются.";
            this.instructions.TextAlign = ContentAlignment.MiddleLeft;
            this.bottom.Name = "bottom";
            this.bottom.Dock = DockStyle.Bottom;
            this.bottom.Height = 42;
            this.bottom.Padding = new Padding(0, 6, 0, 6);
            this.ok.Name = "ok";
            this.ok.Text = "Применить";
            this.ok.Dock = DockStyle.Right;
            this.ok.Width = 160;
            this.ok.DialogResult = DialogResult.OK;
            this.cancel.Name = "cancel";
            this.cancel.Text = "Отмена";
            this.cancel.Dock = DockStyle.Right;
            this.cancel.Width = 100;
            this.cancel.DialogResult = DialogResult.Cancel;
            this.ClientSize = new Size(850, 530);
            this.MinimumSize = new Size(690, 400);
            this.StartPosition = FormStartPosition.CenterParent;
            this.AcceptButton = this.ok;
            this.CancelButton = this.cancel;
            this.Text = "Начать после №";
            this.Controls.Add(this.body);
            this.body.Controls.Add(this.tableHost);
            this.body.Controls.Add(this.instructions);
            this.body.Controls.Add(this.bottom);
            this.bottom.Controls.Add(this.ok);
            this.bottom.Controls.Add(this.cancel);
            this.themeControlAppearance.SetButtonColorRole(this.ok, ButtonColorRole.Accent);
            this.ResumeLayout(false);
        }
    }
}
