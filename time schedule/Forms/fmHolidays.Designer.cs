namespace time_schedule
{
    partial class fmHolidays
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.LBxHolidays = new System.Windows.Forms.ListBox();
            this.btnSetListDays = new ButtonForShedule();
            this.dTPListDays = new time_schedule.StyledDateTimePicker();
            this.tXBListDays = new System.Windows.Forms.TextBox();
            this.btnSetIntervalDays = new ButtonForShedule();
            this.dTPFirstInTheInterval = new time_schedule.StyledDateTimePicker();
            this.dTPSecondInTheInterval = new time_schedule.StyledDateTimePicker();
            this.groupBox1 = new StyledGroupBox();
            this.dTPOnceDay = new time_schedule.StyledDateTimePicker();
            this.groupBox2 = new StyledGroupBox();
            this.button2 = new ButtonForShedule();
            this.button1 = new ButtonForShedule();
            this.label1 = new System.Windows.Forms.Label();
            this.groupBox3 = new StyledGroupBox();
            this.label3 = new System.Windows.Forms.Label();
            this.RemoveDay = new ButtonForShedule();
            this.label2 = new System.Windows.Forms.Label();
            this.btnApply = new ButtonForShedule();
            this.groupBox4 = new StyledGroupBox();
            this.btnCancel = new ButtonForShedule();
            this.btnSort = new ButtonForShedule();
            this.groupBox1.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.groupBox3.SuspendLayout();
            this.groupBox4.SuspendLayout();
            this.SuspendLayout();
            // 
            // LBxHolidays
            // 
            this.LBxHolidays.FormattingEnabled = true;
            this.LBxHolidays.Location = new System.Drawing.Point(13, 55);
            this.LBxHolidays.Name = "LBxHolidays";
            this.LBxHolidays.Size = new System.Drawing.Size(126, 212);
            this.LBxHolidays.TabIndex = 0;
            // 
            // btnSetListDays
            // 
            this.btnSetListDays.Location = new System.Drawing.Point(294, 64);
            this.btnSetListDays.Name = "btnSetListDays";
            this.btnSetListDays.Size = new System.Drawing.Size(130, 27);
            this.btnSetListDays.TabIndex = 6;
            this.btnSetListDays.Text = "Отправить";
            this.btnSetListDays.UseVisualStyleBackColor = true;
            this.btnSetListDays.Click += new System.EventHandler(this.btnSetListDays_Click);
            // 
            // dTPListDays
            // 
            this.dTPListDays.Location = new System.Drawing.Point(82, 71);
            this.dTPListDays.Name = "dTPListDays";
            this.dTPListDays.Size = new System.Drawing.Size(130, 20);
            this.dTPListDays.TabIndex = 5;
            this.dTPListDays.CloseUp += new System.EventHandler(this.dTPListDays_CloseUp);
            this.dTPListDays.KeyUp += new System.Windows.Forms.KeyEventHandler(this.dTPListDays_KeyUp);
            // 
            // tXBListDays
            // 
            this.tXBListDays.AutoSize = false;
            this.tXBListDays.Location = new System.Drawing.Point(4, 36);
            this.tXBListDays.Name = "tXBListDays";
            this.tXBListDays.Size = new System.Drawing.Size(358, 24);
            this.tXBListDays.TabIndex = 4;
            // 
            // btnSetIntervalDays
            // 
            this.btnSetIntervalDays.Location = new System.Drawing.Point(294, 15);
            this.btnSetIntervalDays.Name = "btnSetIntervalDays";
            this.btnSetIntervalDays.Size = new System.Drawing.Size(130, 28);
            this.btnSetIntervalDays.TabIndex = 9;
            this.btnSetIntervalDays.Text = "Отправить";
            this.btnSetIntervalDays.UseVisualStyleBackColor = true;
            this.btnSetIntervalDays.Click += new System.EventHandler(this.btnSetIntervalDays_Click);
            // 
            // dTPFirstInTheInterval
            // 
            this.dTPFirstInTheInterval.Location = new System.Drawing.Point(6, 19);
            this.dTPFirstInTheInterval.Name = "dTPFirstInTheInterval";
            this.dTPFirstInTheInterval.Size = new System.Drawing.Size(130, 20);
            this.dTPFirstInTheInterval.TabIndex = 8;
            // 
            // dTPSecondInTheInterval
            // 
            this.dTPSecondInTheInterval.Location = new System.Drawing.Point(158, 19);
            this.dTPSecondInTheInterval.Name = "dTPSecondInTheInterval";
            this.dTPSecondInTheInterval.Size = new System.Drawing.Size(130, 20);
            this.dTPSecondInTheInterval.TabIndex = 10;
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.dTPOnceDay);
            this.groupBox1.Location = new System.Drawing.Point(145, 12);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(431, 50);
            this.groupBox1.TabIndex = 11;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "Отправить дату";
            // 
            // dTPOnceDay
            // 
            this.dTPOnceDay.Location = new System.Drawing.Point(6, 19);
            this.dTPOnceDay.Name = "dTPOnceDay";
            this.dTPOnceDay.Size = new System.Drawing.Size(130, 20);
            this.dTPOnceDay.TabIndex = 12;
            this.dTPOnceDay.CloseUp += new System.EventHandler(this.dTPOnceDay_CloseUp);
            this.dTPOnceDay.ValueChanged += new System.EventHandler(this.dTPOnceDay_ValueChanged);
            this.dTPOnceDay.KeyUp += new System.Windows.Forms.KeyEventHandler(this.dTPOnceDay_KeyUp);
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.button2);
            this.groupBox2.Controls.Add(this.button1);
            this.groupBox2.Controls.Add(this.label1);
            this.groupBox2.Controls.Add(this.tXBListDays);
            this.groupBox2.Controls.Add(this.dTPListDays);
            this.groupBox2.Controls.Add(this.btnSetListDays);
            this.groupBox2.Location = new System.Drawing.Point(145, 68);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(431, 100);
            this.groupBox2.TabIndex = 12;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "Отправить список дат";
            // 
            // button2
            // 
            this.button2.Location = new System.Drawing.Point(398, 35);
            this.button2.Name = "button2";
            this.button2.Size = new System.Drawing.Size(26, 23);
            this.button2.TabIndex = 9;
            this.button2.Text = "X";
            this.button2.UseVisualStyleBackColor = true;
            this.button2.Click += new System.EventHandler(this.button2_Click);
            // 
            // button1
            // 
            this.button1.Location = new System.Drawing.Point(366, 35);
            this.button1.Name = "button1";
            this.button1.Size = new System.Drawing.Size(26, 23);
            this.button1.TabIndex = 8;
            this.button1.Text = "<-";
            this.button1.UseVisualStyleBackColor = true;
            this.button1.Click += new System.EventHandler(this.button1_Click);
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(6, 22);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(86, 13);
            this.label1.TabIndex = 7;
            this.label1.Text = "Даты через \"; \"";
            // 
            // groupBox3
            // 
            this.groupBox3.Controls.Add(this.label3);
            this.groupBox3.Controls.Add(this.dTPFirstInTheInterval);
            this.groupBox3.Controls.Add(this.btnSetIntervalDays);
            this.groupBox3.Controls.Add(this.dTPSecondInTheInterval);
            this.groupBox3.Location = new System.Drawing.Point(145, 174);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(431, 51);
            this.groupBox3.TabIndex = 13;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "Отправить интервал дат";
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(142, 25);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(10, 13);
            this.label3.TabIndex = 11;
            this.label3.Text = "-";
            // 
            // RemoveDay
            // 
            this.RemoveDay.Location = new System.Drawing.Point(145, 235);
            this.RemoveDay.Name = "RemoveDay";
            this.RemoveDay.Size = new System.Drawing.Size(92, 29);
            this.RemoveDay.TabIndex = 14;
            this.RemoveDay.Text = "Удалить дату";
            this.RemoveDay.UseVisualStyleBackColor = true;
            this.RemoveDay.Click += new System.EventHandler(this.RemoveDay_Click);
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(13, 9);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(83, 13);
            this.label2.TabIndex = 15;
            this.label2.Text = "Нерабочие дни";
            // 
            // btnApply
            // 
            this.btnApply.Location = new System.Drawing.Point(187, 11);
            this.btnApply.Name = "btnApply";
            this.btnApply.Size = new System.Drawing.Size(92, 27);
            this.btnApply.TabIndex = 16;
            this.btnApply.Text = "Применить";
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(this.btnApply, ButtonColorRole.Accent);
            this.btnApply.UseVisualStyleBackColor = true;
            this.btnApply.Click += new System.EventHandler(this.btnApply_Click);
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.btnCancel);
            this.groupBox4.Controls.Add(this.btnApply);
            this.groupBox4.Location = new System.Drawing.Point(13, 269);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(563, 44);
            this.groupBox4.TabIndex = 18;
            this.groupBox4.TabStop = false;
            this.groupBox4.Enter += new System.EventHandler(this.groupBox4_Enter);
            // 
            // btnCancel
            // 
            this.btnCancel.Location = new System.Drawing.Point(285, 11);
            this.btnCancel.Name = "btnCancel";
            this.btnCancel.Size = new System.Drawing.Size(92, 27);
            this.btnCancel.TabIndex = 17;
            this.btnCancel.Text = "Отмена";
            this.btnCancel.UseVisualStyleBackColor = true;
            this.btnCancel.Click += new System.EventHandler(this.btnCancel_Click);
            // 
            // btnSort
            // 
            this.btnSort.Location = new System.Drawing.Point(13, 28);
            this.btnSort.Name = "btnSort";
            this.btnSort.Size = new System.Drawing.Size(126, 23);
            this.btnSort.TabIndex = 19;
            this.btnSort.Text = "≡↓";
            this.btnSort.UseVisualStyleBackColor = true;
            this.btnSort.Click += new System.EventHandler(this.btnSort_Click);
            // 
            // fmHolidays
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(590, 322);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.Controls.Add(this.btnSort);
            this.Controls.Add(this.groupBox4);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.RemoveDay);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.LBxHolidays);
            this.ShowIcon = false;
            this.Name = "fmHolidays";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Нерабочие дни";
            this.Load += new System.EventHandler(this.fmHolidays_Load);
            this.groupBox1.ResumeLayout(false);
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.groupBox4.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.ListBox LBxHolidays;
        private System.Windows.Forms.Button btnSetListDays;
        private System.Windows.Forms.DateTimePicker dTPListDays;
        private System.Windows.Forms.TextBox tXBListDays;
        private System.Windows.Forms.Button btnSetIntervalDays;
        private System.Windows.Forms.DateTimePicker dTPFirstInTheInterval;
        private System.Windows.Forms.DateTimePicker dTPSecondInTheInterval;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.DateTimePicker dTPOnceDay;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.GroupBox groupBox3;
        private System.Windows.Forms.Button RemoveDay;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.Button button2;
        private System.Windows.Forms.Button button1;
        private System.Windows.Forms.Button btnApply;
        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.Button btnSort;
    }
}