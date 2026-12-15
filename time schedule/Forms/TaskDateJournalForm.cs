using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общий диалог причины и открытие журнала из всех потребителей.</summary>
    internal static class DateJournalDialogs
    {
        /// <summary>Согласует одну причину для всех фактических изменений операции вне файловых блокировок.</summary>
        internal static bool Confirm(IWin32Window owner, DateJournalBatch batch, DateJournalIntent intent)
        {
            if (Maintenance.ShutdownRequested) return false;
            using (var dialog = new DateJournalReasonForm(batch))
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK || Maintenance.ShutdownRequested) return false;
                intent.Reason = dialog.Reason;
                batch.SetIntent(intent);
                return true;
            }
        }

        /// <summary>Согласует точный состав изменений уже проверенного табличного плана.</summary>
        internal static bool ApprovePlan(IWin32Window owner, TaskTablePlan plan, DateJournalSource source, out DateJournalIntent intent)
        {
            var existing = plan.Changes.Where(c => c.Existing != null).ToArray();
            intent = new DateJournalIntent { Source = source,
                Roots = plan.Changes.Where(IsRoot).Select(c => c.Number).ToArray() };
            var batch = TaskDateJournal.Compare(TaskDateJournal.Capture(existing.Select(c => c.Existing)),
                existing.Select(c => c.Desired), intent);
            intent.ApprovedTasks = new HashSet<Guid>(batch == null ? Array.Empty<Guid>() : batch.Changes.Select(c => c.After.Id));
            return batch == null || !batch.HasDateChanges || Confirm(owner, batch, intent);
        }

        /// <summary>Отличает явное редактирование от вычисленной строки каскада.</summary>
        private static bool IsRoot(TaskTableChange change)
        {
            if (change.Existing == null) return true;
            if (change.Row.SourceRow != 0) return change.Changed;
            var old = TaskTableRow.Values(change.Existing);
            return new[] { TaskField.Start, TaskField.Finish, TaskField.Days, TaskField.Previous, TaskField.Dependency }
                .Any(f => !change.Row.CalculatedEdits.Contains(f) && change.Row.Input[(int)f] != old[(int)f]);
        }

        /// <summary>Открывает журнал выбранного проекта с проверкой доступности директории.</summary>
        internal static void OpenProject(IWin32Window owner)
        {
            try { Open(owner, Dals.TakeMainPathFile(Constants.TASKS_BIN), null); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is System.Security.SecurityException)
            {
                System.Diagnostics.Trace.WriteLine("Директория журнала: " + ex);
                ThemedMessageBox.Show(owner, "Не удалось открыть журнал проекта: " + ex.Message);
            }
        }

        /// <summary>Открывает неизменяемый опубликованный журнал; ошибка чтения не изменяет данные.</summary>
        internal static void Open(IWin32Window owner, string file, Guid? taskId)
        {
            try
            {
                if (string.IsNullOrEmpty(file)) return;
                using (var dialog = new TaskDateJournalForm(file, taskId)) dialog.ShowDialog(owner);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is System.Runtime.Serialization.SerializationException || ex is InvalidDataException ||
                ex is InvalidOperationException || ex is ArgumentException || ex is System.Security.SecurityException)
            {
                System.Diagnostics.Trace.WriteLine("Чтение журнала дат: " + ex);
                ThemedMessageBox.Show(owner, "Не удалось открыть журнал изменений: " + ex.Message);
            }
        }
    }

    /// <summary>Штатное модальное окно выбора произвольной или типовой причины.</summary>
    internal sealed class DateJournalReasonForm : UnifiedWindowForm
    {
        /// <summary>Поле допускает произвольный текст и пустое значение.</summary>
        private readonly ComboBox reason = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 1000 };
        /// <summary>Причина, подтверждённая пользователем.</summary>
        internal string Reason => reason.Text.Trim();

        /// <summary>Показывает фактическое количество затронутых задач и предлагает одну причину.</summary>
        internal DateJournalReasonForm(DateJournalBatch batch)
        {
            bool duplicate = batch.Source == DateJournalSource.Duplicate;
            Text = duplicate ? "Причина дублирования с историей" : "Причина изменения сроков";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(495, 165);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            var description = new Label { Location = new Point(12, 12), Size = new Size(470, 43),
                Text = duplicate ? "Создаётся новая задача с предысторией. Исходная задача не изменяется.\r\nУкажите причину прерывания / возобновления работ." :
                    "Затронуто задач: " + batch.Changes.Length + ". Изменение дат или длительности: " +
                    batch.Changes.Count(c => c.Before.DatesDiffer(c.After)) + ".\r\nУкажите общую причину или оставьте поле пустым." };
            reason.SetBounds(12, 62, 470, 25);
            if (duplicate) reason.Items.AddRange(new object[] { "Прерывание работ", "Возобновление работ", "Перенос оставшейся части работ" });
            else reason.Items.AddRange(new object[] { "Изменение сроков заказчиком", "Изменение приоритета",
                "Изменение трудоёмкости", "Задержка предшествующей задачи", "Уточнение плана", "Исправление ошибки" });
            var ok = new Button { Text = "Сохранить", Bounds = new Rectangle(240, 115, 116, 30), DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Отмена", Bounds = new Rectangle(366, 115, 116, 30), DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { description, reason, ok, cancel });
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            AcceptButton = ok; CancelButton = cancel;
        }
    }

    /// <summary>Строка неизменяемой истории для общей таблицы.</summary>
    internal sealed class DateJournalViewRow
    {
        /// <summary>Реквизиты общего пакета.</summary>
        internal DateJournalBatch Batch;
        /// <summary>Изменённые значения конкретной задачи.</summary>
        internal DateJournalChange Change;
        /// <summary>Признак удаления экземпляра из текущей базы.</summary>
        internal bool Deleted;
        /// <summary>Предыстория другого экземпляра, показанная через событие дублирования.</summary>
        internal bool Inherited;
        /// <summary>Единое название фактически изменённых полей для всех потребителей.</summary>
        internal string Changes => Change.Changes;
    }

    /// <summary>Общая таблица с обычными фильтрами, сортировкой и сравнением прежних значений, без редакторов.</summary>
    internal sealed class DateJournalTable : SharedTaskTable<DateJournalViewRow>
    {
        /// <summary>Создаёт независимую пользовательскую раскладку журнала.</summary>
        internal DateJournalTable() : base(Columns(), r => false, (r, v) => { }, "TaskTable.dateJournal.layout.txt", false) { }

        /// <summary>Описывает данные истории; текущие и прежние значения рисует существующий механизм таблицы.</summary>
        private static TableColumn<DateJournalViewRow>[] Columns() => new[]
        {
            Column("Date", "Когда (местное)", 150, r => new DateTime(r.Batch.UtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), TaskFilterKind.Timestamp),
            Column("Number", "№ задачи", 80, r => r.Change.After.Number.ToString(), TaskFilterKind.Number),
            Column("Name", "Наименование", 235, r => r.Change.After.Name),
            Column("Origin", "Исходная задача №", 130, r => r.Change.IsDuplication ? r.Change.Before.Number.ToString() : "", TaskFilterKind.Number),
            Column("Account", "Учётная запись", 160, r => r.Batch.Account),
            Column("Reason", "Причина", 220, r => r.Batch.Reason),
            Column("Changes", "Изменено", 145, r => r.Changes),
            Column("Start", "Начало", 108, r => DateJournalEntry.Date(r.Change.After.Start), TaskFilterKind.Date, r => DateJournalEntry.Date(r.Change.Before.Start)),
            Column("Finish", "Окончание", 108, r => DateJournalEntry.Date(r.Change.After.Finish), TaskFilterKind.Date, r => DateJournalEntry.Date(r.Change.Before.Finish)),
            Column("Days", "Раб. дни", 78, r => r.Change.After.Days.ToString(), TaskFilterKind.Number, r => r.Change.Before.Days.ToString()),
            Column("Links", "Предшественники", 140, r => DateJournalEntry.Links(r.Change.After), TaskFilterKind.Text, r => DateJournalEntry.Links(r.Change.Before)),
            Column("Mode", "Режим связи", 100, r => DateJournalEntry.Mode(r.Change.After), TaskFilterKind.Text, r => DateJournalEntry.Mode(r.Change.Before)),
            Column("Source", "Операция", 160, r => DateJournalIntent.Label(r.Batch.Source) + (r.Change.Cascade ? " (каскад)" : "")),
            Column("Roots", "Задачи-триггеры", 150, r => string.Join("; ", r.Batch.Roots ?? Array.Empty<long>())),
            Column("State", "Состояние", 105, r => r.Inherited ? "Предыстория" : r.Deleted ? "Удалена" : "В базе"),
            Column("Operation", "ID операции", 180, r => r.Batch.OperationId.ToString()),
            Column("Identity", "ID задачи", 180, r => r.Change.After.Id.ToString())
        };

        /// <summary>Описывает фильтруемое поле, опционально со сравнением старого значения.</summary>
        private static TableColumn<DateJournalViewRow> Column(string key, string title, int width, Func<DateJournalViewRow, string> value,
            TaskFilterKind kind = TaskFilterKind.Text, Func<DateJournalViewRow, string> before = null) =>
            new TableColumn<DateJournalViewRow> { Key = key, Title = title, Width = width, Kind = kind, Editable = false,
                CompactWidth = true, Value = value, Before = before ?? (r => "") };

        /// <summary>Редактирование истории не поддерживается.</summary>
        protected override void EditRows(DateJournalViewRow[] rows, int field) { }
        /// <summary>Групповая запись истории не поддерживается.</summary>
        protected override void CopyValue(DateJournalViewRow source, DateJournalViewRow[] targets, int field) { }
    }

    /// <summary>Просмотр истории задачи или всего проекта, включая удалённые экземпляры.</summary>
    internal sealed class TaskDateJournalForm : UnifiedWindowForm
    {
        /// <summary>Показывает журнал по устойчивой идентичности, в порядке от новых событий к старым.</summary>
        internal TaskDateJournalForm(string file, Guid? taskId)
        {
            Text = taskId.HasValue ? "Журнал изменений задачи" : "Журнал изменений задач";
            StartPosition = FormStartPosition.CenterParent;
            var area = Screen.FromPoint(Control.MousePosition).WorkingArea;
            ClientSize = new Size(Math.Min(1390, area.Width - 40), Math.Min(650, area.Height - 70));
            MinimumSize = new Size(670, 350);
            var index = TaskStore.ReadJournalIndex(file, out HashSet<Guid> active);
            var entries = taskId.HasValue ? index.ForTask(taskId.Value) : index.All;
            var rows = entries.Select(r => new DateJournalViewRow { Batch = r.Batch, Change = r.Change,
                Deleted = !active.Contains(r.Change.After.Id), Inherited = taskId.HasValue && r.Change.After.Id != taskId.Value }).ToArray();
            var table = new DateJournalTable { Dock = DockStyle.Fill };
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 40 };
            var close = new Button { Text = "Закрыть", Dock = DockStyle.Right, Width = 125, DialogResult = DialogResult.Cancel };
            var hint = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                Text = rows.Length == 0 ? "Записей пока нет." : "Прежние значения зачёркнуты. Журнал доступен только для чтения." };
            footer.Controls.AddRange(new Control[] { hint, close });
            Controls.Add(table); Controls.Add(footer);
            table.SetItems(rows);
            CancelButton = close;
            FormClosing += (s, e) => table.PrepareToClose();
        }
    }
}
