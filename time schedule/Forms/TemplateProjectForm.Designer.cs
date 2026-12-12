using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class TemplateProjectForm
    {
        /// <summary>Отдельная группа выбора файла и управления шаблонами.</summary>
        private StyledGroupBox templateGroup;
        /// <summary>Заголовок рабочей области подготовки проекта, независимой от управления шаблонами.</summary>
        private Label preparationCaption;
        /// <summary>Элемент компоновки catalogCaption.</summary>
        private Label catalogCaption;
        /// <summary>Элемент компоновки catalog.</summary>
        private ComboBox catalog;
        /// <summary>Элемент компоновки btnCreate.</summary>
        private Button btnCreate;
        /// <summary>Элемент компоновки btnExtract.</summary>
        private Button btnExtract;
        /// <summary>Элемент компоновки btnCopy.</summary>
        private Button btnCopy;
        /// <summary>Элемент компоновки btnEdit.</summary>
        private Button btnEdit;
        /// <summary>Элемент компоновки details.</summary>
        private TextBox details;
        /// <summary>Подпись описания выбранного шаблона.</summary>
        private Label detailsCaption;
        /// <summary>Подпись физического адреса шаблона.</summary>
        private Label templatePathCaption;
        /// <summary>Полный путь выбранного файла, доступный для копирования.</summary>
        private TextBox templatePath;
        /// <summary>Подключение ранее сохранённого файла.</summary>
        private Button btnOpen;
        /// <summary>Элемент компоновки targetCaption.</summary>
        private Label targetCaption;
        /// <summary>Элемент компоновки btnChoose.</summary>
        private Button btnChoose;
        /// <summary>Элемент компоновки btnTree.</summary>
        private Button btnTree;
        /// <summary>Элемент компоновки target.</summary>
        private Label target;

        /// <summary>Статическая компоновка, доступная в Windows Forms Designer.</summary>
        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.templateGroup = new StyledGroupBox();
            this.templateGroup.SuspendLayout();
            this.catalogCaption = new Label();
            this.catalog = new ComboBox();
            this.btnCreate = new Button();
            this.btnExtract = new Button();
            this.btnCopy = new Button();
            this.btnEdit = new Button();
            this.details = new TextBox();
            this.detailsCaption = new Label();
            this.templatePathCaption = new Label();
            this.templatePath = new TextBox();
            this.btnOpen = new Button();
            this.preparationCaption = new Label();
            this.targetCaption = new Label();
            this.btnChoose = new Button();
            this.btnTree = new Button();
            this.target = new Label();
            this.templateGroup.Name = "templateGroup";
            this.templateGroup.Text = "Управление шаблонами";
            this.templateGroup.Location = new Point(0, 0);
            this.templateGroup.Size = new Size(1230, 136);
            this.templateGroup.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.catalogCaption.Name = "catalogCaption";
            this.catalogCaption.Location = new Point(12, 18);
            this.catalogCaption.Size = new Size(140, 25);
            this.catalogCaption.Text = "Шаблон проекта";
            this.catalogCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.catalog.Name = "catalog";
            this.catalog.Location = new Point(157, 20);
            this.catalog.Size = new Size(430, 25);
            this.catalog.DropDownStyle = ComboBoxStyle.DropDownList;
            this.btnCreate.Name = "btnCreate";
            this.btnCreate.Location = new Point(597, 17);
            this.btnCreate.Size = new Size(76, 28);
            this.btnCreate.Text = "Создать";
            this.btnExtract.Name = "btnExtract";
            this.btnExtract.Location = new Point(679, 17);
            this.btnExtract.Size = new Size(88, 28);
            this.btnExtract.Text = "Из проекта";
            this.btnCopy.Name = "btnCopy";
            this.btnCopy.Location = new Point(773, 17);
            this.btnCopy.Size = new Size(96, 28);
            this.btnCopy.Text = "Копировать";
            this.btnEdit.Name = "btnEdit";
            this.btnEdit.Location = new Point(875, 17);
            this.btnEdit.Size = new Size(110, 28);
            this.btnEdit.Text = "Редактировать";
            this.details.Name = "details";
            this.detailsCaption.Name = "detailsCaption";
            this.detailsCaption.Text = "Описание";
            this.detailsCaption.Location = new Point(12, 49);
            this.detailsCaption.Size = new Size(140, 25);
            this.detailsCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.details.Location = new Point(157, 49);
            this.details.Size = new Size(1055, 48);
            this.details.Multiline = true;
            this.details.ReadOnly = true;
            this.details.ScrollBars = ScrollBars.Vertical;
            this.details.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.templatePathCaption.Name = "templatePathCaption";
            this.templatePathCaption.Location = new Point(12, 104);
            this.templatePathCaption.Size = new Size(140, 25);
            this.templatePathCaption.Text = "Адрес файла шаблона";
            this.templatePathCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.templatePath.Name = "templatePath";
            this.templatePath.Location = new Point(157, 105);
            this.templatePath.Size = new Size(930, 23);
            this.templatePath.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.templatePath.ReadOnly = true;
            this.btnOpen.Name = "btnOpen";
            this.btnOpen.Location = new Point(1092, 102);
            this.btnOpen.Size = new Size(120, 28);
            this.btnOpen.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            this.btnOpen.Text = "Открыть файл…";
            this.preparationCaption.Name = "preparationCaption";
            this.preparationCaption.Location = new Point(0, 162);
            this.preparationCaption.Size = new Size(420, 24);
            this.preparationCaption.Text = "Подготовка проекта";
            this.preparationCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.preparationCaption.Font = new Font("Microsoft Sans Serif", 9F, FontStyle.Bold);
            this.targetCaption.Name = "targetCaption";
            this.targetCaption.Location = new Point(0, 196);
            this.targetCaption.Size = new Size(110, 28);
            this.targetCaption.Text = "Целевой проект";
            this.targetCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.btnChoose.Name = "btnChoose";
            this.btnChoose.Location = new Point(115, 196);
            this.btnChoose.Size = new Size(100, 28);
            this.btnChoose.Text = "Выбрать…";
            this.btnTree.Name = "btnTree";
            this.btnTree.Location = new Point(222, 196);
            this.btnTree.Size = new Size(220, 28);
            this.btnTree.Text = "Редактировать дерево проектов…";
            this.target.Name = "target";
            this.target.Location = new Point(450, 196);
            this.target.Size = new Size(750, 28);
            this.target.Text = "";
            this.target.TextAlign = ContentAlignment.MiddleLeft;
            this.target.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.target.AutoEllipsis = true;
            this.header.Height = 232;
            this.MinimumSize = new Size(1050, 586);
            this.accept.Text = "Создать проект по шаблону";
            this.Text = "Создание проекта по шаблону";
            this.templateGroup.Controls.Add(this.catalogCaption);
            this.templateGroup.Controls.Add(this.catalog);
            this.templateGroup.Controls.Add(this.btnCreate);
            this.templateGroup.Controls.Add(this.btnExtract);
            this.templateGroup.Controls.Add(this.btnCopy);
            this.templateGroup.Controls.Add(this.btnEdit);
            this.templateGroup.Controls.Add(this.detailsCaption);
            this.templateGroup.Controls.Add(this.details);
            this.templateGroup.Controls.Add(this.templatePathCaption);
            this.templateGroup.Controls.Add(this.templatePath);
            this.templateGroup.Controls.Add(this.btnOpen);
            this.header.Controls.Add(this.templateGroup);
            this.header.Controls.Add(this.preparationCaption);
            this.header.Controls.Add(this.targetCaption);
            this.header.Controls.Add(this.btnChoose);
            this.header.Controls.Add(this.btnTree);
            this.header.Controls.Add(this.target);
            this.templateGroup.ResumeLayout(false);
            this.ResumeLayout(false);
        }
    }
}
