using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Редактирует пакет Excel на общей таблице и подтверждает точный план изменений.</summary>
    public partial class fmExcelImport : UnifiedWindowForm
    {
        /// <summary>Хранилище, выбранное при открытии.</summary>
        private readonly string taskFile;
        /// <summary>Текущая книга без COM-объектов.</summary>
        private ExcelImportSheet sheet;
        /// <summary>Имя читаемой книги.</summary>
        private string fileName;
        /// <summary>Текущая раскладка; имя листа может быть временно переопределено для выбранной книги.</summary>
        private ExcelMapping mapping;
        /// <summary>Имена рабочих листов, доступны даже если раскладка пока не выбрана.</summary>
        private string[] sheetNames = Array.Empty<string>();
        /// <summary>Согласованный снимок задач и исполнителей для предпросмотра.</summary>
        private ListTasks snapshot;
        /// <summary>Справочник того же снимка.</summary>
        private ListPersons people;
        /// <summary>Календарь и общее дерево выбранного хранилища.</summary>
        private BatchSettings settings;
        /// <summary>Проверенный план текущего черновика.</summary>
        private TaskTablePlan plan;
        /// <summary>Проверка всех строк с учётом флажков, независимо от фильтров.</summary>
        private TaskTablePlan previewPlan;
        /// <summary>Удалённые строки текущего листа: ключи для корректной отвязки, не часть таблицы или пакета записи.</summary>
        private readonly List<TaskTableRow> removedRows = new List<TaskTableRow>();
        /// <summary>Кооперативная отмена чтения.</summary>
        private CancellationTokenSource cancellation;
        /// <summary>Закрытие отложено до освобождения Excel.</summary>
        private bool closePending;
        /// <summary>Подавляет событие выбора листа при заполнении.</summary>
        private bool populating;
        /// <summary>Повторное подтверждение после неопределённой публикации запрещено.</summary>
        private bool attempted;
        /// <summary>Отложенная проверка после окончания редактирования грида.</summary>
        private bool previewPending;
        /// <summary>После первого заполненного листа размер подбирается один раз, не при последующих изменениях.</summary>
        private bool fittedLoadedSheet;
        /// <summary>Исходный цвет новой задачи.</summary>
        private readonly Color taskColor;
        /// <summary>Календарь требуется перечитать даже при неопределённом исходе.</summary>
        internal bool NeedsRefresh { get; private set; }

        /// <summary>Создаёт форму в Designer и подключает общую таблицу.</summary>
        public fmExcelImport()
        {
            InitializeComponent();
            table.Configure(true, true);
            table.Edited += Edited;
            table.FiltersApplied += (s, e) => UpdateScope();
            table.EditRequested += ApplyEdit;
            table.SpecialEdit += (field, rows) => EditSpecialFor(rows, field);
        }

        /// <summary>Фиксирует физическое хранилище и штатный цвет новой задачи.</summary>
        internal fmExcelImport(string file, Color color) : this()
        {
            taskFile = Path.GetFullPath(file); taskColor = color;
            lblFile.Text = "Хранилище: " + Path.GetDirectoryName(taskFile);
            var store = ExcelMappingStore.Load();
            mapping = store.Last(false); ReloadMappings(store);
            if (store.Warning != null) lblStatus.Text = store.Warning;
        }

        /// <summary>Подбирает исходный размер окна по восстановленной схеме столбцов.</summary>
        /// <param name="e">Данные события первого показа.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            table?.FitInitialWindow(this);
        }

        /// <summary>Выбирает книгу; прежний неподтверждённый пакет заменяется только явно.</summary>
        private async void ChooseFile(object sender, EventArgs e)
        {
            if (!CanDiscard()) return;
            using (var dialog = new fmFolderChoice { Text = "Открыть книгу Excel", FilePattern = "*.xlsx;*.xlsm",
                InitialDirectory = string.IsNullOrEmpty(fileName) ? null : Path.GetDirectoryName(fileName) })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || Maintenance.ShutdownRequested) return;
                fileName = dialog.SelectedFilePath;
            }
            await LoadSheet(0, true);
        }

        /// <summary>Читает лист и согласованный снимок модели вне UI-потока.</summary>
        /// <param name="index">Индекс стандартного листа; для профиля выбирается имя.</param>
        /// <param name="newFile">Перечитать метаданные новой книги.</param>
        private async System.Threading.Tasks.Task LoadSheet(int index, bool newFile = false)
        {
            if (cancellation != null || attempted || Maintenance.ShutdownRequested) return;
            BeginWork("Чтение Excel…");
            sheet = null; snapshot = null; settings = null; removedRows.Clear(); table.SetItems(Array.Empty<TaskTableRow>());
            if (newFile)
            {
                sheetNames = Array.Empty<string>(); populating = true;
                try { cbSheet.Items.Clear(); } finally { populating = false; }
            }
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                if (newFile) sheetNames = await System.Threading.Tasks.Task.Run(() => ExcelTaskImport.SheetNames(fileName));
                cancellation.Token.ThrowIfCancellationRequested();
                index = mapping.ResolveSheetIndex(sheetNames, index);
                populating = true;
                try
                {
                    cbSheet.Items.Clear(); cbSheet.Items.AddRange(sheetNames.Cast<object>().ToArray());
                    cbSheet.SelectedIndex = index >= 0 && index < sheetNames.Length ? index : -1;
                    lastSheetIndex = cbSheet.SelectedIndex;
                }
                finally { populating = false; }
                lblFile.Text = Path.GetFileName(fileName) + " → " + Path.GetDirectoryName(taskFile);
                if (cbSheet.SelectedIndex < 0)
                {
                    lblStatus.Text = "Выбранный рабочий лист отсутствует. Выберите другой лист.";
                    return;
                }
                sheet = await ExcelTaskImport.ReadAsync(fileName, index, cancellation.Token, mapping);
                if (closePending || Maintenance.ShutdownRequested) return;
                watch.Restart();
                await ReadSnapshot();
                System.Diagnostics.Trace.WriteLine("TimeSchedule import snapshot: ms=" + watch.ElapsedMilliseconds);
                cancellation.Token.ThrowIfCancellationRequested();
                watch.Restart();
                populating = true;
                try
                {
                    sheetNames = sheet.SheetNames.ToArray();
                    cbSheet.Items.Clear(); cbSheet.Items.AddRange(sheetNames.Cast<object>().ToArray());
                    cbSheet.SelectedIndex = mapping.ResolveSheetIndex(sheetNames, index);
                    lastSheetIndex = cbSheet.SelectedIndex;
                }
                finally { populating = false; }
                table.SetItems(sheet.Rows.Select(TaskTableRow.FromExcel));
                lblFile.Text = Path.GetFileName(fileName) + " → " + Path.GetDirectoryName(taskFile);
                Recheck();
                if (!fittedLoadedSheet && table.Items.Count > 0)
                {
                    table.FitInitialWindow(this);
                    fittedLoadedSheet = true;
                }
                System.Diagnostics.Trace.WriteLine("TimeSchedule import preview: ms=" + watch.ElapsedMilliseconds);
            }
            catch (OperationCanceledException) { lblStatus.Text = "Чтение отменено."; }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
            finally { EndWork(); }
        }

        /// <summary>Получает актуальные данные указанного при открытии хранилища.</summary>
        private async System.Threading.Tasks.Task ReadSnapshot()
        {
            snapshot = null; settings = null;
            await System.Threading.Tasks.Task.Run(() =>
            {
                ListPersons currentPeople;
                ListTasks tasks = TaskStore.ReadProject(taskFile, out currentPeople);
                BatchSettings currentSettings = BatchSettings.Read(taskFile);
                people = currentPeople; settings = currentSettings; snapshot = tasks;
            });
            table.Persons = people.Persons.Select(p => p.PersonFamaly).ToArray();
            table.ProjectTree = settings.Tree;
        }

        /// <summary>Выбор другого листа требует нового предпросмотра.</summary>
        private async void SheetChanged(object sender, EventArgs e)
        {
            if (!populating && cbSheet.SelectedIndex >= 0 && cancellation == null)
            {
                if (!CanDiscard())
                {
                    populating = true;
                    try { cbSheet.SelectedIndex = lastSheetIndex; } finally { populating = false; }
                    return;
                }
                mapping = mapping.Copy();
                if (mapping.SheetNumber > 0) mapping.SheetNumber = cbSheet.SelectedIndex + 1;
                else mapping.Sheet = cbSheet.Text;
                await LoadSheet(cbSheet.SelectedIndex);
            }
        }

        /// <summary>Обновляет список персональных шаблонов, не меняя строки и фильтры таблицы.</summary>
        private void ReloadMappings(ExcelMappingStore store)
        {
            populating = true;
            try
            {
                cbMapping.Items.Clear(); cbMapping.Items.AddRange(store.Choices(false).Cast<object>().ToArray());
                cbMapping.SelectedItem = cbMapping.Items.Cast<ExcelMapping>().FirstOrDefault(p => p.Id == mapping.Id);
            }
            finally { populating = false; }
        }

        /// <summary>Применяет другой профиль только после подтверждения замены отредактированного предпросмотра.</summary>
        private async void MappingChanged(object sender, EventArgs e)
        {
            if (populating || cancellation != null || !(cbMapping.SelectedItem is ExcelMapping selected)) return;
            if (mapping != null && !CanDiscard()) { ReloadMappings(ExcelMappingStore.Load()); return; }
            mapping = selected.Copy();
            if (fileName != null) await LoadSheet(Math.Max(0, cbSheet.SelectedIndex));
        }

        /// <summary>Открывает редактор без переустановки таблицы; перечитывает данные только при изменении раскладки.</summary>
        private async void ConfigureMapping(object sender, EventArgs e)
        {
            if (cancellation != null || attempted || Maintenance.ShutdownRequested) return;
            try
            {
                var current = ExcelMappingStore.Load().Choices(false).FirstOrDefault(p => p.Id == mapping.Id) ?? ExcelMapping.Standard(false);
                if (!current.IsStandard && current.FirstRow == mapping.FirstRow &&
                    current.Columns.Select(c => Tuple.Create(c.Field, c.Column)).SequenceEqual(mapping.Columns.Select(c => Tuple.Create(c.Field, c.Column))))
                    { current.Sheet = mapping.Sheet; current.SheetNumber = mapping.SheetNumber; }
                if (current.IsStandard) { current.Sheet = mapping.Sheet; current.SheetNumber = mapping.SheetNumber; }
                using (var dialog = new fmExcelMapping(false, fileName, current, cbSheet.Text, sheetNames))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK || Maintenance.ShutdownRequested) return;
                    var selected = dialog.Selected;
                    int index = selected.ResolveSheetIndex(sheetNames, cbSheet.SelectedIndex);
                    bool changed = mapping.Id != selected.Id || mapping.FirstRow != selected.FirstRow ||
                        !mapping.Columns.Select(c => Tuple.Create(c.Field, c.Column)).SequenceEqual(
                            selected.Columns.Select(c => Tuple.Create(c.Field, c.Column))) ||
                        index != cbSheet.SelectedIndex;
                    if (changed && !CanDiscard()) { ReloadMappings(ExcelMappingStore.Load()); return; }
                    mapping = selected.Copy(); ReloadMappings(ExcelMappingStore.Load());
                    if (changed && fileName != null) await LoadSheet(index >= 0 ? index : 0);
                }
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
        }

        /// <summary>Последний прочитанный лист для отката отменённого выбора.</summary>
        private int lastSheetIndex;

        /// <summary>Запрашивает подтверждение замены редактировавшегося черновика.</summary>
        private bool CanDiscard() => (removedRows.Count == 0 && !table.Items.Any(r => r.Dirty || !r.Checked)) ||
            ThemedMessageBox.Show(this, "Отменить неподтверждённые изменения предпросмотра?",
                "Импорт", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        /// <summary>Смена флажка требует нового сопоставления, но не меняет даты остальных строк.</summary>
        private void Edited(TaskTableRow row, int field, string old)
        {
            if (settings != null && !attempted) QueuePreview();
        }

        /// <summary>Применяет подтверждённое редактирование и каскад в черновике до проверки плана.</summary>
        /// <param name="rows">Строки подтверждённого редактирования.</param>
        /// <param name="field">Логическое поле.</param>
        /// <param name="value">Новое значение.</param>
        /// <param name="mode">Способ пересчёта дат.</param>
        private void ApplyEdit(TaskTableRow[] rows, int field, string value, TaskDateMode mode)
        {
            if (settings == null || attempted || cancellation != null || Maintenance.ShutdownRequested) return;
            try
            {
                TaskTableDates.Edit(table.Items, rows, field, value, mode, true, snapshot, settings,
                    new HashSet<TaskTableRow>(table.VisibleItems));
                QueuePreview();
            }
            catch (Exception ex) when (IsRecoverable(ex))
            { BatchImportDiagnostics.Write("Редактирование Excel", ex); ThemedMessageBox.Show(this, ex.Message); }
        }

        /// <summary>Снимает разрешение на публикацию до завершения проверки нового ввода.</summary>
        private void QueuePreview()
        {
            plan = previewPlan = null; btnConfirm.Enabled = false;
            if (previewPending || !IsHandleCreated) return;
            previewPending = true;
            BeginInvoke(new Action(() =>
            {
                previewPending = false;
                if (!IsDisposed && !Disposing && !table.IsClosing && !closePending && cancellation == null && !attempted) Recheck();
            }));
        }

        /// <summary>Пересчитывает исходные номера, изменения, связи и ошибки по черновику.</summary>
        private void Recheck()
        {
            if (sheet == null || snapshot == null || settings == null || cancellation != null && closePending) return;
            try
            {
                lastSheetIndex = cbSheet.SelectedIndex;
                previewPlan = TaskTableBatch.PrepareImportPreview(taskFile, table.Items, snapshot, people, settings, taskColor, removedRows);
                table.RefreshItems();
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
        }

        /// <summary>Пересчитывает разрешение записи строго по отмеченным видимым строкам, не меняя их отображение.</summary>
        private void UpdateScope()
        {
            btnRemove.Enabled = cancellation == null && !attempted && sheet != null && snapshot != null &&
                !table.IsClosing && table.CheckedVisibleItems.Any();
            if (previewPlan == null || snapshot == null || settings == null || attempted || table.IsClosing) return;
            try
            {
                var visible = new HashSet<TaskTableRow>(table.VisibleItems);
                int hidden = table.CheckedItems.Count(r => !visible.Contains(r));
                plan = hidden == 0 ? previewPlan : TaskTableBatch.PrepareScoped(taskFile, table.Items, visible,
                    true, snapshot, people, settings, taskColor, removedRows);
                lblPersons.Text = "Новые исполнители (" + plan.NewPersons.Count + "): " + string.Join(", ", plan.NewPersons);
                lblStatus.Text = plan.Changes.Count == 0 ? "Отметьте видимые задачи для импорта." :
                    plan.Valid ? "Создание: " + plan.Changes.Count(c => c.Existing == null) + "; изменение: " +
                        plan.Changes.Count(c => c.Existing != null && c.Changed) + "; без изменений: " +
                        plan.Changes.Count(c => !c.Changed) + ". Проверьте и подтвердите." :
                    "Исправьте ошибки включённых видимых строк или исключите их.";
                if (hidden > 0)
                {
                    if (!plan.Valid && plan.Changes.Count > 0)
                    {
                        string error = plan.Changes.Select(c => c.Row.Error).FirstOrDefault(e => e.Length > 0);
                        if (error != null) lblStatus.Text = error + ".";
                    }
                    lblStatus.Text += " Скрытые выбранные строки не участвуют: " + hidden + ".";
                }
                btnConfirm.Enabled = cancellation == null && plan.Valid;
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
        }

        /// <summary>Согласует незнакомые теги только для фактического пакета, не изменяя исходный черновик и справочник.</summary>
        /// <param name="candidate">Подготовленный пакет отмеченных видимых строк.</param>
        private TaskTablePlan ApproveImportedTags(TaskTablePlan candidate)
        {
            if (!candidate.Changes.Any(c => c.Row.Input[(int)TaskField.Tags] != null)) return candidate;
            var known = snapshot.TagCatalog.ToDictionary(t => t, t => t, StringComparer.OrdinalIgnoreCase);
            var unknown = TaskMetadata.NormalizeTags(candidate.Changes.SelectMany(c => c.Desired.Tags).Where(t => !known.ContainsKey(t)));
            if (unknown.Length > 0)
            {
                using (var dialog = new ImportTagApprovalForm(unknown))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return null;
                    foreach (string tag in dialog.Approved) known.Add(tag, tag);
                }
            }
            candidate = PrepareApprovedTagPlan(candidate, known);
            candidate.ConfirmedTagCatalog = snapshot.TagCatalog.ToArray();
            return candidate;
        }

        /// <summary>Повторно проверяет тот же набор строк после замены тегов каноническими и исключения несогласованных.</summary>
        /// <param name="candidate">Первоначальный план подтверждаемых видимых строк.</param>
        /// <param name="known">Справочник с согласованными новыми именами.</param>
        private TaskTablePlan PrepareApprovedTagPlan(TaskTablePlan candidate, Dictionary<string, string> known)
        {
            var included = new HashSet<int>(candidate.Changes.Select(c => c.Row.SourceRow));
            int field = (int)TaskField.Tags;
            var replacements = new Dictionary<TaskTableRow, TaskTableRow>();
            foreach (var row in table.Items.Where(r => included.Contains(r.SourceRow) && r.Input[field] != null))
            {
                string canonical = TaskMetadata.TagText(TaskMetadata.TagsFromText(row.Input[field])
                    .Where(known.ContainsKey).Select(t => known[t]));
                if (canonical == row.Input[field]) continue;
                var copy = row.CopyDraft(); copy.Input[field] = canonical;
                replacements.Add(row, copy);
            }
            if (replacements.Count == 0) return candidate;
            var rows = table.Items.Select(r => replacements.TryGetValue(r, out TaskTableRow copy) ? copy : r).ToArray();
            var scope = new HashSet<TaskTableRow>(rows.Where(r => included.Contains(r.SourceRow)));
            return TaskTableBatch.PrepareScoped(taskFile, rows, scope, true, snapshot, people, settings, taskColor, removedRows);
        }

        /// <summary>Предупреждает об изменении состава и показывает номера и связи точного пакета, если они изменились из-за фильтра.</summary>
        /// <param name="confirmed">Точный пакет, который будет опубликован после согласия.</param>
        private string ConfirmationText(TaskTablePlan confirmed)
        {
            int hidden = table.Items.Count - table.VisibleItems.Count();
            string status = "Создание: " + confirmed.Changes.Count(c => c.Existing == null) + "; изменение: " +
                confirmed.Changes.Count(c => c.Existing != null && c.Changed) + "; без изменений: " +
                confirmed.Changes.Count(c => !c.Changed) + ".";
            if (hidden == 0) return table.HasActiveFilters
                ? "Фильтр или поиск активен. Все строки видны. Импортируются только отмеченные задачи.\n" + status
                : status;
            var text = "Часть задач не видна из-за фильтра или поиска (" + hidden + ").\n" +
                "Добавлены или изменены будут только выбранные видимые задачи (" + confirmed.Changes.Count + ").\n" + status;
            var displayed = table.Items.ToDictionary(r => r.SourceRow);
            var changes = confirmed.Changes.Where(c => c.Row.Display[0] != displayed[c.Row.SourceRow].Display[0] ||
                c.Row.Display[6] != displayed[c.Row.SourceRow].Display[6]).Select(c => "Строка " + c.Row.SourceRow +
                ": № " + c.Row.Display[0] + ", начать после № " + c.Row.Display[6]).ToArray();
            if (changes.Length > 0) text += "\nНомера и связи для текущего состава:\n" + string.Join("\n", changes);
            return text;
        }

        /// <summary>Выбирает проект или цвет только для отмеченных видимых строк.</summary>
        private void EditSpecial(int field)
        {
            var rows = table.CheckedVisibleItems.ToArray();
            if (rows.Length == 0) { ThemedMessageBox.Show(this, "Отметьте видимые задачи флажками."); return; }
            EditSpecialFor(rows, field);
        }

        /// <summary>Использует штатную форму дерева или палитру для группы черновиков.</summary>
        private void EditSpecialFor(TaskTableRow[] rows, int field)
        {
            if (settings == null || rows.Length == 0 || attempted || Maintenance.ShutdownRequested) return;
            try
            {
                if (field == (int)TaskField.Tags)
                {
                    using (var dialog = new TaskTagsEditor(taskFile, TaskMetadata.TagsFromText(rows[0].Display[field]), true))
                        if (dialog.ShowDialog(this) == DialogResult.OK)
                        {
                            foreach (var row in rows) row.Input[field] = TaskMetadata.TagText(dialog.Tags);
                            QueuePreview();
                        }
                }
                else if (field == (int)TaskField.Comment)
                {
                    using (var dialog = new TaskCommentEditor(rows[0].Display[field], true))
                        if (dialog.ShowDialog(this) == DialogResult.OK)
                        {
                            foreach (var row in rows) row.Input[field] = dialog.Comment;
                            QueuePreview();
                        }
                }
                else if (EditGroupValue(this, rows, field, settings, taskColor)) QueuePreview();
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
        }

        /// <summary>Общий выбор проекта или цвета для произвольной группы строк.</summary>
        /// <param name="owner">Владелец штатного диалога.</param>
        /// <param name="rows">Выбранные строки черновика.</param>
        /// <param name="field">Проект или цвет.</param>
        /// <param name="settings">Дерево выбранного хранилища.</param>
        /// <param name="defaultColor">Исходный RGB новой задачи.</param>
        internal static bool EditGroupValue(Form owner, TaskTableRow[] rows, int field, BatchSettings settings, Color defaultColor)
        {
            if (rows.Length == 0) return false;
            string value;
            if (field == (int)TaskField.Project)
            {
                if (!TaskProjectPaths.Choose(owner, settings.Tree, rows[0].Display[field], out value)) return false;
            }
            else
            {
                Color initial = defaultColor;
                int rgb;
                string displayed = rows[0].Display[field];
                if (!string.IsNullOrEmpty(displayed) && displayed.StartsWith("#") &&
                    int.TryParse(displayed.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out rgb))
                    initial = Color.FromArgb(unchecked((int)0xff000000) | rgb);
                using (var dialog = new TaskColorPaletteForm(initial))
                {
                    dialog.PositionBeforeShow(owner);
                    if (dialog.ShowDialog(owner) != DialogResult.OK) return false;
                    value = TaskTableRow.ColorText(dialog.SelectedColor);
                }
            }
            foreach (var row in rows) row.Input[field] = value;
            return true;
        }

        /// <summary>Назначает проект группе выделенных строк.</summary>
        private void ChooseProjects(object sender, EventArgs e) => EditSpecial((int)TaskField.Project);
        /// <summary>Назначает цвет группе выделенных строк.</summary>
        private void ChooseColor(object sender, EventArgs e) => EditSpecial((int)TaskField.Color);

        /// <summary>Исключает из отображаемого черновика только отмеченные видимые строки, не удаляя задачи из базы или Excel.</summary>
        private void RemovePreview(object sender, EventArgs e)
        {
            if (sheet == null || snapshot == null || settings == null || cancellation != null ||
                attempted || table.IsClosing || Maintenance.ShutdownRequested) return;
            table.FinishEdit();
            var rows = new HashSet<TaskTableRow>(table.CheckedVisibleItems);
            if (rows.Count == 0) return;
            string message = "Удалить из предпросмотра выбранные видимые строки (" + rows.Count +
                ")?\nИсходная книга Excel и база задач не изменятся. Зависимости от удалённых строк будут исключены из пакета.";
            if (ThemedMessageBox.Show(this, message, "Удаление из предпросмотра", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes || Maintenance.ShutdownRequested) return;
            try
            {
                plan = previewPlan = null; btnConfirm.Enabled = false;
                table.RemoveItems(rows);
                removedRows.AddRange(rows);
                Recheck();
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
        }

        /// <summary>Перечитывает актуальное хранилище, сохраняя редактируемый ввод.</summary>
        private async void RefreshPreview(object sender, EventArgs e)
        {
            if (cancellation != null || attempted || sheet == null) return;
            table.FinishEdit(); BeginWork("Обновление данных…");
            try { await ReadSnapshot(); cancellation.Token.ThrowIfCancellationRequested(); Recheck(); }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
            finally { EndWork(); }
        }

        /// <summary>Публикует один подтверждённый пакет; при неопределённости повтор запрещён.</summary>
        private void Confirm(object sender, EventArgs e)
        {
            table.FinishEdit(); Recheck();
            if (plan == null || !plan.Valid || attempted || Program.UserType != UserType.Admin || Maintenance.ShutdownRequested) return;
            if (!string.Equals(Path.GetFullPath(Dals.TakeMainPathFile(Constants.TASKS_BIN)), taskFile, StringComparison.OrdinalIgnoreCase))
            { ShowError(new InvalidOperationException("Хранилище изменилось. Откройте импорт заново.")); return; }
            TaskTablePlan confirmed;
            try { confirmed = ApproveImportedTags(plan); }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); return; }
            if (confirmed == null) return;
            if (!confirmed.Valid) { ThemedMessageBox.Show(this, "После отбора тегов пакет требует повторной проверки."); return; }
            if (ThemedMessageBox.Show(this, ConfirmationText(confirmed), "Подтвердить импорт", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (Maintenance.ShutdownRequested) return;
            DateJournalIntent journal;
            try { if (!DateJournalDialogs.ApprovePlan(this, confirmed, DateJournalSource.Excel, out journal)) return; }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); return; }
            attempted = true; SetControls();
            System.Diagnostics.Trace.WriteLine("TimeSchedule import confirmed: rows=" + confirmed.Changes.Count +
                "; total=" + table.Items.Count + "; visible=" + table.VisibleItems.Count());
            BatchTaskResult result = TaskTableBatch.Commit(confirmed, journal);
            NeedsRefresh = result.Status != BatchPublicationStatus.NotPublished;
            if (result.Error != null) BatchImportDiagnostics.Write("Импорт: " + result.Status + "; " + taskFile +
                "; номера: " + string.Join(", ", confirmed.Changes.Select(c => c.Row.SourceRow + " → " + c.Number)), result.Error);
            if (result.Error == null && result.Status == BatchPublicationStatus.Published)
            {
                ThemedMessageBox.Show(this, "Создано задач: " + confirmed.Changes.Count(c => c.Existing == null) +
                    ". Изменено: " + confirmed.Changes.Count(c => c.Existing != null && c.Changed) +
                    ". Новых исполнителей: " + result.NewPersons.Count + ".", "Импорт завершён",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                try { ExcelMappingStore.Remember(mapping); }
                catch (Exception ex) when (ExcelMappingStore.IsSettingsError(ex))
                { BatchImportDiagnostics.Write("Импорт: запоминание шаблона", ex); ThemedMessageBox.Show(this, "Импорт завершён. Не удалось запомнить шаблон: " + ex.Message); }
                DialogResult = DialogResult.OK; Close();
            }
            else if (result.Status == BatchPublicationStatus.NotPublished)
            {
                attempted = false; plan = previewPlan = null; snapshot = null;
                lblStatus.Text = "Изменения не опубликованы. Обновите проверку: " + result.Error?.Message;
                SetControls();
            }
            else
            {
                lblStatus.Text = "Результат требует проверки. НЕ повторяйте импорт. " + result.Error?.Message +
                    "\nНомера для сверки: " + string.Join(", ", confirmed.Changes.Select(c => c.Number));
                ThemedMessageBox.Show(this, lblStatus.Text, "Проверка публикации", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Блокирует редактирование до окончания фоновой операции.</summary>
        private void BeginWork(string title)
        {
            plan = previewPlan = null; cancellation = new CancellationTokenSource(); lblStatus.Text = title; SetControls();
        }

        /// <summary>Освобождает отмену и при необходимости завершает закрытие.</summary>
        private void EndWork()
        {
            cancellation?.Dispose(); cancellation = null;
            if (closePending || Maintenance.ShutdownRequested) { Close(); return; }
            SetControls();
        }

        /// <summary>Восстанавливает доступность команд только для актуального черновика.</summary>
        private void SetControls()
        {
            bool ready = cancellation == null && !attempted;
            btnFile.Enabled = cbMapping.Enabled = btnMapping.Enabled = ready;
            cbSheet.Enabled = ready && sheetNames.Length > 0;
            table.Enabled = btnProject.Enabled = btnColor.Enabled = btnRefresh.Enabled = ready && sheet != null;
            btnConfirm.Enabled = ready && plan != null && plan.Valid;
            btnRemove.Enabled = ready && sheet != null && snapshot != null && table.CheckedVisibleItems.Any();
        }

        /// <summary>Показывает и журналирует штатную ошибку подготовки.</summary>
        private void ShowError(Exception ex)
        {
            plan = previewPlan = null; btnConfirm.Enabled = false; lblStatus.Text = ex.Message;
            BatchImportDiagnostics.Write("Подготовка Excel: " + fileName, ex);
            if (!closePending && !Maintenance.ShutdownRequested)
                ThemedMessageBox.Show(this, ex.Message, "Ошибка импорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        /// <summary>Штатные ошибки операции, кроме критических исключений процесса.</summary>
        private static bool IsRecoverable(Exception ex) => !(ex is OutOfMemoryException) &&
            !(ex is AccessViolationException) && !(ex is ThreadAbortException) && !(ex is StackOverflowException);

        /// <summary>Отменяет чтение и освобождает таблицу только после завершения операции.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (cancellation != null)
            {
                closePending = true; cancellation.Cancel(); e.Cancel = true;
                lblStatus.Text = "Ожидание завершения чтения книги…";
            }
            if (!e.Cancel)
            {
                try { table.PrepareToClose(); }
                catch (InvalidOperationException ex)
                {
                    e.Cancel = true;
                    if (!Maintenance.ShutdownRequested) ThemedMessageBox.Show(this, "Не удалось закрыть таблицу: " + ex.Message);
                }
            }
        }
    }
}
