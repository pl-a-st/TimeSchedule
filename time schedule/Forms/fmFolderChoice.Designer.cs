using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class fmFolderChoice
    {
        /// <summary>Компоненты, принадлежащие диалогу выбора папки.</summary>
        private IContainer components = null;

        /// <summary>Освобождает компоненты Designer вместе с формой.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null) components.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Создаёт статическую компоновку диалога в Designer.</summary>
        private void InitializeComponent()
        {
            this.components = new Container();
            this.lblAddress = new Label();
            this.btnBack = new Button();
            this.btnForward = new Button();
            this.btnUp = new Button();
            this.txtAddress = new TextBox();
            this.btnGo = new Button();
            this.lblPlaces = new Label();
            this.btnRefresh = new Button();
            this.btnNewFolder = new Button();
            this.lstPlaces = new ListBox();
            this.folderHost = new Panel();
            this.btnPathSegments = new Button();
            this.btnCopyPath = new Button();
            this.btnFavorite = new Button();
            this.btnCurrentFolder = new Button();
            this.chkHidden = new CheckBox();
            this.lblStatus = new Label();
            this.lblSelected = new Label();
            this.txtSelected = new TextBox();
            this.btnSelect = new Button();
            this.btnCancel = new Button();
            this.lblName = new Label();
            this.txtName = new TextBox();
            this.SuspendLayout();
            // lblAddress
            this.lblAddress.Name = "lblAddress";
            this.lblAddress.Location = new Point(12, 10);
            this.lblAddress.Size = new Size(150, 15);
            this.lblAddress.TabIndex = 0;
            this.lblAddress.Text = "Текущая папка";
            // btnBack
            this.btnBack.Name = "btnBack";
            this.btnBack.Location = new Point(12, 30);
            this.btnBack.Size = new Size(36, 28);
            this.btnBack.TabIndex = 1;
            this.btnBack.Text = "←";
            this.btnBack.UseVisualStyleBackColor = true;
            this.btnBack.Enabled = false;
            this.btnBack.Click += new System.EventHandler(this.btnBack_Click);
            // btnForward
            this.btnForward.Name = "btnForward";
            this.btnForward.Location = new Point(54, 30);
            this.btnForward.Size = new Size(36, 28);
            this.btnForward.TabIndex = 2;
            this.btnForward.Text = "→";
            this.btnForward.UseVisualStyleBackColor = true;
            this.btnForward.Enabled = false;
            this.btnForward.Click += new System.EventHandler(this.btnForward_Click);
            // btnUp
            this.btnUp.Name = "btnUp";
            this.btnUp.Location = new Point(96, 30);
            this.btnUp.Size = new Size(58, 28);
            this.btnUp.TabIndex = 3;
            this.btnUp.Text = "Вверх";
            this.btnUp.UseVisualStyleBackColor = true;
            this.btnUp.Enabled = false;
            this.btnUp.Click += new System.EventHandler(this.btnUp_Click);
            // txtAddress
            this.txtAddress.Name = "txtAddress";
            this.txtAddress.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.txtAddress.AutoSize = false;
            this.txtAddress.Location = new Point(161, 30);
            this.txtAddress.Size = new Size(543, 28);
            this.txtAddress.TabIndex = 4;
            this.txtAddress.TextChanged += new System.EventHandler(this.txtAddress_TextChanged);
            // btnGo
            this.btnGo.Name = "btnGo";
            this.btnGo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            this.btnGo.Location = new Point(710, 30);
            this.btnGo.Size = new Size(70, 28);
            this.btnGo.TabIndex = 5;
            this.btnGo.Text = "Перейти";
            this.btnGo.UseVisualStyleBackColor = true;
            this.btnGo.Click += new System.EventHandler(this.btnGo_Click);
            // lblPlaces
            this.lblPlaces.Name = "lblPlaces";
            this.lblPlaces.Location = new Point(12, 71);
            this.lblPlaces.Size = new Size(150, 15);
            this.lblPlaces.TabIndex = 6;
            this.lblPlaces.Text = "Расположения";
            // btnRefresh
            this.btnRefresh.Name = "btnRefresh";
            this.btnRefresh.Location = new Point(202, 65);
            this.btnRefresh.Size = new Size(88, 26);
            this.btnRefresh.TabIndex = 7;
            this.btnRefresh.Text = "Обновить";
            this.btnRefresh.UseVisualStyleBackColor = true;
            this.btnRefresh.Enabled = false;
            this.btnRefresh.Click += new System.EventHandler(this.btnRefresh_Click);
            // btnNewFolder
            this.btnNewFolder.Name = "btnNewFolder";
            this.btnNewFolder.Location = new Point(296, 65);
            this.btnNewFolder.Size = new Size(108, 26);
            this.btnNewFolder.TabIndex = 8;
            this.btnNewFolder.Text = "Новая папка";
            this.btnNewFolder.UseVisualStyleBackColor = true;
            this.btnNewFolder.Enabled = false;
            this.btnNewFolder.Click += new System.EventHandler(this.btnNewFolder_Click);
            // lstPlaces
            this.lstPlaces.Name = "lstPlaces";
            this.lstPlaces.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom;
            this.lstPlaces.Location = new Point(12, 95);
            this.lstPlaces.Size = new Size(180, 302);
            this.lstPlaces.TabIndex = 9;
            this.lstPlaces.IntegralHeight = false;
            this.lstPlaces.HorizontalScrollbar = true;
            this.lstPlaces.SelectedIndexChanged += new System.EventHandler(this.lstPlaces_SelectedIndexChanged);
            // folderHost
            this.folderHost.Name = "folderHost";
            this.folderHost.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            this.folderHost.Location = new Point(202, 95);
            this.folderHost.Size = new Size(578, 302);
            this.folderHost.TabIndex = 10;
            // Команды работы с каталогом
            this.btnPathSegments.Location = new Point(165, 3);
            this.btnPathSegments.Size = new Size(132, 25);
            this.btnPathSegments.Text = "Сегменты пути ▾";
            this.btnPathSegments.Click += new System.EventHandler(this.btnPathSegments_Click);
            this.btnCopyPath.Location = new Point(303, 3);
            this.btnCopyPath.Size = new Size(132, 25);
            this.btnCopyPath.Text = "Копировать путь";
            this.btnCopyPath.Click += new System.EventHandler(this.btnCopyPath_Click);
            this.btnFavorite.Location = new Point(441, 3);
            this.btnFavorite.Size = new Size(132, 25);
            this.btnFavorite.Text = "★ В избранное";
            this.btnFavorite.Click += new System.EventHandler(this.btnFavorite_Click);
            this.chkHidden.Location = new Point(416, 65);
            this.chkHidden.Size = new Size(170, 26);
            this.chkHidden.Text = "Показать скрытые";
            this.chkHidden.CheckedChanged += new System.EventHandler(this.chkHidden_CheckedChanged);
            this.btnCurrentFolder.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            this.btnCurrentFolder.Location = new Point(12, 400);
            this.btnCurrentFolder.Size = new Size(180, 24);
            this.btnCurrentFolder.Text = "Текущая папка";
            this.btnCurrentFolder.Click += new System.EventHandler(this.btnCurrentFolder_Click);
            // lblStatus
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.lblStatus.Location = new Point(202, 403);
            this.lblStatus.Size = new Size(578, 16);
            this.lblStatus.TabIndex = 11;
            this.lblName.Name = "lblName";
            this.lblName.Text = "Название";
            this.lblName.Location = new Point(12, 398);
            this.lblName.Size = new Size(180, 25);
            this.lblName.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            this.lblName.Visible = false;
            this.txtName.Name = "txtName";
            this.txtName.Location = new Point(202, 398);
            this.txtName.Size = new Size(578, 23);
            this.txtName.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.txtName.Visible = false;
            this.txtName.TextChanged += this.txtName_TextChanged;
            // lblSelected
            this.lblSelected.Name = "lblSelected";
            this.lblSelected.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            this.lblSelected.Location = new Point(12, 425);
            this.lblSelected.Size = new Size(150, 15);
            this.lblSelected.TabIndex = 12;
            this.lblSelected.Text = "Выбранная папка";
            // txtSelected
            this.txtSelected.Name = "txtSelected";
            this.txtSelected.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.txtSelected.AutoSize = false;
            this.txtSelected.Location = new Point(12, 444);
            this.txtSelected.Size = new Size(552, 28);
            this.txtSelected.TabIndex = 13;
            this.txtSelected.ReadOnly = true;
            // btnSelect
            this.btnSelect.Name = "btnSelect";
            this.btnSelect.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            this.btnSelect.Location = new Point(576, 444);
            this.btnSelect.Size = new Size(98, 28);
            this.btnSelect.TabIndex = 14;
            this.btnSelect.Text = "Выбрать";
            this.btnSelect.UseVisualStyleBackColor = true;
            this.btnSelect.Enabled = false;
            this.btnSelect.Click += new System.EventHandler(this.btnSelect_Click);
            // btnCancel
            this.btnCancel.Name = "btnCancel";
            this.btnCancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            this.btnCancel.Location = new Point(682, 444);
            this.btnCancel.Size = new Size(98, 28);
            this.btnCancel.TabIndex = 15;
            this.btnCancel.Text = "Отмена";
            this.btnCancel.UseVisualStyleBackColor = true;
            this.btnCancel.DialogResult = DialogResult.Cancel;
            // fmFolderChoice
            this.AutoScaleDimensions = new SizeF(6F, 13F);
            this.AutoScaleMode = AutoScaleMode.Font;
            this.ClientSize = new Size(792, 484);
            this.Controls.Add(this.lblAddress);
            this.Controls.Add(this.btnBack);
            this.Controls.Add(this.btnForward);
            this.Controls.Add(this.btnUp);
            this.Controls.Add(this.txtAddress);
            this.Controls.Add(this.btnGo);
            this.Controls.Add(this.lblPlaces);
            this.Controls.Add(this.btnRefresh);
            this.Controls.Add(this.btnNewFolder);
            this.Controls.Add(this.lstPlaces);
            this.Controls.Add(this.folderHost);
            this.Controls.Add(this.btnPathSegments);
            this.Controls.Add(this.btnCopyPath);
            this.Controls.Add(this.btnFavorite);
            this.Controls.Add(this.chkHidden);
            this.Controls.Add(this.btnCurrentFolder);
            this.Controls.Add(this.lblStatus);
            this.Controls.Add(this.lblName);
            this.Controls.Add(this.txtName);
            this.Controls.Add(this.lblSelected);
            this.Controls.Add(this.txtSelected);
            this.Controls.Add(this.btnSelect);
            this.Controls.Add(this.btnCancel);
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MinimumSize = new Size(620, 365);
            this.MaximizeBox = true;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.Name = "fmFolderChoice";
            this.Text = "Выберите папку проекта";
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #region Компоненты Designer
        /// <summary>Подпись адресной строки.</summary>
        private Label lblAddress;
        /// <summary>Шаг назад по истории открытых папок.</summary>
        private Button btnBack;
        /// <summary>Шаг вперёд по истории.</summary>
        private Button btnForward;
        /// <summary>Переход к родительской папке.</summary>
        private Button btnUp;
        /// <summary>Редактируемый адрес открываемой папки.</summary>
        private TextBox txtAddress;
        /// <summary>Переход по введённому адресу.</summary>
        private Button btnGo;
        /// <summary>Подпись панели быстрого доступа.</summary>
        private Label lblPlaces;
        /// <summary>Повторное чтение открытого каталога.</summary>
        private Button btnRefresh;
        /// <summary>Создание подкаталога по подтверждению пользователя.</summary>
        private Button btnNewFolder;
        /// <summary>Список быстрых расположений и дисков.</summary>
        private ListBox lstPlaces;
        /// <summary>Список подкаталогов открытой папки.</summary>
        private Panel folderHost;
        /// <summary>Команды перехода по сегментам адреса и работы с выбранным путём.</summary>
        private Button btnPathSegments, btnCopyPath, btnFavorite, btnCurrentFolder;
        /// <summary>Отметка видимости скрытых объектов.</summary>
        private CheckBox chkHidden;
        /// <summary>Сообщение о состоянии файловой операции.</summary>
        private Label lblStatus;
        /// <summary>Подпись подтверждаемого пути.</summary>
        private Label lblSelected;
        /// <summary>Полный путь выбранной папки.</summary>
        private TextBox txtSelected;
        /// <summary>Подтверждение выбранного каталога.</summary>
        private Button btnSelect;
        /// <summary>Отмена без изменения выбранного проекта.</summary>
        private Button btnCancel;
        /// <summary>Подпись имени новой записи в режиме сохранения.</summary>
        private Label lblName;
        /// <summary>Имя новой записи при выборе её папки.</summary>
        private TextBox txtName;
        #endregion
    }
}
