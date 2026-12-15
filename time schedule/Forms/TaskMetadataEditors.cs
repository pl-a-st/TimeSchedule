using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Выбирает предшественников флажками штатной таблицы и показывает выбранные независимо от фильтрации.</summary>
    internal sealed class TaskPredecessorEditor : UnifiedWindowForm
    {
        /// <summary>Таблица только для выбора, без редактирования базы.</summary>
        private readonly TaskTableControl table = new TaskTableControl("TaskTable.predecessors.layout.txt");
        /// <summary>Подтверждённые номера в порядке исходных назначений и новых выборов.</summary>
        internal long[] Numbers { get; private set; }

        /// <summary>Открывает полный список задач, исключая саму задачу и её потомков.</summary>
        /// <param name="tasks">Полный согласованный снимок, не только задачи текущего фильтра календаря.</param>
        /// <param name="tree">Дерево для штатного фильтра проектов.</param>
        /// <param name="excludedRoots">Номера редактируемых задач, 0 для новой; их потомки тоже исключаются.</param>
        /// <param name="initial">Ранее назначенные номера.</param>
        internal TaskPredecessorEditor(IEnumerable<Task> tasks, TreeProjects tree, IEnumerable<long> excludedRoots, long[] initial)
        {
            Text = "Выбор предшественников";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Math.Min(1180, Screen.FromPoint(Control.MousePosition).WorkingArea.Width - 40),
                Math.Min(690, Screen.FromPoint(Control.MousePosition).WorkingArea.Height - 70));
            MinimumSize = new Size(720, 480);
            Numbers = initial.ToArray();
            var source = tasks.ToArray();
            var excluded = new HashSet<long>(excludedRoots);
            var children = source.SelectMany(t => t.Predecessors.Select(n => new KeyValuePair<long, long>(n, t.Number)))
                .ToLookup(p => p.Key, p => p.Value);
            var queue = new Queue<long>(excluded);
            while (queue.Count > 0)
                foreach (long child in children[queue.Dequeue()])
                    if (excluded.Add(child)) queue.Enqueue(child);
            var rows = source.Where(t => !excluded.Contains(t.Number)).Select(TaskTableRow.FromTask).ToArray();
            foreach (var row in rows) row.Checked = initial.Contains(row.Original.Number);
            var top = new Panel { Dock = DockStyle.Top, Height = 55 };
            var label = new Label { Text = "Найти задачу:", AutoSize = true, Location = new Point(12, 12) };
            var search = new TextBox { Location = new Point(110, 9), Width = 380 };
            var tip = new Label { Text = "«Добавить отмеченные» переносит все отмеченные задачи, в том числе скрытые.", AutoSize = true,
                Location = new Point(12, 35) };
            top.Controls.AddRange(new Control[] { label, search, tip });
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 44 };
            var ok = new Button { Text = "Применить выбор", Dock = DockStyle.Right, Width = 155 };
            var cancel = new Button { Text = "Отмена", Dock = DockStyle.Right, Width = 110, DialogResult = DialogResult.Cancel };
            bottom.Controls.AddRange(new Control[] { ok, cancel });
            table.Dock = DockStyle.Fill;
            table.Configure(false, false);
            table.ProjectTree = tree;
            table.PredecessorFilterSource = () => source.Select(TaskTableRow.FromTask);
            table.ExternalFilter = r => r.Original.Number.ToString().Contains(search.Text) ||
                r.Original.Name.IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0;
            search.TextChanged += (s, e) => table.ApplyFilters();
            table.SetItems(rows);
            var selection = new PredecessorSelectionPanel<TaskTableRow>(table,
                new TaskTableControl("TaskTable.selectedPredecessors.layout.txt"), r => r.Original.Number, r => TaskTableRow.FromTask(r.Original));
            ok.Click += (s, e) =>
            {
                var selected = selection.SelectedItems.Select(r => r.Original.Number).ToArray();
                Numbers = initial.Where(selected.Contains).Concat(selected.Where(n => !initial.Contains(n))).ToArray();
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(selection); Controls.Add(top); Controls.Add(bottom);
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            AcceptButton = ok; CancelButton = cancel;
            FormClosing += (s, e) => selection.PrepareToClose();
        }
    }

    /// <summary>Согласует включение новых тегов из подтверждаемого пакета Excel без самостоятельной записи.</summary>
    internal sealed class ImportTagApprovalForm : UnifiedWindowForm
    {
        /// <summary>Новые теги, ещё не внесённые в справочник.</summary>
        private readonly CheckedListBox tags = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        /// <summary>Только явно подтверждённые значения в исходном порядке.</summary>
        internal string[] Approved => tags.CheckedItems.Cast<string>().ToArray();

        /// <summary>Предлагает согласовать новые назначения одним списком.</summary>
        /// <param name="values">Уникальные отсутствующие в справочнике значения.</param>
        internal ImportTagApprovalForm(IEnumerable<string> values)
        {
            Text = "Новые теги из Excel"; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(540, 410); MinimumSize = new Size(450, 320);
            var explanation = new Label { Dock = DockStyle.Top, Height = 62,
                Text = "Отмеченные теги будут добавлены в справочник вместе с импортом задач. " +
                "Неотмеченные не назначаются. Отмена возвращает к черновику без изменений." };
            foreach (string value in values) tags.Items.Add(value, true);
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 42 };
            var all = new Button { Text = "Выбрать все", Dock = DockStyle.Left, Width = 110 };
            var none = new Button { Text = "Снять все", Dock = DockStyle.Left, Width = 105 };
            var ok = new Button { Text = "Продолжить", Dock = DockStyle.Right, Width = 125, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Отмена", Dock = DockStyle.Right, Width = 95, DialogResult = DialogResult.Cancel };
            all.Click += (s, e) => MarkAll(true); none.Click += (s, e) => MarkAll(false);
            bottom.Controls.AddRange(new Control[] { all, none, ok, cancel });
            Controls.Add(tags); Controls.Add(explanation); Controls.Add(bottom);
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            AcceptButton = ok; CancelButton = cancel;
        }

        /// <summary>Меняет только отметки окна согласования.</summary>
        /// <param name="value">Установить или снять все отметки.</param>
        private void MarkAll(bool value)
        {
            for (int i = 0; i < tags.Items.Count; i++) tags.SetItemChecked(i, value);
        }
    }

    /// <summary>Назначает только значения общего справочника; порядок хранится в независимом черновике задачи.</summary>
    internal sealed class TaskTagsEditor : UnifiedWindowForm
    {
        /// <summary>Путь именно того проекта, в котором открыт редактор.</summary>
        private readonly string file;
        /// <summary>Комбобокс поиска по общему справочнику.</summary>
        private readonly ComboBox search = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
        /// <summary>Упорядоченные назначения текущего черновика.</summary>
        private readonly ListBox assigned = new ListBox();
        /// <summary>Актуальные канонические имена тегов.</summary>
        private string[] catalog;
        /// <summary>Выбор удаления вместо добавления при групповой операции.</summary>
        private readonly RadioButton removeGroup = new RadioButton { Text = "Удалить выбранные теги", AutoSize = true };
        /// <summary>Уведомляет владельца о независимой публикации справочника.</summary>
        private readonly Action<ListTasks, ListTasks, string, string> catalogChanged;
        /// <summary>Подтверждённый список в заданном порядке.</summary>
        internal string[] Tags { get; private set; }
        /// <summary>Групповая команда удаления, а не назначения.</summary>
        internal bool RemoveFromGroup => removeGroup.Checked;

        /// <summary>Открывает независимый редактор одной задачи или операцию над отмеченной группой.</summary>
        /// <param name="file">Абсолютный путь файла задач проекта.</param>
        /// <param name="initial">Начальные назначения; для группы — пустой набор операции.</param>
        /// <param name="editable">Разрешить изменение назначений и создание записи справочника.</param>
        /// <param name="group">Групповое добавление или удаление без замены прежнего списка.</param>
        /// <param name="catalogChanged">Уведомление о глобальной правке; null запрещает её в этом контексте.</param>
        internal TaskTagsEditor(string file, IEnumerable<string> initial, bool editable, bool group = false, Action<ListTasks, ListTasks, string, string> catalogChanged = null)
        {
            this.file = file; this.catalogChanged = catalogChanged; Tags = TaskMetadata.NormalizeTags(initial);
            catalog = TaskStore.ReadTagCatalog(file);
            Text = group ? "Теги выбранных задач" : "Теги задачи";
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(545, 340);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            var caption = new Label { Text = "Поиск в справочнике тегов проекта", Location = new Point(12, 10), AutoSize = true };
            search.SetBounds(12, 32, 304, 25);
            var manage = ButtonAt("Справочник тегов…", 322, 30, 210, 28, (s, e) => OpenCatalog());
            var add = ButtonAt(group ? "Выбрать тег для операции" : "Назначить выбранный", 12, 65, 304, 29, (s, e) => AssignTag());
            var message = new Label { Text = group ? "Теги для групповой операции:" : "Назначенные теги (первый — основной):",
                Location = new Point(12, 103), AutoSize = true };
            assigned.SetBounds(12, 125, 382, 137);
            assigned.Items.AddRange(Tags.Select(Canonical).Cast<object>().ToArray());
            var up = ButtonAt("Выше ↑", 402, 125, 130, 29, (s, e) => MoveTag(-1));
            var down = ButtonAt("Ниже ↓", 402, 159, 130, 29, (s, e) => MoveTag(1));
            var main = ButtonAt("Основным", 402, 193, 130, 29, (s, e) => MoveTag(-assigned.SelectedIndex));
            var remove = ButtonAt("Убрать", 402, 227, 130, 29, (s, e) =>
            { if (assigned.SelectedIndex >= 0) assigned.Items.RemoveAt(assigned.SelectedIndex); });
            var addGroup = new RadioButton { Text = "Добавить выбранные теги", AutoSize = true, Checked = true, Location = new Point(12, 270) };
            removeGroup.Location = new Point(235, 270);
            var ok = ButtonAt(editable ? "Применить" : "Закрыть", 292, 303, 115, 29, (s, e) =>
            {
                Tags = assigned.Items.Cast<string>().ToArray();
                DialogResult = editable ? DialogResult.OK : DialogResult.Cancel; Close();
            });
            var cancel = ButtonAt("Отмена", 417, 303, 115, 29, (s, e) => { DialogResult = DialogResult.Cancel; Close(); });
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            Controls.AddRange(new Control[] { caption, search, manage, add, message, assigned, up, down, main, remove,
                addGroup, removeGroup, ok, cancel });
            addGroup.Visible = removeGroup.Visible = group;
            up.Visible = down.Visible = main.Visible = !group;
            search.Enabled = manage.Enabled = add.Enabled = up.Enabled = down.Enabled = main.Enabled = remove.Enabled = editable;
            cancel.Visible = editable;
            CancelButton = cancel;
            FillSearch("");
            if (assigned.Items.Count > 0) assigned.SelectedIndex = 0;
        }

        /// <summary>Создаёт стандартную тематическую кнопку с локальным обработчиком.</summary>
        /// <param name="text">Надпись кнопки.</param>
        /// <param name="x">Левая координата.</param>
        /// <param name="y">Верхняя координата.</param>
        /// <param name="width">Ширина.</param>
        /// <param name="height">Высота.</param>
        /// <param name="handler">Команда кнопки.</param>
        internal static Button ButtonAt(string text, int x, int y, int width, int height, EventHandler handler)
        {
            var button = new Button { Text = text, Bounds = new Rectangle(x, y, width, height) };
            button.Click += handler; return button;
        }

        /// <summary>Возвращает точное написание из справочника; старые назначения доступны даже при различии регистра.</summary>
        private string Canonical(string tag) => catalog.FirstOrDefault(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) ?? tag;

        /// <summary>Обновляет выпадающий список и штатное автодополнение по существующим значениям.</summary>
        private void FillSearch(string selected)
        {
            search.AutoCompleteMode = AutoCompleteMode.None;
            search.Items.Clear();
            search.Items.AddRange(catalog.OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).Cast<object>().ToArray());
            search.AutoCompleteSource = AutoCompleteSource.ListItems;
            search.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            search.Text = selected;
        }

        /// <summary>Назначает лишь найденное значение; свободный ввод не создаёт тег автоматически.</summary>
        private void AssignTag()
        {
            string key = TaskMetadata.NormalizeTags(new[] { search.Text }).FirstOrDefault();
            string tag = catalog.FirstOrDefault(t => string.Equals(t, key, StringComparison.OrdinalIgnoreCase));
            if (tag == null)
            { ThemedMessageBox.Show(this, "Выберите существующий тег. Для нового откройте «Справочник тегов…»."); return; }
            int index = assigned.Items.Cast<string>().ToList().FindIndex(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
            if (index < 0) index = assigned.Items.Add(tag);
            assigned.SelectedIndex = index; search.Text = "";
        }

        /// <summary>Открывает единственное окно управления общим справочником.</summary>
        private void OpenCatalog()
        {
            using (var dialog = new TaskTagCatalogForm(file, catalog, search.Text, catalogChanged != null, ApplyCatalogPublication))
                dialog.ShowDialog(this);
        }

        /// <summary>Согласует локальный черновик с независимо опубликованной правкой общего справочника.</summary>
        /// <param name="before">Снимок перед подтверждённым изменением; null для добавления.</param>
        /// <param name="after">Опубликованный снимок.</param>
        /// <param name="oldTag">Прежнее название либо null для добавления.</param>
        /// <param name="newTag">Новое название либо null для удаления.</param>
        private void ApplyCatalogPublication(ListTasks before, ListTasks after, string oldTag, string newTag)
        {
            if (oldTag != null)
            {
                Tags = TaskMetadata.ReplaceTag(Tags, oldTag, newTag);
                var draft = TaskMetadata.ReplaceTag(assigned.Items.Cast<string>(), oldTag, newTag);
                assigned.Items.Clear(); assigned.Items.AddRange(draft.Cast<object>().ToArray());
                catalogChanged?.Invoke(before, after, oldTag, newTag);
            }
            catalog = after.TagCatalog.ToArray();
            FillSearch(newTag ?? "");
        }

        /// <summary>Перемещает выделенный элемент без изменения остальных назначений.</summary>
        /// <param name="offset">Смещение относительно текущей позиции.</param>
        private void MoveTag(int offset)
        {
            int index = assigned.SelectedIndex, target = index + offset;
            if (index < 0 || target < 0 || target >= assigned.Items.Count || target == index) return;
            object tag = assigned.Items[index]; assigned.Items.RemoveAt(index); assigned.Items.Insert(target, tag);
            assigned.SelectedIndex = target;
        }
    }

    /// <summary>Единственное окно управления общим справочником тегов конкретного проекта.</summary>
    internal sealed class TaskTagCatalogForm : UnifiedWindowForm
    {
        /// <summary>Физический путь проекта, не зависит от текущей карточки.</summary>
        private readonly string file;
        /// <summary>Поиск по текущему справочнику.</summary>
        private readonly TextBox search = new TextBox();
        /// <summary>Канонический список для выбора записи.</summary>
        private readonly ListBox list = new ListBox();
        /// <summary>Актуальный справочник после каждой публикации.</summary>
        private string[] catalog;
        /// <summary>Сообщает владельцу о публикации, даже если его черновик позже отменят.</summary>
        private readonly Action<ListTasks, ListTasks, string, string> publishedChange;

        /// <summary>Открывает управление записями без изменения назначений черновика.</summary>
        /// <param name="file">Абсолютный путь файла задач.</param>
        /// <param name="catalog">Актуальные значения справочника.</param>
        /// <param name="initial">Начальное условие поиска.</param>
        /// <param name="allowGlobalChange">Разрешение глобальных правок в контексте с согласованием версий.</param>
        /// <param name="publishedChange">Уведомление о каждой успешной публикации.</param>
        internal TaskTagCatalogForm(string file, string[] catalog, string initial, bool allowGlobalChange,
            Action<ListTasks, ListTasks, string, string> publishedChange)
        {
            this.file = file; this.catalog = catalog; this.publishedChange = publishedChange;
            Text = "Справочник тегов"; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(545, 365); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            var caption = new Label { Text = "Поиск по справочнику", Location = new Point(12, 10), AutoSize = true };
            search.SetBounds(12, 32, 520, 25);
            list.SetBounds(12, 68, 362, 245);
            var create = TaskTagsEditor.ButtonAt("Добавить", 384, 68, 148, 32, (s, e) => CreateTag());
            var rename = TaskTagsEditor.ButtonAt("Переименовать", 384, 107, 148, 32, (s, e) => ChangeTag(false));
            var delete = TaskTagsEditor.ButtonAt("Удалить", 384, 146, 148, 32, (s, e) => ChangeTag(true));
            rename.Enabled = delete.Enabled = allowGlobalChange;
            var notice = new Label { Location = new Point(384, 187), Size = new Size(148, 126),
                Text = allowGlobalChange ? "Изменения справочника сохраняются сразу после подтверждения." :
                    "Для переименования или удаления откройте справочник из карточки или списка задач." };
            var close = TaskTagsEditor.ButtonAt("Закрыть", 417, 326, 115, 29, (s, e) => Close());
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(close, ButtonColorRole.Accent);
            Controls.AddRange(new Control[] { caption, search, list, create, rename, delete, notice, close });
            search.TextChanged += (s, e) => PopulateList(null);
            search.Text = initial ?? ""; PopulateList(initial);
            CancelButton = close;
        }

        /// <summary>Показывает актуальные имена с учётом поиска, не меняя назначения.</summary>
        private void PopulateList(string selected)
        {
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                list.Items.AddRange(catalog.Where(t => t.IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    .OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).Cast<object>().ToArray());
                if (selected != null) list.SelectedItem = selected;
                if (list.SelectedIndex < 0 && list.Items.Count != 0) list.SelectedIndex = 0;
            }
            finally { list.EndUpdate(); }
        }

        /// <summary>После подтверждённой операции показывает новый полный справочник.</summary>
        private void RefreshList(string selected)
        {
            search.Text = "";
            PopulateList(selected);
        }

        /// <summary>Явно публикует новый тег независимо от сохранения самой задачи.</summary>
        private void CreateTag()
        {
            using (var dialog = new fmInpootText())
            {
                dialog.Text = "Добавление тега в справочник";
                dialog.GetLabel().Text = "Наименование тега:";
                dialog.GetTextBox().Text = search.Text;
                dialog.GetBtnYes().Text = "Добавить";
                dialog.ShowDialog(this);
                if (dialog.ChoiceIsMade != ChoiceIsMade.yes) return;
                string tag = TaskMetadata.NormalizeTags(new[] { dialog.GetTextBox().Text }).FirstOrDefault();
                if (tag == null) { ThemedMessageBox.Show(this, "Наименование тега не может быть пустым."); return; }
                bool published = false;
                try
                {
                    ListTasks result = TaskStore.Update(file, current => current.MergeTagCatalog(new[] { tag }),
                        new Dictionary<long, string>());
                    published = true;
                    catalog = result.TagCatalog.ToArray();
                    RefreshList(tag);
                    publishedChange(null, result, null, tag);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                    ex is ArgumentException || ex is InvalidOperationException || ex is System.Runtime.Serialization.SerializationException)
                {
                    System.Diagnostics.Trace.WriteLine("TimeSchedule tag catalog: " + ex);
                    ThemedMessageBox.Show(this, (published ? "Тег сохранён, но не удалось обновить редактор: " : "Не удалось добавить тег: ") + ex.Message);
                }
            }
        }

        /// <summary>Подтверждает изменение справочника и всех назначений под общей блокировкой.</summary>
        /// <param name="delete">Удаление вместо переименования.</param>
        private void ChangeTag(bool delete)
        {
            string oldTag = list.SelectedItem as string;
            if (oldTag == null) { ThemedMessageBox.Show(this, "Выберите тег в справочнике."); return; }
            bool published = false;
            try
            {
                string newTag = null;
                if (!delete)
                {
                    using (var dialog = new fmInpootText())
                    {
                        dialog.Text = "Переименование тега";
                        dialog.GetLabel().Text = "Новое наименование:";
                        dialog.GetTextBox().Text = oldTag;
                        dialog.GetBtnYes().Text = "Переименовать";
                        dialog.ShowDialog(this);
                        if (dialog.ChoiceIsMade != ChoiceIsMade.yes) return;
                        newTag = TaskMetadata.NormalizeTags(new[] { dialog.GetTextBox().Text }).FirstOrDefault();
                        if (newTag == null) { ThemedMessageBox.Show(this, "Укажите непустое название."); return; }
                        if (newTag == oldTag) return;
                    }
                }
                ListTasks before = TaskStore.Read(file);
                if (newTag != null && before.TagCatalog.Any(t => string.Equals(t, newTag, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(t, oldTag, StringComparison.OrdinalIgnoreCase)))
                { ThemedMessageBox.Show(this, "Тег с таким именем уже существует."); return; }
                int count = before.Tasks.Count(t => t.Tags.Contains(oldTag, StringComparer.OrdinalIgnoreCase));
                string action = delete ? "Удалить тег «" + oldTag + "»" : "Переименовать «" + oldTag + "» в «" + newTag + "»";
                if (ThemedMessageBox.Show(this, action + " во всём проекте? Затронуто задач: " + count +
                    ". Изменение справочника сохраняется независимо от отмены карточки.", "Справочник тегов",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                ListTasks after = TaskStore.ChangeTagCatalog(file, before, oldTag, newTag);
                published = true;
                catalog = after.TagCatalog.ToArray();
                RefreshList(newTag ?? "");
                publishedChange(before, after, oldTag, newTag);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is System.Runtime.Serialization.SerializationException)
            {
                System.Diagnostics.Trace.WriteLine("TimeSchedule tag catalog: " + ex);
                ThemedMessageBox.Show(this, (published ? "Справочник сохранён, но обновить окно не удалось. Переоткройте его: " :
                    "Не удалось подтвердить изменение справочника: ") + ex.Message);
            }
        }

    }

    /// <summary>Просмотр и редактирование одного многострочного комментария без записи до подтверждения задачи.</summary>
    internal sealed class TaskCommentEditor : UnifiedWindowForm
    {
        /// <summary>Контрол редактируемого черновика.</summary>
        private readonly TextBox editor;
        /// <summary>Подтверждённый исходный текст.</summary>
        internal string Comment { get; private set; }

        /// <summary>Открывает отдельное окно с сохранением исходного комментария при отмене.</summary>
        /// <param name="initial">Текст до редактирования.</param>
        /// <param name="editable">Разрешено ли редактирование.</param>
        internal TaskCommentEditor(string initial, bool editable)
        {
            Comment = initial ?? "";
            Text = "Комментарий задачи"; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(570, 360); MinimumSize = new Size(440, 275);
            editor = new TextBox { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
                Text = Comment, ReadOnly = !editable, Dock = DockStyle.Fill };
            string shown = editor.Text;
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(6) };
            var append = new Button { Text = "Добавить запись", Dock = DockStyle.Left, Width = 145, Enabled = editable };
            var ok = new Button { Text = editable ? "Применить" : "Закрыть", Dock = DockStyle.Right, Width = 115 };
            var cancel = new Button { Text = "Отмена", Dock = DockStyle.Right, Width = 100, DialogResult = DialogResult.Cancel, Visible = editable };
            append.Click += (s, e) =>
            {
                editor.AppendText((editor.TextLength == 0 ? "" : Environment.NewLine + Environment.NewLine) +
                    DateTime.Now.ToString("dd.MM.yyyy HH:mm") + " — " + Environment.UserDomainName + "\\" +
                    Environment.UserName + Environment.NewLine);
                editor.Focus();
            };
            ok.Click += (s, e) =>
            {
                if (editable) { if (editor.Text != shown) Comment = editor.Text; DialogResult = DialogResult.OK; }
                else DialogResult = DialogResult.Cancel;
                Close();
            };
            using (var appearance = new ThemeControlAppearance()) appearance.SetButtonColorRole(ok, ButtonColorRole.Accent);
            bottom.Controls.AddRange(new Control[] { append, ok, cancel });
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) }; body.Controls.Add(editor);
            Controls.Add(body); Controls.Add(bottom); CancelButton = cancel;
        }
    }
}
