using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Тип сравнения границ фильтра.</summary>
    internal enum TaskFilterKind { Text, Number, Date, Color }

    /// <summary>Независимые ограничения по значениям и диапазону; сохраняются при повторном открытии фильтра.</summary>
    internal sealed class TaskColumnCriterion
    {
        /// <summary>Отмеченные значения; null означает все значения, включая новые.</summary>
        internal HashSet<string> Chosen;
        /// <summary>Нижняя и верхняя границы; пустое значение означает отсутствие границы.</summary>
        internal string From, To;
        /// <summary>Тип проверки границ.</summary>
        internal TaskFilterKind Kind;

        /// <summary>Проверяет попадание значения и в выбранный набор, и в диапазон.</summary>
        internal bool Matches(string value) => (Chosen == null || Chosen.Contains(value)) && InRange(value, From, To, Kind);

        /// <summary>Проверяет диапазон только для корректных чисел или дат соответствующего типа.</summary>
        /// <param name="value">Проверяемое содержимое столбца.</param>
        /// <param name="from">Нижняя граница или пустая строка.</param>
        /// <param name="to">Верхняя граница или пустая строка.</param>
        /// <param name="kind">Тип значения.</param>
        internal static bool InRange(string value, string from, string to, TaskFilterKind kind)
        {
            if (string.IsNullOrEmpty(from) && string.IsNullOrEmpty(to)) return true;
            if (!ValidValue(value, kind)) return false;
            return (string.IsNullOrEmpty(from) || TaskTableControl.CompareValues(value, from) >= 0) &&
                (string.IsNullOrEmpty(to) || TaskTableControl.CompareValues(value, to) <= 0);
        }

        /// <summary>Проверяет значение согласно типу столбца, не сравнивая ошибочный текст как дату.</summary>
        internal static bool ValidValue(string value, TaskFilterKind kind)
        {
            if (kind == TaskFilterKind.Number) return long.TryParse(value, out _);
            if (kind == TaskFilterKind.Date) return TryDate(value, out _);
            return true;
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

    /// <summary>Уточняющий фильтр одного столбца; изменяет только видимость данных.</summary>
    internal sealed class TaskColumnFilter : UnifiedWindowForm
    {
        /// <summary>Значения полного набора и локальные отметки, в том числе скрытые диапазоном.</summary>
        private readonly string[] values;
        /// <summary>Локальные отметки до подтверждения.</summary>
        private readonly HashSet<string> chosen;
        /// <summary>Тип диапазона.</summary>
        private readonly TaskFilterKind kind;
        /// <summary>Поиск и текстовые границы для числовых полей.</summary>
        private readonly TextBox search = new TextBox(), from = new TextBox(), to = new TextBox();
        /// <summary>Границы дат в штатных контролах.</summary>
        private readonly StyledDateTimePicker dateFrom = new StyledDateTimePicker(), dateTo = new StyledDateTimePicker();
        /// <summary>Необязательные границы дат.</summary>
        private readonly CheckBox useFrom = new CheckBox(), useTo = new CheckBox();
        /// <summary>Отображаемые значения после текущего отбора.</summary>
        private readonly CheckedListBox list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        /// <summary>Подавляет события при заполнении списка.</summary>
        private bool filling;
        /// <summary>Подтверждённый критерий; null означает отсутствие ограничения.</summary>
        internal TaskColumnCriterion Filter { get; private set; }
        /// <summary>Текущая нижняя граница.</summary>
        private string From => kind == TaskFilterKind.Date ? (useFrom.Checked ? TaskTableRow.DateText(dateFrom.Value) : "") : from.Text.Trim();
        /// <summary>Текущая верхняя граница.</summary>
        private string To => kind == TaskFilterKind.Date ? (useTo.Checked ? TaskTableRow.DateText(dateTo.Value) : "") : to.Text.Trim();

        /// <summary>Восстанавливает предыдущее состояние и создаёт редактор границ соответствующего типа.</summary>
        /// <param name="title">Название столбца.</param>
        /// <param name="values">Уникальные значения полного набора.</param>
        /// <param name="previous">Предыдущий критерий либо null.</param>
        /// <param name="kind">Тип диапазона.</param>
        internal TaskColumnFilter(string title, string[] values, TaskColumnCriterion previous, TaskFilterKind kind)
        {
            this.kind = kind;
            if (kind == TaskFilterKind.Color) list.Tag = TaskFilterKind.Color;
            this.values = values.OrderBy(v => v, Comparer<string>.Create(TaskTableControl.CompareValues)).ToArray();
            chosen = new HashSet<string>(values.Where(v => previous?.Chosen == null || previous.Chosen.Contains(v)));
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
            var top = new Panel { Dock = DockStyle.Top, Width = ClientSize.Width, Height = kind == TaskFilterKind.Number || kind == TaskFilterKind.Date ? 72 : 36 };
            top.Controls.Add(new Label { Text = "Поиск", Location = new Point(10, 8), AutoSize = true });
            search.AutoSize = false; search.SetBounds(75, 5, 392, 25); search.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            top.Controls.Add(search);
            if (kind == TaskFilterKind.Date)
            {
                var dates = this.values.Where(v => TaskColumnCriterion.TryDate(v, out _))
                    .Select(v => DateTime.ParseExact(v, "dd.MM.yyyy", CultureInfo.InvariantCulture)).ToArray();
                DateTime lower = dates.Length == 0 ? DateTime.Today : dates.Min();
                DateTime upper = dates.Length == 0 ? DateTime.Today : dates.Max();
                ConfigureDate(top, useFrom, dateFrom, "От", 10, previous?.From, lower);
                ConfigureDate(top, useTo, dateTo, "До", 235, previous?.To, upper);
            }
            else if (kind == TaskFilterKind.Number)
            {
                top.Controls.Add(new Label { Text = "От", Location = new Point(10, 43), AutoSize = true });
                top.Controls.Add(new Label { Text = "До", Location = new Point(235, 43), AutoSize = true });
                from.AutoSize = to.AutoSize = false;
                from.SetBounds(45, 39, 165, 25); to.SetBounds(270, 39, 165, 25);
                from.Text = previous?.From ?? ""; to.Text = previous?.To ?? "";
                top.Controls.AddRange(new Control[] { from, to });
            }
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
            if (kind != TaskFilterKind.Number) { from.Dispose(); to.Dispose(); }
            if (kind != TaskFilterKind.Date) { dateFrom.Dispose(); dateTo.Dispose(); useFrom.Dispose(); useTo.Dispose(); }
        }

        /// <summary>Размещает календарь в обычной панели и подключает немедленную актуализацию значений.</summary>
        /// <param name="parent">Панель диапазона.</param>
        /// <param name="check">Флажок использования границы.</param>
        /// <param name="picker">Штатный календарь.</param>
        /// <param name="label">Название границы.</param>
        /// <param name="x">Горизонтальное положение.</param>
        /// <param name="saved">Предыдущая граница.</param>
        /// <param name="fallback">Исходная дата из набора.</param>
        private void ConfigureDate(Panel parent, CheckBox check, StyledDateTimePicker picker, string label,
            int x, string saved, DateTime fallback)
        {
            check.Text = label; check.SetBounds(x, 39, 54, 24);
            picker.SetBounds(x + 58, 39, 157, 24);
            picker.Format = DateTimePickerFormat.Custom; picker.CustomFormat = "dd.MM.yyyy";
            DateTime date;
            check.Checked = TaskColumnCriterion.TryDate(saved, out date);
            picker.Value = check.Checked ? date : fallback; picker.Enabled = check.Checked;
            parent.Controls.AddRange(new Control[] { check, picker });
            using (var appearance = new ThemeControlAppearance()) appearance.SetDatePickerVisualHeight(picker, 25);
            check.CheckedChanged += (s, e) => { picker.Enabled = check.Checked; Populate(); };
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
            if (!ValidRange()) { ThemedMessageBox.Show(this, "Проверьте границы диапазона (от ≤ до)."); return; }
            var accepted = list.Items.Cast<string>().Where(chosen.Contains).ToArray();
            bool allValues = accepted.Length == values.Length;
            if (allValues && From.Length == 0 && To.Length == 0) Filter = null;
            else Filter = new TaskColumnCriterion { Kind = kind, From = From, To = To,
                Chosen = allValues ? null : new HashSet<string>(accepted) };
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
