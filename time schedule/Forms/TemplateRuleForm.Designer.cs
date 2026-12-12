using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class TemplateRuleForm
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
        /// <summary>Элемент компоновки hint.</summary>
        private Label hint;
        /// <summary>Элемент компоновки choices.</summary>
        private ComboBox choices;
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
            this.hint = new Label();
            this.choices = new ComboBox();
            this.bottom = new Panel();
            this.ok = new Button();
            this.cancel = new Button();
            this.body.Name = "body";
            this.body.Dock = DockStyle.Fill;
            this.body.Padding = new Padding(10);
            this.hint.Name = "hint";
            this.hint.Size = new Size(580, 58);
            this.hint.Text = "Автоматически — расчёт от окончания или последователя.\r\nДо окончания проекта — фиксирует окончание задачи.\r\nПосле начала проекта — фиксирует начало задачи.";
            this.hint.TextAlign = ContentAlignment.MiddleLeft;
            this.hint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.hint.Location = new Point(10, 6);
            this.choices.Name = "choices";
            this.choices.Location = new Point(10, 74);
            this.choices.Size = new Size(580, 24);
            this.choices.DropDownStyle = ComboBoxStyle.DropDownList;
            this.choices.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.bottom.Name = "bottom";
            this.bottom.Dock = DockStyle.Bottom;
            this.bottom.Height = 44;
            this.bottom.Padding = new Padding(10, 6, 10, 6);
            this.ok.Name = "ok";
            this.ok.Text = "Применить";
            this.ok.Dock = DockStyle.Right;
            this.ok.Width = 110;
            this.cancel.Name = "cancel";
            this.cancel.Text = "Отмена";
            this.cancel.Dock = DockStyle.Right;
            this.cancel.Width = 95;
            this.cancel.DialogResult = DialogResult.Cancel;
            this.ClientSize = new Size(600, 164);
            this.body.Size = new Size(600, 120);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.AcceptButton = this.ok;
            this.CancelButton = this.cancel;
            this.Text = "Правило размещения";
            this.Controls.Add(this.body);
            this.body.Controls.Add(this.hint);
            this.body.Controls.Add(this.choices);
            this.Controls.Add(this.bottom);
            this.bottom.Controls.Add(this.ok);
            this.bottom.Controls.Add(this.cancel);
            this.themeControlAppearance.SetButtonColorRole(this.ok, ButtonColorRole.Accent);
            this.ResumeLayout(false);
        }
    }
}
