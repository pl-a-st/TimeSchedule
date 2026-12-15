using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class fmExcelMapping
    {
        /// <summary>Выбор шаблона, листа и назначения полей.</summary>
        private ComboBox profiles, sheets, sheetMode, writeMode;
        /// <summary>Контейнеры с независимой видимостью после оформления полей.</summary>
        private Panel namedSheetPanel, numberedSheetPanel, compactPanel, destinationPanel;
        /// <summary>Рабочий лист по порядковому номеру.</summary>
        private NumericUpDown sheetNumber;
        /// <summary>Постоянно видимый путь исходной книги при экспорте.</summary>
        private Label templatePath;
        /// <summary>Выбор способа записи книги.</summary>
        private TableLayoutPanel destinationModePanel;
        /// <summary>Редактируемое имя шаблона и путь результата.</summary>
        private TextBox profileName, output;
        /// <summary>Границы данных, заголовков и необязательной очистки.</summary>
        private NumericUpDown firstRow, headerRow, clearThrough;
        /// <summary>Настройка записи заголовков.</summary>
        private CheckBox headers, clearTail;
        /// <summary>Дополнительная выгрузка полного журнала на отдельный лист.</summary>
        private CheckBox exportJournal;
        /// <summary>Таблица смысловых назначений.</summary>
        private DataGridView mappings;
        /// <summary>Команды редактора и выборки.</summary>
        private Button create, copy, save, delete, standard, add, remove, sample, calculateDays, apply, cancel, browse, configure;
        /// <summary>Редактируемые параметры, скрытые при штатном выборе шаблона экспорта.</summary>
        private TableLayoutPanel settingsPanel;
        /// <summary>Компактное представление выбранного профиля экспорта.</summary>
        private TextBox compactSummary;
        /// <summary>Области параметров и диагностики.</summary>
        private Panel body;
        /// <summary>Параметры, общие для направления, и параметры экспорта.</summary>
        private FlowLayoutPanel exportOptions, mappingActions;
        /// <summary>Сообщения проверки и состояние выбора.</summary>
        private Label status;

        /// <summary>Размещает адаптивную форму с наследуемой типографикой и общими контролами.</summary>
        private void InitializeComponent()
        {
            SuspendLayout();
            body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            profiles = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            profileName = new TextBox { Dock = DockStyle.Fill };
            sheets = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
            firstRow = new NumericUpDown { Minimum = 1, Maximum = ExcelMapping.MaxRow, Value = 2, Width = 130 };
            var chooser = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
            chooser.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            chooser.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            configure = Command("Настроить…");
            chooser.Controls.Add(profiles, 0, 0); chooser.Controls.Add(configure, 1, 0);
            AddSetting(top, "Шаблон Excel", chooser);
            settingsPanel = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            settingsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
            settingsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            create = Command("Создать"); copy = Command("Копировать"); save = Command("Сохранить");
            delete = Command("Удалить"); standard = Command("Стандартный");
            actions.Controls.AddRange(new Control[] { create, copy, save, delete, standard });
            AddSetting(settingsPanel, "Управление", actions);
            AddSetting(settingsPanel, "Имя шаблона", profileName);
            sheetMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            sheetMode.Items.AddRange(new object[] { "По имени", "По номеру" });
            sheetNumber = new NumericUpDown { Minimum = 1, Maximum = ExcelMapping.MaxRow, Value = 1, Width = 130 };
            namedSheetPanel = new Panel { Dock = DockStyle.Fill, Height = 28 };
            numberedSheetPanel = new Panel { Dock = DockStyle.Fill, Height = 28 };
            namedSheetPanel.Controls.Add(sheets); numberedSheetPanel.Controls.Add(sheetNumber);
            var sheetValue = new Panel { Dock = DockStyle.Fill, Height = 28 };
            sheetValue.Controls.Add(namedSheetPanel); sheetValue.Controls.Add(numberedSheetPanel);
            var sheetChoice = new TableLayoutPanel { Dock = DockStyle.Fill, Height = 32, ColumnCount = 2 };
            sheetChoice.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
            sheetChoice.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sheetChoice.Controls.Add(sheetMode, 0, 0); sheetChoice.Controls.Add(sheetValue, 1, 0);
            AddSetting(settingsPanel, "Рабочий лист", sheetChoice);
            var firstRowPanel = new Panel { Dock = DockStyle.Fill, Height = 28 };
            firstRowPanel.Controls.Add(firstRow);
            AddSetting(settingsPanel, "Первая строка данных", firstRowPanel);

            destinationModePanel = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            destinationModePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
            destinationModePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            writeMode = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            writeMode.Items.AddRange(new object[] { "Создать новую книгу по шаблону", "Создать новую книгу без шаблона" });
            templatePath = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, Height = 24, TextAlign = ContentAlignment.MiddleLeft };
            AddSetting(destinationModePanel, "Режим экспорта", writeMode);
            AddSetting(destinationModePanel, "Книга-шаблон", templatePath);
            exportJournal = new CheckBox { Text = "Выгрузить журнал изменений отдельным листом", AutoSize = true };
            AddSetting(destinationModePanel, "", exportJournal);

            exportOptions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            headers = new CheckBox { Text = "Записать заголовки", AutoSize = true, Checked = true, Margin = new Padding(3, 8, 8, 3) };
            headerRow = new NumericUpDown { Minimum = 1, Maximum = ExcelMapping.MaxRow, Value = 1, Width = 100 };
            clearTail = new CheckBox { Text = "Очистить хвост до строки", AutoSize = true, Margin = new Padding(12, 8, 3, 3) };
            clearThrough = new NumericUpDown { Minimum = 1, Maximum = ExcelMapping.MaxRow, Width = 100, Enabled = false };
            exportOptions.Controls.AddRange(new Control[] { headers, headerRow, clearTail, clearThrough });

            mappings = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true,
                EditMode = DataGridViewEditMode.EditOnEnter };
            var field = new DataGridViewComboBoxColumn { HeaderText = "Поле TimeSchedule", FillWeight = 42, FlatStyle = FlatStyle.Flat };
            field.Items.AddRange(System.Array.ConvertAll(ExcelMapping.VisibleFields, f => ExcelMapping.Labels[(int)f]));
            mappings.Columns.Add(field);
            mappings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Столбец (A–XFD)", FillWeight = 26 });
            mappings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Заголовок / пример", FillWeight = 65 });

            mappingActions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            add = Command("Добавить назначение"); remove = Command("Удалить назначение");
            sample = Command("Проверить сопоставление"); calculateDays = Command("Раб. дни: рассчитать по датам");
            mappingActions.Controls.AddRange(new Control[] { add, remove, sample, calculateDays });
            status = new Label { Dock = DockStyle.Bottom, Height = 62, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = false };
            destinationPanel = new Panel { Dock = DockStyle.Bottom, Height = 35 };
            var outputPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            outputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
            outputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            outputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            output = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
            browse = Command("Обзор…");
            outputPanel.Controls.Add(new Label { Text = "Сохранить новую книгу", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            outputPanel.Controls.Add(output, 1, 0); outputPanel.Controls.Add(browse, 2, 0);
            destinationPanel.Controls.Add(outputPanel);
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft };
            cancel = Command("Отмена"); cancel.DialogResult = DialogResult.Cancel;
            apply = Command("Применить");
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(apply, ButtonColorRole.Accent);
            bottom.Controls.AddRange(new Control[] { apply, cancel });
            compactSummary = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true,
                ScrollBars = ScrollBars.Vertical, WordWrap = true };
            compactPanel = new Panel { Dock = DockStyle.Fill, Visible = false };
            compactPanel.Controls.Add(compactSummary);
            body.Controls.Add(mappings); body.Controls.Add(compactPanel); body.Controls.Add(mappingActions);
            body.Controls.Add(exportOptions); body.Controls.Add(settingsPanel); body.Controls.Add(destinationModePanel); body.Controls.Add(top);
            body.Controls.Add(status); body.Controls.Add(destinationPanel); body.Controls.Add(bottom);
            Controls.Add(body);
            Text = "Настройка шаблона Excel"; ClientSize = new Size(850, 580); MinimumSize = new Size(700, 530);
            StartPosition = FormStartPosition.CenterParent; CancelButton = cancel;
            ResumeLayout(false);
        }

        /// <summary>Формирует однотипную кнопку, которую оформляет общая тема.</summary>
        private static Button Command(string text) => new Button { Text = text, AutoSize = true, MinimumSize = new Size(92, 30) };

        /// <summary>Добавляет строку параметров без фиксированной позиции поля ввода.</summary>
        /// <param name="panel">Контейнер параметров.</param>
        /// <param name="title">Подпись параметра.</param>
        /// <param name="control">Поле или группа команд.</param>
        private static void AddSetting(TableLayoutPanel panel, string title, Control control)
        {
            int row = panel.RowCount++;
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = true }, 0, row);
            panel.Controls.Add(control, 1, row);
        }
    }
}
