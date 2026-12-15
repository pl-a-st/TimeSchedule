using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Тип сравнения границ фильтра.</summary>
    internal enum TaskFilterKind { Text, Number, Date, Color, Tags, Predecessors, Timestamp }

    /// <summary>Независимые ограничения по значениям и диапазону; сохраняются при повторном открытии фильтра.</summary>
    internal sealed class TaskColumnCriterion
    {
        /// <summary>Отмеченные значения; null означает все значения, включая новые.</summary>
        internal HashSet<string> Chosen;
        /// <summary>Нижняя и верхняя границы; пустое значение означает отсутствие границы.</summary>
        internal string From, To;
        /// <summary>Тип проверки границ.</summary>
        internal TaskFilterKind Kind;
        /// <summary>Режим И для наборов тегов или предшественников.</summary>
        internal bool AllTags;
        /// <summary>Точность границ временной отметки при повторном открытии фильтра.</summary>
        internal bool IncludeTime;
        /// <summary>Режим точного списка имён фиксируется до сброса фильтра, даже если изменилось отображение префикса.</summary>
        internal bool? TaggedNameCriterion;
        /// <summary>Проверяет скалярное значение либо набор тегов в выбранном режиме И/ИЛИ.</summary>
        internal bool Matches(string value)
        {
            if (Kind == TaskFilterKind.Predecessors)
            {
                var numbers = new HashSet<string>(TaskMetadata.PredecessorFilterValues(value)
                    .Where(n => InRange(n, From, To, TaskFilterKind.Number)));
                if (Chosen == null) return numbers.Count > 0;
                return Chosen.Count > 0 && (AllTags ? Chosen.All(numbers.Contains) : Chosen.Any(numbers.Contains));
            }
            if (Kind != TaskFilterKind.Tags)
                return (Chosen == null || Chosen.Contains(value)) && InRange(value, From, To, Kind);
            if (Chosen == null) return true;
            if (Chosen.Count == 0) return false;
            var tags = new HashSet<string>(TaskMetadata.TagsFromText(value), StringComparer.OrdinalIgnoreCase);
            if (tags.Count == 0) tags.Add("");
            return AllTags ? Chosen.All(tags.Contains) : Chosen.Any(tags.Contains);
        }

        /// <summary>Проверяет диапазон только для корректных чисел или дат соответствующего типа.</summary>
        /// <param name="value">Проверяемое содержимое столбца.</param>
        /// <param name="from">Нижняя граница или пустая строка.</param>
        /// <param name="to">Верхняя граница или пустая строка.</param>
        /// <param name="kind">Тип значения.</param>
        internal static bool InRange(string value, string from, string to, TaskFilterKind kind)
        {
            if (string.IsNullOrEmpty(from) && string.IsNullOrEmpty(to)) return true;
            if (!ValidValue(value, kind)) return false;
            if (kind == TaskFilterKind.Timestamp) return InTimestampRange(value, from, to);
            return (string.IsNullOrEmpty(from) || TaskTableControl.CompareValues(value, from) >= 0) &&
                (string.IsNullOrEmpty(to) || TaskTableControl.CompareValues(value, to) <= 0);
        }

        /// <summary>Проверяет значение согласно типу столбца, не сравнивая ошибочный текст как дату.</summary>
        internal static bool ValidValue(string value, TaskFilterKind kind)
        {
            if ((kind == TaskFilterKind.Number || kind == TaskFilterKind.Predecessors)) return long.TryParse(value, out _);
            if (kind == TaskFilterKind.Date) return TryDate(value, out _);
            if (kind == TaskFilterKind.Timestamp) return TryTimestamp(value, out _);
            return true;
        }

        /// <summary>Допустимые форматы календарного дня и временной отметки общей таблицы.</summary>
        private static readonly string[] TimestampFormats = { "dd.MM.yyyy", "dd.MM.yyyy HH:mm:ss" };

        /// <summary>Разбирает дату с необязательным временем, не меняя строгий формат даты задач.</summary>
        internal static bool TryTimestamp(string value, out DateTime date) =>
            DateTime.TryParseExact(value, TimestampFormats,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        /// <summary>Сравнивает временную отметку с включительными границами; дата без времени охватывает весь день.</summary>
        /// <param name="value">Фактическая временная отметка.</param>
        /// <param name="from">Необязательная нижняя граница.</param>
        /// <param name="to">Необязательная верхняя граница.</param>
        private static bool InTimestampRange(string value, string from, string to)
        {
            if (!TryTimestamp(value, out DateTime date)) return false;
            if (!string.IsNullOrEmpty(from) && (!TryTimestamp(from, out DateTime lower) || date < lower)) return false;
            if (string.IsNullOrEmpty(to)) return true;
            if (!TryTimestamp(to, out DateTime upper)) return false;
            return to.Length == 10 ? date.Date <= upper.Date : date <= upper;
        }

        /// <summary>Разбирает отображаемый формат даты, допустимый для штатного календаря.</summary>
        internal static bool TryDate(string value, out DateTime date) =>
            DateTime.TryParseExact(value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) &&
            date >= DateTimePicker.MinimumDateTime && date <= DateTimePicker.MaximumDateTime;
    }

    /// <summary>Модальный редактор поля черновика с подходящим типом ввода.</summary>
    internal sealed class TaskCellEditor : UnifiedWindowForm
    {
        /// <summary>Подтверждённое значение, не затрагивающее модель до закрытия с OK.</summary>
        internal string Value { get; private set; }
        /// <summary>Выбранный способ согласования даты и длительности.</summary>
        internal TaskDateMode DateMode { get; private set; } = TaskDateMode.KeepDays;

        /// <summary>Выбирает текстовый редактор, штатный календарь или список статусов.</summary>
        /// <param name="title">Заголовок редактируемого столбца.</param>
        /// <param name="field">Тип поля черновика.</param>
        /// <param name="initial">Исходный редактируемый текст (в том числе временный номер Excel).</param>
        /// <param name="display">Подготовленное к сохранению значение.</param>
        /// <param name="persons">Справочник доступных исполнителей, включая новых из черновика.</param>
        /// <param name="count">Количество редактируемых задач.</param>
        /// <param name="addPerson">Необязательная явная команда пополнения справочника; возвращает сохранённое имя и актуальный список.</param>
        /// <param name="explanation">Дополнительное многострочное пояснение значения.</param>
        internal TaskCellEditor(string title, TaskField field, string initial, string display, string[] persons, int count,
            Func<IWin32Window, string, Tuple<string, string[]>> addPerson = null, string explanation = null)
        {
            Text = "Редактирование: " + title; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(540, field == TaskField.Name || field == TaskField.Start || field == TaskField.Finish || field == TaskField.Days ? 235 : 150);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10),
                Size = new Size(ClientSize.Width, ClientSize.Height - 43) };
            var info = new Label { Text = count > 1 ? "Изменить отмеченные видимые задачи (" + count + ")." : initial != display && field != TaskField.Name ? "Введено: " + initial + "   |   Подготовлено: " + display : title,
                AutoEllipsis = true, Location = new Point(12, 8), Size = new Size(510, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            body.Controls.Add(info);
            if (!string.IsNullOrEmpty(explanation))
            {
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + 120);
                body.Controls.Add(new Label { Text = explanation, Location = new Point(12, field == TaskField.Start || field == TaskField.Finish ? 174 : 78),
                    Size = new Size(510, 120), TextAlign = ContentAlignment.TopLeft });
            }
            Func<string> read = CreateEditor(body, field, initial, display, persons, addPerson);
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 43, Padding = new Padding(6) };
            var cancel = new Button { Text = "Отмена", Dock = DockStyle.Right, Width = 110, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "Применить", Dock = DockStyle.Right, Width = 130 };
            bottom.Controls.Add(ok); bottom.Controls.Add(cancel);
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            ok.Click += (s, e) =>
            {
                string value = read();
                if (value == null) { ThemedMessageBox.Show(this, "Выберите значение."); return; }
                Value = value; DialogResult = DialogResult.OK; Close();
            };
            AcceptButton = ok; CancelButton = cancel;
            Controls.Add(body); Controls.Add(bottom);
        }

        /// <summary>Размещает редактор поля и возвращает чтение его значения при подтверждении.</summary>
        /// <param name="body">Клиентская панель диалога.</param>
        /// <param name="field">Тип поля.</param>
        /// <param name="initial">Исходное значение.</param>
        /// <param name="display">Результат предпросмотра.</param>
        /// <param name="persons">Доступные исполнители.</param>
        /// <param name="addPerson">Явное добавление исполнителя в справочник, если разрешено вызывающим окном.</param>
        private Func<string> CreateEditor(Panel body, TaskField field, string initial, string display, string[] persons,
            Func<IWin32Window, string, Tuple<string, string[]>> addPerson)
        {
            if (field == TaskField.Start || field == TaskField.Finish)
            {
                DateTime date;
                var picker = new StyledDateTimePicker { Location = new Point(12, 42), Width = 180,
                    Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy",
                    Value = TaskColumnCriterion.TryDate(initial, out date) || TaskColumnCriterion.TryDate(display, out date) ? date : DateTime.Today };
                body.Controls.Add(picker);
                using (var appearance = new ThemeControlAppearance()) appearance.SetDatePickerVisualHeight(picker, 25);
                var keepDays = new RadioButton { Text = "Оставить число рабочих дней (изменить " +
                    (field == TaskField.Start ? "окончание)" : "начало)"), Location = new Point(12, 82), AutoSize = true, Checked = true };
                var keepOther = new RadioButton { Text = "Оставить " + (field == TaskField.Start ? "окончание" : "начало") +
                    " (изменить число рабочих дней)", Location = new Point(12, 110), AutoSize = true };
                body.Controls.AddRange(new Control[] { keepDays, keepOther });
                keepOther.CheckedChanged += (s, e) => DateMode = keepOther.Checked ? TaskDateMode.KeepOtherDate : TaskDateMode.KeepDays;
                body.Controls.Add(new Label { Text = "Зависимые задачи пересчитываются с сохранением длительности.",
                    Location = new Point(12, 143), AutoSize = true });
                return () => TaskTableRow.DateText(picker.Value);
            }
            else if (field == TaskField.Days)
            {
                var manual = new RadioButton { Text = "Ввести рабочие дни", Location = new Point(12, 42), AutoSize = true, Checked = true };
                var editor = new TextBox { Text = initial, Location = new Point(32, 70), Width = 180 };
                var calculate = new RadioButton { Text = "Рассчитать по датам начала и окончания",
                    Location = new Point(12, 110), AutoSize = true };
                body.Controls.AddRange(new Control[] { manual, editor, calculate });
                calculate.CheckedChanged += (s, e) =>
                {
                    editor.Enabled = !calculate.Checked;
                    DateMode = calculate.Checked ? TaskDateMode.CalculateDays : TaskDateMode.KeepDays;
                };
                Shown += (s, e) => { editor.Focus(); editor.SelectAll(); };
                return () => calculate.Checked ? "" : editor.Text;
            }
            else if (field == TaskField.Person)
            {
                var combo = new ComboBox { Location = new Point(12, 42), Width = 480,
                    DropDownStyle = ComboBoxStyle.DropDown };
                combo.Items.AddRange(persons.Cast<object>().ToArray());
                combo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
                combo.AutoCompleteSource = AutoCompleteSource.ListItems;
                combo.Text = initial;
                body.Controls.Add(combo);
                if (addPerson != null)
                {
                    combo.Width = 338;
                    var add = new Button { Text = "Добавить в базу…", Location = new Point(360, 39), Size = new Size(160, 28) };
                    add.Click += (s, e) =>
                    {
                        var result = addPerson(this, combo.Text.Trim());
                        if (result == null) return;
                        combo.Items.Clear(); combo.Items.AddRange(result.Item2.Cast<object>().ToArray());
                        combo.Text = result.Item1; combo.Focus();
                    };
                    body.Controls.Add(add);
                }
                Shown += (s, e) => { combo.Focus(); combo.SelectAll(); };
                return () => string.IsNullOrWhiteSpace(combo.Text) ? null : combo.Text.Trim();
            }
            else if (field == TaskField.Dependency)
            {
                var combo = new ComboBox { Location = new Point(12, 42), Width = 310, DropDownStyle = ComboBoxStyle.DropDownList };
                combo.Items.AddRange(new object[] { TaskMetadata.DependencyLabel(TaskDependencyMode.Soft), TaskMetadata.DependencyLabel(TaskDependencyMode.Hard) });
                combo.SelectedIndex = combo.Items.IndexOf(initial);
                if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
                body.Controls.Add(combo); return () => combo.SelectedItem as string;
            }
            else if (field == TaskField.Status)
            {
                var combo = new ComboBox { Location = new Point(12, 42), Width = 310, DropDownStyle = ComboBoxStyle.DropDownList };
                combo.Items.AddRange(Enum.GetValues(typeof(TaskStatusRus)).Cast<TaskStatusRus>()
                    .Select(v => (object)v.ToString().Replace('_', ' ')).ToArray());
                combo.SelectedIndex = combo.Items.IndexOf(initial);
                if (combo.SelectedIndex < 0) combo.SelectedIndex = combo.Items.IndexOf(display ?? "");
                body.Controls.Add(combo); return () => combo.SelectedItem as string;
            }
            else
            {
                var editor = new TextBox { Text = initial, Location = new Point(12, 42), Width = 510,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    Multiline = field == TaskField.Name };
                if (editor.Multiline) { editor.Height = 95; editor.ScrollBars = ScrollBars.Vertical; editor.WordWrap = true; }
                body.Controls.Add(editor);
                Shown += (s, e) => { editor.Focus(); editor.SelectAll(); };
                return () => editor.Text;
            }
        }
    }

    /// <summary>Компактный поиск по точной дате вынесен из столбца, чтобы ширина календаря не ограничивала таблицу.</summary>
    internal sealed class TaskExactDateSearch : UnifiedWindowForm
    {
        /// <summary>Подтверждённая дата; null означает отключение поиска по точной дате.</summary>
        internal DateTime? SelectedDate { get; private set; }

        /// <summary>Открывает штатный редактор даты с возможностью применить, очистить или отменить поиск.</summary>
        /// <param name="title">Название столбца.</param>
        /// <param name="previous">Действующий критерий либо null.</param>
        internal TaskExactDateSearch(string title, DateTime? previous)
        {
            Text = "Поиск по дате: " + title;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(365, 142);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            var body = new Panel { Dock = DockStyle.Fill, Size = new Size(ClientSize.Width, 95) };
            body.Controls.Add(new Label { Text = "Точная дата", Location = new Point(12, 8), AutoSize = true });
            var picker = new StyledDateTimePicker { Location = new Point(12, 35), Width = 180,
                Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", Value = previous ?? DateTime.Today };
            body.Controls.Add(picker);
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 43, Padding = new Padding(6) };
            var apply = new Button { Text = "Применить", Dock = DockStyle.Right, Width = 117 };
            var cancel = new Button { Text = "Отмена", Dock = DockStyle.Right, Width = 105, DialogResult = DialogResult.Cancel };
            var clear = new Button { Text = "Очистить", Dock = DockStyle.Left, Width = 110 };
            bottom.Controls.AddRange(new Control[] { apply, cancel, clear });
            using (var appearance = new ThemeControlAppearance())
            {
                appearance.SetDatePickerVisualHeight(picker, 25);
                appearance.SetButtonColorRole(apply, ButtonColorRole.Accent);
            }
            apply.Click += (s, e) => { SelectedDate = picker.Value.Date; DialogResult = DialogResult.OK; Close(); };
            clear.Click += (s, e) => { SelectedDate = null; DialogResult = DialogResult.OK; Close(); };
            AcceptButton = apply; CancelButton = cancel;
            Controls.Add(body); Controls.Add(bottom);
        }
    }

    /// <summary>Единая справка о логике И/ИЛИ для фильтров наборов.</summary>
    internal static class FilterLogicHelp
    {
        /// <summary>Размещает флажок и тематический значок информации рядом с ним.</summary>
        /// <param name="parent">Контейнер фильтра.</param>
        /// <param name="check">Флажок режима И.</param>
        /// <param name="predecessors">Выбор терминологии связей вместо тегов.</param>
        /// <param name="point">Положение флажка.</param>
        internal static void Add(Control parent, CheckBox check, bool predecessors, Point point)
        {
            check.Text = predecessors ? "Все выбранные задачи (И), иначе любая (ИЛИ)" : "Все выбранные теги (И), иначе любой (ИЛИ)";
            check.AutoSize = true; check.Location = point;
            parent.Controls.Add(check);
            var info = new Button { Text = "ⓘ", AccessibleName = "Пояснение логики фильтра", Size = new Size(26, 25),
                Location = new Point(point.X + check.PreferredSize.Width + 6, point.Y - 4), TabStop = true };
            parent.Controls.Add(info);
            EventHandler align = (s, e) =>
            {
                if (!info.IsDisposed) info.Location = new Point(check.Right + 6, check.Top + (check.Height - info.Height) / 2);
            };
            check.SizeChanged += align; check.LocationChanged += align;
            align(null, EventArgs.Empty);
            var tip = new ToolTip { ShowAlways = true };
            string body = predecessors
                ? "Отметка установлена — задачи, у которых есть все выбранные предшественники.\r\n\r\nОтметка снята — задачи, у которых есть хотя бы один выбранный предшественник."
                : "Отметка установлена — задачи, у которых есть все выбранные теги.\r\n\r\nОтметка снята — задачи, у которых есть хотя бы один выбранный тег.";
            EventHandler show = (s, e) =>
            {
                try { ThemeToolTips.ShowHelp(tip, info, "По результатам фильтрации", body, new Point(0, info.Height + 3)); }
                catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException || ex is System.Runtime.InteropServices.ExternalException)
                { System.Diagnostics.Trace.WriteLine("TimeSchedule filter help: " + ex); }
            };
            info.MouseEnter += show; info.Click += show;
            info.MouseLeave += (s, e) => tip.Hide(info);
            info.Disposed += (s, e) =>
            { check.SizeChanged -= align; check.LocationChanged -= align; tip.Dispose(); };
        }
    }

    /// <summary>Фильтр по предшественникам на основе независимой копии общей таблицы с отключённой рекурсивной колонкой.</summary>
    internal sealed class PredecessorColumnFilter<T> : UnifiedWindowForm where T : class
    {
        /// <summary>Подтверждённое ограничение, null — сброс.</summary>
        internal TaskColumnCriterion Filter { get; private set; }

        /// <summary>Открывает выбор встречающихся в фильтруемом поле номеров с реквизитами задач.</summary>
        /// <param name="table">Независимая таблица выбора.</param>
        /// <param name="rows">Копии задач, номера которых встречаются в фильтруемом столбце.</param>
        /// <param name="number">Номер, соответствующий фактическому значению ссылок.</param>
        /// <param name="name">Наименование задачи для общего поиска.</param>
        /// <param name="setChecked">Устанавливает начальную отметку копии.</param>
        /// <param name="observed">Номера, реально встречающиеся в фильтруемом поле.</param>
        /// <param name="previous">Прежний критерий.</param>
        internal PredecessorColumnFilter(SharedTaskTable<T> table, T[] rows, Func<T, string> number,
            Func<T, string> name, Action<T, bool> setChecked, string[] observed, TaskColumnCriterion previous)
        {
            Text = "Фильтр: Начать после №"; StartPosition = FormStartPosition.CenterParent;
            var screen = Screen.FromPoint(Control.MousePosition).WorkingArea;
            ClientSize = new Size(Math.Min(1180, screen.Width - 40), Math.Min(650, screen.Height - 70));
            MinimumSize = new Size(720, 420);
            var top = new Panel { Dock = DockStyle.Top, Width = ClientSize.Width, Height = 110 };
            var searchGroup = new GroupBox { Text = "Отбор задач в таблице", Location = new Point(8, 32), Size = new Size(ClientSize.Width - 16, 75),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var clearHidden = new CheckBox { Text = "Снять отметки скрытых значений", AutoSize = true, Checked = true, Location = new Point(10, 48) };
            var search = new TextBox { Location = new Point(154, 19), Width = searchGroup.Width - 167,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            searchGroup.Controls.AddRange(new Control[] { new Label { Text = "Поиск (номер, имя)", Location = new Point(10, 23), AutoSize = true }, search, clearHidden });
            table.ExternalFilter = r => number(r).IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (name(r) ?? "").IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0;
            search.TextChanged += (s, e) => table.ApplyFilters(); top.Controls.Add(searchGroup);
            var all = new CheckBox { Checked = previous?.AllTags == true };
            FilterLogicHelp.Add(top, all, true, new Point(12, 8));
            var known = new HashSet<string>(rows.Select(number));
            var missing = observed.Where(n => !known.Contains(n)).Distinct().OrderBy(n => n != "0").ToArray();
            var extra = new CheckedListBox { CheckOnClick = true, Dock = DockStyle.Bottom, Height = Math.Min(80, 23 * missing.Length), FormattingEnabled = true };
            extra.Format += (s, e) => { if ((string)e.ListItem == "0") e.Value = "(без предшественников)"; else e.Value = "№ " + e.ListItem + " (нет в таблице)"; };
            Func<string, bool> chosen = n => previous?.Chosen == null || previous.Chosen.Contains(n);
            foreach (string n in missing) extra.Items.Add(n, chosen(n));
            foreach (T row in rows) setChecked(row, chosen(number(row)));
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 44 };
            var reset = new Button { Text = "Сбросить", Dock = DockStyle.Left, Width = 130 };
            var ok = new Button { Text = "Применить", Dock = DockStyle.Right, Width = 145 };
            var cancel = new Button { Text = "Отмена", Dock = DockStyle.Right, Width = 110, DialogResult = DialogResult.Cancel };
            bottom.Controls.AddRange(new Control[] { reset, ok, cancel });
            table.Dock = DockStyle.Fill; table.Configure(false, false); table.HideColumn("Previous");
            table.SetItems(rows);
            table.HideColumn("Previous");
            Func<bool> showExtras = () => extra.Items.Count > 0 &&
                (!clearHidden.Checked || (search.TextLength == 0 && !table.HasActiveFilters));
            Action updateExtras = () => extra.Visible = showExtras();
            table.FiltersApplied += (s, e) => updateExtras();
            clearHidden.CheckedChanged += (s, e) => updateExtras();
            updateExtras();
            reset.Click += (s, e) => { Filter = null; DialogResult = DialogResult.OK; Close(); };
            ok.Click += (s, e) =>
            {
                table.FinishEdit();
                var selected = (clearHidden.Checked ? table.CheckedVisibleItems : table.CheckedItems).Select(number)
                    .Concat(showExtras() ? extra.CheckedItems.Cast<string>() : Enumerable.Empty<string>());
                var selectedSet = new HashSet<string>(selected);
                bool unrestricted = !all.Checked && known.All(selectedSet.Contains) && extra.Items.Cast<string>().All(selectedSet.Contains);
                Filter = unrestricted ? null : new TaskColumnCriterion { Kind = TaskFilterKind.Predecessors, Chosen = selectedSet, AllTags = all.Checked };
                DialogResult = DialogResult.OK; Close();
            };
            Controls.Add(table); Controls.Add(extra); Controls.Add(top); Controls.Add(bottom);
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            AcceptButton = ok; CancelButton = cancel;
            FormClosing += (s, e) => table.PrepareToClose();
        }
    }

    /// <summary>Две штатные таблицы: отметки кандидатов и независимый список назначенных предшественников.</summary>
    internal sealed class PredecessorSelectionPanel<T> : UserControl where T : class
    {
        /// <summary>Все допустимые задачи и отмечаемые для удаления копии назначенных задач.</summary>
        private readonly SharedTaskTable<T> table, selected;
        /// <summary>Устойчивый номер строки.</summary>
        private readonly Func<T, long> number;
        /// <summary>Фабрика независимого представления без отметки кандидата.</summary>
        private readonly Func<T, T> copy;
        /// <summary>Назначенные строки и их копии в порядке добавления.</summary>
        private readonly List<T> assigned = new List<T>(), displayed = new List<T>();
        /// <summary>Заголовок с общим количеством назначенных предшественников.</summary>
        private readonly GroupBox selectionGroup = new GroupBox { Dock = DockStyle.Fill };
        /// <summary>Подтверждаемые назначения независимо от отметок и фильтров обеих таблиц.</summary>
        internal IEnumerable<T> SelectedItems => assigned;

        /// <summary>Создаёт две независимые таблицы; исходные назначения сразу размещаются во второй.</summary>
        /// <param name="table">Полная таблица кандидатов.</param>
        /// <param name="selected">Полная таблица выбранных задач без столбца предшественников.</param>
        /// <param name="number">Логический номер задачи.</param>
        /// <param name="copy">Фабрика строки с независимой отметкой.</param>
        internal PredecessorSelectionPanel(SharedTaskTable<T> table, SharedTaskTable<T> selected, Func<T, long> number, Func<T, T> copy)
        {
            this.table = table; this.selected = selected; this.number = number; this.copy = copy;
            Size = new Size(800, 500); Dock = DockStyle.Fill;
            var split = new SplitContainer { Size = ClientSize, Dock = DockStyle.Fill, Orientation = Orientation.Horizontal,
                SplitterWidth = 6, SplitterDistance = 250, Panel1MinSize = 140, Panel2MinSize = 140 };
            var all = new GroupBox { Text = "Все задачи", Dock = DockStyle.Fill };
            var commands = new Panel { Dock = DockStyle.Bottom, Height = 34 };
            var add = new Button { Text = "Добавить отмеченные ↓", Dock = DockStyle.Right, Width = 190 };
            commands.Controls.Add(add);
            table.Dock = DockStyle.Fill; all.Controls.Add(table); all.Controls.Add(commands); split.Panel1.Controls.Add(all);

            var removal = new Panel { Dock = DockStyle.Bottom, Height = 34 };
            var remove = new Button { Text = "Убрать отмеченные", Dock = DockStyle.Right, Width = 165 };
            var clear = new Button { Text = "Убрать все", Dock = DockStyle.Right, Width = 110 };
            removal.Controls.AddRange(new Control[] { remove, clear });
            selected.Dock = DockStyle.Fill; selected.Configure(false, false);
            selected.ProjectTree = table.ProjectTree; selected.HideColumn("Previous");
            selectionGroup.Controls.Add(selected); selectionGroup.Controls.Add(removal);
            split.Panel2.Controls.Add(selectionGroup); Controls.Add(split);
            AddMarked();
            add.Click += (s, e) => AddMarked();
            remove.Click += (s, e) => RemoveMarked(false);
            clear.Click += (s, e) => RemoveMarked(true);
        }

        /// <summary>Переносит все отмеченные кандидатуры, включая скрытые фильтрами, без дублей.</summary>
        private void AddMarked()
        {
            table.FinishEdit();
            var marked = table.CheckedItems.ToArray();
            var numbers = new HashSet<long>(assigned.Select(number));
            foreach (T row in marked)
                if (numbers.Add(number(row))) { assigned.Add(row); displayed.Add(copy(row)); }
            table.SetChecked(marked, false);
            RefreshSelected();
        }

        /// <summary>Удаляет отмеченные назначения либо все назначения, не меняя отметок кандидатов.</summary>
        /// <param name="all">Удалить все назначения независимо от отметок и фильтров.</param>
        private void RemoveMarked(bool all)
        {
            selected.FinishEdit();
            var remove = new HashSet<long>((all ? displayed : selected.CheckedItems).Select(number));
            assigned.RemoveAll(r => remove.Contains(number(r)));
            displayed.RemoveAll(r => remove.Contains(number(r)));
            RefreshSelected();
        }

        /// <summary>Обновляет вторую таблицу, оставляя её фильтры и независимые отметки.</summary>
        private void RefreshSelected()
        {
            selected.SetItems(displayed);
            selected.HideColumn("Previous");
            selectionGroup.Text = "Выбранные (" + assigned.Count + ")";
        }

        /// <summary>Завершает работу обеих таблиц и сохраняет их независимые раскладки.</summary>
        internal void PrepareToClose()
        {
            table.PrepareToClose();
            selected.PrepareToClose();
        }
    }

    /// <summary>Уточняющий фильтр одного столбца; изменяет только видимость данных.</summary>
    internal sealed class TaskColumnFilter : UnifiedWindowForm
    {
        /// <summary>Значения полного набора и локальные отметки, в том числе скрытые диапазоном.</summary>
        private readonly string[] values;
        /// <summary>Локальные отметки до подтверждения.</summary>
        private readonly HashSet<string> chosen;
        /// <summary>Тип диапазона.</summary>
        private readonly TaskFilterKind kind;
        /// <summary>При подтверждении исключает скрытые поиском или диапазоном значения.</summary>
        private readonly CheckBox clearHidden = new CheckBox { Text = "Снять отметки скрытых значений", AutoSize = true, Checked = true };
        /// <summary>Выбор логики И для фильтра по нескольким тегам.</summary>
        private readonly CheckBox allTags = new CheckBox { AutoSize = true };
        /// <summary>Поиск и текстовые границы для числовых полей.</summary>
        private readonly TextBox search = new TextBox(), from = new TextBox(), to = new TextBox();
        /// <summary>Границы дат в штатных контролах.</summary>
        private readonly StyledDateTimePicker dateFrom = new StyledDateTimePicker(), dateTo = new StyledDateTimePicker();
        /// <summary>Отдельные поля времени используются только для столбцов с временной отметкой.</summary>
        private readonly TextBox timeFrom = new TextBox(), timeTo = new TextBox();
        /// <summary>Разрешает точность до секунды, сохраняя обычный отбор по дням по умолчанию.</summary>
        private readonly CheckBox includeTime = new CheckBox { Text = "Учитывать время", AutoSize = true };
        /// <summary>Общий календарный диапазон даты или временной отметки.</summary>
        private bool CalendarRange => kind == TaskFilterKind.Date || kind == TaskFilterKind.Timestamp;
        /// <summary>Необязательные границы дат.</summary>
        private readonly CheckBox useFrom = new CheckBox(), useTo = new CheckBox();
        /// <summary>Отображаемые значения после текущего отбора.</summary>
        private readonly CheckedListBox list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        /// <summary>Подавляет события при заполнении списка.</summary>
        private bool filling;
        /// <summary>Подтверждённый критерий; null означает отсутствие ограничения.</summary>
        internal TaskColumnCriterion Filter { get; private set; }
        /// <summary>Текущая нижняя граница.</summary>
        private string From => CalendarRange ? DateBoundary(useFrom, dateFrom, timeFrom) : from.Text.Trim();
        /// <summary>Текущая верхняя граница.</summary>
        private string To => CalendarRange ? DateBoundary(useTo, dateTo, timeTo) : to.Text.Trim();

        /// <summary>Формирует границу по текущему режиму, оставляя проверку введённого времени общему критерию.</summary>
        /// <param name="check">Признак активной границы.</param>
        /// <param name="date">Календарное значение.</param>
        /// <param name="time">Текст времени в режиме точности.</param>
        private string DateBoundary(CheckBox check, StyledDateTimePicker date, TextBox time) =>
            !check.Checked ? "" : TaskTableRow.DateText(date.Value) +
                (kind == TaskFilterKind.Timestamp && includeTime.Checked ? " " + time.Text.Trim() : "");

        /// <summary>Восстанавливает предыдущее состояние и создаёт редактор границ соответствующего типа.</summary>
        /// <param name="title">Название столбца.</param>
        /// <param name="values">Уникальные значения полного набора.</param>
        /// <param name="previous">Предыдущий критерий либо null.</param>
        /// <param name="kind">Тип диапазона.</param>
        internal TaskColumnFilter(string title, string[] values, TaskColumnCriterion previous, TaskFilterKind kind)
        {
            this.kind = kind;
            if (kind == TaskFilterKind.Color) list.Tag = TaskFilterKind.Color;
            if (kind == TaskFilterKind.Tags)
            {
                list.FormattingEnabled = true;
                list.Format += (sender, args) => { if (args.ListItem is string tag && tag.Length == 0) args.Value = "(без тегов)"; };
            }
            this.values = values.OrderBy(v => v, Comparer<string>.Create(TaskTableControl.CompareValues)).ToArray();
            chosen = new HashSet<string>(values.Where(v => previous?.Chosen == null || previous.Chosen.Contains(v)),
                kind == TaskFilterKind.Tags ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            allTags.Checked = previous?.AllTags == true;
            Text = "Фильтр: " + title; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 440); MinimumSize = new Size(480, 350);
            Controls.Add(list); Controls.Add(CreateTop(previous)); Controls.Add(CreateBottom());
            search.TextChanged += (s, e) => Populate();
            from.TextChanged += (s, e) => Populate(); to.TextChanged += (s, e) => Populate();
            list.ItemCheck += (s, e) =>
            {
                if (filling) return;
                string v = (string)list.Items[e.Index];
                if (e.NewValue == CheckState.Checked) chosen.Add(v); else chosen.Remove(v);
            };
            Populate();
            Disposed += (s, e) => DisposeUnusedFields();
        }

        /// <summary>Создаёт поиск и диапазон с восстановлением сохранённого критерия.</summary>
        /// <param name="previous">Предыдущий критерий либо null.</param>
        private Panel CreateTop(TaskColumnCriterion previous)
        {
            bool range = kind == TaskFilterKind.Number || kind == TaskFilterKind.Predecessors || CalendarRange;
            bool timestamp = kind == TaskFilterKind.Timestamp;
            bool multiple = kind == TaskFilterKind.Tags || kind == TaskFilterKind.Predecessors;
            int groupHeight = timestamp ? 171 : range ? 111 : 79;
            var top = new Panel { Dock = DockStyle.Top, Width = ClientSize.Width, Height = groupHeight + (multiple ? 35 : 5) };
            var group = new GroupBox { Text = "Поиск и отбор значений", Bounds = new Rectangle(8, multiple ? 35 : 3, ClientSize.Width - 16, groupHeight - 3),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            group.Controls.Add(new Label { Text = "Поиск", Location = new Point(10, 23), AutoSize = true });
            search.AutoSize = false; search.SetBounds(75, 19, group.Width - 85, 25); search.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            group.Controls.Add(search);
            if (CalendarRange) ConfigureCalendarRange(group, previous);
            else if (range)
            {
                group.Controls.Add(new Label { Text = "От", Location = new Point(10, 55), AutoSize = true });
                group.Controls.Add(new Label { Text = "До", Location = new Point(228, 55), AutoSize = true });
                from.AutoSize = to.AutoSize = false;
                from.SetBounds(45, 51, 165, 25); to.SetBounds(263, 51, 165, 25);
                from.Text = previous?.From ?? ""; to.Text = previous?.To ?? "";
                group.Controls.AddRange(new Control[] { from, to });
            }
            clearHidden.Location = new Point(10, timestamp ? 141 : range ? 81 : 49);
            group.Controls.Add(clearHidden);
            top.Controls.Add(group);
            if (multiple)
                FilterLogicHelp.Add(top, allTags, kind == TaskFilterKind.Predecessors, new Point(12, 8));
            return top;
        }

        /// <summary>Создаёт команды выбора, отмены и применения критерия.</summary>
        private Panel CreateBottom()
        {
            var bottom = new Panel { Dock = DockStyle.Bottom, Width = ClientSize.Width, Height = 70 };
            var all = new Button { Text = "Все видимые", Location = new Point(8, 3), Size = new Size(145, 30) };
            var none = new Button { Text = "Снять видимые", Location = new Point(160, 3), Size = new Size(145, 30) };
            var reset = new Button { Text = "Сбросить", Location = new Point(312, 3), Size = new Size(145, 30) };
            var ok = new Button { Text = "Применить", Location = new Point(162, 36), Size = new Size(145, 30),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            var cancel = new Button { Text = "Отмена", Location = new Point(312, 36), Size = new Size(145, 30),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.Cancel };
            bottom.Controls.AddRange(new Control[] { all, none, reset, ok, cancel });
            all.Click += (s, e) => ChooseVisible(true); none.Click += (s, e) => ChooseVisible(false);
            reset.Click += (s, e) => { Filter = null; DialogResult = DialogResult.OK; Close(); };
            ok.Click += (s, e) => Confirm();
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            CancelButton = cancel;
            return bottom;
        }

        /// <summary>Освобождает редакторы, не добавленные в дерево контролов для выбранного типа фильтра.</summary>
        private void DisposeUnusedFields()
        {
            if (kind != TaskFilterKind.Number && kind != TaskFilterKind.Predecessors) { from.Dispose(); to.Dispose(); }
            if (!CalendarRange) { dateFrom.Dispose(); dateTo.Dispose(); useFrom.Dispose(); useTo.Dispose(); }
            if (kind != TaskFilterKind.Timestamp) { timeFrom.Dispose(); timeTo.Dispose(); includeTime.Dispose(); }
            if (kind != TaskFilterKind.Tags && kind != TaskFilterKind.Predecessors) allTags.Dispose();
        }

        /// <summary>Восстанавливает диапазон дат и, для временных отметок, независимую точность ввода.</summary>
        /// <param name="group">Контейнер поиска и отбора.</param>
        /// <param name="previous">Последний подтверждённый критерий.</param>
        private void ConfigureCalendarRange(Control group, TaskColumnCriterion previous)
        {
            var dates = values.Select(v => TaskColumnCriterion.TryTimestamp(v, out DateTime parsed) ? (DateTime?)parsed : null)
                .Where(d => d.HasValue).Select(d => d.Value).ToArray();
            ConfigureDate(group, useFrom, dateFrom, "От", 10, previous?.From, dates.Length == 0 ? DateTime.Today : dates.Min());
            ConfigureDate(group, useTo, dateTo, "До", 228, previous?.To, dates.Length == 0 ? DateTime.Today : dates.Max());
            if (kind != TaskFilterKind.Timestamp) return;
            includeTime.Location = new Point(10, 112);
            includeTime.Checked = previous?.IncludeTime == true;
            ConfigureTime(group, timeFrom, 64, previous?.From, "00:00:00");
            ConfigureTime(group, timeTo, 282, previous?.To, "23:59:59");
            group.Controls.Add(includeTime);
            includeTime.CheckedChanged += (s, e) => { UpdateTimeEditors(); Populate(); };
            UpdateTimeEditors();
        }

        /// <summary>Размещает короткое текстовое поле времени с проверкой формата при фильтрации.</summary>
        /// <param name="group">Контейнер диапазона.</param>
        /// <param name="time">Поле времени.</param>
        /// <param name="x">Горизонтальная координата под календарём.</param>
        /// <param name="saved">Ранее подтверждённая граница.</param>
        /// <param name="fallback">Время по умолчанию для данной границы.</param>
        private void ConfigureTime(Control group, TextBox time, int x, string saved, string fallback)
        {
            time.AutoSize = false; time.SetBounds(x, 81, 149, 25); time.MaxLength = 8;
            time.Text = saved != null && saved.Length == 19 ? saved.Substring(11) : fallback;
            group.Controls.Add(time);
            time.TextChanged += (s, e) => Populate();
        }

        /// <summary>Время доступно только для активной границы при включённой точности.</summary>
        private void UpdateTimeEditors()
        {
            timeFrom.Enabled = includeTime.Checked && useFrom.Checked;
            timeTo.Enabled = includeTime.Checked && useTo.Checked;
        }

        /// <summary>Размещает календарь в обычной панели и подключает немедленную актуализацию значений.</summary>
        /// <param name="parent">Панель диапазона.</param>
        /// <param name="check">Флажок использования границы.</param>
        /// <param name="picker">Штатный календарь.</param>
        /// <param name="label">Название границы.</param>
        /// <param name="x">Горизонтальное положение.</param>
        /// <param name="saved">Предыдущая граница.</param>
        /// <param name="fallback">Исходная дата из набора.</param>
        private void ConfigureDate(Control parent, CheckBox check, StyledDateTimePicker picker, string label,
            int x, string saved, DateTime fallback)
        {
            check.Text = label; check.SetBounds(x, 51, 54, 24);
            picker.SetBounds(x + 54, 51, 149, 24);
            picker.Format = DateTimePickerFormat.Custom; picker.CustomFormat = "dd.MM.yyyy";
            DateTime date;
            check.Checked = kind == TaskFilterKind.Timestamp ? TaskColumnCriterion.TryTimestamp(saved, out date) : TaskColumnCriterion.TryDate(saved, out date);
            DateTime selected = check.Checked ? date : fallback;
            picker.Value = selected < picker.MinDate ? picker.MinDate : selected > picker.MaxDate ? picker.MaxDate : selected;
            picker.Enabled = check.Checked;
            parent.Controls.AddRange(new Control[] { check, picker });
            using (var appearance = new ThemeControlAppearance()) appearance.SetDatePickerVisualHeight(picker, 25);
            check.CheckedChanged += (s, e) => { picker.Enabled = check.Checked; if (kind == TaskFilterKind.Timestamp) UpdateTimeEditors(); Populate(); };
            picker.ValueChanged += (s, e) => Populate();
        }

        /// <summary>Проверяет корректность границ до применения фильтра.</summary>
        private bool ValidRange() =>
            (From.Length == 0 || TaskColumnCriterion.ValidValue(From, kind)) &&
            (To.Length == 0 || TaskColumnCriterion.ValidValue(To, kind)) &&
            (From.Length == 0 || To.Length == 0 || TaskTableControl.CompareValues(From, To) <= 0);

        /// <summary>Подтверждает диапазон и независимый набор отметок.</summary>
        private void Confirm()
        {
            if (!ValidRange())
            {
                ThemedMessageBox.Show(this, kind == TaskFilterKind.Timestamp && includeTime.Checked
                    ? "Проверьте границы диапазона (от ≤ до) и формат времени ЧЧ:ММ:СС."
                    : "Проверьте границы диапазона (от ≤ до).");
                return;
            }
            var accepted = clearHidden.Checked ? list.Items.Cast<string>().Where(chosen.Contains).ToArray() : chosen.ToArray();
            bool allValues = accepted.Length == values.Length && !((kind == TaskFilterKind.Tags || kind == TaskFilterKind.Predecessors) && allTags.Checked);
            if (allValues && From.Length == 0 && To.Length == 0) Filter = null;
            else Filter = new TaskColumnCriterion { Kind = kind, From = From, To = To, AllTags = allTags.Checked, IncludeTime = includeTime.Checked,
                Chosen = allValues ? null : new HashSet<string>(accepted, kind == TaskFilterKind.Tags
                    ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal) };
            DialogResult = DialogResult.OK; Close();
        }

        /// <summary>Немедленно обновляет список по введённому поиску и границам, сохраняя скрытые отметки.</summary>
        private void Populate()
        {
            filling = true;
            try
            {
                list.BeginUpdate();
                list.Items.Clear();
                if (!ValidRange()) return;
                foreach (string v in values.Where(x => x.IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0 &&
                    TaskColumnCriterion.InRange(x, From, To, kind)))
                    list.Items.Add(v, chosen.Contains(v));
            }
            finally { list.EndUpdate(); filling = false; }
        }

        /// <summary>Изменяет отметки только видимых значений.</summary>
        private void ChooseVisible(bool value)
        {
            for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, value);
        }
    }
}
