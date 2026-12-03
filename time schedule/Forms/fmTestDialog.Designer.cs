namespace time_schedule
{
    partial class fmTestDialog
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
            this.components = new System.ComponentModel.Container();
            this.lblPrompt = new System.Windows.Forms.Label();
            this.txtDialog = new System.Windows.Forms.TextBox();
            this.btnTheme = new System.Windows.Forms.Button();
            this.btnMessage = new System.Windows.Forms.Button();
            this.btnModeless = new System.Windows.Forms.Button();
            this.lblResult = new System.Windows.Forms.Label();
            this.btnOk = new System.Windows.Forms.Button();
            this.btnCancel = new System.Windows.Forms.Button();
            this.SuspendLayout();
            this.lblPrompt.Location = new System.Drawing.Point(12, 8);
            this.lblPrompt.Size = new System.Drawing.Size(480, 19);
            this.lblPrompt.Name = "lblPrompt";
            this.lblPrompt.TabIndex = 0;
            this.lblPrompt.Text = "Проверка заголовка, модальности и Enter/Esc";
            this.txtDialog.Location = new System.Drawing.Point(12, 36);
            this.txtDialog.Size = new System.Drawing.Size(496, 24);
            this.txtDialog.Name = "txtDialog";
            this.txtDialog.TabIndex = 1;
            this.txtDialog.Text = "Проверка фокуса";
            this.txtDialog.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.btnTheme.Location = new System.Drawing.Point(12, 74);
            this.btnTheme.Size = new System.Drawing.Size(150, 28);
            this.btnTheme.Name = "btnTheme";
            this.btnTheme.TabIndex = 2;
            this.btnTheme.Text = "Сменить тему";
            this.btnMessage.Location = new System.Drawing.Point(172, 74);
            this.btnMessage.Size = new System.Drawing.Size(165, 28);
            this.btnMessage.Name = "btnMessage";
            this.btnMessage.TabIndex = 3;
            this.btnMessage.Text = "ThemedMessageBox";
            this.btnModeless.Location = new System.Drawing.Point(347, 74);
            this.btnModeless.Size = new System.Drawing.Size(161, 28);
            this.btnModeless.Name = "btnModeless";
            this.btnModeless.TabIndex = 4;
            this.btnModeless.Text = "Немодальное окно";
            this.lblResult.Location = new System.Drawing.Point(12, 115);
            this.lblResult.Size = new System.Drawing.Size(496, 50);
            this.lblResult.Name = "lblResult";
            this.lblResult.TabIndex = 5;
            this.lblResult.Text = "Результат сообщения появится здесь";
            this.btnOk.Location = new System.Drawing.Point(282, 216);
            this.btnOk.Size = new System.Drawing.Size(108, 28);
            this.btnOk.Name = "btnOk";
            this.btnOk.TabIndex = 6;
            this.btnOk.Text = "ОК";
            this.btnOk.DialogResult = System.Windows.Forms.DialogResult.OK;
            this.btnOk.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            this.btnCancel.Location = new System.Drawing.Point(400, 216);
            this.btnCancel.Size = new System.Drawing.Size(108, 28);
            this.btnCancel.Name = "btnCancel";
            this.btnCancel.TabIndex = 7;
            this.btnCancel.Text = "Отмена";
            this.btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnCancel.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(520, 270);
            this.Name = "fmTestDialog";
            this.Text = "TS-04 — диалоги";
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Controls.Add(this.lblPrompt);
            this.Controls.Add(this.txtDialog);
            this.Controls.Add(this.btnTheme);
            this.Controls.Add(this.btnMessage);
            this.Controls.Add(this.btnModeless);
            this.Controls.Add(this.lblResult);
            this.Controls.Add(this.btnOk);
            this.Controls.Add(this.btnCancel);
            this.AcceptButton = this.btnOk;
            this.CancelButton = this.btnCancel;
            this.btnTheme.Click += new System.EventHandler(this.ThemeClick);
            this.btnMessage.Click += new System.EventHandler(this.MessageClick);
            this.btnModeless.Click += new System.EventHandler(this.ModelessClick);
            this.btnOk.Click += new System.EventHandler(this.OkClick);
            this.btnCancel.Click += new System.EventHandler(this.CancelClick);
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        /// <summary>Подпись раздела «Проверка заголовка, модальности и Enter/Esc».</summary>
        private System.Windows.Forms.Label lblPrompt;
        /// <summary>Поле для проверки клавиатурного фокуса в диалоге.</summary>
        private System.Windows.Forms.TextBox txtDialog;
        /// <summary>Переключает текущую тему без записи предпочтений.</summary>
        private System.Windows.Forms.Button btnTheme;
        /// <summary>Открывает существующий тематический диалог сообщения.</summary>
        private System.Windows.Forms.Button btnMessage;
        /// <summary>Открывает дочернее немодальное окно.</summary>
        private System.Windows.Forms.Button btnModeless;
        /// <summary>Область результата вложенного сообщения.</summary>
        private System.Windows.Forms.Label lblResult;
        /// <summary>Возвращает положительный результат модального диалога.</summary>
        private System.Windows.Forms.Button btnOk;
        /// <summary>Возвращает отмену модального диалога.</summary>
        private System.Windows.Forms.Button btnCancel;
    }
}
