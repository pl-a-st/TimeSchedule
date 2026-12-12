using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class TemplateDraftForm
    {
        /// <summary>Компоненты оформления, принадлежащие форме.</summary>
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
        protected Panel tableHost;
        /// <summary>Элемент компоновки datesHost.</summary>
        protected Panel datesHost;
        /// <summary>Элемент компоновки header.</summary>
        protected Panel header;
        /// <summary>Элемент компоновки actions.</summary>
        private Panel actions;
        /// <summary>Элемент компоновки message.</summary>
        protected Label message;
        /// <summary>Элемент компоновки bottom.</summary>
        private Panel bottom;
        /// <summary>Элемент компоновки durationCaption.</summary>
        private Label durationCaption;
        /// <summary>Элемент компоновки duration.</summary>
        protected Label duration;
        /// <summary>Элемент компоновки datesFrame.</summary>
        protected StyledGroupBox datesFrame;
        /// <summary>Элемент компоновки finishCaption.</summary>
        protected Label finishCaption;
        /// <summary>Выбор направления расчёта.</summary>
        protected ComboBox calculationMode;
        /// <summary>Ввод начала при прямом расчёте.</summary>
        protected StyledDateTimePicker begin;
        /// <summary>Расчётное окончание при прямом расчёте.</summary>
        protected Label calculatedFinish;
        /// <summary>Элемент компоновки end.</summary>
        protected StyledDateTimePicker end;
        /// <summary>Элемент компоновки startCaption.</summary>
        protected Label startCaption;
        /// <summary>Элемент компоновки start.</summary>
        protected Label start;
        /// <summary>Элемент компоновки dateNote.</summary>
        protected Label dateNote;
        /// <summary>Элемент компоновки btnAdd.</summary>
        private Button btnAdd;
        /// <summary>Элемент компоновки btnDuplicate.</summary>
        private Button btnDuplicate;
        /// <summary>Элемент компоновки btnRemove.</summary>
        private Button btnRemove;
        /// <summary>Элемент компоновки btnUp.</summary>
        private Button btnUp;
        /// <summary>Элемент компоновки btnDown.</summary>
        private Button btnDown;
        /// <summary>Элемент компоновки btnPreview.</summary>
        private Button btnPreview;
        /// <summary>Элемент компоновки cancel.</summary>
        private Button cancel;
        /// <summary>Элемент компоновки accept.</summary>
        protected Button accept;

        /// <summary>Статическая компоновка, доступная в Windows Forms Designer.</summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.themeControlAppearance = new ThemeControlAppearance(this.components);
            this.SuspendLayout();
            this.body = new Panel();
            this.tableHost = new Panel();
            this.datesHost = new Panel();
            this.header = new Panel();
            this.actions = new Panel();
            this.message = new Label();
            this.bottom = new Panel();
            this.durationCaption = new Label();
            this.duration = new Label();
            this.datesFrame = new StyledGroupBox();
            this.finishCaption = new Label();
            this.calculationMode = new ComboBox();
            this.begin = new StyledDateTimePicker();
            this.calculatedFinish = new Label();
            this.end = new StyledDateTimePicker();
            this.startCaption = new Label();
            this.start = new Label();
            this.dateNote = new Label();
            this.btnAdd = new Button();
            this.btnDuplicate = new Button();
            this.btnRemove = new Button();
            this.btnUp = new Button();
            this.btnDown = new Button();
            this.btnPreview = new Button();
            this.cancel = new Button();
            this.accept = new Button();
            this.body.Name = "body";
            this.body.Dock = DockStyle.Fill;
            this.body.Padding = new Padding(10, 6, 10, 6);
            this.tableHost.Name = "tableHost";
            this.tableHost.Dock = DockStyle.Fill;
            this.datesHost.Name = "datesHost";
            this.datesHost.Dock = DockStyle.Top;
            this.datesHost.Height = 89;
            this.header.Name = "header";
            this.header.Dock = DockStyle.Top;
            this.header.Height = 82;
            this.header.Width = 1230;
            this.actions.Name = "actions";
            this.actions.Dock = DockStyle.Bottom;
            this.actions.Height = 36;
            this.message.Name = "message";
            this.message.Dock = DockStyle.Bottom;
            this.message.Height = 32;
            this.message.AutoEllipsis = true;
            this.message.TextAlign = ContentAlignment.MiddleLeft;
            this.bottom.Name = "bottom";
            this.bottom.Dock = DockStyle.Bottom;
            this.bottom.Height = 36;
            this.calculationMode.Name = "calculationMode";
            this.calculationMode.Location = new Point(420, 0);
            this.calculationMode.Size = new Size(255, 25);
            this.calculationMode.DropDownStyle = ComboBoxStyle.DropDownList;
            this.calculationMode.Items.AddRange(new object[] { "Расчёт по дате завершения", "Расчёт по дате начала" });
            this.durationCaption.Name = "durationCaption";
            this.durationCaption.Location = new Point(0, 0);
            this.durationCaption.Size = new Size(237, 24);
            this.durationCaption.Text = "Продолжительность проекта, раб. дн.";
            this.durationCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.duration.Name = "duration";
            this.duration.Location = new Point(240, 0);
            this.duration.Size = new Size(140, 24);
            this.duration.Text = "—";
            this.duration.TextAlign = ContentAlignment.MiddleLeft;
            this.datesFrame.Name = "datesFrame";
            this.datesFrame.Location = new Point(0, 27);
            this.datesFrame.Size = new Size(835, 54);
            this.datesFrame.Text = "";
            this.datesFrame.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            this.finishCaption.Name = "finishCaption";
            this.finishCaption.Location = new Point(350, 16);
            this.finishCaption.Size = new Size(180, 25);
            this.finishCaption.Text = "Дата завершения проекта";
            this.finishCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.end.Name = "end";
            this.end.Location = new Point(535, 17);
            this.end.Size = new Size(140, 23);
            this.end.Format = DateTimePickerFormat.Custom;
            this.end.CustomFormat = "dd.MM.yyyy";
            this.begin.Name = "begin";
            this.begin.Location = new Point(198, 17);
            this.begin.Size = new Size(140, 23);
            this.begin.Format = DateTimePickerFormat.Custom;
            this.begin.CustomFormat = "dd.MM.yyyy";
            this.begin.Visible = false;
            this.calculatedFinish.Name = "calculatedFinish";
            this.calculatedFinish.Location = new Point(535, 16);
            this.calculatedFinish.Size = new Size(140, 25);
            this.calculatedFinish.Text = "—";
            this.calculatedFinish.TextAlign = ContentAlignment.MiddleLeft;
            this.calculatedFinish.Visible = false;
            this.startCaption.Name = "startCaption";
            this.startCaption.Location = new Point(16, 16);
            this.startCaption.Size = new Size(174, 25);
            this.startCaption.Text = "Расчётное начало проекта";
            this.startCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.start.Name = "start";
            this.start.Location = new Point(198, 16);
            this.start.Size = new Size(125, 25);
            this.start.Text = "—";
            this.start.TextAlign = ContentAlignment.MiddleLeft;
            this.dateNote.Name = "dateNote";
            this.dateNote.Location = new Point(16, 49);
            this.dateNote.Size = new Size(803, 24);
            this.dateNote.Text = "ⓘ  Даты не сохраняются в шаблон, приведены для ориентира и демонстрации календарного размещения задач.";
            this.dateNote.TextAlign = ContentAlignment.MiddleLeft;
            this.dateNote.Enabled = false;
            this.dateNote.Visible = false;
            this.dateNote.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.btnAdd.Name = "btnAdd";
            this.btnAdd.Location = new Point(0, 4);
            this.btnAdd.Size = new Size(94, 28);
            this.btnAdd.Text = "Добавить";
            this.btnDuplicate.Name = "btnDuplicate";
            this.btnDuplicate.Location = new Point(100, 4);
            this.btnDuplicate.Size = new Size(105, 28);
            this.btnDuplicate.Text = "Дублировать";
            this.btnRemove.Name = "btnRemove";
            this.btnRemove.Location = new Point(211, 4);
            this.btnRemove.Size = new Size(85, 28);
            this.btnRemove.Text = "Удалить";
            this.btnUp.Name = "btnUp";
            this.btnUp.Location = new Point(302, 4);
            this.btnUp.Size = new Size(42, 28);
            this.btnUp.Text = "↑";
            this.btnDown.Name = "btnDown";
            this.btnDown.Location = new Point(350, 4);
            this.btnDown.Size = new Size(42, 28);
            this.btnDown.Text = "↓";
            this.btnPreview.Name = "btnPreview";
            this.btnPreview.Location = new Point(398, 4);
            this.btnPreview.Size = new Size(185, 28);
            this.btnPreview.Text = "Предпросмотр календаря";
            this.cancel.Name = "cancel";
            this.cancel.Location = new Point(1130, 4);
            this.cancel.Size = new Size(90, 28);
            this.cancel.Text = "Отмена";
            this.cancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            this.cancel.DialogResult = DialogResult.Cancel;
            this.accept.Name = "accept";
            this.accept.Location = new Point(915, 4);
            this.accept.Size = new Size(207, 28);
            this.accept.Text = "Применить";
            this.accept.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            this.accept.Enabled = false;
            this.ClientSize = new Size(1250, 680);
            this.MinimumSize = new Size(1010, 500);
            this.StartPosition = FormStartPosition.CenterParent;
            this.CancelButton = this.cancel;
            this.Text = "Шаблон проекта";
            this.body.Size = new Size(1250, 680);
            this.bottom.Size = new Size(1230, 36);
            this.datesHost.Size = new Size(1230, 89);
            this.datesFrame.Width = 835;
            this.Controls.Add(this.body);
            this.body.Controls.Add(this.tableHost);
            this.body.Controls.Add(this.datesHost);
            this.body.Controls.Add(this.header);
            this.body.Controls.Add(this.actions);
            this.body.Controls.Add(this.message);
            this.body.Controls.Add(this.bottom);
            this.datesHost.Controls.Add(this.calculationMode);
            this.datesHost.Controls.Add(this.durationCaption);
            this.datesHost.Controls.Add(this.duration);
            this.datesHost.Controls.Add(this.datesFrame);
            this.datesFrame.Controls.Add(this.begin);
            this.datesFrame.Controls.Add(this.calculatedFinish);
            this.datesFrame.Controls.Add(this.finishCaption);
            this.datesFrame.Controls.Add(this.end);
            this.datesFrame.Controls.Add(this.startCaption);
            this.datesFrame.Controls.Add(this.start);
            this.datesFrame.Controls.Add(this.dateNote);
            this.actions.Controls.Add(this.btnAdd);
            this.actions.Controls.Add(this.btnDuplicate);
            this.actions.Controls.Add(this.btnRemove);
            this.actions.Controls.Add(this.btnUp);
            this.actions.Controls.Add(this.btnDown);
            this.actions.Controls.Add(this.btnPreview);
            this.bottom.Controls.Add(this.cancel);
            this.bottom.Controls.Add(this.accept);
            this.themeControlAppearance.SetDatePickerVisualHeight(this.end, 25);
            this.themeControlAppearance.SetDatePickerVisualHeight(this.begin, 25);
            this.themeControlAppearance.SetButtonColorRole(this.accept, ButtonColorRole.Accent);
            this.ResumeLayout(false);
        }
    }
}
