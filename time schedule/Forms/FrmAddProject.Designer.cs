
namespace time_schedule
{
    partial class FrmAddProject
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
            this.butAddTask = new ButtonForShedule();
            this.pnlMain = new System.Windows.Forms.Panel();
            this.butDelete = new ButtonForShedule();
            this.butUplift = new ButtonForShedule();
            this.butDown = new ButtonForShedule();
            this.butNum = new ButtonForShedule();
            this.butTaskName = new ButtonForShedule();
            this.butDateStart = new ButtonForShedule();
            this.butDateFinish = new ButtonForShedule();
            this.butWorkDaysCount = new ButtonForShedule();
            this.button1 = new ButtonForShedule();
            this.button2 = new ButtonForShedule();
            this.txtProjectName = new System.Windows.Forms.TextBox();
            this.lblProjectName = new System.Windows.Forms.Label();
            this.lblDateFinish = new System.Windows.Forms.Label();
            this.dateTimePicker1 = new time_schedule.StyledDateTimePicker();
            this.lblPatern = new System.Windows.Forms.Label();
            this.comboBox1 = new System.Windows.Forms.ComboBox();
            this.SuspendLayout();
            // 
            // butAddTask
            // 
            this.butAddTask.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.butAddTask.Location = new System.Drawing.Point(1109, 115);
            this.butAddTask.Name = "butAddTask";
            this.butAddTask.Size = new System.Drawing.Size(110, 31);
            this.butAddTask.TabIndex = 4;
            this.butAddTask.Text = "Добавить задачу";
            this.butAddTask.UseVisualStyleBackColor = true;
            this.butAddTask.Click += new System.EventHandler(this.butAddTask_Click);
            // 
            // pnlMain
            // 
            this.pnlMain.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) | System.Windows.Forms.AnchorStyles.Left)));
            this.pnlMain.AutoScroll = true;
            this.pnlMain.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnlMain.Location = new System.Drawing.Point(19, 117);
            this.pnlMain.Name = "pnlMain";
            this.pnlMain.Size = new System.Drawing.Size(1047, 660);
            this.pnlMain.TabIndex = 3;
            // 
            // butDelete
            // 
            this.butDelete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.butDelete.Location = new System.Drawing.Point(1109, 152);
            this.butDelete.Name = "butDelete";
            this.butDelete.Size = new System.Drawing.Size(110, 31);
            this.butDelete.TabIndex = 5;
            this.butDelete.Text = "Удалить задачу";
            this.butDelete.UseVisualStyleBackColor = true;
            this.butDelete.Click += new System.EventHandler(this.butDelete_Click);
            // 
            // butUplift
            // 
            this.butUplift.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.butUplift.Location = new System.Drawing.Point(1072, 409);
            this.butUplift.Name = "butUplift";
            this.butUplift.Size = new System.Drawing.Size(29, 23);
            this.butUplift.TabIndex = 6;
            this.butUplift.Text = "▲";
            this.butUplift.UseVisualStyleBackColor = true;
            this.butUplift.Click += new System.EventHandler(this.butUplift_Click);
            // 
            // butDown
            // 
            this.butDown.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.butDown.Location = new System.Drawing.Point(1072, 464);
            this.butDown.Name = "butDown";
            this.butDown.Size = new System.Drawing.Size(29, 23);
            this.butDown.TabIndex = 7;
            this.butDown.Text = "▼";
            this.butDown.UseVisualStyleBackColor = true;
            this.butDown.Click += new System.EventHandler(this.butDown_Click);
            // 
            // butNum
            // 
            this.butNum.Location = new System.Drawing.Point(17, 89);
            this.butNum.Name = "butNum";
            this.butNum.Size = new System.Drawing.Size(40, 23);
            this.butNum.TabStop = false;
            this.butNum.TabIndex = 4;
            this.butNum.Text = "№";
            this.butNum.UseVisualStyleBackColor = true;
            // 
            // butTaskName
            // 
            this.butTaskName.Location = new System.Drawing.Point(60, 89);
            this.butTaskName.Name = "butTaskName";
            this.butTaskName.Size = new System.Drawing.Size(400, 23);
            this.butTaskName.TabStop = false;
            this.butTaskName.TabIndex = 4;
            this.butTaskName.Text = "Задача";
            this.butTaskName.UseVisualStyleBackColor = true;
            // 
            // butDateStart
            // 
            this.butDateStart.Location = new System.Drawing.Point(462, 89);
            this.butDateStart.Name = "butDateStart";
            this.butDateStart.Size = new System.Drawing.Size(134, 23);
            this.butDateStart.TabStop = false;
            this.butDateStart.TabIndex = 4;
            this.butDateStart.Text = "Начало";
            this.butDateStart.UseVisualStyleBackColor = true;
            // 
            // butDateFinish
            // 
            this.butDateFinish.Location = new System.Drawing.Point(598, 89);
            this.butDateFinish.Name = "butDateFinish";
            this.butDateFinish.Size = new System.Drawing.Size(134, 23);
            this.butDateFinish.TabStop = false;
            this.butDateFinish.TabIndex = 4;
            this.butDateFinish.Text = "Окончание";
            this.butDateFinish.UseVisualStyleBackColor = true;
            // 
            // butWorkDaysCount
            // 
            this.butWorkDaysCount.Location = new System.Drawing.Point(734, 89);
            this.butWorkDaysCount.Name = "butWorkDaysCount";
            this.butWorkDaysCount.Size = new System.Drawing.Size(72, 23);
            this.butWorkDaysCount.TabStop = false;
            this.butWorkDaysCount.TabIndex = 4;
            this.butWorkDaysCount.Text = "Раб. дни";
            this.butWorkDaysCount.UseVisualStyleBackColor = true;
            // 
            // button1
            // 
            this.button1.Location = new System.Drawing.Point(808, 89);
            this.button1.Name = "button1";
            this.button1.Size = new System.Drawing.Size(200, 23);
            this.button1.TabStop = false;
            this.button1.TabIndex = 4;
            this.button1.Text = "Исполнитель";
            this.button1.UseVisualStyleBackColor = true;
            // 
            // button2
            // 
            this.button2.Location = new System.Drawing.Point(1010, 89);
            this.button2.Name = "button2";
            this.button2.Size = new System.Drawing.Size(53, 23);
            this.button2.TabStop = false;
            this.button2.TabIndex = 4;
            this.button2.Text = "После";
            this.button2.UseVisualStyleBackColor = true;
            // 
            // txtProjectName
            // 
            this.txtProjectName.AutoSize = false;
            this.txtProjectName.Location = new System.Drawing.Point(123, 41);
            this.txtProjectName.Name = "txtProjectName";
            this.txtProjectName.Size = new System.Drawing.Size(685, 24);
            this.txtProjectName.TabIndex = 1;
            // 
            // lblProjectName
            // 
            this.lblProjectName.AutoSize = true;
            this.lblProjectName.Location = new System.Drawing.Point(18, 46);
            this.lblProjectName.Name = "lblProjectName";
            this.lblProjectName.Size = new System.Drawing.Size(101, 13);
            this.lblProjectName.TabIndex = 6;
            this.lblProjectName.Text = "Название проекта";
            // 
            // lblDateFinish
            // 
            this.lblDateFinish.AutoSize = true;
            this.lblDateFinish.Location = new System.Drawing.Point(817, 46);
            this.lblDateFinish.Name = "lblDateFinish";
            this.lblDateFinish.Size = new System.Drawing.Size(98, 13);
            this.lblDateFinish.TabIndex = 7;
            this.lblDateFinish.Text = "Дата завершения";
            // 
            // dateTimePicker1
            // 
            this.dateTimePicker1.Location = new System.Drawing.Point(921, 43);
            this.dateTimePicker1.Name = "dateTimePicker1";
            this.dateTimePicker1.Size = new System.Drawing.Size(142, 20);
            this.dateTimePicker1.TabIndex = 2;
            // 
            // lblPatern
            // 
            this.lblPatern.AutoSize = true;
            this.lblPatern.Location = new System.Drawing.Point(17, 15);
            this.lblPatern.Name = "lblPatern";
            this.lblPatern.Size = new System.Drawing.Size(100, 13);
            this.lblPatern.TabIndex = 9;
            this.lblPatern.Text = "Выбрать прототип";
            // 
            // comboBox1
            // 
            this.comboBox1.FormattingEnabled = true;
            this.comboBox1.Location = new System.Drawing.Point(125, 12);
            this.comboBox1.Name = "comboBox1";
            this.comboBox1.Size = new System.Drawing.Size(392, 21);
            this.comboBox1.TabIndex = 0;
            // 
            // FrmAddProject
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1261, 789);
            this.Controls.Add(this.comboBox1);
            this.Controls.Add(this.lblPatern);
            this.Controls.Add(this.dateTimePicker1);
            this.Controls.Add(this.lblDateFinish);
            this.Controls.Add(this.lblProjectName);
            this.Controls.Add(this.txtProjectName);
            this.Controls.Add(this.button1);
            this.Controls.Add(this.button2);
            this.Controls.Add(this.butWorkDaysCount);
            this.Controls.Add(this.butDateFinish);
            this.Controls.Add(this.butDateStart);
            this.Controls.Add(this.butTaskName);
            this.Controls.Add(this.butNum);
            this.Controls.Add(this.butDown);
            this.Controls.Add(this.butUplift);
            this.Controls.Add(this.pnlMain);
            this.Controls.Add(this.butDelete);
            this.Controls.Add(this.butAddTask);
            this.ShowIcon = false;
            this.Name = "FrmAddProject";
            this.Text = "Создание проекта";
            this.Load += new System.EventHandler(this.FrmAddProject_Load);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private System.Windows.Forms.Button butAddTask;
        private System.Windows.Forms.Panel pnlMain;
        private System.Windows.Forms.Button butDelete;
        private System.Windows.Forms.Button butUplift;
        private System.Windows.Forms.Button butDown;
        private System.Windows.Forms.Button butNum;
        private System.Windows.Forms.Button butTaskName;
        private System.Windows.Forms.Button butDateStart;
        private System.Windows.Forms.Button butDateFinish;
        private System.Windows.Forms.Button butWorkDaysCount;
        private System.Windows.Forms.Button button1;
        private System.Windows.Forms.Button button2;
        private System.Windows.Forms.TextBox txtProjectName;
        private System.Windows.Forms.Label lblProjectName;
        private System.Windows.Forms.Label lblDateFinish;
        private System.Windows.Forms.DateTimePicker dateTimePicker1;
        private System.Windows.Forms.Label lblPatern;
        private System.Windows.Forms.ComboBox comboBox1;
    }
}