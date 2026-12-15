namespace time_schedule
{
    public partial class Form1
    {
        /// <summary>
        /// Обязательная переменная конструктора.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Освободить все используемые ресурсы.
        /// </summary>
        /// <param name="disposing">истинно, если управляемый ресурс должен быть удален; иначе ложно.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Код, автоматически созданный конструктором форм Windows

        /// <summary>
        /// Требуемый метод для поддержки конструктора — не изменяйте 
        /// содержимое этого метода с помощью редактора кода.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Form1));
            this.themeControlAppearance = new time_schedule.ThemeControlAppearance(this.components);
            this.dateTimePicker1 = new time_schedule.StyledDateTimePicker();
            this.bTnToDay = new time_schedule.ButtonForShedule();
            this.themeButtonGeometry = new time_schedule.ThemeButtonGeometry(this.components);
            this.btnSetings = new time_schedule.ButtonForShedule();
            this.button1 = new time_schedule.ButtonForShedule();
            this.plMain = new System.Windows.Forms.Panel();
            this.pBForLine = new System.Windows.Forms.PictureBox();
            this.plForDate = new System.Windows.Forms.Panel();
            this.toolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
            this.сенитьПользователяToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem2 = new System.Windows.Forms.ToolStripMenuItem();
            this.adminToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.проектToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.выбратьToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.chooseProjectDirectoryMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.создатьToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.задачиToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.importExcelMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.templateProjectMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.menuPersons = new System.Windows.Forms.ToolStripMenuItem();
            this.нерабочиеДниToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.восстановлениеЗадачToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.journalMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.mainTagMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.cBxShowTask = new time_schedule.StyledToolStripComboBox();
            this.menuStrip1 = new System.Windows.Forms.MenuStrip();
            this.plPersonButton = new System.Windows.Forms.Panel();
            this.timer1 = new System.Windows.Forms.Timer(this.components);
            this.cBxSeetingsProjects = new System.Windows.Forms.ComboBox();
            this.lblProjects = new System.Windows.Forms.Label();
            this.button2 = new time_schedule.ButtonForShedule();
            this.minusFiveDay = new time_schedule.ButtonForShedule();
            this.addFiveDays = new time_schedule.ButtonForShedule();
            this.NewRefresh = new time_schedule.ButtonForShedule();
            this.btnNewTask = new time_schedule.ButtonForShedule();
            this.mainToolbarLayout = new System.Windows.Forms.TableLayoutPanel();
            this.mainToolbarGroup = new System.Windows.Forms.FlowLayoutPanel();
            this.mainDateSlot = new System.Windows.Forms.Panel();
            this.mainToolbarSeparator = new time_schedule.StyledSeparator();
            this.plMain.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pBForLine)).BeginInit();
            this.menuStrip1.SuspendLayout();
            this.mainToolbarLayout.SuspendLayout();
            this.mainToolbarGroup.SuspendLayout();
            this.mainDateSlot.SuspendLayout();
            this.SuspendLayout();
            // 
            // dateTimePicker1
            // 
            this.dateTimePicker1.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.dateTimePicker1.CalendarMonthBackground = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(32)))), ((int)(((byte)(32)))));
            this.themeControlAppearance.SetDatePickerVisualHeight(this.dateTimePicker1, 34);
            this.dateTimePicker1.Font = new System.Drawing.Font("Microsoft Sans Serif", 9F);
            this.dateTimePicker1.Location = new System.Drawing.Point(0, 6);
            this.dateTimePicker1.Name = "dateTimePicker1";
            this.dateTimePicker1.Size = new System.Drawing.Size(220, 21);
            this.dateTimePicker1.TabIndex = 0;
            this.dateTimePicker1.CloseUp += new System.EventHandler(this.dateTimePicker1_CloseUp);
            this.dateTimePicker1.ValueChanged += new System.EventHandler(this.dateTimePicker1_ValueChanged);
            this.dateTimePicker1.Enter += new System.EventHandler(this.dateTimePicker1_Enter);
            this.dateTimePicker1.KeyUp += new System.Windows.Forms.KeyEventHandler(this.dateTimePicker1_KeyUp);
            // 
            // bTnToDay
            // 
            this.bTnToDay.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.bTnToDay.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.themeControlAppearance.SetButtonColorRole(this.bTnToDay, time_schedule.ButtonColorRole.Accent);
            this.bTnToDay.FlatAppearance.BorderSize = 0;
            this.bTnToDay.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.bTnToDay.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.bTnToDay.Location = new System.Drawing.Point(56, 0);
            this.bTnToDay.Margin = new System.Windows.Forms.Padding(4, 0, 5, 0);
            this.bTnToDay.Name = "bTnToDay";
            this.bTnToDay.Size = new System.Drawing.Size(75, 34);
            this.bTnToDay.TabIndex = 1;
            this.bTnToDay.Text = "Сегодня";
            this.bTnToDay.UseVisualStyleBackColor = false;
            this.bTnToDay.Click += new System.EventHandler(this.button3_Click);
            // 
            // btnSetings
            // 
            this.btnSetings.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.themeButtonGeometry.SetButtonGeometry(this.btnSetings, time_schedule.ButtonGeometry.Square);
            this.btnSetings.FlatAppearance.BorderSize = 0;
            this.btnSetings.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSetings.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.btnSetings.Location = new System.Drawing.Point(23, 39);
            this.btnSetings.Name = "btnSetings";
            this.btnSetings.Size = new System.Drawing.Size(30, 21);
            this.btnSetings.TabIndex = 13;
            this.btnSetings.Text = "...";
            this.btnSetings.UseVisualStyleBackColor = false;
            this.btnSetings.Click += new System.EventHandler(this.btnSetings_Click);
            // 
            // button1
            // 
            this.button1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.themeButtonGeometry.SetButtonGeometry(this.button1, time_schedule.ButtonGeometry.Square);
            this.button1.FlatAppearance.BorderSize = 0;
            this.button1.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.button1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.button1.Location = new System.Drawing.Point(23, 64);
            this.button1.Name = "button1";
            this.button1.Size = new System.Drawing.Size(169, 31);
            this.button1.TabIndex = 10;
            this.button1.Text = "Проекты";
            this.button1.UseVisualStyleBackColor = false;
            this.button1.Click += new System.EventHandler(this.Projects_Click_2);
            // 
            // plMain
            // 
            this.plMain.AutoScroll = true;
            this.plMain.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(245)))), ((int)(((byte)(248)))));
            this.plMain.Controls.Add(this.pBForLine);
            this.plMain.Location = new System.Drawing.Point(193, 97);
            this.plMain.Name = "plMain";
            this.plMain.Size = new System.Drawing.Size(990, 656);
            this.plMain.TabIndex = 0;
            this.plMain.Scroll += new System.Windows.Forms.ScrollEventHandler(this.ScrollChange);
            this.plMain.MouseEnter += new System.EventHandler(this.plMain_MouseEnter);
            this.plMain.MouseMove += new System.Windows.Forms.MouseEventHandler(this.plMain_MouseMove);
            // 
            // pBForLine
            // 
            this.pBForLine.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(200)))), ((int)(((byte)(200)))), ((int)(((byte)(210)))));
            this.pBForLine.Location = new System.Drawing.Point(0, 0);
            this.pBForLine.Name = "pBForLine";
            this.pBForLine.Size = new System.Drawing.Size(100, 51);
            this.pBForLine.TabIndex = 0;
            this.pBForLine.TabStop = false;
            // 
            // plForDate
            // 
            this.plForDate.AutoScroll = true;
            this.plForDate.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.plForDate.Enabled = false;
            this.plForDate.Font = new System.Drawing.Font("Microsoft Sans Serif", 8F);
            this.plForDate.Location = new System.Drawing.Point(193, 65);
            this.plForDate.Name = "plForDate";
            this.plForDate.Size = new System.Drawing.Size(990, 50);
            this.plForDate.TabIndex = 1;
            // 
            // toolStripMenuItem1
            // 
            this.toolStripMenuItem1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(245)))), ((int)(((byte)(250)))));
            this.toolStripMenuItem1.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.сенитьПользователяToolStripMenuItem,
            this.проектToolStripMenuItem,
            this.задачиToolStripMenuItem,
            this.importExcelMenuItem,
            this.templateProjectMenuItem,
            this.menuPersons,
            this.нерабочиеДниToolStripMenuItem,
            this.восстановлениеЗадачToolStripMenuItem,
            this.journalMenuItem,
            this.mainTagMenuItem,
            this.cBxShowTask});
            this.toolStripMenuItem1.ForeColor = System.Drawing.Color.Black;
            this.toolStripMenuItem1.Name = "toolStripMenuItem1";
            this.toolStripMenuItem1.Size = new System.Drawing.Size(48, 22);
            this.toolStripMenuItem1.Text = "Меню";
            // 
            // сенитьПользователяToolStripMenuItem
            // 
            this.сенитьПользователяToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.toolStripMenuItem2,
            this.adminToolStripMenuItem});
            this.сенитьПользователяToolStripMenuItem.Name = "сенитьПользователяToolStripMenuItem";
            this.сенитьПользователяToolStripMenuItem.Size = new System.Drawing.Size(218, 22);
            this.сенитьПользователяToolStripMenuItem.Text = "Сменить пользователя";
            // 
            // toolStripMenuItem2
            // 
            this.toolStripMenuItem2.Name = "toolStripMenuItem2";
            this.toolStripMenuItem2.Size = new System.Drawing.Size(104, 22);
            this.toolStripMenuItem2.Text = "reader";
            this.toolStripMenuItem2.Click += new System.EventHandler(this.toolStripMenuItem2_Click_1);
            // 
            // adminToolStripMenuItem
            // 
            this.adminToolStripMenuItem.Name = "adminToolStripMenuItem";
            this.adminToolStripMenuItem.Size = new System.Drawing.Size(104, 22);
            this.adminToolStripMenuItem.Text = "admin";
            this.adminToolStripMenuItem.Click += new System.EventHandler(this.adminToolStripMenuItem_Click);
            // 
            // проектToolStripMenuItem
            // 
            this.проектToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.выбратьToolStripMenuItem,
            this.chooseProjectDirectoryMenuItem,
            this.создатьToolStripMenuItem});
            this.проектToolStripMenuItem.Name = "проектToolStripMenuItem";
            this.проектToolStripMenuItem.Size = new System.Drawing.Size(218, 22);
            this.проектToolStripMenuItem.Text = "Файл";
            this.проектToolStripMenuItem.Click += new System.EventHandler(this.ToolStripMenuProject_Click);
            // 
            // выбратьToolStripMenuItem
            // 
            this.выбратьToolStripMenuItem.Name = "выбратьToolStripMenuItem";
            this.выбратьToolStripMenuItem.Size = new System.Drawing.Size(118, 22);
            this.выбратьToolStripMenuItem.Text = "Выбрать";
            this.выбратьToolStripMenuItem.Click += new System.EventHandler(this.выбратьToolStripMenuItem_Click);
            // 
            // chooseProjectDirectoryMenuItem
            //
            this.chooseProjectDirectoryMenuItem.Name = "chooseProjectDirectoryMenuItem";
            this.chooseProjectDirectoryMenuItem.Size = new System.Drawing.Size(218, 22);
            this.chooseProjectDirectoryMenuItem.Text = "Выбрать папку проекта…";
            this.chooseProjectDirectoryMenuItem.Click += new System.EventHandler(this.ChooseProjectDirectoryMenuItem_Click);
            //
            // создатьToolStripMenuItem
            // 
            this.создатьToolStripMenuItem.Name = "создатьToolStripMenuItem";
            this.создатьToolStripMenuItem.Size = new System.Drawing.Size(118, 22);
            this.создатьToolStripMenuItem.Text = "Создать";
            this.создатьToolStripMenuItem.Click += new System.EventHandler(this.создатьToolStripMenuItem_Click);
            // 
            // задачиToolStripMenuItem
            // 
            this.задачиToolStripMenuItem.Name = "задачиToolStripMenuItem";
            this.задачиToolStripMenuItem.Size = new System.Drawing.Size(218, 22);
            this.задачиToolStripMenuItem.Text = "Задачи";
            this.задачиToolStripMenuItem.Click += new System.EventHandler(this.задачиToolStripMenuItem_Click);
            this.importExcelMenuItem.Name = "importExcelMenuItem";
            this.importExcelMenuItem.Text = "Импорт задач из Excel";
            this.importExcelMenuItem.Visible = false;
            this.importExcelMenuItem.Click += new System.EventHandler(this.ImportExcel_Click);
            this.templateProjectMenuItem.Name = "templateProjectMenuItem";
            this.templateProjectMenuItem.Text = "Создать проект по шаблону";
            this.templateProjectMenuItem.Visible = false;
            this.templateProjectMenuItem.Click += new System.EventHandler(this.TemplateProject_Click);
            // 
            // menuPersons
            // 
            this.menuPersons.Name = "menuPersons";
            this.menuPersons.Size = new System.Drawing.Size(218, 22);
            this.menuPersons.Text = "Исполнители";
            this.menuPersons.Click += new System.EventHandler(this.toolStripMenuItem2_Click);
            // 
            // нерабочиеДниToolStripMenuItem
            // 
            this.нерабочиеДниToolStripMenuItem.Name = "нерабочиеДниToolStripMenuItem";
            this.нерабочиеДниToolStripMenuItem.Size = new System.Drawing.Size(218, 22);
            this.нерабочиеДниToolStripMenuItem.Text = "Нерабочие дни";
            this.нерабочиеДниToolStripMenuItem.Click += new System.EventHandler(this.нерабочиеДниToolStripMenuItem_Click);
            // 
            // восстановлениеЗадачToolStripMenuItem
            // 
            this.восстановлениеЗадачToolStripMenuItem.Name = "восстановлениеЗадачToolStripMenuItem";
            this.восстановлениеЗадачToolStripMenuItem.Size = new System.Drawing.Size(218, 22);
            this.восстановлениеЗадачToolStripMenuItem.Text = "Восстановление задач";
            this.восстановлениеЗадачToolStripMenuItem.Click += new System.EventHandler(this.восстановлениеЗадачToolStripMenuItem_Click);
            // 
            // journalMenuItem
            //
            this.journalMenuItem.Name = "journalMenuItem";
            this.journalMenuItem.Size = new System.Drawing.Size(218, 22);
            this.journalMenuItem.Text = "Журнал изменений задач";
            this.journalMenuItem.Click += new System.EventHandler(this.JournalMenuItem_Click);
            //
            // mainTagMenuItem
            //
            this.mainTagMenuItem.CheckOnClick = true;
            this.mainTagMenuItem.Name = "mainTagMenuItem";
            this.mainTagMenuItem.Size = new System.Drawing.Size(218, 22);
            this.mainTagMenuItem.Text = "Показывать основной тег";
            this.mainTagMenuItem.Click += new System.EventHandler(this.MainTagMenuItem_Click);
            //
            // cBxShowTask
            // 
            this.cBxShowTask.AutoSize = false;
            this.cBxShowTask.BackColor = System.Drawing.Color.White;
            this.cBxShowTask.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.cBxShowTask.Items.AddRange(new object[] {
            "Актуальные задачи",
            "Все задачи"});
            this.cBxShowTask.Margin = new System.Windows.Forms.Padding(8, 3, 8, 5);
            this.cBxShowTask.Name = "cBxShowTask";
            this.cBxShowTask.Size = new System.Drawing.Size(158, 23);
            this.cBxShowTask.Text = "Актуальные задачи";
            this.cBxShowTask.SelectedIndexChanged += new System.EventHandler(this.cBxShowTask_SelectedIndexChanged);
            this.cBxShowTask.Click += new System.EventHandler(this.cBxShowTask_Click);
            // 
            // menuStrip1
            // 
            this.menuStrip1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(245)))), ((int)(((byte)(250)))));
            this.menuStrip1.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F);
            this.menuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.toolStripMenuItem1});
            this.menuStrip1.Location = new System.Drawing.Point(0, 0);
            this.menuStrip1.Name = "menuStrip1";
            this.menuStrip1.Padding = new System.Windows.Forms.Padding(5, 1, 5, 1);
            this.menuStrip1.Size = new System.Drawing.Size(1199, 24);
            this.menuStrip1.TabIndex = 2;
            this.menuStrip1.Text = "menuStrip1";
            this.menuStrip1.ItemClicked += new System.Windows.Forms.ToolStripItemClickedEventHandler(this.menuStrip1_ItemClicked);
            // 
            // plPersonButton
            // 
            this.plPersonButton.AutoScroll = true;
            this.plPersonButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(245)))), ((int)(((byte)(248)))));
            this.plPersonButton.Location = new System.Drawing.Point(23, 97);
            this.plPersonButton.Name = "plPersonButton";
            this.plPersonButton.Size = new System.Drawing.Size(200, 656);
            this.plPersonButton.TabIndex = 4;
            this.plPersonButton.Scroll += new System.Windows.Forms.ScrollEventHandler(this.plPersonButton_Scroll);
            // 
            // timer1
            // 
            this.timer1.Enabled = true;
            this.timer1.Interval = 900000;
            this.timer1.Tick += new System.EventHandler(this.timer1_Tick);
            // 
            // cBxSeetingsProjects
            // 
            this.cBxSeetingsProjects.FormattingEnabled = true;
            this.cBxSeetingsProjects.Location = new System.Drawing.Point(56, 39);
            this.cBxSeetingsProjects.Name = "cBxSeetingsProjects";
            this.cBxSeetingsProjects.Size = new System.Drawing.Size(135, 21);
            this.cBxSeetingsProjects.TabIndex = 11;
            this.cBxSeetingsProjects.DropDown += new System.EventHandler(this.cBxSeetingsProjects_DropDown);
            this.cBxSeetingsProjects.SelectedIndexChanged += new System.EventHandler(this.cBxSeetingsProgects_SelectedIndexChanged);
            // 
            // lblProjects
            // 
            this.lblProjects.AutoSize = true;
            this.lblProjects.Font = new System.Drawing.Font("Microsoft Sans Serif", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.lblProjects.ForeColor = System.Drawing.Color.Black;
            this.lblProjects.Location = new System.Drawing.Point(201, 41);
            this.lblProjects.Name = "lblProjects";
            this.lblProjects.Size = new System.Drawing.Size(46, 17);
            this.lblProjects.TabIndex = 12;
            this.lblProjects.Text = "label1";
            // 
            // button2
            // 
            this.button2.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.button2.FlatAppearance.BorderSize = 0;
            this.button2.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.button2.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.button2.Location = new System.Drawing.Point(34, 759);
            this.button2.Name = "button2";
            this.button2.Size = new System.Drawing.Size(80, 24);
            this.button2.TabIndex = 14;
            this.button2.Text = "button2";
            this.button2.UseVisualStyleBackColor = false;
            this.button2.Visible = false;
            this.button2.Click += new System.EventHandler(this.button2_Click);
            // 
            // minusFiveDay
            // 
            this.minusFiveDay.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.minusFiveDay.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.minusFiveDay.FlatAppearance.BorderSize = 0;
            this.minusFiveDay.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.minusFiveDay.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.minusFiveDay.Location = new System.Drawing.Point(4, 0);
            this.minusFiveDay.Margin = new System.Windows.Forms.Padding(4, 0, 5, 0);
            this.minusFiveDay.Name = "minusFiveDay";
            this.minusFiveDay.Size = new System.Drawing.Size(43, 34);
            this.minusFiveDay.TabIndex = 0;
            this.minusFiveDay.Text = "-5 ";
            this.minusFiveDay.UseVisualStyleBackColor = false;
            this.minusFiveDay.Click += new System.EventHandler(this.MinusFiveDays_Click);
            // 
            // addFiveDays
            // 
            this.addFiveDays.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.addFiveDays.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.addFiveDays.FlatAppearance.BorderSize = 0;
            this.addFiveDays.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.addFiveDays.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.addFiveDays.Location = new System.Drawing.Point(140, 0);
            this.addFiveDays.Margin = new System.Windows.Forms.Padding(4, 0, 5, 0);
            this.addFiveDays.Name = "addFiveDays";
            this.addFiveDays.Size = new System.Drawing.Size(42, 34);
            this.addFiveDays.TabIndex = 2;
            this.addFiveDays.Text = "+5";
            this.addFiveDays.UseVisualStyleBackColor = false;
            this.addFiveDays.Click += new System.EventHandler(this.PlusFiveDays);
            // 
            // NewRefresh
            // 
            this.NewRefresh.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.NewRefresh.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.NewRefresh.Cursor = System.Windows.Forms.Cursors.Default;
            this.NewRefresh.FlatAppearance.BorderSize = 0;
            this.NewRefresh.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.NewRefresh.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.NewRefresh.Location = new System.Drawing.Point(420, 0);
            this.NewRefresh.Margin = new System.Windows.Forms.Padding(4, 0, 5, 0);
            this.NewRefresh.Name = "NewRefresh";
            this.NewRefresh.Size = new System.Drawing.Size(110, 34);
            this.NewRefresh.TabIndex = 4;
            this.NewRefresh.Text = "Обновить";
            this.NewRefresh.UseVisualStyleBackColor = false;
            this.NewRefresh.Click += new System.EventHandler(this.NewRefresh_Click);
            // 
            // btnNewTask
            // 
            this.btnNewTask.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.btnNewTask.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(85)))));
            this.btnNewTask.Cursor = System.Windows.Forms.Cursors.Default;
            this.btnNewTask.FlatAppearance.BorderSize = 0;
            this.btnNewTask.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnNewTask.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.btnNewTask.Location = new System.Drawing.Point(539, 0);
            this.btnNewTask.Margin = new System.Windows.Forms.Padding(4, 0, 5, 0);
            this.btnNewTask.Name = "btnNewTask";
            this.btnNewTask.Size = new System.Drawing.Size(110, 34);
            this.btnNewTask.TabIndex = 5;
            this.btnNewTask.Text = "Новая задача";
            this.btnNewTask.UseVisualStyleBackColor = false;
            this.btnNewTask.Click += new System.EventHandler(this.btnTask_Click);
            // 
            // mainToolbarLayout
            // 
            this.mainToolbarLayout.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.mainToolbarLayout.ColumnCount = 3;
            this.mainToolbarLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.mainToolbarLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.mainToolbarLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.mainToolbarLayout.Controls.Add(this.mainToolbarGroup, 1, 0);
            this.mainToolbarLayout.Location = new System.Drawing.Point(8, 792);
            this.mainToolbarLayout.Margin = new System.Windows.Forms.Padding(0);
            this.mainToolbarLayout.Name = "mainToolbarLayout";
            this.mainToolbarLayout.RowCount = 1;
            this.mainToolbarLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.mainToolbarLayout.Size = new System.Drawing.Size(1183, 34);
            this.mainToolbarLayout.TabIndex = 3;
            // 
            // mainToolbarGroup
            // 
            this.mainToolbarGroup.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.mainToolbarGroup.AutoSize = true;
            this.mainToolbarGroup.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.mainToolbarGroup.Controls.Add(this.minusFiveDay);
            this.mainToolbarGroup.Controls.Add(this.bTnToDay);
            this.mainToolbarGroup.Controls.Add(this.addFiveDays);
            this.mainToolbarGroup.Controls.Add(this.mainDateSlot);
            this.mainToolbarGroup.Controls.Add(this.NewRefresh);
            this.mainToolbarGroup.Controls.Add(this.btnNewTask);
            this.mainToolbarGroup.Location = new System.Drawing.Point(264, 0);
            this.mainToolbarGroup.Margin = new System.Windows.Forms.Padding(0);
            this.mainToolbarGroup.Name = "mainToolbarGroup";
            this.mainToolbarGroup.Size = new System.Drawing.Size(654, 34);
            this.mainToolbarGroup.TabIndex = 0;
            this.mainToolbarGroup.WrapContents = false;
            // 
            // mainDateSlot
            // 
            this.mainDateSlot.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.mainDateSlot.Controls.Add(this.dateTimePicker1);
            this.mainDateSlot.Location = new System.Drawing.Point(191, 0);
            this.mainDateSlot.Margin = new System.Windows.Forms.Padding(4, 0, 5, 0);
            this.mainDateSlot.Name = "mainDateSlot";
            this.mainDateSlot.Size = new System.Drawing.Size(220, 34);
            this.mainDateSlot.TabIndex = 3;
            // 
            // mainToolbarSeparator
            // 
            this.mainToolbarSeparator.Location = new System.Drawing.Point(268, 777);
            this.mainToolbarSeparator.Name = "mainToolbarSeparator";
            this.mainToolbarSeparator.Size = new System.Drawing.Size(662, 1);
            this.mainToolbarSeparator.TabIndex = 0;
            this.mainToolbarSeparator.TabStop = false;
            this.mainToolbarSeparator.TargetControl = this.mainToolbarGroup;
            this.mainToolbarSeparator.TargetInset = -4;
            this.mainToolbarSeparator.TargetOffset = 15;
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(159)))), ((int)(((byte)(183)))), ((int)(((byte)(213)))));
            this.ClientSize = new System.Drawing.Size(1199, 848);
            this.Controls.Add(this.button2);
            this.Controls.Add(this.btnSetings);
            this.Controls.Add(this.lblProjects);
            this.Controls.Add(this.button1);
            this.Controls.Add(this.plMain);
            this.Controls.Add(this.plForDate);
            this.Controls.Add(this.menuStrip1);
            this.Controls.Add(this.plPersonButton);
            this.Controls.Add(this.mainToolbarSeparator);
            this.Controls.Add(this.mainToolbarLayout);
            this.Controls.Add(this.cBxSeetingsProjects);
            this.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(25)))), ((int)(((byte)(39)))), ((int)(((byte)(60)))));
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.MainMenuStrip = this.menuStrip1;
            this.Name = "Form1";
            this.SizeGripStyle = System.Windows.Forms.SizeGripStyle.Hide;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Form1";
            this.TransparencyKey = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
            this.Load += new System.EventHandler(this.Form1_Load);
            this.Shown += new System.EventHandler(this.Form1_Shown);
            this.SizeChanged += new System.EventHandler(this.Form1_SizeChanged);
            this.plMain.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.pBForLine)).EndInit();
            this.menuStrip1.ResumeLayout(false);
            this.menuStrip1.PerformLayout();
            this.mainToolbarLayout.ResumeLayout(false);
            this.mainToolbarLayout.PerformLayout();
            this.mainToolbarGroup.ResumeLayout(false);
            this.mainDateSlot.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        /// <summary>Цветовые роли кнопок и визуальная высота даты, заданные в Designer.</summary>
        private time_schedule.ThemeControlAppearance themeControlAppearance;
        /// <summary>Геометрия кнопок шапки календаря.</summary>
        private time_schedule.ThemeButtonGeometry themeButtonGeometry;

        /// <summary>Штатная раскладка нижних команд, задающая положение группы.</summary>
        private System.Windows.Forms.TableLayoutPanel mainToolbarLayout;
        /// <summary>Группа команд с редактируемыми размерами, порядком и интервалами.</summary>
        private System.Windows.Forms.FlowLayoutPanel mainToolbarGroup;
        /// <summary>Фиксированная ячейка даты, изолирующая декоративный слой от поточной раскладки.</summary>
        private System.Windows.Forms.Panel mainDateSlot;
        /// <summary>Тематическая линия, связанная с геометрией группы.</summary>
        private time_schedule.StyledSeparator mainToolbarSeparator;

        private System.Windows.Forms.Panel plMain;
        private System.Windows.Forms.Panel plForDate;
        private ButtonForShedule btnNewTask;
        private System.Windows.Forms.ToolStripMenuItem toolStripMenuItem1;
        private System.Windows.Forms.ToolStripMenuItem сенитьПользователяToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem проектToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem menuPersons;
        private System.Windows.Forms.ToolStripMenuItem нерабочиеДниToolStripMenuItem;
        private System.Windows.Forms.MenuStrip menuStrip1;
        private System.Windows.Forms.Panel plPersonButton;
        private System.Windows.Forms.PictureBox pBForLine;
        private System.Windows.Forms.ToolStripMenuItem задачиToolStripMenuItem;
        /// <summary>Импорт новых задач, доступный администратору.</summary>
        private System.Windows.Forms.ToolStripMenuItem importExcelMenuItem;
        /// <summary>Создание проекта по переносимому шаблону.</summary>
        private System.Windows.Forms.ToolStripMenuItem templateProjectMenuItem;
        private System.Windows.Forms.ToolStripMenuItem toolStripMenuItem2;
        private System.Windows.Forms.ToolStripMenuItem adminToolStripMenuItem;
        private System.Windows.Forms.Timer timer1;
        private System.Windows.Forms.ToolStripMenuItem выбратьToolStripMenuItem;
        /// <summary>Команда выбора произвольной рабочей папки проекта.</summary>
        private System.Windows.Forms.ToolStripMenuItem chooseProjectDirectoryMenuItem;
        private System.Windows.Forms.ToolStripMenuItem создатьToolStripMenuItem;
        private System.Windows.Forms.ComboBox cBxSeetingsProjects;
        private System.Windows.Forms.Label lblProjects;
        private time_schedule.StyledToolStripComboBox cBxShowTask;
        private System.Windows.Forms.ToolStripMenuItem восстановлениеЗадачToolStripMenuItem;
        /// <summary>Команда просмотра журнала изменений текущего проекта.</summary>
        private System.Windows.Forms.ToolStripMenuItem journalMenuItem;
        /// <summary>Независимый переключатель основного тега календаря.</summary>
        private System.Windows.Forms.ToolStripMenuItem mainTagMenuItem;
        private ButtonForShedule bTnToDay;
        private ButtonForShedule addFiveDays;
        private ButtonForShedule minusFiveDay;
        private ButtonForShedule button1;
        private ButtonForShedule btnSetings;
        private ButtonForShedule button2;
        private ButtonForShedule NewRefresh;
        private StyledDateTimePicker dateTimePicker1;
    }
}

