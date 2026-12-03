using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Проверяет стандартные контейнеры и динамический жизненный цикл поля на общей теме.</summary>
    public partial class fmTestLayout : StyledWindowForm
    {
        /// <summary>Испытывает общий механизм компоновки до его распространения на рабочие окна.</summary>
        internal override bool UseUnifiedInputLayout { get { return true; } }

        /// <summary>Образец поля, создаваемого после показа окна.</summary>
        private TextBox dynamicInput;

        /// <summary>Создаёт редактируемую испытательную компоновку.</summary>
        public fmTestLayout()
        {
            InitializeComponent();
        }

        /// <summary>Выбирает начальные значения списков независимо от сериализации Designer.</summary>
        /// <param name="e">Данные события жизненного цикла формы.</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            menuCombo.ComboBox.SelectedIndex = 0;
            cmbFlow.SelectedIndex = 0;
            cmbTable.SelectedIndex = 0;
            txtFill.WordWrap = false;
            txtFill.Text += "\r\n" + string.Join("\r\n", Enumerable.Range(1, 35).Select(i => "Строка " + i)) +
                "\r\n" + string.Join(" ", Enumerable.Repeat("Горизонтальная прокрутка", 12));
        }

        /// <summary>Проверяет штатное уведомление хоста списка в меню.</summary>
        private void MenuSelection(object sender, EventArgs e) { lblStatus.Text = "Выбор в меню: " + menuCombo.Text; }

        /// <summary>Переключает тему в памяти испытательного процесса.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void ThemeClick(object sender, EventArgs e)
        {
            ThemeManager.SetTheme(ThemeManager.Current == ThemeKind.Light ? ThemeKind.Dark : ThemeKind.Light);
            ReportDynamicState();
        }

        /// <summary>Позволяет сменить тему, не передавая фокус от проверяемого поля кнопке.</summary>
        /// <param name="msg">Сообщение клавиатуры.</param>
        /// <param name="keyData">Комбинация клавиш.</param>
        /// <returns>Признак обработки сочетания Ctrl+T.</returns>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != (Keys.Control | Keys.T)) return base.ProcessCmdKey(ref msg, keyData);
            string before = DescribeComboState(cmbTable);
            ThemeClick(this, EventArgs.Empty);
            string after = DescribeComboState(cmbTable);
            lblStatus.Text = before == after ? "Состояние ComboBox сохранено" : "Состояние ComboBox изменилось; см. Output";
            System.Diagnostics.Debug.WriteLine("TS-04 combo theme: " + before + " -> " + after);
            return true;
        }

        /// <summary>Фиксирует выбор, текст, выделение и фокус редактируемого списка без их изменения.</summary>
        /// <param name="combo">Проверяемый список.</param>
        private static string DescribeComboState(ComboBox combo)
        {
            return "index=" + combo.SelectedIndex + ", text=" + combo.Text +
                ", selection=" + combo.SelectionStart + ":" + combo.SelectionLength +
                ", focus=" + combo.ContainsFocus;
        }

        /// <summary>Добавляет штатный TextBox после подключения наблюдения за контейнером.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void AddClick(object sender, EventArgs e)
        {
            if (dynamicInput == null)
            {
                dynamicInput = new TextBox { Name = "dynamicInput", Text = "Динамическое поле", Location = new Point(8, 8), Width = 220 };
                dynamicPanel.Controls.Add(dynamicInput);
            }
            ReportDynamicState();
        }

        /// <summary>Освобождает поле штатным способом, не удаляя декораторы вручную.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void RemoveClick(object sender, EventArgs e)
        {
            if (dynamicInput != null)
            {
                dynamicInput.Dispose();
                dynamicInput = null;
            }
            ReportDynamicState();
        }

        /// <summary>Показывает остаток дочерних элементов после добавления или удаления поля.</summary>
        private void ReportDynamicState()
        {
            lblStatus.Text = "Динамическое поле: " + (dynamicInput == null ? "нет" : "есть") +
                "; дочерних элементов контейнера: " + dynamicPanel.Controls.Count;
        }

        /// <summary>Подтверждает событие кнопки или меню.</summary>
        /// <param name="sender">Источник события испытательного контрола.</param>
        /// <param name="e">Данные стандартного события WinForms.</param>
        private void MenuClick(object sender, EventArgs e)
        {
            lblStatus.Text = "Событие Click: " + sender.GetType().Name;
        }

        /// <summary>Закрывает окно испытаний компоновки.</summary>
        private void CloseClick(object sender, EventArgs e) { Close(); }
    }
}
