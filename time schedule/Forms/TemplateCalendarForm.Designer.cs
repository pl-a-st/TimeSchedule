using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class TemplateCalendarForm
    {
        /// <summary>Элемент компоновки body.</summary>
        private Panel body;
        /// <summary>Элемент компоновки calendarHost.</summary>
        private Panel calendarHost;
        /// <summary>Элемент компоновки toolbar.</summary>
        private Panel toolbar;
        /// <summary>Элемент компоновки info.</summary>
        private Label info;
        /// <summary>Явный режим расчёта проекта.</summary>
        private Label calculationCaption;
        /// <summary>Элемент компоновки bottom.</summary>
        private Panel bottom;
        /// <summary>Элемент компоновки scroll.</summary>
        private Panel scroll;
        /// <summary>Элемент компоновки personHeader.</summary>
        private Panel personHeader;
        /// <summary>Элемент компоновки headerHost.</summary>
        private Panel headerHost;
        /// <summary>Элемент компоновки dateHeader.</summary>
        private Panel dateHeader;
        /// <summary>Элемент компоновки personCaption.</summary>
        private Label personCaption;
        /// <summary>Фоновый зазор вокруг заголовка исполнителей.</summary>
        private Panel personCaptionHost;
        /// <summary>Элемент компоновки canvas.</summary>
        private PictureBox canvas;
        /// <summary>Элемент компоновки showExisting.</summary>
        private CheckBox showExisting;
        /// <summary>Элемент компоновки choose.</summary>
        private Button choose;
        /// <summary>Элемент компоновки linksCaption.</summary>
        private Label linksCaption;
        /// <summary>Элемент компоновки linkMode.</summary>
        private ComboBox linkMode;
        /// <summary>Элемент компоновки undoButton.</summary>
        private Button undoButton;
        /// <summary>Элемент компоновки restoreButton.</summary>
        private Button restoreButton;
        /// <summary>Элемент компоновки ok.</summary>
        private Button ok;
        /// <summary>Элемент компоновки cancel.</summary>
        private Button cancel;
        /// <summary>Промежуток между подтверждением и отменой.</summary>
        private Panel buttonGap;
        /// <summary>Штатные команды календарной навигации.</summary>
        private Panel navigation;
        /// <summary>Центрированная панель навигации без изменения штатных полей.</summary>
        private FlowLayoutPanel navigationCommands;
        /// <summary>Штатная тематическая линия над группой навигации.</summary>
        private StyledSeparator navigationSeparator;
        /// <summary>Контейнер даты, как в навигации главного календаря.</summary>
        private Panel navigationDateSlot;
        /// <summary>Переход к рабочей дате.</summary>
        private StyledDateTimePicker goDate;
        /// <summary>Шаг по рабочей неделе.</summary>
        private Button previousWeek, nextWeek;
        /// <summary>Переход к сегодняшнему дню и началу проекта.</summary>
        private Button today, projectStart;
        /// <summary>Добавление задачи в черновик.</summary>
        private Button newTask;

        /// <summary>Статическая компоновка, доступная в Windows Forms Designer.</summary>
        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.body = new Panel();
            this.calendarHost = new Panel();
            this.toolbar = new Panel();
            this.info = new Label();
            this.calculationCaption = new Label();
            this.bottom = new Panel();
            this.scroll = new Panel();
            this.personHeader = new Panel();
            this.headerHost = new Panel();
            this.dateHeader = new Panel();
            this.personCaption = new Label();
            this.personCaptionHost = new Panel();
            this.canvas = new PictureBox();
            this.showExisting = new CheckBox();
            this.choose = new Button();
            this.linksCaption = new Label();
            this.linkMode = new ComboBox();
            this.undoButton = new Button();
            this.restoreButton = new Button();
            this.ok = new Button();
            this.cancel = new Button();
            this.buttonGap = new Panel();
            this.navigation = new Panel();
            this.navigationCommands = new FlowLayoutPanel();
            this.navigationSeparator = new StyledSeparator();
            this.navigationDateSlot = new Panel();
            this.goDate = new StyledDateTimePicker();
            this.previousWeek = new Button();
            this.nextWeek = new Button();
            this.today = new Button();
            this.projectStart = new Button();
            this.newTask = new Button();
            this.body.Name = "body";
            this.body.Dock = DockStyle.Fill;
            this.body.Padding = new Padding(10, 6, 10, 6);
            this.calendarHost.Name = "calendarHost";
            this.calendarHost.Dock = DockStyle.Top;
            this.calendarHost.Height = 300;
            this.toolbar.Name = "toolbar";
            this.toolbar.Dock = DockStyle.Top;
            this.toolbar.Height = 38;
            this.navigation.Name = "navigation";
            this.navigation.Dock = DockStyle.Bottom;
            this.navigation.Height = 58;
            this.navigationCommands.Name = "navigationCommands";
            this.navigationCommands.Location = new Point(190, 16);
            this.navigationCommands.AutoSize = true;
            this.navigationCommands.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            this.navigationCommands.WrapContents = false;
            this.navigationCommands.Margin = new Padding(0);
            this.navigationCommands.Anchor = AnchorStyles.Top;
            this.navigationSeparator.Name = "navigationSeparator";
            this.navigationSeparator.TargetControl = this.navigationCommands;
            this.navigationSeparator.TargetInset = -4;
            this.navigationSeparator.TargetOffset = 12;
            this.goDate.Name = "goDate";
            this.navigationDateSlot.Name = "navigationDateSlot";
            this.navigationDateSlot.Margin = new Padding(4, 0, 5, 0);
            this.navigationDateSlot.Anchor = AnchorStyles.None;
            this.navigationDateSlot.Size = new Size(220, 34);
            this.goDate.Location = new Point(0, 6);
            this.goDate.Size = new Size(220, 21);
            this.goDate.Font = new Font("Microsoft Sans Serif", 9F);
            this.previousWeek.Name = "previousWeek";
            this.previousWeek.Margin = new Padding(4, 0, 5, 0);
            this.previousWeek.Anchor = AnchorStyles.None;
            this.previousWeek.Size = new Size(43, 34);
            this.previousWeek.Text = "-5";
            this.nextWeek.Name = "nextWeek";
            this.nextWeek.Margin = new Padding(4, 0, 5, 0);
            this.nextWeek.Anchor = AnchorStyles.None;
            this.nextWeek.Size = new Size(43, 34);
            this.nextWeek.Text = "+5";
            this.today.Name = "today";
            this.today.Margin = new Padding(4, 0, 5, 0);
            this.today.Anchor = AnchorStyles.None;
            this.today.Size = new Size(90, 34);
            this.today.Text = "Сегодня";
            this.projectStart.Name = "projectStart";
            this.projectStart.Margin = new Padding(4, 0, 5, 0);
            this.projectStart.Anchor = AnchorStyles.None;
            this.projectStart.Size = new Size(140, 34);
            this.projectStart.Text = "Начало проекта";
            this.info.Name = "info";
            this.calculationCaption.Name = "calculationCaption";
            this.calculationCaption.Dock = DockStyle.Top;
            this.calculationCaption.Height = 26;
            this.calculationCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.calculationCaption.Font = new Font("Microsoft Sans Serif", 9F, FontStyle.Bold);
            this.newTask.Name = "newTask";
            this.newTask.Margin = new Padding(4, 0, 5, 0);
            this.newTask.Anchor = AnchorStyles.None;
            this.newTask.Size = new Size(125, 34);
            this.newTask.Text = "Новая задача";
            this.info.Dock = DockStyle.Top;
            this.info.Height = 30;
            this.info.TextAlign = ContentAlignment.MiddleLeft;
            this.info.AutoEllipsis = true;
            this.bottom.Name = "bottom";
            this.bottom.Dock = DockStyle.Bottom;
            this.bottom.Height = 38;
            this.bottom.Padding = new Padding(0, 4, 0, 4);
            this.scroll.Name = "scroll";
            this.scroll.Dock = DockStyle.Fill;
            this.scroll.AutoScroll = true;
            this.personHeader.Name = "personHeader";
            this.personHeader.Dock = DockStyle.Left;
            this.personHeader.Width = PersonWidth;
            this.headerHost.Name = "headerHost";
            this.headerHost.Dock = DockStyle.Top;
            this.headerHost.Height = HeaderHeight;
            this.dateHeader.Name = "dateHeader";
            this.dateHeader.Dock = DockStyle.Fill;
            this.dateHeader.Font = new Font("Microsoft Sans Serif", 8F);
            this.personCaption.Name = "personCaption";
            this.personCaption.Text = "Исполнители";
            this.personCaptionHost.Name = "personCaptionHost";
            this.personCaptionHost.Dock = DockStyle.Left;
            this.personCaptionHost.Width = PersonWidth;
            this.personCaptionHost.Padding = new Padding(0, 0, 1, Constants.MIN_ROW_HIGHT);
            this.personCaption.Dock = DockStyle.Fill;
            this.personCaption.TextAlign = ContentAlignment.MiddleCenter;
            this.canvas.Name = "canvas";
            this.canvas.Location = new Point(0, 0);
            this.canvas.Size = new Size(500, 150);
            this.showExisting.Name = "showExisting";
            this.showExisting.Location = new Point(0, 4);
            this.showExisting.Size = new Size(185, 26);
            this.showExisting.Text = "С существующими задачами";
            this.choose.Name = "choose";
            this.choose.Location = new Point(190, 3);
            this.choose.Size = new Size(140, 28);
            this.choose.Text = "Выбор проектов…";
            this.choose.Enabled = false;
            this.linksCaption.Name = "linksCaption";
            this.linksCaption.Location = new Point(337, 3);
            this.linksCaption.Size = new Size(48, 28);
            this.linksCaption.Text = "Связи:";
            this.linksCaption.TextAlign = ContentAlignment.MiddleLeft;
            this.linkMode.Name = "linkMode";
            this.linkMode.Location = new Point(388, 5);
            this.linkMode.Size = new Size(170, 25);
            this.linkMode.DropDownStyle = ComboBoxStyle.DropDownList;
            this.undoButton.Name = "undoButton";
            this.undoButton.Location = new Point(566, 3);
            this.undoButton.Size = new Size(130, 28);
            this.undoButton.Text = "Отменить действие";
            this.restoreButton.Name = "restoreButton";
            this.restoreButton.Location = new Point(702, 3);
            this.restoreButton.Size = new Size(151, 28);
            this.restoreButton.Text = "Восстановить расчёт";
            this.ok.Name = "ok";
            this.ok.Text = "Применить изменения";
            this.ok.Dock = DockStyle.Right;
            this.ok.Width = 174;
            this.ok.DialogResult = DialogResult.OK;
            this.cancel.Name = "cancel";
            this.cancel.Text = "Отмена";
            this.cancel.Dock = DockStyle.Right;
            this.cancel.Width = 94;
            this.cancel.DialogResult = DialogResult.Cancel;
            this.buttonGap.Name = "buttonGap";
            this.buttonGap.Dock = DockStyle.Right;
            this.buttonGap.Width = 8;
            this.ClientSize = new Size(1100, 620);
            this.MinimumSize = new Size(910, 460);
            this.StartPosition = FormStartPosition.CenterParent;
            this.CancelButton = this.cancel;
            this.KeyPreview = true;
            this.Text = "Предпросмотр календаря";
            this.Controls.Add(this.body);
            this.body.Controls.Add(this.calendarHost);
            this.body.Controls.Add(this.navigation);
            this.body.Controls.Add(this.info);
            this.body.Controls.Add(this.calculationCaption);
            this.body.Controls.Add(this.toolbar);
            this.body.Controls.Add(this.bottom);
            this.calendarHost.Controls.Add(this.scroll);
            this.calendarHost.Controls.Add(this.personHeader);
            this.calendarHost.Controls.Add(this.headerHost);
            this.headerHost.Controls.Add(this.dateHeader);
            this.headerHost.Controls.Add(this.personCaptionHost);
            this.personCaptionHost.Controls.Add(this.personCaption);
            this.scroll.Controls.Add(this.canvas);
            this.navigation.Controls.Add(this.navigationCommands);
            this.navigation.Controls.Add(this.navigationSeparator);
            this.navigationCommands.Controls.Add(this.previousWeek);
            this.navigationCommands.Controls.Add(this.today);
            this.navigationCommands.Controls.Add(this.nextWeek);
            this.navigationCommands.Controls.Add(this.navigationDateSlot);
            this.navigationDateSlot.Controls.Add(this.goDate);
            this.navigationCommands.Controls.Add(this.projectStart);
            this.navigationCommands.Controls.Add(this.newTask);
            this.toolbar.Controls.Add(this.showExisting);
            this.toolbar.Controls.Add(this.choose);
            this.toolbar.Controls.Add(this.linksCaption);
            this.toolbar.Controls.Add(this.linkMode);
            this.toolbar.Controls.Add(this.undoButton);
            this.toolbar.Controls.Add(this.restoreButton);
            this.bottom.Controls.Add(this.ok);
            this.bottom.Controls.Add(this.buttonGap);
            this.bottom.Controls.Add(this.cancel);
            this.ResumeLayout(false);
        }
    }
}
