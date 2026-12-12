using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class TemplateSourceForm
    {
        /// <summary>Элемент компоновки body.</summary>
        private Panel body;
        /// <summary>Элемент компоновки tableHost.</summary>
        private Panel tableHost;
        /// <summary>Элемент компоновки children.</summary>
        private CheckBox children;
        /// <summary>Элемент компоновки bottom.</summary>
        private Panel bottom;
        /// <summary>Элемент компоновки ok.</summary>
        private Button ok;
        /// <summary>Элемент компоновки cancel.</summary>
        private Button cancel;

        /// <summary>Статическая компоновка, доступная в Windows Forms Designer.</summary>
        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.body = new Panel();
            this.tableHost = new Panel();
            this.children = new CheckBox();
            this.bottom = new Panel();
            this.ok = new Button();
            this.cancel = new Button();
            this.body.Name = "body";
            this.body.Dock = DockStyle.Fill;
            this.body.Padding = new Padding(10, 6, 10, 6);
            this.tableHost.Name = "tableHost";
            this.tableHost.Dock = DockStyle.Fill;
            this.children.Name = "children";
            this.children.Text = "Включать дочерние проекты";
            this.children.Dock = DockStyle.Top;
            this.children.Height = 30;
            this.children.Checked = true;
            this.bottom.Name = "bottom";
            this.bottom.Dock = DockStyle.Bottom;
            this.bottom.Height = 42;
            this.bottom.Padding = new Padding(0, 6, 0, 6);
            this.ok.Name = "ok";
            this.ok.Text = "Открыть редактор";
            this.ok.Dock = DockStyle.Right;
            this.ok.Width = 160;
            this.ok.DialogResult = DialogResult.OK;
            this.cancel.Name = "cancel";
            this.cancel.Text = "Отмена";
            this.cancel.Dock = DockStyle.Right;
            this.cancel.Width = 100;
            this.cancel.DialogResult = DialogResult.Cancel;
            this.ClientSize = new Size(1000, 500);
            this.MinimumSize = new Size(700, 400);
            this.StartPosition = FormStartPosition.CenterParent;
            this.AcceptButton = this.ok;
            this.CancelButton = this.cancel;
            this.Text = "Задачи исходного проекта";
            this.Controls.Add(this.body);
            this.body.Controls.Add(this.tableHost);
            this.body.Controls.Add(this.children);
            this.body.Controls.Add(this.bottom);
            this.bottom.Controls.Add(this.ok);
            this.bottom.Controls.Add(this.cancel);
            this.ResumeLayout(false);
        }
    }
}
