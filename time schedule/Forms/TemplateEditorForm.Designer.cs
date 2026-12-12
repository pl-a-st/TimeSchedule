using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class TemplateEditorForm
    {
        /// <summary>Элемент компоновки nameCaption.</summary>
        private Label nameCaption;
        /// <summary>Элемент компоновки name.</summary>
        private TextBox name;
        /// <summary>Элемент компоновки descriptionCaption.</summary>
        private Label descriptionCaption;
        /// <summary>Элемент компоновки description.</summary>
        private TextBox description;

        /// <summary>Статическая компоновка, доступная в Windows Forms Designer.</summary>
        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.nameCaption = new Label();
            this.name = new TextBox();
            this.descriptionCaption = new Label();
            this.description = new TextBox();
            this.nameCaption.Name = "nameCaption";
            this.nameCaption.Location = new Point(0, 3);
            this.nameCaption.Size = new Size(155, 25);
            this.nameCaption.Text = "Название шаблона";
            this.nameCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.name.Name = "name";
            this.name.MaxLength = 120;
            this.name.Location = new Point(160, 5);
            this.name.Size = new Size(630, 23);
            this.name.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.descriptionCaption.Name = "descriptionCaption";
            this.descriptionCaption.Location = new Point(0, 37);
            this.descriptionCaption.Size = new Size(155, 25);
            this.descriptionCaption.Text = "Описание";
            this.descriptionCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.description.Name = "description";
            this.description.Location = new Point(160, 39);
            this.description.Size = new Size(630, 23);
            this.description.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.header.Height = 70;
            this.datesHost.Height = 119;
            this.datesFrame.Height = 86;
            this.dateNote.Visible = true;
            this.accept.Text = "Сохранить";
            this.Text = "Редактор шаблона проекта";
            this.header.Controls.Add(this.nameCaption);
            this.header.Controls.Add(this.name);
            this.header.Controls.Add(this.descriptionCaption);
            this.header.Controls.Add(this.description);
            this.ResumeLayout(false);
        }
    }
}
