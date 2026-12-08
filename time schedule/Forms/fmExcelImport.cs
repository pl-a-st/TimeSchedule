using System;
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
        /// <summary>Согласованный снимок задач и исполнителей для предпросмотра.</summary>
        private ListTasks snapshot;
        /// <summary>Справочник того же снимка.</summary>
        private ListPersons people;
        /// <summary>Календарь и общее дерево выбранного хранилища.</summary>
        private BatchSettings settings;
        /// <summary>Проверенный план текущего черновика.</summary>
        private TaskTablePlan plan;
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
            table.EditRequested += ApplyEdit;
            table.SpecialEdit += (field, rows) => EditSpecialFor(rows, field);
        }

        /// <summary>Фиксирует физическое хранилище и штатный цвет новой задачи.</summary>
        internal fmExcelImport(string file, Color color) : this()
        {
            taskFile = Path.GetFullPath(file); taskColor = color;
            lblFile.Text = "Хранилище: " + Path.GetDirectoryName(taskFile);
        }

        /// <summary>Выбирает книгу; прежний неподтверждённый пакет заменяется только явно.</summary>
        private async void ChooseFile(object sender, EventArgs e)
        {
            if (!CanDiscard()) return;
            using (var dialog = new OpenFileDialog { Filter = "Книги Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm",
                CheckFileExists = true, RestoreDirectory = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || Maintenance.ShutdownRequested) return;
                fileName = dialog.FileName;
            }
            await LoadSheet(0);
        }

        /// <summary>Читает лист и согласованный снимок модели вне UI-потока.</summary>
        private async System.Threading.Tasks.Task LoadSheet(int index)
        {
            if (cancellation != null || attempted || Maintenance.ShutdownRequested) return;
            BeginWork("Чтение Excel…");
            sheet = null; table.SetItems(Array.Empty<TaskTableRow>());
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                sheet = await ExcelTaskImport.ReadAsync(fileName, index, cancellation.Token);
                if (closePending || Maintenance.ShutdownRequested) return;
                watch.Restart();
                await ReadSnapshot();
                System.Diagnostics.Trace.WriteLine("TimeSchedule import snapshot: ms=" + watch.ElapsedMilliseconds);
                cancellation.Token.ThrowIfCancellationRequested();
                watch.Restart();
                populating = true;
                try
                {
                    cbSheet.Items.Clear(); cbSheet.Items.AddRange(sheet.SheetNames.Cast<object>().ToArray());
                    cbSheet.SelectedIndex = index;
                }
                finally { populating = false; }
                table.SetItems(sheet.Rows.Select(TaskTableRow.FromExcel));
                lblFile.Text = Path.GetFileName(fileName) + " → " + Path.GetDirectoryName(taskFile);
                Recheck();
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
                await LoadSheet(cbSheet.SelectedIndex);
            }
        }

        /// <summary>Последний прочитанный лист для отката отменённого выбора.</summary>
        private int lastSheetIndex;

        /// <summary>Запрашивает подтверждение замены редактировавшегося черновика.</summary>
        private bool CanDiscard() => !table.Items.Any(r => r.Dirty || !r.Checked) ||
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
                TaskTableDates.Edit(table.Items, rows, field, value, mode, true, snapshot, settings);
                QueuePreview();
            }
            catch (Exception ex) when (IsRecoverable(ex))
            { BatchImportDiagnostics.Write("Редактирование Excel", ex); ThemedMessageBox.Show(this, ex.Message); }
        }

        /// <summary>Снимает разрешение на публикацию до завершения проверки нового ввода.</summary>
        private void QueuePreview()
        {
            plan = null; btnConfirm.Enabled = false;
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
            if (snapshot == null || settings == null) return;
            try
            {
                lastSheetIndex = cbSheet.SelectedIndex;
                plan = TaskTableBatch.Prepare(taskFile, table.Items, true, snapshot, people, settings, taskColor);
                lblPersons.Text = "Новые исполнители (" + plan.NewPersons.Count + "): " + string.Join(", ", plan.NewPersons);
                lblStatus.Text = plan.Valid
                    ? "Создание: " + plan.Changes.Count(c => c.Existing == null) + "; изменение: " +
                        plan.Changes.Count(c => c.Existing != null && c.Changed) + "; без изменений: " +
                        plan.Changes.Count(c => !c.Changed) + ". Проверьте и подтвердите."
                    : "Исправьте ошибки или исключите строки. Скрытые фильтром включённые строки участвуют.";
                table.RefreshItems();
                btnConfirm.Enabled = plan.Valid && !attempted;
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ShowError(ex); }
        }

        /// <summary>Выбирает проект или цвет для выделенных мышью строк.</summary>
        private void EditSpecial(int field)
        {
            var rows = table.CheckedItems.ToArray();
            if (rows.Length == 0 && table.Current != null) rows = new[] { table.Current };
            EditSpecialFor(rows, field);
        }

        /// <summary>Использует штатную форму дерева или палитру для группы черновиков.</summary>
        private void EditSpecialFor(TaskTableRow[] rows, int field)
        {
            if (settings == null || rows.Length == 0 || attempted || Maintenance.ShutdownRequested) return;
            try
            {
                if (EditGroupValue(this, rows, field, settings, taskColor)) QueuePreview();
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
            if (ThemedMessageBox.Show(this, lblStatus.Text, "Подтвердить импорт", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            attempted = true; SetControls();
            BatchTaskResult result = TaskTableBatch.Commit(plan);
            NeedsRefresh = result.Status != BatchPublicationStatus.NotPublished;
            if (result.Error != null) BatchImportDiagnostics.Write("Импорт: " + result.Status + "; " + taskFile +
                "; номера: " + string.Join(", ", plan.Changes.Select(c => c.Row.SourceRow + " → " + c.Number)), result.Error);
            if (result.Error == null && result.Status == BatchPublicationStatus.Published)
            {
                ThemedMessageBox.Show(this, "Создано задач: " + plan.Changes.Count(c => c.Existing == null) +
                    ". Изменено: " + plan.Changes.Count(c => c.Existing != null && c.Changed) +
                    ". Новых исполнителей: " + result.NewPersons.Count + ".", "Импорт завершён",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK; Close();
            }
            else if (result.Status == BatchPublicationStatus.NotPublished)
            {
                attempted = false; plan = null; snapshot = null;
                lblStatus.Text = "Изменения не опубликованы. Обновите проверку: " + result.Error?.Message;
                SetControls();
            }
            else
            {
                lblStatus.Text = "Результат требует проверки. НЕ повторяйте импорт. " + result.Error?.Message +
                    "\nНомера для сверки: " + string.Join(", ", plan.Changes.Select(c => c.Number));
                ThemedMessageBox.Show(this, lblStatus.Text, "Проверка публикации", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Блокирует редактирование до окончания фоновой операции.</summary>
        private void BeginWork(string title)
        {
            plan = null; cancellation = new CancellationTokenSource(); lblStatus.Text = title; SetControls();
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
            btnFile.Enabled = ready; cbSheet.Enabled = table.Enabled = btnProject.Enabled = btnColor.Enabled = btnRefresh.Enabled = ready && sheet != null;
            btnConfirm.Enabled = ready && plan != null && plan.Valid;
        }

        /// <summary>Показывает и журналирует штатную ошибку подготовки.</summary>
        private void ShowError(Exception ex)
        {
            plan = null; btnConfirm.Enabled = false; lblStatus.Text = ex.Message;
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
