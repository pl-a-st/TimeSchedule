using System;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Проверяет штатную модальность, управление окнами и общий диалог сообщений.</summary>
    public partial class fmTestDialog : StyledWindowForm
    {
        /// <summary>Испытывает общий механизм компоновки до его распространения на рабочие окна.</summary>
        internal override bool UseUnifiedInputLayout { get { return true; } }

        /// <summary>Создаёт диалог со стандартными свойствами AcceptButton и CancelButton.</summary>
        public fmTestDialog() { InitializeComponent(); }

        /// <summary>Переключает тему в памяти испытательного процесса.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void ThemeClick(object sender, EventArgs e)
        {
            ThemeManager.SetTheme(ThemeManager.Current == ThemeKind.Light ? ThemeKind.Dark : ThemeKind.Light);
        }

        /// <summary>Проверяет вложенный модальный диалог и его результат.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void MessageClick(object sender, EventArgs e)
        {
            lblResult.Text = "Результат: " + ThemedMessageBox.Show(this, "Проверка результата и клавиш Enter/Esc.",
                "Испытательное сообщение", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        }

        /// <summary>Открывает немодальное окно с владельцем; WinForms освобождает его при закрытии.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void ModelessClick(object sender, EventArgs e)
        {
            var form = new fmTestDialog();
            form.btnModeless.Enabled = false;
            form.Show(this);
        }

        /// <summary>Закрывает окно с результатом OK также в немодальном режиме.</summary>
        private void OkClick(object sender, EventArgs e) { if (!Modal) Close(); }
        /// <summary>Закрывает окно с результатом Cancel также в немодальном режиме.</summary>
        private void CancelClick(object sender, EventArgs e) { if (!Modal) Close(); }
    }
}
