namespace time_schedule
{
    partial class fmTestControls
    {
        /// <summary>Контейнер компонентов, освобождаемых вместе с формой.</summary>
        private System.ComponentModel.IContainer components;
        /// <summary>Редактируемое свойство геометрии стандартных кнопок.</summary>
        private time_schedule.ThemeButtonGeometry buttonGeometry;

        /// <summary>Освобождает компоненты и штатные ресурсы окна.</summary>
        /// <param name="disposing">Признак освобождения управляемых ресурсов.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null) components.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Создаёт редактируемое в Windows Forms Designer дерево контролов.</summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.buttonGeometry = new time_schedule.ThemeButtonGeometry(this.components);
            this.btnStandard = new System.Windows.Forms.Button();
            this.btnLegacy = new time_schedule.ButtonForShedule();
            this.btnStyled = new time_schedule.StyledButton();
            this.lblSearch = new System.Windows.Forms.Label();
            this.txtSearch = new System.Windows.Forms.TextBox();
            this.btnTheme = new System.Windows.Forms.Button();
            this.btnLayout = new System.Windows.Forms.Button();
            this.btnDialog = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.chkDisable = new System.Windows.Forms.CheckBox();
            this.grpInput = new System.Windows.Forms.GroupBox();
            this.lblInput = new System.Windows.Forms.Label();
            this.txtInput = new System.Windows.Forms.TextBox();
            this.txtReadOnly = new System.Windows.Forms.TextBox();
            this.txtMulti = new System.Windows.Forms.TextBox();
            this.lblMasked = new System.Windows.Forms.Label();
            this.txtMasked = new System.Windows.Forms.MaskedTextBox();
            this.lblRich = new System.Windows.Forms.Label();
            this.txtRich = new System.Windows.Forms.RichTextBox();
            this.lblNumber = new System.Windows.Forms.Label();
            this.numValue = new System.Windows.Forms.NumericUpDown();
            this.txtCalendarHeader = new time_schedule.StyledCalendarDateTextBox();
            this.btnDisabled = new System.Windows.Forms.Button();
            this.chkSample = new System.Windows.Forms.CheckBox();
            this.chkThreeState = new System.Windows.Forms.CheckBox();
            this.radioA = new System.Windows.Forms.RadioButton();
            this.radioB = new System.Windows.Forms.RadioButton();
            this.linkSample = new System.Windows.Forms.LinkLabel();
            this.grpChoice = new time_schedule.StyledGroupBox();
            this.lblCombo = new System.Windows.Forms.Label();
            this.cmbList = new System.Windows.Forms.ComboBox();
            this.cmbEdit = new System.Windows.Forms.ComboBox();
            this.lblLists = new System.Windows.Forms.Label();
            this.lstSample = new System.Windows.Forms.ListBox();
            this.contextMenu = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.contextItem = new System.Windows.Forms.ToolStripMenuItem();
            this.lstChecked = new System.Windows.Forms.CheckedListBox();
            this.lblDate = new System.Windows.Forms.Label();
            this.dateNative = new System.Windows.Forms.DateTimePicker();
            this.dateStyled = new time_schedule.StyledDateTimePicker();
            this.calendar = new System.Windows.Forms.MonthCalendar();
            this.lblAccess = new System.Windows.Forms.Label();
            this.dateAccess = new time_schedule.DateTimePickerAccess();
            this.numAccess = new time_schedule.NudAccess();
            this.grpData = new System.Windows.Forms.GroupBox();
            this.lblTree = new System.Windows.Forms.Label();
            this.treeSample = new System.Windows.Forms.TreeView();
            this.listView = new System.Windows.Forms.ListView();
            this.colList = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colListState = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.lblGrid = new System.Windows.Forms.Label();
            this.gridSample = new System.Windows.Forms.DataGridView();
            this.colName = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colDone = new System.Windows.Forms.DataGridViewCheckBoxColumn();
            this.lblProgress = new System.Windows.Forms.Label();
            this.progress = new System.Windows.Forms.ProgressBar();
            this.track = new System.Windows.Forms.TrackBar();
            this.lblScroll = new System.Windows.Forms.Label();
            this.scrollH = new System.Windows.Forms.HScrollBar();
            this.scrollV = new System.Windows.Forms.VScrollBar();
            this.picture = new System.Windows.Forms.PictureBox();
            this.marquee = new time_schedule.StyledMarqueeProgressIndicator();
            this.trackVertical = new System.Windows.Forms.TrackBar();
            this.lblMarquee = new System.Windows.Forms.Label();
            this.progressMarquee = new System.Windows.Forms.ProgressBar();
            this.lblEvent = new System.Windows.Forms.Label();
            this.tips = new System.Windows.Forms.ToolTip(this.components);
            this.grpInput.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numValue)).BeginInit();
            this.grpChoice.SuspendLayout();
            this.contextMenu.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numAccess)).BeginInit();
            this.grpData.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridSample)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.track)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.picture)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.trackVertical)).BeginInit();
            this.SuspendLayout();
            // 
            // btnStandard
            // 
            this.buttonGeometry.SetButtonGeometry(this.btnStandard, time_schedule.ButtonGeometry.Square);
            this.btnStandard.Location = new System.Drawing.Point(12, 383);
            this.btnStandard.Name = "btnStandard";
            this.btnStandard.Size = new System.Drawing.Size(138, 28);
            this.btnStandard.TabIndex = 11;
            this.btnStandard.Text = "Button (без скругл.)";
            this.tips.SetToolTip(this.btnStandard, "Подсказка ToolTip");
            this.btnStandard.Click += new System.EventHandler(this.SampleChanged);
            // 
            // btnLegacy
            // 
            this.buttonGeometry.SetButtonGeometry(this.btnLegacy, time_schedule.ButtonGeometry.Square);
            this.btnLegacy.Location = new System.Drawing.Point(162, 383);
            this.btnLegacy.Name = "btnLegacy";
            this.btnLegacy.Size = new System.Drawing.Size(138, 28);
            this.btnLegacy.TabIndex = 12;
            this.btnLegacy.Text = "ButtonForShedule";
            this.btnLegacy.Click += new System.EventHandler(this.SampleChanged);
            // 
            // btnStyled
            // 
            this.buttonGeometry.SetButtonGeometry(this.btnStyled, time_schedule.ButtonGeometry.Rounded);
            this.btnStyled.Location = new System.Drawing.Point(12, 418);
            this.btnStyled.Name = "btnStyled";
            this.btnStyled.Size = new System.Drawing.Size(138, 28);
            this.btnStyled.TabIndex = 13;
            this.btnStyled.Text = "StyledButton";
            this.btnStyled.Click += new System.EventHandler(this.SampleChanged);
            // 
            // lblSearch
            // 
            this.lblSearch.Location = new System.Drawing.Point(12, 8);
            this.lblSearch.Name = "lblSearch";
            this.lblSearch.Size = new System.Drawing.Size(105, 19);
            this.lblSearch.TabIndex = 0;
            this.lblSearch.Text = "Проверка Designer:";
            // 
            // txtSearch
            // 
            this.txtSearch.Location = new System.Drawing.Point(120, 5);
            this.txtSearch.Name = "txtSearch";
            this.txtSearch.Size = new System.Drawing.Size(220, 20);
            this.txtSearch.TabIndex = 1;
            this.txtSearch.Text = "Текст поиска";
            this.txtSearch.TextChanged += new System.EventHandler(this.SampleChanged);
            // 
            // btnTheme
            // 
            this.btnTheme.Location = new System.Drawing.Point(350, 4);
            this.btnTheme.Name = "btnTheme";
            this.btnTheme.Size = new System.Drawing.Size(125, 28);
            this.btnTheme.TabIndex = 2;
            this.btnTheme.Text = "Сменить тему";
            this.btnTheme.Click += new System.EventHandler(this.ThemeClick);
            // 
            // btnLayout
            // 
            this.btnLayout.Location = new System.Drawing.Point(485, 4);
            this.btnLayout.Name = "btnLayout";
            this.btnLayout.Size = new System.Drawing.Size(125, 28);
            this.btnLayout.TabIndex = 3;
            this.btnLayout.Text = "Компоновка";
            this.btnLayout.Click += new System.EventHandler(this.LayoutClick);
            // 
            // btnDialog
            // 
            this.btnDialog.Location = new System.Drawing.Point(620, 4);
            this.btnDialog.Name = "btnDialog";
            this.btnDialog.Size = new System.Drawing.Size(125, 28);
            this.btnDialog.TabIndex = 4;
            this.btnDialog.Text = "Диалог";
            this.btnDialog.Click += new System.EventHandler(this.DialogClick);
            // 
            // btnClose
            // 
            this.btnClose.Location = new System.Drawing.Point(755, 4);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(100, 28);
            this.btnClose.TabIndex = 5;
            this.btnClose.Text = "Закрыть";
            this.btnClose.Click += new System.EventHandler(this.CloseClick);
            // 
            // chkDisable
            // 
            this.chkDisable.Location = new System.Drawing.Point(865, 7);
            this.chkDisable.Name = "chkDisable";
            this.chkDisable.Size = new System.Drawing.Size(150, 22);
            this.chkDisable.TabIndex = 6;
            this.chkDisable.Text = "Отключить образцы";
            this.chkDisable.CheckedChanged += new System.EventHandler(this.DisableChanged);
            // 
            // grpInput
            // 
            this.grpInput.Controls.Add(this.lblInput);
            this.grpInput.Controls.Add(this.txtInput);
            this.grpInput.Controls.Add(this.txtReadOnly);
            this.grpInput.Controls.Add(this.txtMulti);
            this.grpInput.Controls.Add(this.lblMasked);
            this.grpInput.Controls.Add(this.txtMasked);
            this.grpInput.Controls.Add(this.lblRich);
            this.grpInput.Controls.Add(this.txtRich);
            this.grpInput.Controls.Add(this.lblNumber);
            this.grpInput.Controls.Add(this.numValue);
            this.grpInput.Controls.Add(this.txtCalendarHeader);
            this.grpInput.Controls.Add(this.btnStandard);
            this.grpInput.Controls.Add(this.btnLegacy);
            this.grpInput.Controls.Add(this.btnStyled);
            this.grpInput.Controls.Add(this.btnDisabled);
            this.grpInput.Controls.Add(this.chkSample);
            this.grpInput.Controls.Add(this.chkThreeState);
            this.grpInput.Controls.Add(this.radioA);
            this.grpInput.Controls.Add(this.radioB);
            this.grpInput.Controls.Add(this.linkSample);
            this.grpInput.Location = new System.Drawing.Point(12, 40);
            this.grpInput.Name = "grpInput";
            this.grpInput.Size = new System.Drawing.Size(320, 578);
            this.grpInput.TabIndex = 7;
            this.grpInput.TabStop = false;
            this.grpInput.Text = "Ввод и кнопки";
            // 
            // lblInput
            // 
            this.lblInput.Location = new System.Drawing.Point(12, 22);
            this.lblInput.Name = "lblInput";
            this.lblInput.Size = new System.Drawing.Size(280, 19);
            this.lblInput.TabIndex = 0;
            this.lblInput.Text = "TextBox / ReadOnly / Multiline";
            // 
            // txtInput
            // 
            this.txtInput.Location = new System.Drawing.Point(12, 43);
            this.txtInput.Name = "txtInput";
            this.txtInput.Size = new System.Drawing.Size(288, 20);
            this.txtInput.TabIndex = 1;
            this.txtInput.Text = "Редактируемое поле";
            this.txtInput.TextChanged += new System.EventHandler(this.SampleChanged);
            // 
            // txtReadOnly
            // 
            this.txtReadOnly.Location = new System.Drawing.Point(12, 75);
            this.txtReadOnly.Name = "txtReadOnly";
            this.txtReadOnly.ReadOnly = true;
            this.txtReadOnly.Size = new System.Drawing.Size(288, 20);
            this.txtReadOnly.TabIndex = 2;
            this.txtReadOnly.Text = "Только чтение";
            // 
            // txtMulti
            // 
            this.txtMulti.Location = new System.Drawing.Point(12, 107);
            this.txtMulti.Multiline = true;
            this.txtMulti.Name = "txtMulti";
            this.txtMulti.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtMulti.Size = new System.Drawing.Size(288, 55);
            this.txtMulti.TabIndex = 3;
            this.txtMulti.Text = "Первая строка\r\nВторая строка\r\nТретья строка\r\nЧетвёртая строка\r\nПятая строка\r\nШест" +
    "ая строка";
            this.txtMulti.TextChanged += new System.EventHandler(this.SampleChanged);
            // 
            // lblMasked
            // 
            this.lblMasked.Location = new System.Drawing.Point(12, 169);
            this.lblMasked.Name = "lblMasked";
            this.lblMasked.Size = new System.Drawing.Size(280, 19);
            this.lblMasked.TabIndex = 4;
            this.lblMasked.Text = "MaskedTextBox";
            // 
            // txtMasked
            // 
            this.txtMasked.Location = new System.Drawing.Point(12, 190);
            this.txtMasked.Mask = "00/00/0000";
            this.txtMasked.Name = "txtMasked";
            this.txtMasked.Size = new System.Drawing.Size(288, 20);
            this.txtMasked.TabIndex = 5;
            this.txtMasked.TextChanged += new System.EventHandler(this.SampleChanged);
            // 
            // lblRich
            // 
            this.lblRich.Location = new System.Drawing.Point(12, 221);
            this.lblRich.Name = "lblRich";
            this.lblRich.Size = new System.Drawing.Size(280, 19);
            this.lblRich.TabIndex = 6;
            this.lblRich.Text = "RichTextBox";
            // 
            // txtRich
            // 
            this.txtRich.Location = new System.Drawing.Point(12, 242);
            this.txtRich.Name = "txtRich";
            this.txtRich.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
            this.txtRich.Size = new System.Drawing.Size(288, 66);
            this.txtRich.TabIndex = 7;
            this.txtRich.Text = "Форматированный текст\nВторая строка\nТретья строка\nЧетвёртая строка\nПятая строка\nШ" +
    "естая строка\nСедьмая строка";
            this.txtRich.TextChanged += new System.EventHandler(this.SampleChanged);
            // 
            // lblNumber
            // 
            this.lblNumber.Location = new System.Drawing.Point(12, 318);
            this.lblNumber.Name = "lblNumber";
            this.lblNumber.Size = new System.Drawing.Size(150, 19);
            this.lblNumber.TabIndex = 8;
            this.lblNumber.Text = "NumericUpDown (−10…100)";
            // 
            // numValue
            // 
            this.numValue.Location = new System.Drawing.Point(12, 339);
            this.numValue.Minimum = new decimal(new int[] {
            10,
            0,
            0,
            -2147483648});
            this.numValue.Name = "numValue";
            this.numValue.Size = new System.Drawing.Size(140, 20);
            this.numValue.TabIndex = 9;
            this.numValue.Value = new decimal(new int[] {
            25,
            0,
            0,
            0});
            this.numValue.ValueChanged += new System.EventHandler(this.SampleChanged);
            // 
            // txtCalendarHeader
            // 
            this.txtCalendarHeader.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.txtCalendarHeader.Location = new System.Drawing.Point(164, 331);
            this.txtCalendarHeader.Multiline = true;
            this.txtCalendarHeader.Name = "txtCalendarHeader";
            this.txtCalendarHeader.ReadOnly = true;
            this.txtCalendarHeader.Size = new System.Drawing.Size(136, 42);
            this.txtCalendarHeader.TabIndex = 10;
            this.txtCalendarHeader.TabStop = false;
            this.txtCalendarHeader.Text = "28 ноября\r\nСуббота";
            this.txtCalendarHeader.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            this.txtCalendarHeader.WordWrap = false;
            // 
            // btnDisabled
            // 
            this.btnDisabled.Enabled = false;
            this.btnDisabled.Location = new System.Drawing.Point(162, 418);
            this.btnDisabled.Name = "btnDisabled";
            this.btnDisabled.Size = new System.Drawing.Size(138, 28);
            this.btnDisabled.TabIndex = 14;
            this.btnDisabled.Text = "Недоступна";
            this.btnDisabled.Click += new System.EventHandler(this.SampleChanged);
            // 
            // chkSample
            // 
            this.chkSample.Location = new System.Drawing.Point(12, 456);
            this.chkSample.Name = "chkSample";
            this.chkSample.Size = new System.Drawing.Size(138, 23);
            this.chkSample.TabIndex = 15;
            this.chkSample.Text = "CheckBox";
            this.chkSample.CheckedChanged += new System.EventHandler(this.SampleChanged);
            // 
            // chkThreeState
            // 
            this.chkThreeState.Checked = true;
            this.chkThreeState.CheckState = System.Windows.Forms.CheckState.Indeterminate;
            this.chkThreeState.Location = new System.Drawing.Point(162, 456);
            this.chkThreeState.Name = "chkThreeState";
            this.chkThreeState.Size = new System.Drawing.Size(138, 23);
            this.chkThreeState.TabIndex = 16;
            this.chkThreeState.Text = "ThreeState";
            this.chkThreeState.ThreeState = true;
            this.chkThreeState.CheckStateChanged += new System.EventHandler(this.SampleChanged);
            // 
            // radioA
            // 
            this.radioA.Checked = true;
            this.radioA.Location = new System.Drawing.Point(12, 485);
            this.radioA.Name = "radioA";
            this.radioA.Size = new System.Drawing.Size(138, 23);
            this.radioA.TabIndex = 17;
            this.radioA.TabStop = true;
            this.radioA.Text = "Radio A";
            this.radioA.CheckedChanged += new System.EventHandler(this.SampleChanged);
            // 
            // radioB
            // 
            this.radioB.Location = new System.Drawing.Point(162, 485);
            this.radioB.Name = "radioB";
            this.radioB.Size = new System.Drawing.Size(138, 23);
            this.radioB.TabIndex = 18;
            this.radioB.Text = "Radio B";
            this.radioB.CheckedChanged += new System.EventHandler(this.SampleChanged);
            // 
            // linkSample
            // 
            this.linkSample.Location = new System.Drawing.Point(12, 518);
            this.linkSample.Name = "linkSample";
            this.linkSample.Size = new System.Drawing.Size(288, 24);
            this.linkSample.TabIndex = 19;
            this.linkSample.TabStop = true;
            this.linkSample.Text = "LinkLabel (без перехода)";
            this.linkSample.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.LinkClicked);
            // 
            // grpChoice
            // 
            this.grpChoice.Controls.Add(this.lblCombo);
            this.grpChoice.Controls.Add(this.cmbList);
            this.grpChoice.Controls.Add(this.cmbEdit);
            this.grpChoice.Controls.Add(this.lblLists);
            this.grpChoice.Controls.Add(this.lstSample);
            this.grpChoice.Controls.Add(this.lstChecked);
            this.grpChoice.Controls.Add(this.lblDate);
            this.grpChoice.Controls.Add(this.dateNative);
            this.grpChoice.Controls.Add(this.dateStyled);
            this.grpChoice.Controls.Add(this.calendar);
            this.grpChoice.Controls.Add(this.lblAccess);
            this.grpChoice.Controls.Add(this.dateAccess);
            this.grpChoice.Controls.Add(this.numAccess);
            this.grpChoice.Location = new System.Drawing.Point(342, 40);
            this.grpChoice.Name = "grpChoice";
            this.grpChoice.Size = new System.Drawing.Size(320, 578);
            this.grpChoice.TabIndex = 8;
            this.grpChoice.TabStop = false;
            this.grpChoice.Text = "Выбор и календарь";
            // 
            // lblCombo
            // 
            this.lblCombo.Location = new System.Drawing.Point(12, 22);
            this.lblCombo.Name = "lblCombo";
            this.lblCombo.Size = new System.Drawing.Size(280, 19);
            this.lblCombo.TabIndex = 0;
            this.lblCombo.Text = "ComboBox: выбор / ввод";
            // 
            // cmbList
            // 
            this.cmbList.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbList.Items.AddRange(new object[] {
            "Первый",
            "Второй",
            "Третий",
            "Четвёртый",
            "Пятый",
            "Шестой",
            "Седьмой",
            "Восьмой",
            "Девятый",
            "Десятый",
            "Одиннадцатый",
            "Двенадцатый",
            "Тринадцатый",
            "Четырнадцатый",
            "Пятнадцатый",
            "Шестнадцатый"});
            this.cmbList.Location = new System.Drawing.Point(12, 43);
            this.cmbList.Name = "cmbList";
            this.cmbList.Size = new System.Drawing.Size(288, 21);
            this.cmbList.TabIndex = 1;
            this.cmbList.SelectedIndexChanged += new System.EventHandler(this.SampleChanged);
            // 
            // cmbEdit
            // 
            this.cmbEdit.Items.AddRange(new object[] {
            "Альфа",
            "Бета",
            "Гамма"});
            this.cmbEdit.Location = new System.Drawing.Point(12, 75);
            this.cmbEdit.Name = "cmbEdit";
            this.cmbEdit.Size = new System.Drawing.Size(288, 21);
            this.cmbEdit.TabIndex = 2;
            this.cmbEdit.Text = "Альфа";
            this.cmbEdit.SelectedIndexChanged += new System.EventHandler(this.SampleChanged);
            this.cmbEdit.TextChanged += new System.EventHandler(this.SampleChanged);
            // 
            // lblLists
            // 
            this.lblLists.Location = new System.Drawing.Point(12, 108);
            this.lblLists.Name = "lblLists";
            this.lblLists.Size = new System.Drawing.Size(288, 19);
            this.lblLists.TabIndex = 3;
            this.lblLists.Text = "ListBox / CheckedListBox";
            // 
            // lstSample
            // 
            this.lstSample.ContextMenuStrip = this.contextMenu;
            this.lstSample.Items.AddRange(new object[] {
            "Элемент 01",
            "Элемент 02",
            "Элемент 03",
            "Элемент 04",
            "Элемент 05",
            "Элемент 06",
            "Элемент 07",
            "Элемент 08",
            "Элемент 09",
            "Элемент 10",
            "Элемент 11",
            "Элемент 12",
            "Элемент 13",
            "Элемент 14",
            "Элемент 15",
            "Элемент 16",
            "Элемент 17",
            "Элемент 18",
            "Элемент 19",
            "Элемент 20"});
            this.lstSample.Location = new System.Drawing.Point(12, 130);
            this.lstSample.Name = "lstSample";
            this.lstSample.Size = new System.Drawing.Size(138, 95);
            this.lstSample.TabIndex = 4;
            this.lstSample.SelectedIndexChanged += new System.EventHandler(this.SampleChanged);
            // 
            // contextMenu
            // 
            this.contextMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.contextItem});
            this.contextMenu.Name = "contextMenu";
            this.contextMenu.Size = new System.Drawing.Size(241, 26);
            // 
            // contextItem
            // 
            this.contextItem.Name = "contextItem";
            this.contextItem.Size = new System.Drawing.Size(240, 22);
            this.contextItem.Text = "Проверка контекстного меню";
            this.contextItem.Click += new System.EventHandler(this.SampleChanged);
            // 
            // lstChecked
            // 
            this.lstChecked.CheckOnClick = true;
            this.lstChecked.Items.AddRange(new object[] {
            "Один",
            "Два",
            "Три",
            "Четыре",
            "Пять",
            "Шесть",
            "Семь",
            "Восемь"});
            this.lstChecked.Location = new System.Drawing.Point(162, 130);
            this.lstChecked.Name = "lstChecked";
            this.lstChecked.Size = new System.Drawing.Size(138, 94);
            this.lstChecked.TabIndex = 5;
            this.lstChecked.ItemCheck += new System.Windows.Forms.ItemCheckEventHandler(this.ItemChecked);
            // 
            // lblDate
            // 
            this.lblDate.Location = new System.Drawing.Point(12, 240);
            this.lblDate.Name = "lblDate";
            this.lblDate.Size = new System.Drawing.Size(288, 19);
            this.lblDate.TabIndex = 6;
            this.lblDate.Text = "DateTimePicker / StyledDateTimePicker";
            // 
            // dateNative
            // 
            this.dateNative.Format = System.Windows.Forms.DateTimePickerFormat.Short;
            this.dateNative.Location = new System.Drawing.Point(12, 261);
            this.dateNative.Name = "dateNative";
            this.dateNative.Size = new System.Drawing.Size(121, 20);
            this.dateNative.TabIndex = 7;
            this.dateNative.Value = new System.DateTime(2026, 11, 28, 0, 0, 0, 0);
            this.dateNative.ValueChanged += new System.EventHandler(this.SampleChanged);
            // 
            // dateStyled
            // 
            this.dateStyled.Format = System.Windows.Forms.DateTimePickerFormat.Short;
            this.dateStyled.Location = new System.Drawing.Point(12, 293);
            this.dateStyled.Name = "dateStyled";
            this.dateStyled.Size = new System.Drawing.Size(121, 20);
            this.dateStyled.TabIndex = 8;
            this.dateStyled.Value = new System.DateTime(2026, 11, 28, 0, 0, 0, 0);
            this.dateStyled.ValueChanged += new System.EventHandler(this.SampleChanged);
            // 
            // calendar
            // 
            this.calendar.Location = new System.Drawing.Point(12, 336);
            this.calendar.MaxSelectionCount = 1;
            this.calendar.Name = "calendar";
            this.calendar.TabIndex = 9;
            this.calendar.DateChanged += new System.Windows.Forms.DateRangeEventHandler(this.DateChanged);
            // 
            // lblAccess
            // 
            this.lblAccess.Location = new System.Drawing.Point(12, 506);
            this.lblAccess.Name = "lblAccess";
            this.lblAccess.Size = new System.Drawing.Size(288, 19);
            this.lblAccess.TabIndex = 10;
            this.lblAccess.Text = "DateTimePickerAccess / NudAccess";
            // 
            // dateAccess
            // 
            this.dateAccess.Format = System.Windows.Forms.DateTimePickerFormat.Short;
            this.dateAccess.Location = new System.Drawing.Point(12, 528);
            this.dateAccess.Name = "dateAccess";
            this.dateAccess.Size = new System.Drawing.Size(185, 20);
            this.dateAccess.TabIndex = 11;
            this.dateAccess.Value = new System.DateTime(2026, 11, 28, 0, 0, 0, 0);
            this.dateAccess.ValueChanged += new System.EventHandler(this.SampleChanged);
            // 
            // numAccess
            // 
            this.numAccess.Location = new System.Drawing.Point(205, 528);
            this.numAccess.Name = "numAccess";
            this.numAccess.Size = new System.Drawing.Size(95, 20);
            this.numAccess.TabIndex = 12;
            this.numAccess.Value = new decimal(new int[] {
            5,
            0,
            0,
            0});
            this.numAccess.ValueChanged += new System.EventHandler(this.SampleChanged);
            // 
            // grpData
            // 
            this.grpData.Controls.Add(this.lblTree);
            this.grpData.Controls.Add(this.treeSample);
            this.grpData.Controls.Add(this.listView);
            this.grpData.Controls.Add(this.lblGrid);
            this.grpData.Controls.Add(this.gridSample);
            this.grpData.Controls.Add(this.lblProgress);
            this.grpData.Controls.Add(this.progress);
            this.grpData.Controls.Add(this.track);
            this.grpData.Controls.Add(this.lblScroll);
            this.grpData.Controls.Add(this.scrollH);
            this.grpData.Controls.Add(this.scrollV);
            this.grpData.Controls.Add(this.picture);
            this.grpData.Controls.Add(this.marquee);
            this.grpData.Controls.Add(this.trackVertical);
            this.grpData.Controls.Add(this.lblMarquee);
            this.grpData.Controls.Add(this.progressMarquee);
            this.grpData.Location = new System.Drawing.Point(672, 40);
            this.grpData.Name = "grpData";
            this.grpData.Size = new System.Drawing.Size(346, 578);
            this.grpData.TabIndex = 9;
            this.grpData.TabStop = false;
            this.grpData.Text = "Данные и индикаторы";
            // 
            // lblTree
            // 
            this.lblTree.Location = new System.Drawing.Point(12, 22);
            this.lblTree.Name = "lblTree";
            this.lblTree.Size = new System.Drawing.Size(320, 19);
            this.lblTree.TabIndex = 0;
            this.lblTree.Text = "TreeView / ListView";
            // 
            // treeSample
            // 
            this.treeSample.Location = new System.Drawing.Point(12, 43);
            this.treeSample.Name = "treeSample";
            this.treeSample.ShowNodeToolTips = true;
            this.treeSample.Size = new System.Drawing.Size(154, 124);
            this.treeSample.TabIndex = 1;
            this.treeSample.AfterSelect += new System.Windows.Forms.TreeViewEventHandler(this.TreeSelected);
            // 
            // listView
            // 
            this.listView.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.colList,
            this.colListState});
            this.listView.FullRowSelect = true;
            this.listView.HideSelection = false;
            this.listView.Location = new System.Drawing.Point(176, 43);
            this.listView.Name = "listView";
            this.listView.ShowItemToolTips = true;
            this.listView.Size = new System.Drawing.Size(154, 124);
            this.listView.TabIndex = 2;
            this.listView.UseCompatibleStateImageBehavior = false;
            this.listView.View = System.Windows.Forms.View.Details;
            this.listView.SelectedIndexChanged += new System.EventHandler(this.SampleChanged);
            // 
            // colList
            // 
            this.colList.Name = "colList";
            this.colList.Text = "Название";
            this.colList.Width = 120;
            // 
            // colListState
            // 
            this.colListState.Name = "colListState";
            this.colListState.Text = "Состояние";
            this.colListState.Width = 110;
            // 
            // lblGrid
            // 
            this.lblGrid.Location = new System.Drawing.Point(12, 177);
            this.lblGrid.Name = "lblGrid";
            this.lblGrid.Size = new System.Drawing.Size(320, 19);
            this.lblGrid.TabIndex = 3;
            this.lblGrid.Text = "DataGridView";
            // 
            // gridSample
            // 
            this.gridSample.AllowUserToAddRows = false;
            this.gridSample.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.gridSample.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            this.colName,
            this.colDone});
            this.gridSample.Location = new System.Drawing.Point(12, 198);
            this.gridSample.Name = "gridSample";
            this.gridSample.RowHeadersVisible = false;
            this.gridSample.Size = new System.Drawing.Size(318, 130);
            this.gridSample.TabIndex = 4;
            this.gridSample.CellValueChanged += new System.Windows.Forms.DataGridViewCellEventHandler(this.GridChanged);
            // 
            // colName
            // 
            this.colName.HeaderText = "Задача";
            this.colName.Name = "colName";
            // 
            // colDone
            // 
            this.colDone.HeaderText = "Готово";
            this.colDone.Name = "colDone";
            // 
            // lblProgress
            // 
            this.lblProgress.Location = new System.Drawing.Point(12, 341);
            this.lblProgress.Name = "lblProgress";
            this.lblProgress.Size = new System.Drawing.Size(320, 19);
            this.lblProgress.TabIndex = 5;
            this.lblProgress.Text = "ProgressBar / TrackBar (H/V)";
            // 
            // progress
            // 
            this.progress.Location = new System.Drawing.Point(12, 363);
            this.progress.Name = "progress";
            this.progress.Size = new System.Drawing.Size(258, 22);
            this.progress.TabIndex = 6;
            this.progress.Value = 40;
            // 
            // track
            // 
            this.track.Location = new System.Drawing.Point(12, 392);
            this.track.Maximum = 100;
            this.track.Name = "track";
            this.track.Size = new System.Drawing.Size(258, 45);
            this.track.TabIndex = 7;
            this.track.TickFrequency = 10;
            this.track.Value = 40;
            this.track.ValueChanged += new System.EventHandler(this.TrackChanged);
            // 
            // lblScroll
            // 
            this.lblScroll.Location = new System.Drawing.Point(12, 438);
            this.lblScroll.Name = "lblScroll";
            this.lblScroll.Size = new System.Drawing.Size(320, 19);
            this.lblScroll.TabIndex = 8;
            this.lblScroll.Text = "HScrollBar / VScrollBar / PictureBox";
            // 
            // scrollH
            // 
            this.scrollH.Location = new System.Drawing.Point(12, 465);
            this.scrollH.Name = "scrollH";
            this.scrollH.Size = new System.Drawing.Size(240, 20);
            this.scrollH.TabIndex = 9;
            this.scrollH.ValueChanged += new System.EventHandler(this.SampleChanged);
            // 
            // scrollV
            // 
            this.scrollV.Location = new System.Drawing.Point(260, 462);
            this.scrollV.Name = "scrollV";
            this.scrollV.Size = new System.Drawing.Size(20, 76);
            this.scrollV.TabIndex = 10;
            this.scrollV.ValueChanged += new System.EventHandler(this.SampleChanged);
            // 
            // picture
            // 
            this.picture.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.picture.Location = new System.Drawing.Point(12, 496);
            this.picture.Name = "picture";
            this.picture.Size = new System.Drawing.Size(75, 45);
            this.picture.TabIndex = 11;
            this.picture.TabStop = false;
            // 
            // marquee
            // 
            this.marquee.AccessibleName = "Выполняется загрузка";
            this.marquee.AccessibleRole = System.Windows.Forms.AccessibleRole.ProgressBar;
            this.marquee.Location = new System.Drawing.Point(100, 505);
            this.marquee.Name = "marquee";
            this.marquee.Size = new System.Drawing.Size(145, 22);
            this.marquee.TabIndex = 12;
            this.marquee.TabStop = false;
            // 
            // trackVertical
            // 
            this.trackVertical.AutoSize = false;
            this.trackVertical.Location = new System.Drawing.Point(280, 353);
            this.trackVertical.Maximum = 100;
            this.trackVertical.Name = "trackVertical";
            this.trackVertical.Orientation = System.Windows.Forms.Orientation.Vertical;
            this.trackVertical.Size = new System.Drawing.Size(50, 79);
            this.trackVertical.TabIndex = 13;
            this.trackVertical.TickFrequency = 20;
            this.trackVertical.TickStyle = System.Windows.Forms.TickStyle.Both;
            this.tips.SetToolTip(this.trackVertical, "Вертикальный регулятор: от 0 до 100");
            this.trackVertical.Value = 40;
            this.trackVertical.ValueChanged += new System.EventHandler(this.TrackChanged);
            // 
            // lblMarquee
            // 
            this.lblMarquee.Location = new System.Drawing.Point(12, 550);
            this.lblMarquee.Name = "lblMarquee";
            this.lblMarquee.Size = new System.Drawing.Size(146, 19);
            this.lblMarquee.TabIndex = 14;
            this.lblMarquee.Text = "ProgressBar.Marquee";
            // 
            // progressMarquee
            // 
            this.progressMarquee.Location = new System.Drawing.Point(162, 547);
            this.progressMarquee.MarqueeAnimationSpeed = 40;
            this.progressMarquee.Name = "progressMarquee";
            this.progressMarquee.Size = new System.Drawing.Size(168, 22);
            this.progressMarquee.Style = System.Windows.Forms.ProgressBarStyle.Marquee;
            this.progressMarquee.TabIndex = 15;
            this.tips.SetToolTip(this.progressMarquee, "Штатный индикатор неопределённого прогресса");
            // 
            // lblEvent
            // 
            this.lblEvent.Location = new System.Drawing.Point(12, 626);
            this.lblEvent.Name = "lblEvent";
            this.lblEvent.Size = new System.Drawing.Size(1006, 24);
            this.lblEvent.TabIndex = 10;
            this.lblEvent.Text = "События: измените значение или нажмите кнопку";
            // 
            // fmTestControls
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1030, 660);
            this.Controls.Add(this.lblSearch);
            this.Controls.Add(this.txtSearch);
            this.Controls.Add(this.btnTheme);
            this.Controls.Add(this.btnLayout);
            this.Controls.Add(this.btnDialog);
            this.Controls.Add(this.btnClose);
            this.Controls.Add(this.chkDisable);
            this.Controls.Add(this.grpInput);
            this.Controls.Add(this.grpChoice);
            this.Controls.Add(this.grpData);
            this.Controls.Add(this.lblEvent);
            this.MinimumSize = new System.Drawing.Size(1030, 660);
            this.Name = "fmTestControls";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "TS-04 — испытания контролов";
            this.grpInput.ResumeLayout(false);
            this.grpInput.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numValue)).EndInit();
            this.grpChoice.ResumeLayout(false);
            this.contextMenu.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.numAccess)).EndInit();
            this.grpData.ResumeLayout(false);
            this.grpData.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridSample)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.track)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.picture)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.trackVertical)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        /// <summary>Подпись раздела «Проверка Designer:».</summary>
        private System.Windows.Forms.Label lblSearch;
        /// <summary>Поле верхней строки для проверки перекрытия заголовком и ввода.</summary>
        private System.Windows.Forms.TextBox txtSearch;
        /// <summary>Переключает текущую тему без записи предпочтений.</summary>
        private System.Windows.Forms.Button btnTheme;
        /// <summary>Открывает проверку компоновки.</summary>
        private System.Windows.Forms.Button btnLayout;
        /// <summary>Открывает проверку модального окна.</summary>
        private System.Windows.Forms.Button btnDialog;
        /// <summary>Завершает работу текущего испытательного окна.</summary>
        private System.Windows.Forms.Button btnClose;
        /// <summary>Управляет доступностью групп образцов.</summary>
        private System.Windows.Forms.CheckBox chkDisable;
        /// <summary>Образец GroupBox «Ввод и кнопки».</summary>
        private System.Windows.Forms.GroupBox grpInput;
        /// <summary>Образец StyledGroupBox «Выбор и календарь».</summary>
        private time_schedule.StyledGroupBox grpChoice;
        /// <summary>Образец GroupBox «Данные и индикаторы».</summary>
        private System.Windows.Forms.GroupBox grpData;
        /// <summary>Подпись раздела «TextBox / ReadOnly / Multiline».</summary>
        private System.Windows.Forms.Label lblInput;
        /// <summary>Образец TextBox «Редактируемое поле».</summary>
        private System.Windows.Forms.TextBox txtInput;
        /// <summary>Образец поля в режиме только чтения.</summary>
        private System.Windows.Forms.TextBox txtReadOnly;
        /// <summary>Образец многострочного поля с прокруткой.</summary>
        private System.Windows.Forms.TextBox txtMulti;
        /// <summary>Подпись раздела «MaskedTextBox».</summary>
        private System.Windows.Forms.Label lblMasked;
        /// <summary>Образец ввода по маске даты.</summary>
        private System.Windows.Forms.MaskedTextBox txtMasked;
        /// <summary>Подпись раздела «RichTextBox».</summary>
        private System.Windows.Forms.Label lblRich;
        /// <summary>Образец RichTextBox «Форматированный текст».</summary>
        private System.Windows.Forms.RichTextBox txtRich;
        /// <summary>Подпись раздела «NumericUpDown (−10…100)».</summary>
        private System.Windows.Forms.Label lblNumber;
        /// <summary>Образец целочисленного ввода с отрицательной нижней границей.</summary>
        private System.Windows.Forms.NumericUpDown numValue;
        /// <summary>Образец двухстрочной календарной ячейки.</summary>
        private time_schedule.StyledCalendarDateTextBox txtCalendarHeader;
        /// <summary>Образец Button «Button».</summary>
        private System.Windows.Forms.Button btnStandard;
        /// <summary>Образец ButtonForShedule «ButtonForShedule».</summary>
        private time_schedule.ButtonForShedule btnLegacy;
        /// <summary>Образец StyledButton «StyledButton».</summary>
        private time_schedule.StyledButton btnStyled;
        /// <summary>Образец Button «Недоступна».</summary>
        private System.Windows.Forms.Button btnDisabled;
        /// <summary>Образец CheckBox «CheckBox».</summary>
        private System.Windows.Forms.CheckBox chkSample;
        /// <summary>Образец всех трёх состояний флажка.</summary>
        private System.Windows.Forms.CheckBox chkThreeState;
        /// <summary>Образец RadioButton «Radio A».</summary>
        private System.Windows.Forms.RadioButton radioA;
        /// <summary>Образец RadioButton «Radio B».</summary>
        private System.Windows.Forms.RadioButton radioB;
        /// <summary>Образец LinkLabel «LinkLabel (без перехода)».</summary>
        private System.Windows.Forms.LinkLabel linkSample;
        /// <summary>Подпись раздела «ComboBox: выбор / ввод».</summary>
        private System.Windows.Forms.Label lblCombo;
        /// <summary>Образец списка без произвольного ввода.</summary>
        private System.Windows.Forms.ComboBox cmbList;
        /// <summary>Образец списка с редактируемым текстом.</summary>
        private System.Windows.Forms.ComboBox cmbEdit;
        /// <summary>Подпись раздела «ListBox / CheckedListBox».</summary>
        private System.Windows.Forms.Label lblLists;
        /// <summary>Длинный список для проверки прокрутки и выбора.</summary>
        private System.Windows.Forms.ListBox lstSample;
        /// <summary>Список с несколькими флажками.</summary>
        private System.Windows.Forms.CheckedListBox lstChecked;
        /// <summary>Подпись раздела «DateTimePicker / StyledDateTimePicker».</summary>
        private System.Windows.Forms.Label lblDate;
        /// <summary>Образец DateTimePicker для проверки оформления и стандартного взаимодействия.</summary>
        private System.Windows.Forms.DateTimePicker dateNative;
        /// <summary>Образец StyledDateTimePicker для проверки оформления и стандартного взаимодействия.</summary>
        private time_schedule.StyledDateTimePicker dateStyled;
        /// <summary>Образец MonthCalendar для проверки оформления и стандартного взаимодействия.</summary>
        private System.Windows.Forms.MonthCalendar calendar;
        /// <summary>Подпись раздела «DateTimePickerAccess / NudAccess».</summary>
        private System.Windows.Forms.Label lblAccess;
        /// <summary>Образец даты из панели задачи.</summary>
        private time_schedule.DateTimePickerAccess dateAccess;
        /// <summary>Образец числового поля из панели задачи.</summary>
        private time_schedule.NudAccess numAccess;
        /// <summary>Подпись раздела «TreeView / ListView».</summary>
        private System.Windows.Forms.Label lblTree;
        /// <summary>Образец TreeView для проверки оформления и стандартного взаимодействия.</summary>
        private System.Windows.Forms.TreeView treeSample;
        /// <summary>Образец ListView для проверки оформления и стандартного взаимодействия.</summary>
        private System.Windows.Forms.ListView listView;
        /// <summary>Столбец имени в списке подробностей.</summary>
        private System.Windows.Forms.ColumnHeader colList;
        /// <summary>Второй столбец для проверки заголовка и горизонтальной прокрутки.</summary>
        private System.Windows.Forms.ColumnHeader colListState;
        /// <summary>Подпись раздела «DataGridView».</summary>
        private System.Windows.Forms.Label lblGrid;
        /// <summary>Таблица с редактируемым текстом и флажками.</summary>
        private System.Windows.Forms.DataGridView gridSample;
        /// <summary>Текстовый столбец испытательной таблицы.</summary>
        private System.Windows.Forms.DataGridViewTextBoxColumn colName;
        /// <summary>Столбец флажков испытательной таблицы.</summary>
        private System.Windows.Forms.DataGridViewCheckBoxColumn colDone;
        /// <summary>Подпись раздела «ProgressBar / TrackBar».</summary>
        private System.Windows.Forms.Label lblProgress;
        /// <summary>Индикатор значения регулятора.</summary>
        private System.Windows.Forms.ProgressBar progress;
        /// <summary>Регулятор для проверки изменения значения.</summary>
        private System.Windows.Forms.TrackBar track;
        /// <summary>Вертикальный регулятор с делениями с обеих сторон.</summary>
        private System.Windows.Forms.TrackBar trackVertical;
        /// <summary>Подпись штатного индикатора Marquee.</summary>
        private System.Windows.Forms.Label lblMarquee;
        /// <summary>Штатный ProgressBar в режиме неопределённого прогресса.</summary>
        private System.Windows.Forms.ProgressBar progressMarquee;
        /// <summary>Подпись раздела «HScrollBar / VScrollBar / PictureBox».</summary>
        private System.Windows.Forms.Label lblScroll;
        /// <summary>Образец HScrollBar для проверки оформления и стандартного взаимодействия.</summary>
        private System.Windows.Forms.HScrollBar scrollH;
        /// <summary>Образец VScrollBar для проверки оформления и стандартного взаимодействия.</summary>
        private System.Windows.Forms.VScrollBar scrollV;
        /// <summary>Образец PictureBox для проверки оформления и стандартного взаимодействия.</summary>
        private System.Windows.Forms.PictureBox picture;
        /// <summary>Индикатор неопределённого прогресса.</summary>
        private time_schedule.StyledMarqueeProgressIndicator marquee;
        /// <summary>Область отображения последнего испытательного события.</summary>
        private System.Windows.Forms.Label lblEvent;
        /// <summary>Компонент всплывающей подсказки.</summary>
        private System.Windows.Forms.ToolTip tips;
        /// <summary>Контекстное меню списка.</summary>
        private System.Windows.Forms.ContextMenuStrip contextMenu;
        /// <summary>Пункт контекстного меню для проверки Click.</summary>
        private System.Windows.Forms.ToolStripMenuItem contextItem;
    }
}
