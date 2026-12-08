using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общая таблица задач: фильтры, выбор, редактирование и отображение подготовленных изменений.</summary>
    internal sealed class TaskTableControl : UserControl
    {
        /// <summary>Штатная таблица, автоматически оформляемая общей темой.</summary>
        private readonly DataGridView grid = new DataGridView();
        /// <summary>Синхронизируемая со столбцами строка поиска.</summary>
        private readonly Panel search = new Panel();
        /// <summary>Счётчик независимо от фильтров.</summary>
        private readonly Label count = new Label();
        /// <summary>Надписи поля поиска соответствуют индексам столбцов.</summary>
        private readonly List<TextBox> searches = new List<TextBox>();
        /// <summary>Независимые контейнеры фильтров, сохраняющие внутреннюю геометрию после оформления темы.</summary>
        private readonly List<Panel> slots = new List<Panel>();
        /// <summary>Точные даты и флажки активации фильтра даты по столбцам.</summary>
        private readonly Dictionary<int, StyledDateTimePicker> dateSearches = new Dictionary<int, StyledDateTimePicker>();
        /// <summary>Флажки использования точной даты.</summary>
        private readonly Dictionary<int, CheckBox> dateEnabled = new Dictionary<int, CheckBox>();
        /// <summary>Подсказки и активность фильтров.</summary>
        private readonly ToolTip hints = new ToolTip();
        /// <summary>Защита восстановления пользовательской геометрии от повторной записи.</summary>
        private bool layoutLoaded, layoutDirty;
        /// <summary>Кнопки выбора значений для каждого столбца.</summary>
        private readonly List<Button> filterButtons = new List<Button>();
        /// <summary>Дополнительные критерии столбцов, включая диапазоны.</summary>
        private readonly Dictionary<int, TaskColumnCriterion> filters = new Dictionary<int, TaskColumnCriterion>();
        /// <summary>Полный независимый набор строк, включая скрытые.</summary>
        internal List<TaskTableRow> Items { get; private set; } = new List<TaskTableRow>();
        /// <summary>Режим импорта: флажок управляет участием, номер редактируется.</summary>
        internal bool ImportMode { get; private set; }
        /// <summary>Внешние фильтры формы списка.</summary>
        internal Func<TaskTableRow, bool> ExternalFilter;
        /// <summary>Изменение черновика: строка, поле (-1 для флажка), предыдущее значение.</summary>
        internal event Action<TaskTableRow, int, string> Edited;
        /// <summary>Двойной щелчок по проекту или цвету для штатного диалога.</summary>
        internal event Action<int, TaskTableRow[]> SpecialEdit;
        /// <summary>Подтверждённое редактирование одной или нескольких строк выполняется владельцем.</summary>
        internal event Action<TaskTableRow[], int, string, TaskDateMode> EditRequested;
        /// <summary>Справочник исполнителей открытого хранилища.</summary>
        internal string[] Persons { get; set; } = Array.Empty<string>();
        /// <summary>Окончательное закрытие таблицы; исключает отложенные события после освобождения.</summary>
        private bool closing;
        /// <summary>Таблица больше не принимает отложенные обновления.</summary>
        internal bool IsClosing => closing;
        /// <summary>Поток создания таблицы для диагностики жизненного цикла.</summary>
        private readonly int ownerThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
        /// <summary>Изменение активной строки списка.</summary>
        internal event EventHandler CurrentChanged;
        /// <summary>Не допускает обработки собственных изменений таблицы.</summary>
        private bool rendering;
        /// <summary>Разрешены ли изменения данных (флажки выбора доступны и читателю списка).</summary>
        private bool canEdit;
        /// <summary>Текущая строка, отдельно от выбранных флажками.</summary>
        internal TaskTableRow Current => grid.CurrentRow?.Tag as TaskTableRow;
        /// <summary>Все видимые строки (включая невыбранные).</summary>
        internal IEnumerable<TaskTableRow> VisibleItems => grid.Rows.Cast<DataGridViewRow>()
            .Where(r => r.Visible).Select(r => (TaskTableRow)r.Tag);
        /// <summary>Выбранные флажками строки, включая скрытые.</summary>
        internal IEnumerable<TaskTableRow> CheckedItems => Items.Where(r => r.Checked);
        /// <summary>Выбранные мышью строки для общего редактирования импорта.</summary>
        internal IEnumerable<TaskTableRow> Highlighted => grid.SelectedRows.Cast<DataGridViewRow>()
            .Select(r => (TaskTableRow)r.Tag).Where(r => r != null);
        /// <summary>Описания общих столбцов, согласованные с TaskField.</summary>
        private static readonly string[] Headers = { "Номер", "Наименование", "Начало", "Окончание", "Раб. дни",
            "Исполнитель", "Начать после №", "Проект", "Цвет", "Статус", "Приоритет" };
        /// <summary>Начальная ширина столбцов; изменение ширины синхронизирует поиск.</summary>
        private static readonly int[] Widths = { 90, 300, 165, 165, 85, 155, 135, 220, 110, 145, 90 };

        /// <summary>Создаёт внутреннюю компоновку без привязки к данным и конкретной форме.</summary>
        public TaskTableControl()
        {
            search.Dock = DockStyle.Top; search.Height = 32;
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 30 };
            var reset = new Button { Text = "Сбросить фильтры", Dock = DockStyle.Right, Width = 145 };
            var select = new Button { Text = "Выбрать видимые", Dock = DockStyle.Right, Width = 145 };
            var clear = new Button { Text = "Снять выбор", Dock = DockStyle.Right, Width = 110 };
            count.Dock = DockStyle.Fill; count.TextAlign = ContentAlignment.MiddleLeft;
            footer.Controls.AddRange(new Control[] { count, clear, select, reset });
            grid.Dock = DockStyle.Fill; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false; grid.RowTemplate.Height = 27; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = true; grid.AllowUserToOrderColumns = true;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "selected", HeaderText = "✓", Width = 54, MinimumWidth = 44 });
            for (int i = 0; i < Headers.Length; i++)
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = ((TaskField)i).ToString(), HeaderText = Headers[i],
                    Width = Widths[i], MinimumWidth = i == (int)TaskField.Start || i == (int)TaskField.Finish ? 154 : 60, SortMode = DataGridViewColumnSortMode.Automatic });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "action", HeaderText = "Действие", Width = 125, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "error", HeaderText = "Проверка", Width = 260, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "source", HeaderText = "Строка Excel", Width = 95, ReadOnly = true });
            Controls.Add(grid); Controls.Add(search); Controls.Add(footer);
            AddSearches();
            grid.Scroll += (s, e) => LayoutSearches();
            grid.ColumnWidthChanged += (s, e) => ColumnLayoutChanged();
            grid.ColumnDisplayIndexChanged += (s, e) => ColumnLayoutChanged();
            grid.Resize += (s, e) => LayoutSearches();
            grid.Layout += (s, e) => LayoutSearches();
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += CheckChanged;
            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex == -1) EditChecked(e.ColumnIndex);
                else EditCell(e.RowIndex, e.ColumnIndex);
            };
            grid.KeyDown += (s, e) =>
            {
                if ((e.KeyCode == Keys.F2 || e.KeyCode == Keys.Enter) && grid.CurrentCell != null && grid.CurrentCell.ColumnIndex > 0)
                {
                    e.Handled = e.SuppressKeyPress = true;
                    EditCell(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex);
                }
            };
            grid.SelectionChanged += (s, e) => { if (!rendering) CurrentChanged?.Invoke(this, EventArgs.Empty); };
            grid.CellPainting += PaintChange;
            var context = new ContextMenuStrip();
            var apply = new ToolStripMenuItem("Значение текущей ячейки — выбранным задачам");
            apply.Click += (s, e) => CopyCurrentValue();
            var edit = new ToolStripMenuItem("Редактировать ячейку (F2)");
            edit.Click += (s, e) => { if (grid.CurrentCell != null) EditCell(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex); };
            context.Items.Add(edit); context.Items.Add(apply);
            context.Opening += (s, e) => edit.Enabled = grid.CurrentCell != null && CanEditField(grid.CurrentCell.ColumnIndex);
            context.Opening += (s, e) => { apply.Enabled = canEdit && grid.CurrentCell != null &&
                grid.CurrentCell.ColumnIndex >= 2 && grid.CurrentCell.ColumnIndex <= Headers.Length; };
            grid.ContextMenuStrip = context;
            Disposed += (s, e) => { context.Dispose(); hints.Dispose(); };
            grid.SortCompare += Compare;
            reset.Click += (s, e) => ResetFilters();
            select.Click += (s, e) => SetChecked(VisibleItems.ToArray(), true);
            clear.Click += (s, e) => SetChecked(Items.ToArray(), false);
            Configure(false, false);
        }

        /// <summary>Настраивает права, режим и доступность специальных столбцов.</summary>
        /// <param name="import">Режим включения строк в пакет; иначе выбор задач.</param>
        /// <param name="editable">Право редактирования полей.</param>
        internal void Configure(bool import, bool editable)
        {
            ImportMode = import; canEdit = editable;
            grid.Columns[0].HeaderText = import ? "Вкл." : "Выбор";
            grid.Columns["source"].Visible = import;
            LayoutSearches();
            for (int i = 1; i <= Headers.Length; i++)
                grid.Columns[i].ReadOnly = true;
        }

        /// <summary>Создаёт независимую ячейку фильтра для каждого логического столбца.</summary>
        private void AddSearches()
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                int index = column.Index;
                var slot = new Panel { Width = column.Width, Height = search.Height };
                var button = new Button { Text = "▾", Padding = Padding.Empty, Size = new Size(24, 25),
                    Location = new Point(slot.Width - 25, 3), Anchor = AnchorStyles.Top | AnchorStyles.Right };
                button.Click += (s, e) => ShowColumnFilter(index);
                hints.SetToolTip(button, "Фильтр: " + column.HeaderText);
                TextBox box = null;
                if (index == 3 || index == 4)
                {
                    var enabled = new CheckBox { Location = new Point(1, 5), Size = new Size(17, 21) };
                    var picker = new StyledDateTimePicker { Location = new Point(19, 5), Width = slot.Width - 47,
                        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                        Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", Enabled = false };
                    dateEnabled.Add(index, enabled); dateSearches.Add(index, picker);
                    hints.SetToolTip(enabled, "Включить поиск по точной дате");
                    enabled.CheckedChanged += (s, e) => { picker.Enabled = enabled.Checked; if (!rendering) ApplyFilters(); };
                    picker.ValueChanged += (s, e) => { if (!rendering) ApplyFilters(); };
                    slot.Controls.AddRange(new Control[] { enabled, picker });
                    using (var appearance = new ThemeControlAppearance()) appearance.SetDatePickerVisualHeight(picker, 25);
                }
                else if (index != 0)
                {
                    box = new TextBox { BorderStyle = BorderStyle.FixedSingle, AutoSize = false, Location = new Point(1, 3),
                        Size = new Size(Math.Max(1, slot.Width - 28), 25), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
                    box.TextChanged += (s, e) => { if (!rendering) ApplyFilters(); };
                    slot.Controls.Add(box);
                }
                searches.Add(box); filterButtons.Add(button); slots.Add(slot);
                slot.Controls.Add(button); search.Controls.Add(slot);
            }
        }

        /// <summary>Перемещает только внешние контейнеры, не нарушая рамки и календарные накладки темы.</summary>
        private void LayoutSearches()
        {
            if (closing || IsDisposed || Disposing || grid.IsDisposed || slots.Count != grid.Columns.Count) return;
            search.SuspendLayout();
            try
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    Rectangle full = grid.GetColumnDisplayRectangle(i, false);
                    Rectangle visible = grid.GetColumnDisplayRectangle(i, true);
                    slots[i].Visible = grid.Columns[i].Visible && visible.Width > 0 && full.Width == visible.Width && full.X == visible.X;
                    if (slots[i].Visible) slots[i].SetBounds(full.X, 0, full.Width, search.Height);
                }
            }
            finally { search.ResumeLayout(); }
        }

        /// <summary>Обновляет геометрию и отмечает пользовательское изменение порядка либо ширины столбцов.</summary>
        private void ColumnLayoutChanged()
        {
            if (layoutLoaded) layoutDirty = true;
            LayoutSearches();
        }

        /// <summary>Восстанавливает независимую конфигурацию списка или импорта при первом показе.</summary>
        /// <param name="e">Данные события загрузки.</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!layoutLoaded)
            {
                ReadLayout();
                layoutLoaded = true; layoutDirty = false;
            }
            LayoutSearches();
        }

        /// <summary>Путь конфигурации текущего пользователя, отдельно для каждой формы.</summary>
        private string LayoutPath() => Dals.TakeUserPath(ImportMode ? "TaskTable.import.layout.txt" : "TaskTable.list.layout.txt");

        /// <summary>Применяет известные ключи столбцов; новые или отсутствующие ключи остаются доступными.</summary>
        private void ReadLayout()
        {
            try
            {
                string file = LayoutPath();
                if (!File.Exists(file)) return;
                int index = 0;
                var seen = new HashSet<string>();
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    string[] parts = line.Split('|');
                    int width;
                    if (parts.Length != 2 || !grid.Columns.Contains(parts[0]) || !seen.Add(parts[0])) continue;
                    var column = grid.Columns[parts[0]];
                    column.DisplayIndex = index++;
                    if (int.TryParse(parts[1], out width) && width >= column.MinimumWidth && width <= 2000) column.Width = width;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
            { Trace.TraceWarning("Настройки столбцов: " + ex); }
        }

        /// <summary>Сохраняет только геометрию интерфейса, без изменения данных задач.</summary>
        /// <param name="disposing">Освобождаются управляемые ресурсы.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && grid != null && grid.IsHandleCreated && grid.InvokeRequired)
            { grid.Invoke(new Action(() => Dispose(true))); return; }
            if (disposing && layoutLoaded && layoutDirty)
            {
                try
                {
                    var lines = grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex)
                        .Select(c => c.Name + "|" + c.Width.ToString(CultureInfo.InvariantCulture));
                    File.WriteAllText(LayoutPath(), string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(true));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
                { Trace.TraceWarning("Сохранение столбцов: " + ex); }
                layoutDirty = false;
            }
            if (disposing && grid != null && !closing && !grid.IsDisposed) PrepareToClose();
            base.Dispose(disposing);
        }

        /// <summary>Показывает отбор по значениям, восстанавливая диапазон и отметки.</summary>
        /// <param name="index">Логический индекс столбца, независимо от его позиции.</param>
        private void ShowColumnFilter(int index)
        {
            grid.EndEdit();
            var values = Items.Select(r => CellText(r, index)).Distinct().ToArray();
            TaskColumnCriterion old;
            filters.TryGetValue(index, out old);
            var kind = index == 3 || index == 4 ? TaskFilterKind.Date :
                index == 1 || index == 5 || index == 7 || index == 11 || index == 14 ? TaskFilterKind.Number :
                index == 1 + (int)TaskField.Color ? TaskFilterKind.Color : TaskFilterKind.Text;
            using (var dialog = new TaskColumnFilter(grid.Columns[index].HeaderText, values, old, kind))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (dialog.Filter == null) filters.Remove(index); else filters[index] = dialog.Filter;
                ApplyFilters();
            }
        }

        /// <summary>Возвращает отображаемое значение, а не зачёркнутый текст.</summary>
        private static string CellText(TaskTableRow row, int index)
        {
            if (index == 0) return row.Checked ? "Да" : "Нет";
            if (index == 1 + (int)TaskField.Count) return row.Action;
            if (index == 2 + (int)TaskField.Count) return row.Error;
            if (index == 3 + (int)TaskField.Count) return row.SourceRow == 0 ? "" : row.SourceRow.ToString();
            return row.Display[index - 1] ?? "";
        }

        /// <summary>Устанавливает модель таблицы без публикации и без потери отображаемых фильтров.</summary>
        /// <param name="rows">Независимые черновики отображаемого набора.</param>
        internal void SetItems(IEnumerable<TaskTableRow> rows)
        {
            if (closing || IsDisposed || Disposing) return;
            Items = rows.ToList(); rendering = true;
            try
            {
                grid.Rows.Clear();
                foreach (var row in Items)
                {
                    int index = grid.Rows.Add();
                    grid.Rows[index].Tag = row;
                }
                FillCells();
            }
            finally { rendering = false; }
            ApplyFilters();
        }

        /// <summary>Завершает редактирование перед проверкой и подтверждением.</summary>
        internal void FinishEdit() { if (!closing && !grid.IsDisposed) grid.EndEdit(); }

        /// <summary>Перерисовывает проверенные значения, сохраняя активную строку и флажки.</summary>
        internal void RefreshItems()
        {
            if (closing || IsDisposed || Disposing) return;
            rendering = true;
            try { FillCells(); }
            finally { rendering = false; }
            ApplyFilters(); grid.Invalidate();
        }

        /// <summary>Заполняет значения редакторов из черновика; вычисленные значения рисуются отдельно.</summary>
        private void FillCells()
        {
            foreach (DataGridViewRow visual in grid.Rows)
            {
                var row = (TaskTableRow)visual.Tag;
                visual.Cells[0].Value = row.Checked;
                for (int i = 0; i < Headers.Length; i++)
                {
                    if (grid.IsCurrentCellInEditMode && visual.Cells[i + 1] == grid.CurrentCell) continue;
                    visual.Cells[i + 1].Value = row.Display[i] ?? "";
                    string before = row.Before[i], after = CellText(row, i + 1);
                    visual.Cells[i + 1].ToolTipText = !string.IsNullOrEmpty(before) && before != after
                        ? before + " → " + after : after;
                }
                visual.Height = Enumerable.Range(0, Headers.Length).Any(i =>
                    !string.IsNullOrEmpty(row.Before[i]) && row.Before[i] != row.Display[i]) ? 43 : 27;
                visual.Cells[Headers.Length + 1].Value = row.Action;
                visual.Cells[Headers.Length + 2].Value = row.Error;
                visual.Cells[Headers.Length + 3].Value = row.SourceRow == 0 ? "" : row.SourceRow.ToString();
            }
        }

        /// <summary>Проверяет возможность редактирования логического столбца.</summary>
        /// <param name="column">Логический индекс столбца.</param>
        private bool CanEditField(int column) => canEdit && column >= 1 && column <= Headers.Length && (ImportMode || column != 1);

        /// <summary>Открывает отдельный редактор значения, не изменяя черновик до подтверждения.</summary>
        /// <param name="rowIndex">Индекс строки таблицы.</param>
        /// <param name="columnIndex">Логический индекс столбца.</param>
        private void EditCell(int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || rowIndex >= grid.Rows.Count || !CanEditField(columnIndex) || grid.Rows[rowIndex].Tag == null) return;
            if (!grid.Rows[rowIndex].Visible) return;
            EditRows(new[] { (TaskTableRow)grid.Rows[rowIndex].Tag }, columnIndex - 1);
        }

        /// <summary>Двойной щелчок заголовка изменяет отмеченные задачи, в том числе скрытые фильтром.</summary>
        /// <param name="column">Логический индекс столбца.</param>
        private void EditChecked(int column)
        {
            if (!CanEditField(column) || column == 1) return;
            var targets = CheckedItems.ToArray();
            if (targets.Length == 0) { ThemedMessageBox.Show(FindForm(), "Отметьте задачи флажками."); return; }
            EditRows(targets, column - 1);
        }

        /// <summary>Открывает один диалог для заданного набора строк; номер допускается менять только индивидуально.</summary>
        /// <param name="rows">Редактируемые черновики.</param>
        /// <param name="field">Логический индекс поля.</param>
        private void EditRows(TaskTableRow[] rows, int field)
        {
            if (closing || rows.Length == 0) return;
            FinishEdit();
            if (field == (int)TaskField.Project || field == (int)TaskField.Color)
            { SpecialEdit?.Invoke(field, rows); return; }
            var row = rows[0];
            string initial = row.Input[field] ?? row.Display[field] ?? "";
            var persons = Persons.Concat(Items.Select(r => r.Input[(int)TaskField.Person]))
                .Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase).ToArray();
            using (var dialog = new TaskCellEditor(Headers[field], (TaskField)field, initial, row.Display[field], persons, rows.Length))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                EditRequested?.Invoke(rows, field, dialog.Value, dialog.DateMode);
            }
        }

        /// <summary>Копирует значение текущего поля отмеченным задачам через тот же календарный пересчёт.</summary>
        private void CopyCurrentValue()
        {
            FinishEdit();
            var source = Current;
            if (!canEdit || source == null || grid.CurrentCell == null) return;
            int field = grid.CurrentCell.ColumnIndex - 1;
            if (field <= 0 || field >= Headers.Length) return;
            var targets = CheckedItems.Where(r => r != source).ToArray();
            if (targets.Length == 0) return;
            EditRequested?.Invoke(targets, field, source.Input[field] ?? source.Display[field], TaskDateMode.KeepDays);
        }

        /// <summary>Снимает фокус и текущую ячейку до разрушения HWND таблицы на потоке владельца.</summary>
        internal void PrepareToClose()
        {
            if (closing || grid.IsDisposed) return;
            Trace.WriteLine("TaskTable closing: owner=" + ownerThread + "; caller=" +
                System.Threading.Thread.CurrentThread.ManagedThreadId + "; invoke=" + grid.InvokeRequired +
                "; handle=" + grid.IsHandleCreated);
            if (grid.InvokeRequired) { grid.Invoke(new Action(PrepareToClose)); return; }
            if (ownerThread != System.Threading.Thread.CurrentThread.ManagedThreadId)
            {
                var error = new InvalidOperationException("Закрытие таблицы вне потока её владельца.");
                BatchImportDiagnostics.Write("TaskTable: неверный поток закрытия", error);
                throw error;
            }
            closing = true; rendering = true;
            try
            {
                grid.EndEdit();
                if (grid.IsHandleCreated) grid.CurrentCell = null;
                grid.ClearSelection();
            }
            catch (InvalidOperationException ex)
            {
                BatchImportDiagnostics.Write("TaskTable: ошибка снятия фокуса перед закрытием; owner=" + ownerThread +
                    "; caller=" + System.Threading.Thread.CurrentThread.ManagedThreadId, ex);
                closing = false; rendering = false;
                throw;
            }
        }

        /// <summary>Фиксирует смену флажка, независимо от видимости и выделения мышью.</summary>
        private void CheckChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (closing || rendering || e.ColumnIndex != 0 || e.RowIndex < 0) return;
            var row = grid.Rows[e.RowIndex].Tag as TaskTableRow;
            if (row == null) return;
            row.Checked = Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value);
            Edited?.Invoke(row, -1, null);
            UpdateCount();
            if (!ImportMode && IsHandleCreated) BeginInvoke(new Action(() => { if (!IsDisposed && !closing) ApplyFilters(); }));
        }

        /// <summary>Групповой выбор сохраняет независимую модель даже для скрытых строк.</summary>
        private void SetChecked(IEnumerable<TaskTableRow> rows, bool value)
        {
            FinishEdit();
            foreach (var row in rows.ToArray())
            {
                if (row.Checked == value) continue;
                row.Checked = value;
                if (ImportMode) Edited?.Invoke(row, -1, null);
            }
            RefreshItems();
        }

        /// <summary>Исключает только отображение строк; флажки и черновики не изменяются.</summary>
        internal void ApplyFilters()
        {
            if (closing || rendering || IsDisposed || Disposing) return;
            if (grid.IsCurrentCellInEditMode && !grid.EndEdit()) return;
            rendering = true;
            try
            {
                var visible = grid.Rows.Cast<DataGridViewRow>().ToDictionary(r => r, r => Matches((TaskTableRow)r.Tag));
                if (grid.CurrentRow != null && !visible[grid.CurrentRow]) grid.CurrentCell = null;
                foreach (var pair in visible) if (pair.Key.Visible != pair.Value) pair.Key.Visible = pair.Value;
                if (grid.CurrentCell == null)
                {
                    var first = visible.FirstOrDefault(pair => pair.Value).Key;
                    if (first != null) grid.CurrentCell = first.Cells[1];
                }
                UpdateCount();
            }
            finally { rendering = false; }
            LayoutSearches();
            CurrentChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Все заполненные поиски и фильтры применяются совместно.</summary>
        private bool Matches(TaskTableRow row)
        {
            if (ExternalFilter != null && !ExternalFilter(row)) return false;
            for (int i = 0; i < searches.Count; i++)
            {
                if (!grid.Columns[i].Visible) continue;
                string value = CellText(row, i);
                if (searches[i] != null && value.IndexOf(searches[i].Text, StringComparison.CurrentCultureIgnoreCase) < 0) return false;
                if (dateEnabled.ContainsKey(i) && dateEnabled[i].Checked &&
                    value != TaskTableRow.DateText(dateSearches[i].Value)) return false;
                TaskColumnCriterion match;
                if (filters.TryGetValue(i, out match) && !match.Matches(value)) return false;
            }
            return true;
        }

        /// <summary>Сбрасывает только табличные критерии.</summary>
        internal void ResetFilters()
        {
            rendering = true;
            try { filters.Clear(); foreach (var text in searches) text?.Clear(); foreach (var check in dateEnabled.Values) check.Checked = false; }
            finally { rendering = false; }
            ApplyFilters();
        }

        /// <summary>Показывает полный набор, видимый поднабор и выбранные флажками строки.</summary>
        private void UpdateCount()
        {
            for (int i = 0; i < filterButtons.Count; i++)
            {
                bool active = filters.ContainsKey(i) || (searches[i] != null && searches[i].TextLength > 0) ||
                    (dateEnabled.ContainsKey(i) && dateEnabled[i].Checked);
                filterButtons[i].Text = active ? "●" : "▾";
                hints.SetToolTip(filterButtons[i], (active ? "Активный фильтр: " : "Фильтр: ") + grid.Columns[i].HeaderText);
            }
            count.Text = "Всего: " + Items.Count + "   Видно: " + VisibleItems.Count() + "   Выбрано: " + CheckedItems.Count();
        }

        /// <summary>Сортирует по фактическим подготовленным значениям, включая числа и даты.</summary>
        private void Compare(object sender, DataGridViewSortCompareEventArgs e)
        {
            var first = grid.Rows[e.RowIndex1].Tag as TaskTableRow;
            var second = grid.Rows[e.RowIndex2].Tag as TaskTableRow;
            if (first == null || second == null) return;
            string a = CellText(first, e.Column.Index);
            string b = CellText(second, e.Column.Index);
            e.SortResult = CompareValues(a, b); e.Handled = true;
        }

        /// <summary>Сравнение используется и для сортировки, и для границ фильтра.</summary>
        internal static int CompareValues(string a, string b)
        {
            long an, bn; DateTime ad, bd;
            if (long.TryParse(a, out an) && long.TryParse(b, out bn)) return an.CompareTo(bn);
            if (DateTime.TryParseExact(a, "dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out ad) &&
                DateTime.TryParseExact(b, "dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out bd)) return ad.CompareTo(bd);
            return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
        }

        /// <summary>Рисует старое значение зачёркнутым над новым, применяя уже вычисленные цвета темы.</summary>
        private void PaintChange(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 1 || e.ColumnIndex > Headers.Length) return;
            var row = grid.Rows[e.RowIndex].Tag as TaskTableRow;
            if (row == null) return;
            int i = e.ColumnIndex - 1;
            string old = row.Before[i] ?? "", value = row.Display[i] ?? "";
            bool changed = old != value && old.Length > 0;
            if (!changed && value == Convert.ToString(e.FormattedValue) && i != (int)TaskField.Color) return;
            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
            Rectangle rect = Rectangle.Inflate(e.CellBounds, -4, -2);
            Color color = (e.State & DataGridViewElementStates.Selected) != 0 ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
            const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping;
            Font cellFont = e.CellStyle.Font ?? grid.Font;
            if (changed)
            {
                int half = rect.Height / 2;
                using (var font = new Font(cellFont, cellFont.Style | FontStyle.Strikeout))
                    TextRenderer.DrawText(e.Graphics, old, font, new Rectangle(rect.X, rect.Y, rect.Width, half), color, flags);
                rect.Y += half; rect.Height -= half;
            }
            if (i == (int)TaskField.Color && value.StartsWith("#") && value.Length == 7)
            {
                int rgb;
                if (int.TryParse(value.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out rgb) && rect.Width > 20)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(unchecked((int)0xff000000) | rgb)))
                        e.Graphics.FillRectangle(brush, rect.X, rect.Y + 2, 14, Math.Max(1, rect.Height - 4));
                    rect.X += 18; rect.Width -= 18;
                }
            }
            TextRenderer.DrawText(e.Graphics, value, cellFont, rect, color, flags);
            e.Handled = true;
        }
    }

}
