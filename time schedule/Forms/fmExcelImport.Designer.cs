using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    partial class fmExcelImport
    {
        /// <summary>Команды работы с пакетом и переключения листа.</summary>
        private Button btnFile, btnProject, btnColor, btnRefresh, btnConfirm, btnCancel;
        /// <summary>Удаляет отмеченные видимые строки только из черновика импорта.</summary>
        private Button btnRemove;
        /// <summary>Выбор рабочего листа.</summary>
        private ComboBox cbSheet, cbMapping;
        /// <summary>Открывает общую настройку сопоставления.</summary>
        private Button btnMapping;
        /// <summary>Общий редактор таблицы.</summary>
        private TaskTableControl table;
        /// <summary>Книга, новые исполнители и итог проверки.</summary>
        private Label lblFile, lblStatus;
        /// <summary>Список новых исполнителей.</summary>
        private TextBox lblPersons;

        /// <summary>Статическая адаптивная компоновка формы.</summary>
        private void InitializeComponent()
        {
            SuspendLayout();
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 6, 10, 6) };
            var commands = new Panel { Dock = DockStyle.Top, Height = 78 };
            btnFile = new Button { Text = "Выбрать файл…", Location = new Point(0, 3), Size = new Size(150, 30) };
            cbSheet = new ComboBox { Location = new Point(160, 6), Size = new Size(165, 24),
                DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
            btnProject = new Button { Text = "Проекты выбранных", Location = new Point(335, 3), Size = new Size(155, 30), Enabled = false };
            btnColor = new Button { Text = "Цвет выбранных", Location = new Point(499, 3), Size = new Size(145, 30), Enabled = false };
            btnRefresh = new Button { Text = "Обновить проверку", Location = new Point(653, 3), Size = new Size(160, 30), Enabled = false };
            cbMapping = new ComboBox { Location = new Point(335, 6), Size = new Size(245, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            btnMapping = new Button { Text = "Настроить Excel…", Location = new Point(590, 3), Size = new Size(185, 30) };
            btnProject.Location = new Point(0, 42); btnColor.Location = new Point(164, 42); btnRefresh.Location = new Point(318, 42);
            btnRemove = new Button { Text = "Удалить из предпросмотра", Location = new Point(487, 42), Size = new Size(200, 30), Enabled = false };
            commands.Controls.AddRange(new Control[] { btnFile, cbSheet, cbMapping, btnMapping, btnProject, btnColor, btnRefresh, btnRemove });
            lblFile = new Label { Dock = DockStyle.Top, Height = 25, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            table = new TaskTableControl { Dock = DockStyle.Fill };
            var result = new Panel { Dock = DockStyle.Bottom, Height = 76 };
            lblPersons = new TextBox { Dock = DockStyle.Top, Height = 32, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Vertical };
            lblStatus = new Label { Dock = DockStyle.Fill, Text = "Выберите книгу Excel.", TextAlign = ContentAlignment.MiddleLeft };
            result.Controls.Add(lblStatus); result.Controls.Add(lblPersons);
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 39 };
            btnConfirm = new Button { Text = "Применить импорт", Dock = DockStyle.Right, Width = 160, Enabled = false };
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(btnConfirm, ButtonColorRole.Accent);
            btnCancel = new Button { Text = "Закрыть", Dock = DockStyle.Right, Width = 150, DialogResult = DialogResult.Cancel };
            bottom.Padding = new Padding(0, 3, 0, 3);
            bottom.Controls.Add(btnConfirm); bottom.Controls.Add(btnCancel);
            body.Controls.Add(table); body.Controls.Add(lblFile); body.Controls.Add(commands);
            body.Controls.Add(result); body.Controls.Add(bottom);
            btnFile.Click += ChooseFile; cbSheet.SelectedIndexChanged += SheetChanged;
            cbMapping.SelectedIndexChanged += MappingChanged; btnMapping.Click += ConfigureMapping;
            btnProject.Click += ChooseProjects; btnColor.Click += ChooseColor; btnRefresh.Click += RefreshPreview;
            btnRemove.Click += RemovePreview; btnConfirm.Click += Confirm;
            CancelButton = btnCancel; ClientSize = new Size(1150, 666); MinimumSize = new Size(880, 480);
            StartPosition = FormStartPosition.CenterParent; Text = "Импорт задач из Excel";
            Controls.Add(body);
            ResumeLayout(false);
        }
    }
}
