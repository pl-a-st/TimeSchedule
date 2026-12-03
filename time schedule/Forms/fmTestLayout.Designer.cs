namespace time_schedule
{
    partial class fmTestLayout
    {
        /// <summary>Контейнер компонентов, освобождаемых вместе с формой.</summary>
        private System.ComponentModel.IContainer components;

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
            this.lblLayout = new System.Windows.Forms.Label();
            this.btnTheme = new System.Windows.Forms.Button();
            this.btnAdd = new System.Windows.Forms.Button();
            this.btnRemove = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.menuHost = new System.Windows.Forms.Panel();
            this.menu = new System.Windows.Forms.MenuStrip();
            this.menuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.menuAction = new System.Windows.Forms.ToolStripMenuItem();
            this.menuSeparator = new System.Windows.Forms.ToolStripSeparator();
            this.menuSubmenu = new System.Windows.Forms.ToolStripMenuItem();
            this.menuSubCheck = new System.Windows.Forms.ToolStripMenuItem();
            this.menuDisabled = new System.Windows.Forms.ToolStripMenuItem();
            this.menuCombo = new time_schedule.StyledToolStripComboBox();
            this.split = new System.Windows.Forms.SplitContainer();
            this.scrollPanel = new System.Windows.Forms.Panel();
            this.lblScrollPanel = new System.Windows.Forms.Label();
            this.txtWide = new System.Windows.Forms.TextBox();
            this.txtAnchor = new System.Windows.Forms.TextBox();
            this.dynamicPanel = new System.Windows.Forms.Panel();
            this.lblBottom = new System.Windows.Forms.Label();
            this.tabs = new System.Windows.Forms.TabControl();
            this.tabFlow = new System.Windows.Forms.TabPage();
            this.flow = new System.Windows.Forms.FlowLayoutPanel();
            this.txtFlow = new System.Windows.Forms.TextBox();
            this.numFlow = new System.Windows.Forms.NumericUpDown();
            this.cmbFlow = new System.Windows.Forms.ComboBox();
            this.btnFlow = new System.Windows.Forms.Button();
            this.table = new System.Windows.Forms.TableLayoutPanel();
            this.txtTable = new System.Windows.Forms.TextBox();
            this.cmbTable = new System.Windows.Forms.ComboBox();
            this.numTable = new System.Windows.Forms.NumericUpDown();
            this.btnTable = new System.Windows.Forms.Button();
            this.tabDock = new System.Windows.Forms.TabPage();
            this.dockPanel = new System.Windows.Forms.Panel();
            this.txtFill = new System.Windows.Forms.TextBox();
            this.txtDockTop = new System.Windows.Forms.TextBox();
            this.dockBottom = new System.Windows.Forms.Panel();
            this.btnDockRight = new System.Windows.Forms.Button();
            this.lblStatus = new System.Windows.Forms.Label();
            this.menuHost.SuspendLayout();
            this.menu.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.split)).BeginInit();
            this.split.Panel1.SuspendLayout();
            this.split.Panel2.SuspendLayout();
            this.split.SuspendLayout();
            this.scrollPanel.SuspendLayout();
            this.tabs.SuspendLayout();
            this.tabFlow.SuspendLayout();
            this.flow.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numFlow)).BeginInit();
            this.table.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numTable)).BeginInit();
            this.tabDock.SuspendLayout();
            this.dockPanel.SuspendLayout();
            this.dockBottom.SuspendLayout();
            this.SuspendLayout();
            // 
            // lblLayout
            // 
            this.lblLayout.Location = new System.Drawing.Point(10, 8);
            this.lblLayout.Name = "lblLayout";
            this.lblLayout.Size = new System.Drawing.Size(275, 19);
            this.lblLayout.TabIndex = 0;
            this.lblLayout.Text = "Anchor / Dock / контейнеры";
            // 
            // btnTheme
            // 
            this.btnTheme.Location = new System.Drawing.Point(292, 4);
            this.btnTheme.Name = "btnTheme";
            this.btnTheme.Size = new System.Drawing.Size(120, 28);
            this.btnTheme.TabIndex = 1;
            this.btnTheme.Text = "Сменить тему";
            this.btnTheme.Click += new System.EventHandler(this.ThemeClick);
            // 
            // btnAdd
            // 
            this.btnAdd.Location = new System.Drawing.Point(422, 4);
            this.btnAdd.Name = "btnAdd";
            this.btnAdd.Size = new System.Drawing.Size(120, 28);
            this.btnAdd.TabIndex = 2;
            this.btnAdd.Text = "Добавить поле";
            this.btnAdd.Click += new System.EventHandler(this.AddClick);
            // 
            // btnRemove
            // 
            this.btnRemove.Location = new System.Drawing.Point(552, 4);
            this.btnRemove.Name = "btnRemove";
            this.btnRemove.Size = new System.Drawing.Size(120, 28);
            this.btnRemove.TabIndex = 3;
            this.btnRemove.Text = "Удалить поле";
            this.btnRemove.Click += new System.EventHandler(this.RemoveClick);
            // 
            // btnClose
            // 
            this.btnClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnClose.Location = new System.Drawing.Point(682, 4);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(120, 28);
            this.btnClose.TabIndex = 4;
            this.btnClose.Text = "Закрыть";
            this.btnClose.Click += new System.EventHandler(this.CloseClick);
            // 
            // menuHost
            // 
            this.menuHost.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.menuHost.Controls.Add(this.menu);
            this.menuHost.Location = new System.Drawing.Point(10, 40);
            this.menuHost.Name = "menuHost";
            this.menuHost.Size = new System.Drawing.Size(830, 30);
            this.menuHost.TabIndex = 5;
            // 
            // menu
            // 
            this.menu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.menuItem,
            this.menuCombo});
            this.menu.Location = new System.Drawing.Point(0, 0);
            this.menu.Name = "menu";
            this.menu.Size = new System.Drawing.Size(830, 30);
            this.menu.TabIndex = 0;
            // 
            // menuItem
            // 
            this.menuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.menuAction,
            this.menuSeparator,
            this.menuSubmenu,
            this.menuDisabled});
            this.menuItem.Name = "menuItem";
            this.menuItem.Size = new System.Drawing.Size(108, 26);
            this.menuItem.Text = "Проверка меню";
            // 
            // menuAction
            // 
            this.menuAction.Name = "menuAction";
            this.menuAction.Size = new System.Drawing.Size(183, 22);
            this.menuAction.Text = "Проверить Click";
            this.menuAction.Click += new System.EventHandler(this.MenuClick);
            // 
            // menuSeparator
            // 
            this.menuSeparator.Name = "menuSeparator";
            this.menuSeparator.Size = new System.Drawing.Size(180, 6);
            // 
            // menuSubmenu
            // 
            this.menuSubmenu.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.menuSubCheck});
            this.menuSubmenu.Name = "menuSubmenu";
            this.menuSubmenu.Size = new System.Drawing.Size(183, 22);
            this.menuSubmenu.Text = "Подменю";
            // 
            // menuSubCheck
            // 
            this.menuSubCheck.Checked = true;
            this.menuSubCheck.CheckOnClick = true;
            this.menuSubCheck.CheckState = System.Windows.Forms.CheckState.Checked;
            this.menuSubCheck.Name = "menuSubCheck";
            this.menuSubCheck.Size = new System.Drawing.Size(181, 22);
            this.menuSubCheck.Text = "Проверить отметку";
            this.menuSubCheck.Click += new System.EventHandler(this.MenuClick);
            // 
            // menuDisabled
            // 
            this.menuDisabled.Enabled = false;
            this.menuDisabled.Name = "menuDisabled";
            this.menuDisabled.Size = new System.Drawing.Size(183, 22);
            this.menuDisabled.Text = "Недоступный пункт";
            // 
            // menuCombo
            // 
            this.menuCombo.AutoSize = false;
            this.menuCombo.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.menuCombo.Items.AddRange(new object[] {
            "Первый",
            "Второй"});
            this.menuCombo.Name = "menuCombo";
            this.menuCombo.Size = new System.Drawing.Size(158, 23);
            this.menuCombo.SelectedIndexChanged += new System.EventHandler(this.MenuSelection);
            // 
            // split
            // 
            this.split.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.split.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.split.Location = new System.Drawing.Point(10, 76);
            this.split.Name = "split";
            // 
            // split.Panel1
            // 
            this.split.Panel1.Controls.Add(this.scrollPanel);
            // 
            // split.Panel2
            // 
            this.split.Panel2.Controls.Add(this.tabs);
            this.split.Size = new System.Drawing.Size(830, 437);
            this.split.SplitterDistance = 300;
            this.split.TabIndex = 6;
            // 
            // scrollPanel
            // 
            this.scrollPanel.AutoScroll = true;
            this.scrollPanel.AutoScrollMinSize = new System.Drawing.Size(380, 540);
            this.scrollPanel.Controls.Add(this.lblScrollPanel);
            this.scrollPanel.Controls.Add(this.txtWide);
            this.scrollPanel.Controls.Add(this.txtAnchor);
            this.scrollPanel.Controls.Add(this.dynamicPanel);
            this.scrollPanel.Controls.Add(this.lblBottom);
            this.scrollPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.scrollPanel.Location = new System.Drawing.Point(0, 0);
            this.scrollPanel.Name = "scrollPanel";
            this.scrollPanel.Size = new System.Drawing.Size(298, 435);
            this.scrollPanel.TabIndex = 0;
            // 
            // lblScrollPanel
            // 
            this.lblScrollPanel.Location = new System.Drawing.Point(10, 10);
            this.lblScrollPanel.Name = "lblScrollPanel";
            this.lblScrollPanel.Size = new System.Drawing.Size(260, 19);
            this.lblScrollPanel.TabIndex = 0;
            this.lblScrollPanel.Text = "Panel: AutoScroll";
            // 
            // txtWide
            // 
            this.txtWide.Location = new System.Drawing.Point(10, 35);
            this.txtWide.Name = "txtWide";
            this.txtWide.Size = new System.Drawing.Size(350, 20);
            this.txtWide.TabIndex = 1;
            this.txtWide.Text = "Широкое поле — прокрутка";
            // 
            // txtAnchor
            // 
            this.txtAnchor.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.txtAnchor.Location = new System.Drawing.Point(10, 70);
            this.txtAnchor.Name = "txtAnchor";
            this.txtAnchor.Size = new System.Drawing.Size(260, 20);
            this.txtAnchor.TabIndex = 2;
            this.txtAnchor.Text = "Anchor слева и справа";
            // 
            // dynamicPanel
            // 
            this.dynamicPanel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.dynamicPanel.Location = new System.Drawing.Point(10, 110);
            this.dynamicPanel.Name = "dynamicPanel";
            this.dynamicPanel.Size = new System.Drawing.Size(260, 95);
            this.dynamicPanel.TabIndex = 3;
            // 
            // lblBottom
            // 
            this.lblBottom.Location = new System.Drawing.Point(10, 510);
            this.lblBottom.Name = "lblBottom";
            this.lblBottom.Size = new System.Drawing.Size(260, 19);
            this.lblBottom.TabIndex = 4;
            this.lblBottom.Text = "Нижняя граница прокрутки";
            // 
            // tabs
            // 
            this.tabs.Controls.Add(this.tabFlow);
            this.tabs.Controls.Add(this.tabDock);
            this.tabs.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tabs.Location = new System.Drawing.Point(0, 0);
            this.tabs.Name = "tabs";
            this.tabs.SelectedIndex = 0;
            this.tabs.Size = new System.Drawing.Size(524, 435);
            this.tabs.TabIndex = 0;
            // 
            // tabFlow
            // 
            this.tabFlow.Controls.Add(this.flow);
            this.tabFlow.Controls.Add(this.table);
            this.tabFlow.Location = new System.Drawing.Point(4, 22);
            this.tabFlow.Name = "tabFlow";
            this.tabFlow.Size = new System.Drawing.Size(516, 409);
            this.tabFlow.TabIndex = 0;
            this.tabFlow.Text = "Flow / Table";
            // 
            // flow
            // 
            this.flow.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.flow.AutoScroll = true;
            this.flow.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.flow.Controls.Add(this.txtFlow);
            this.flow.Controls.Add(this.numFlow);
            this.flow.Controls.Add(this.cmbFlow);
            this.flow.Controls.Add(this.btnFlow);
            this.flow.Location = new System.Drawing.Point(8, 8);
            this.flow.Name = "flow";
            this.flow.Size = new System.Drawing.Size(488, 100);
            this.flow.TabIndex = 0;
            // 
            // txtFlow
            // 
            this.txtFlow.Location = new System.Drawing.Point(3, 3);
            this.txtFlow.Name = "txtFlow";
            this.txtFlow.Size = new System.Drawing.Size(145, 20);
            this.txtFlow.TabIndex = 0;
            this.txtFlow.Text = "Flow: поле";
            // 
            // numFlow
            // 
            this.numFlow.Location = new System.Drawing.Point(154, 3);
            this.numFlow.Name = "numFlow";
            this.numFlow.Size = new System.Drawing.Size(95, 20);
            this.numFlow.TabIndex = 1;
            this.numFlow.Value = new decimal(new int[] {
            5,
            0,
            0,
            0});
            // 
            // cmbFlow
            // 
            this.cmbFlow.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbFlow.Items.AddRange(new object[] {
            "Один",
            "Два"});
            this.cmbFlow.Location = new System.Drawing.Point(255, 3);
            this.cmbFlow.Name = "cmbFlow";
            this.cmbFlow.Size = new System.Drawing.Size(130, 21);
            this.cmbFlow.TabIndex = 2;
            // 
            // btnFlow
            // 
            this.btnFlow.Location = new System.Drawing.Point(3, 30);
            this.btnFlow.Name = "btnFlow";
            this.btnFlow.Size = new System.Drawing.Size(110, 28);
            this.btnFlow.TabIndex = 3;
            this.btnFlow.Text = "Flow Button";
            this.btnFlow.Click += new System.EventHandler(this.MenuClick);
            // 
            // table
            // 
            this.table.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.table.CellBorderStyle = System.Windows.Forms.TableLayoutPanelCellBorderStyle.Single;
            this.table.ColumnCount = 2;
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.table.Controls.Add(this.txtTable, 0, 0);
            this.table.Controls.Add(this.cmbTable, 1, 0);
            this.table.Controls.Add(this.numTable, 0, 1);
            this.table.Controls.Add(this.btnTable, 1, 1);
            this.table.Location = new System.Drawing.Point(8, 120);
            this.table.Name = "table";
            this.table.RowCount = 2;
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.table.Size = new System.Drawing.Size(488, 155);
            this.table.TabIndex = 1;
            // 
            // txtTable
            // 
            this.txtTable.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtTable.Location = new System.Drawing.Point(4, 4);
            this.txtTable.Name = "txtTable";
            this.txtTable.Size = new System.Drawing.Size(236, 20);
            this.txtTable.TabIndex = 0;
            this.txtTable.Text = "Table: Fill";
            // 
            // cmbTable
            // 
            this.cmbTable.Dock = System.Windows.Forms.DockStyle.Top;
            this.cmbTable.Items.AddRange(new object[] {
            "Первый",
            "Второй"});
            this.cmbTable.Location = new System.Drawing.Point(247, 4);
            this.cmbTable.Name = "cmbTable";
            this.cmbTable.Size = new System.Drawing.Size(237, 21);
            this.cmbTable.TabIndex = 1;
            // 
            // numTable
            // 
            this.numTable.Dock = System.Windows.Forms.DockStyle.Top;
            this.numTable.Location = new System.Drawing.Point(4, 81);
            this.numTable.Name = "numTable";
            this.numTable.Size = new System.Drawing.Size(236, 20);
            this.numTable.TabIndex = 2;
            // 
            // btnTable
            // 
            this.btnTable.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnTable.Location = new System.Drawing.Point(247, 81);
            this.btnTable.Name = "btnTable";
            this.btnTable.Size = new System.Drawing.Size(237, 70);
            this.btnTable.TabIndex = 3;
            this.btnTable.Text = "Table Button";
            this.btnTable.Click += new System.EventHandler(this.MenuClick);
            // 
            // tabDock
            // 
            this.tabDock.Controls.Add(this.dockPanel);
            this.tabDock.Location = new System.Drawing.Point(4, 22);
            this.tabDock.Name = "tabDock";
            this.tabDock.Size = new System.Drawing.Size(516, 409);
            this.tabDock.TabIndex = 1;
            this.tabDock.Text = "Dock / Anchor";
            // 
            // dockPanel
            // 
            this.dockPanel.Controls.Add(this.txtFill);
            this.dockPanel.Controls.Add(this.txtDockTop);
            this.dockPanel.Controls.Add(this.dockBottom);
            this.dockPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dockPanel.Location = new System.Drawing.Point(0, 0);
            this.dockPanel.Name = "dockPanel";
            this.dockPanel.Size = new System.Drawing.Size(516, 409);
            this.dockPanel.TabIndex = 0;
            // 
            // txtFill
            // 
            this.txtFill.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtFill.Location = new System.Drawing.Point(0, 20);
            this.txtFill.Multiline = true;
            this.txtFill.Name = "txtFill";
            this.txtFill.ScrollBars = System.Windows.Forms.ScrollBars.Both;
            this.txtFill.Size = new System.Drawing.Size(516, 343);
            this.txtFill.TabIndex = 0;
            this.txtFill.Text = "Dock Fill\r\nПроверка размеров и горизонтальной прокрутки: длинная строка для прове" +
    "рки штатного ползунка при сужении окна.\r\n";
            this.txtFill.WordWrap = false;
            // 
            // txtDockTop
            // 
            this.txtDockTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.txtDockTop.Location = new System.Drawing.Point(0, 0);
            this.txtDockTop.Name = "txtDockTop";
            this.txtDockTop.Size = new System.Drawing.Size(516, 20);
            this.txtDockTop.TabIndex = 1;
            this.txtDockTop.Text = "Dock Top";
            // 
            // dockBottom
            // 
            this.dockBottom.Controls.Add(this.btnDockRight);
            this.dockBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.dockBottom.Location = new System.Drawing.Point(0, 363);
            this.dockBottom.Name = "dockBottom";
            this.dockBottom.Size = new System.Drawing.Size(516, 46);
            this.dockBottom.TabIndex = 2;
            // 
            // btnDockRight
            // 
            this.btnDockRight.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnDockRight.Location = new System.Drawing.Point(358, 8);
            this.btnDockRight.Name = "btnDockRight";
            this.btnDockRight.Size = new System.Drawing.Size(150, 28);
            this.btnDockRight.TabIndex = 0;
            this.btnDockRight.Text = "Anchor Right";
            this.btnDockRight.Click += new System.EventHandler(this.MenuClick);
            // 
            // lblStatus
            // 
            this.lblStatus.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.lblStatus.Location = new System.Drawing.Point(10, 535);
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(830, 32);
            this.lblStatus.TabIndex = 7;
            this.lblStatus.Text = "Добавляйте и удаляйте поле, меняйте размер и вкладки.";
            // 
            // fmTestLayout
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(850, 580);
            this.Controls.Add(this.lblLayout);
            this.Controls.Add(this.btnTheme);
            this.Controls.Add(this.btnAdd);
            this.Controls.Add(this.btnRemove);
            this.Controls.Add(this.btnClose);
            this.Controls.Add(this.menuHost);
            this.Controls.Add(this.split);
            this.Controls.Add(this.lblStatus);
            this.MainMenuStrip = this.menu;
            this.MinimumSize = new System.Drawing.Size(850, 480);
            this.Name = "fmTestLayout";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "TS-04 — компоновка и жизненный цикл";
            this.menuHost.ResumeLayout(false);
            this.menuHost.PerformLayout();
            this.menu.ResumeLayout(false);
            this.menu.PerformLayout();
            this.split.Panel1.ResumeLayout(false);
            this.split.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.split)).EndInit();
            this.split.ResumeLayout(false);
            this.scrollPanel.ResumeLayout(false);
            this.scrollPanel.PerformLayout();
            this.tabs.ResumeLayout(false);
            this.tabFlow.ResumeLayout(false);
            this.flow.ResumeLayout(false);
            this.flow.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numFlow)).EndInit();
            this.table.ResumeLayout(false);
            this.table.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numTable)).EndInit();
            this.tabDock.ResumeLayout(false);
            this.dockPanel.ResumeLayout(false);
            this.dockPanel.PerformLayout();
            this.dockBottom.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        /// <summary>Подпись раздела «Anchor / Dock / контейнеры».</summary>
        private System.Windows.Forms.Label lblLayout;
        /// <summary>Переключает текущую тему без записи предпочтений.</summary>
        private System.Windows.Forms.Button btnTheme;
        /// <summary>Создаёт динамическое поле.</summary>
        private System.Windows.Forms.Button btnAdd;
        /// <summary>Освобождает динамическое поле.</summary>
        private System.Windows.Forms.Button btnRemove;
        /// <summary>Завершает работу текущего испытательного окна.</summary>
        private System.Windows.Forms.Button btnClose;
        /// <summary>Контейнер строки меню.</summary>
        private System.Windows.Forms.Panel menuHost;
        /// <summary>Образец MenuStrip для проверки компоновки и изменения размеров.</summary>
        private System.Windows.Forms.MenuStrip menu;
        /// <summary>Верхний пункт испытательного меню.</summary>
        private System.Windows.Forms.ToolStripMenuItem menuItem;
        /// <summary>Пункт меню для проверки события Click.</summary>
        private System.Windows.Forms.ToolStripMenuItem menuAction;
        /// <summary>Штатный разделитель испытательного меню.</summary>
        private System.Windows.Forms.ToolStripSeparator menuSeparator;
        /// <summary>Пункт со вложенным меню.</summary>
        private System.Windows.Forms.ToolStripMenuItem menuSubmenu;
        /// <summary>Пункт с изменяемой отметкой.</summary>
        private System.Windows.Forms.ToolStripMenuItem menuSubCheck;
        /// <summary>Недоступный пункт для проверки контрастности.</summary>
        private System.Windows.Forms.ToolStripMenuItem menuDisabled;
        /// <summary>Образец штатного специализированного списка в меню.</summary>
        private time_schedule.StyledToolStripComboBox menuCombo;
        /// <summary>Контейнер с изменяемым разделителем.</summary>
        private System.Windows.Forms.SplitContainer split;
        /// <summary>Панель с принудительной областью автопрокрутки.</summary>
        private System.Windows.Forms.Panel scrollPanel;
        /// <summary>Подпись раздела «Panel: AutoScroll».</summary>
        private System.Windows.Forms.Label lblScrollPanel;
        /// <summary>Поле, выходящее за видимую ширину панели.</summary>
        private System.Windows.Forms.TextBox txtWide;
        /// <summary>Поле с горизонтальными привязками.</summary>
        private System.Windows.Forms.TextBox txtAnchor;
        /// <summary>Контейнер, в который поле добавляется и удаляется после показа окна.</summary>
        private System.Windows.Forms.Panel dynamicPanel;
        /// <summary>Подпись раздела «Нижняя граница прокрутки».</summary>
        private System.Windows.Forms.Label lblBottom;
        /// <summary>Контейнер страниц для разных режимов компоновки.</summary>
        private System.Windows.Forms.TabControl tabs;
        /// <summary>Страница потоковой и табличной компоновки.</summary>
        private System.Windows.Forms.TabPage tabFlow;
        /// <summary>Страница пристыковки и привязок.</summary>
        private System.Windows.Forms.TabPage tabDock;
        /// <summary>Контейнер потоковой компоновки.</summary>
        private System.Windows.Forms.FlowLayoutPanel flow;
        /// <summary>Образец TextBox «Flow: поле».</summary>
        private System.Windows.Forms.TextBox txtFlow;
        /// <summary>Образец NumericUpDown для проверки компоновки и изменения размеров.</summary>
        private System.Windows.Forms.NumericUpDown numFlow;
        /// <summary>Образец ComboBox для проверки компоновки и изменения размеров.</summary>
        private System.Windows.Forms.ComboBox cmbFlow;
        /// <summary>Образец Button «Flow Button».</summary>
        private System.Windows.Forms.Button btnFlow;
        /// <summary>Контейнер табличной компоновки.</summary>
        private System.Windows.Forms.TableLayoutPanel table;
        /// <summary>Поле, заполняющее ячейку таблицы.</summary>
        private System.Windows.Forms.TextBox txtTable;
        /// <summary>Образец ComboBox для проверки компоновки и изменения размеров.</summary>
        private System.Windows.Forms.ComboBox cmbTable;
        /// <summary>Образец NumericUpDown для проверки компоновки и изменения размеров.</summary>
        private System.Windows.Forms.NumericUpDown numTable;
        /// <summary>Кнопка, заполняющая ячейку таблицы.</summary>
        private System.Windows.Forms.Button btnTable;
        /// <summary>Контейнер образцов Dock.</summary>
        private System.Windows.Forms.Panel dockPanel;
        /// <summary>Многострочное поле, заполняющее свободное место.</summary>
        private System.Windows.Forms.TextBox txtFill;
        /// <summary>Поле, пристыкованное к верхней границе.</summary>
        private System.Windows.Forms.TextBox txtDockTop;
        /// <summary>Нижняя пристыкованная панель с привязанной кнопкой.</summary>
        private System.Windows.Forms.Panel dockBottom;
        /// <summary>Образец Button «Anchor Right».</summary>
        private System.Windows.Forms.Button btnDockRight;
        /// <summary>Область отображения состояния динамического поля и событий.</summary>
        private System.Windows.Forms.Label lblStatus;
    }
}
