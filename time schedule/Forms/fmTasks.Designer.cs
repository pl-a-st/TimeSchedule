using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class fmTasks
    {
        /// <summary>Общая таблица задач.</summary>
        private TaskTableControl table;
        /// <summary>Прежние быстрые фильтры списка и диапазона.</summary>
        private CheckBox cBxFilterByDate, cBxOverdue, cBxNotStarted;
        /// <summary>Границы быстрого фильтра.</summary>
        private DateTimePicker dTPFilterDateStart, dTPFilterDateFinish;
        /// <summary>Фильтр названия или номера и статуса.</summary>
        private TextBox tBxTargetTask;
        private ComboBox statusFilter;
        /// <summary>Команды базы, сохранения и экспорта.</summary>
        private Button btnNewTask, btnChangeTask, btnDeleteTask, btnGroup, btnAddProjects, btnColor, btnProject,
            btnApply, btnCancelChanges, btnExport, btnLocate, btnRefresh;
        /// <summary>Результат проверки редактирования.</summary>
        private Label lblStatus;

        /// <summary>Статическая форма общего списка с адаптивной таблицей и командами.</summary>
        private void InitializeComponent()
        {
            SuspendLayout();
            var filters = new Panel { Dock = DockStyle.Top, Height = 68 };
            tBxTargetTask = new TextBox { Location = new Point(106, 4), Size = new Size(265, 25), AutoSize = false };
            cBxFilterByDate = new CheckBox { Text = "По датам", Location = new Point(8, 34), Size = new Size(95, 25) };
            dTPFilterDateStart = new StyledDateTimePicker { Location = new Point(130, 35), Width = 135,
                Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", Enabled = false };
            dTPFilterDateFinish = new StyledDateTimePicker { Location = new Point(300, 35), Width = 135,
                Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", Enabled = false };
            using (var appearance = new ThemeControlAppearance())
            {
                appearance.SetDatePickerVisualHeight(dTPFilterDateStart, 25);
                appearance.SetDatePickerVisualHeight(dTPFilterDateFinish, 25);
            }
            statusFilter = new ComboBox { Location = new Point(440, 4), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            statusFilter.Items.AddRange(new object[] { "Все статусы", "Новое", "В работе", "Закрыто", "На согласовании" });
            statusFilter.SelectedIndex = 0;
            cBxOverdue = new CheckBox { Text = "Просроченные", Location = new Point(452, 34), Size = new Size(140, 25) };
            cBxNotStarted = new CheckBox { Text = "Не начатые на сегодня", Location = new Point(600, 34), Size = new Size(202, 25) };
            filters.Controls.AddRange(new Control[] {
                new Label { Text = "Найти задачу", Location = new Point(8, 8), AutoSize = true },
                tBxTargetTask, new Label { Text = "Статус", Location = new Point(391, 8), AutoSize = true }, statusFilter,
                cBxFilterByDate, new Label { Text = "От", Location = new Point(106, 39), AutoSize = true },
                dTPFilterDateStart, new Label { Text = "До", Location = new Point(275, 39), AutoSize = true },
                dTPFilterDateFinish, cBxOverdue, cBxNotStarted });
            var commands = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 72, ColumnCount = 6, RowCount = 2,
                Padding = new Padding(0, 2, 0, 0) };
            for (int i = 0; i < 6; i++) commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6));
            for (int i = 0; i < 2; i++) commands.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            btnNewTask = CreateButton("Создать задачу", NewTask);
            btnChangeTask = CreateButton("Изменить задачу", ChangeTask);
            btnDeleteTask = CreateButton("Удалить из базы", DeleteTasks);
            btnGroup = CreateButton("Изменить группу", GroupChange);
            btnAddProjects = CreateButton("Добавить проекты", AddProjects);
            btnProject = CreateButton("Выбрать проекты", ChooseProjects);
            btnColor = CreateButton("Цвет задач", ChooseColor);
            btnLocate = CreateButton("В календаре", Locate);
            btnExport = CreateButton("Выбор → Excel", Export);
            btnApply = CreateButton("Применить", ApplyChanges);
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(btnApply, ButtonColorRole.Accent);
            btnCancelChanges = CreateButton("Отменить правки", CancelChanges);
            btnRefresh = CreateButton("Обновить список", RefreshList);
            var actions = new[] { btnNewTask, btnChangeTask, btnDeleteTask, btnGroup, btnAddProjects, btnProject,
                btnColor, btnLocate, btnExport, btnApply, btnCancelChanges, btnRefresh };
            for (int i = 0; i < actions.Length; i++) commands.Controls.Add(actions[i], i % 6, i / 6);
            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft };
            table = new TaskTableControl { Dock = DockStyle.Fill };
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 5, 8, 6) };
            body.Controls.Add(table); body.Controls.Add(filters); body.Controls.Add(lblStatus); body.Controls.Add(commands);
            Controls.Add(body);
            tBxTargetTask.TextChanged += FilterChanged;
            cBxFilterByDate.CheckedChanged += FilterChanged; dTPFilterDateStart.ValueChanged += FilterChanged;
            dTPFilterDateFinish.ValueChanged += FilterChanged; statusFilter.SelectedIndexChanged += FilterChanged;
            cBxOverdue.CheckedChanged += FilterChanged; cBxNotStarted.CheckedChanged += FilterChanged;
            Load += fmTasks_Load;
            ClientSize = new Size(1180, 690); MinimumSize = new Size(850, 510);
            StartPosition = FormStartPosition.CenterParent; ShowIcon = false; Text = "Список задач";
            ResumeLayout(false);
        }

        /// <summary>Единая компоновка штатной кнопки действия.</summary>
        private static Button CreateButton(string text, System.EventHandler handler)
        {
            var button = new Button { Text = text, Dock = DockStyle.Fill, Margin = new Padding(3), AutoSize = false };
            button.Click += handler; return button;
        }
    }
}
