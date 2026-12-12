using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace time_schedule
{
    public enum TaskLoadFor { LoadForAll, LoadForPerson }
    public enum NeedCheckStatus { Need, Nedlessly }

    /// <summary>Список сохранённых задач с общим табличным редактором, операциями базы и выбранным экспортом.</summary>
    public partial class fmTasks : UnifiedWindowForm
    {
        /// <summary>Календарь для штатного обновления и перехода к задаче.</summary>
        private readonly Form1 Form1Delegat;
        /// <summary>Хранилище, открытое при входе в список.</summary>
        private readonly string taskFile;
        /// <summary>Изначально показанный согласованный снимок базы.</summary>
        private ListTasks snapshot;
        /// <summary>Справочник согласованного снимка.</summary>
        private ListPersons people;
        /// <summary>Снимок календаря и дерева.</summary>
        private BatchSettings settings;
        /// <summary>План редактирования, ещё не опубликованный.</summary>
        private TaskTablePlan plan;
        /// <summary>Полный план черновика для отображения; запись ограничивается видимыми строками.</summary>
        private TaskTablePlan previewPlan;
        /// <summary>Отложенное пересчитывание после выхода из редактора ячейки.</summary>
        private bool previewPending;
        /// <summary>После неизвестного исхода запись запрещена до явного перечитывания базы.</summary>
        private bool uncertain;
        /// <summary>Вид списка: общий или для конкретного исполнителя.</summary>
        public TaskLoadFor FmTasksStatusLoad { get; private set; } = TaskLoadFor.LoadForAll;
        /// <summary>Выбранный исполнитель при открытии из календаря.</summary>
        private string personFilter;
        /// <summary>Задачи исходного отбора, без временно добавленных зависимых строк.</summary>
        private HashSet<long> listedNumbers = new HashSet<long>();

        /// <summary>Подбирает начальный размер списка по восстановленной раскладке и загруженным задачам.</summary>
        /// <param name="e">Данные события первого показа.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            table?.FitInitialWindow(this);
        }

        /// <summary>Подключает общую таблицу к штатному календарю.</summary>
        public fmTasks(Form1 form1Delegat)
        {
            Form1Delegat = form1Delegat;
            taskFile = Path.GetFullPath(Dals.TakeMainPathFile(Constants.TASKS_BIN));
            InitializeComponent();
            table.Configure(false, Program.UserType == UserType.Admin);
            table.EditRequested += ApplyEdit;
            table.SpecialEdit += (field, rows) => EditSpecialFor(field, rows);
            table.ExternalFilter = Matches;
            table.FiltersApplied += (s, e) => UpdateScope();
        }

        /// <summary>Сохраняет прежний способ запуска списка задач исполнителя.</summary>
        public void SetFmTasksStatusLoad(TaskLoadFor fmTasksStatusLoad)
        {
            FmTasksStatusLoad = fmTasksStatusLoad;
            personFilter = fmTasksStatusLoad == TaskLoadFor.LoadForPerson ? Program.Person.PersonFamaly : null;
        }

        /// <summary>Сохраняет существующий программный доступ к началу фильтра.</summary>
        public void SetFilterDateStart(DateTime dateTime) => dTPFilterDateStart.Value = dateTime;
        /// <summary>Сохраняет существующий программный доступ к концу фильтра.</summary>
        public void SetFilterDateFinish(DateTime dateTime) => dTPFilterDateFinish.Value = dateTime;
        /// <summary>Возвращает существующее поле быстрого поиска.</summary>
        public TextBox SetTextBox1() => tBxTargetTask;
        /// <summary>Возвращает штатную кнопку редактора.</summary>
        public Button GetBtnChangeTask() => btnChangeTask;
        /// <summary>Возвращает штатную кнопку удаления.</summary>
        public Button GetBtnDeleteTask() => btnDeleteTask;
        /// <summary>Возвращает штатную кнопку создания.</summary>
        public Button GetBtnNewTask() => btnNewTask;
        /// <summary>Прежний признак использования фильтра статуса.</summary>
        public NeedCheckStatus NeedCheckStatus => statusFilter.SelectedIndex > 0 ? time_schedule.NeedCheckStatus.Need : time_schedule.NeedCheckStatus.Nedlessly;
        /// <summary>Статусы быстрого фильтра; множественный выбор доступен также по столбцу.</summary>
        public List<TaskStatus> TaskStatuses => statusFilter.SelectedIndex > 0
            ? new List<TaskStatus> { (TaskStatus)(statusFilter.SelectedIndex - 1) } : new List<TaskStatus>();

        /// <summary>Устанавливает выбор исполнителя и быстрый поиск без записи в базу.</summary>
        public void LoadLBxTasksPerson(string targetTaskName, string personFamaly)
        {
            personFilter = personFamaly;
            FmTasksStatusLoad = TaskLoadFor.LoadForPerson;
            tBxTargetTask.Text = targetTaskName;
            if (snapshot != null && !table.Items.Any(r => r.Dirty)) Reload(false);
        }

        /// <summary>Загружает согласованный снимок, сохраняя текущий отбор календаря.</summary>
        public void fmTasks_Load(object sender, EventArgs e)
        {
            dTPFilterDateStart.Value = DateTime.Now.Date;
            var end = Program.ListTasksAllPersonToShow.GetMaxDateFinishTasks();
            if (end >= dTPFilterDateFinish.MinDate && end <= dTPFilterDateFinish.MaxDate)
                dTPFilterDateFinish.Value = end.Date < dTPFilterDateStart.Value.Date ? dTPFilterDateStart.Value.Date : end.Date;
            Reload(false);
        }

        /// <summary>Перечитывает задачи и исполнителей; после успешной загрузки разрешает новые операции.</summary>
        /// <param name="refreshCalendar">Обновить также сохранённый вид календаря перед чтением.</param>
        /// <param name="preserved">Неподтверждённые скрытые черновики после частичного сохранения.</param>
        private void Reload(bool refreshCalendar, TaskTableRow[] preserved = null)
        {
            try
            {
                if (Maintenance.ShutdownRequested) return;
                plan = previewPlan = null;
                if (refreshCalendar) Form1Delegat.LoadRefreshForm(Statuses.ProgressBar.Use);
                var selected = new HashSet<long>(table.CheckedItems.Where(r => r.Original != null).Select(r => r.Original.Number));
                snapshot = TaskStore.ReadProject(taskFile, out people);
                settings = BatchSettings.Read(taskFile);
                table.Persons = people.Persons.Select(p => p.PersonFamaly).ToArray();
                table.ProjectTree = settings.Tree;
                var visibleIds = new HashSet<long>(Program.ListTasksAllPersonToShow.Tasks.Select(t => t.Number));
                var rows = snapshot.Tasks.Where(t => visibleIds.Contains(t.Number) &&
                    (personFilter == null || t.PersonFamaly == personFilter)).Select(TaskTableRow.FromTask).ToList();
                listedNumbers = new HashSet<long>(rows.Select(r => r.Original.Number));
                foreach (var row in rows) row.Checked = selected.Contains(row.Original.Number);
                if (preserved != null)
                {
                    var retained = preserved.ToDictionary(r => r.Original.Number);
                    rows = rows.Where(r => !retained.ContainsKey(r.Original.Number)).Concat(preserved).ToList();
                }
                table.SetItems(rows); uncertain = false;
                lblStatus.Text = "Выберите задачи флажками для экспорта и групповых операций.";
                if (preserved != null && preserved.Length > 0) Recheck(); else SetControls();
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                uncertain = true; ReportError("Не удалось обновить список", ex); SetControls();
            }
        }

        /// <summary>Сохраняет прежние быстрые фильтры по диапазону, просрочке, статусу и названию.</summary>
        private bool Matches(TaskTableRow row)
        {
            var task = row.Original;
            if (task == null) return false;
            if (cBxFilterByDate.Checked && (task.DateFinish < dTPFilterDateStart.Value.Date ||
                task.DateStart > dTPFilterDateFinish.Value.Date)) return false;
            if (cBxOverdue.Checked && !(task.DateFinish.Date < DateTime.Now.Date && task.Status != TaskStatus.Closed)) return false;
            if (cBxNotStarted.Checked && !(task.DateStart.Date < DateTime.Now.Date && task.Status == TaskStatus.New)) return false;
            if (statusFilter.SelectedIndex > 0 && (int)task.Status != statusFilter.SelectedIndex - 1) return false;
            string text = tBxTargetTask.Text;
            return task.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0 || task.Number.ToString().Contains(text);
        }

        /// <summary>Меняет только видимость, сохраняя выделение и черновики.</summary>
        private void FilterChanged(object sender, EventArgs e)
        {
            if (table == null) return;
            dTPFilterDateStart.Enabled = dTPFilterDateFinish.Enabled = cBxFilterByDate.Checked;
            table.ApplyFilters();
        }

        /// <summary>Применяет подтверждённый ввод с расчётом зависимостей полного снимка.</summary>
        /// <param name="rows">Строки подтверждённого редактирования.</param>
        /// <param name="field">Логическое поле.</param>
        /// <param name="value">Новое значение.</param>
        /// <param name="mode">Способ пересчёта дат.</param>
        private void ApplyEdit(TaskTableRow[] rows, int field, string value, TaskDateMode mode)
        {
            if (settings == null || uncertain || Maintenance.ShutdownRequested || Program.UserType != UserType.Admin) return;
            try
            {
                var added = TaskTableDates.Edit(table.Items, rows, field, value, mode, false, snapshot, settings,
                    new HashSet<TaskTableRow>(table.VisibleItems));
                if (added.Length > 0)
                {
                    table.SetItems(table.Items.Concat(added));
                }
                QueuePreview();
                if (added.Length > 0)
                    ThemedMessageBox.Show(this, "В список добавлены связанные задачи для проверки (" + added.Length + ").");
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ReportError("Не удалось изменить параметр", ex); }
        }

        /// <summary>Пересчитывает план вне события завершения редактора.</summary>
        private void QueuePreview()
        {
            plan = previewPlan = null; btnApply.Enabled = false;
            if (previewPending || !IsHandleCreated) return;
            previewPending = true;
            BeginInvoke(new Action(() =>
            {
                previewPending = false;
                if (!IsDisposed && !Disposing && !table.IsClosing && !uncertain) Recheck();
            }));
        }

        /// <summary>Проверяет только изменённые строки, включая их зависимости в полной базе.</summary>
        private void Recheck()
        {
            if (snapshot == null || uncertain) return;
            try
            {
                previewPlan = TaskTableBatch.Prepare(taskFile, table.Items, false, snapshot, people, settings, Program.TaskColor);
                table.RefreshItems();
            }
            catch (Exception ex) when (IsRecoverable(ex))
            { plan = previewPlan = null; ReportError("Ошибка проверки", ex); SetControls(); }
        }

        /// <summary>Ограничивает применение изменений видимыми строками, сохраняя проверку остальных черновиков.</summary>
        private void UpdateScope()
        {
            if (table.IsClosing || uncertain || snapshot == null || settings == null) return;
            if (previewPlan == null) { SetControls(); return; }
            try
            {
                var visible = new HashSet<TaskTableRow>(table.VisibleItems);
                int hidden = table.Items.Count(r => r.Dirty && !visible.Contains(r));
                plan = hidden == 0 ? previewPlan : TaskTableBatch.PrepareScoped(taskFile, table.Items, visible,
                    false, snapshot, people, settings, Program.TaskColor);
                lblStatus.Text = plan.Changes.Count == 0 ? "Нет видимых неподтверждённых изменений." :
                    plan.Valid ? "Готово к применению: " + plan.Changes.Count + "; новых исполнителей: " + plan.NewPersons.Count :
                    "Исправьте ошибки видимых задач в столбце «Проверка» или снимите фильтры для связанных задач.";
                if (hidden > 0)
                {
                    if (!plan.Valid && plan.Changes.Count > 0)
                    {
                        string error = plan.Changes.Select(c => c.Row.Error).FirstOrDefault(e => e.Length > 0);
                        if (error != null) lblStatus.Text = error + ".";
                    }
                    lblStatus.Text += " Скрытых черновиков: " + hidden + " (не сохраняются).";
                }
                SetControls();
            }
            catch (Exception ex) when (IsRecoverable(ex))
            { plan = previewPlan = null; ReportError("Ошибка проверки видимых задач", ex); SetControls(); }
        }

        /// <summary>Состояние управления зависит от режима пользователя и установленного результата записи.</summary>
        private void SetControls()
        {
            bool admin = Program.UserType == UserType.Admin && !uncertain && !Maintenance.ShutdownRequested;
            table.Configure(false, admin);
            btnNewTask.Enabled = btnChangeTask.Enabled = btnDeleteTask.Enabled = btnGroup.Enabled =
                btnAddProjects.Enabled = btnColor.Enabled = btnProject.Enabled = admin;
            btnApply.Enabled = admin && plan != null && plan.Valid;
            btnCancelChanges.Enabled = admin && table.VisibleItems.Any(r => r.Dirty);
            btnExport.Enabled = !uncertain; btnLocate.Enabled = !uncertain;
        }

        /// <summary>Текущие черновики нельзя незаметно заменить другой операцией базы или экспортом.</summary>
        private bool ReadyForOtherAction()
        {
            table.FinishEdit();
            if (uncertain || Maintenance.ShutdownRequested) return false;
            if (!table.Items.Any(r => r.Dirty)) return true;
            ThemedMessageBox.Show(this, "Сначала примените или отмените изменения в таблице.");
            return false;
        }

        /// <summary>Применяет явный подтверждённый пакет к базе, а не к копии Excel.</summary>
        private void ApplyChanges(object sender, EventArgs e)
        {
            table.FinishEdit(); Recheck();
            if (plan == null || !plan.Valid || uncertain || Program.UserType != UserType.Admin || Maintenance.ShutdownRequested) return;
            var visible = new HashSet<TaskTableRow>(table.VisibleItems);
            var preserved = table.Items.Where(r => r.Dirty && !visible.Contains(r)).ToArray();
            var confirmed = plan;
            string message = "Сохранить изменения видимых задач (" + confirmed.Changes.Count + ")?";
            if (preserved.Length > 0) message += "\nСкрытые черновики (" + preserved.Length + ") останутся без изменений.";
            if (ThemedMessageBox.Show(this, message,
                "Изменение задач", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (Maintenance.ShutdownRequested) return;
            Trace.WriteLine("TimeSchedule tasks confirmed: rows=" + confirmed.Changes.Count + "; hidden drafts=" + preserved.Length);
            var result = TaskTableBatch.Commit(confirmed);
            if (result.Error == null && result.Status == BatchPublicationStatus.Published)
            {
                Reload(true, preserved); return;
            }
            uncertain = result.Status != BatchPublicationStatus.NotPublished || result.Error is TaskConflictException;
            if (result.Error != null) BatchImportDiagnostics.Write("Редактор задач: " + result.Status + "; " + taskFile, result.Error);
            lblStatus.Text = (result.Status != BatchPublicationStatus.NotPublished ? "Исход неизвестен или уже опубликован. НЕ повторяйте запись. Обновите список. " :
                "Изменения не опубликованы. ") + result.Error?.Message;
            ThemedMessageBox.Show(this, lblStatus.Text);
            plan = previewPlan = null; SetControls();
        }

        /// <summary>Отмена черновика не изменяет базу.</summary>
        private void CancelChanges(object sender, EventArgs e)
        {
            table.FinishEdit();
            foreach (var row in table.VisibleItems.ToArray()) Array.Copy(row.Initial, row.Input, row.Input.Length);
            table.SetItems(table.Items.Where(r => listedNumbers.Contains(r.Original.Number) || r.Dirty));
            Recheck();
        }

        /// <summary>Явное перечитывание базы после конфликтов и неопределённого результата.</summary>
        private void RefreshList(object sender, EventArgs e)
        {
            table.FinishEdit();
            if (!ConfirmDiscard()) return;
            Reload(true);
        }

        /// <summary>Запрашивает подтверждение потери неподтверждённых изменений.</summary>
        private bool ConfirmDiscard() => !table.Items.Any(r => r.Dirty) ||
            ThemedMessageBox.Show(this, "Отменить неподтверждённые изменения?", "Список задач",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        /// <summary>Сохраняет прежний редактор создания задач.</summary>
        private void NewTask(object sender, EventArgs e)
        {
            if (!ReadyForOtherAction() || Program.UserType != UserType.Admin) return;
            using (var dialog = new fmAddChangeTask(Program.delegatLoadRefreshForm))
            { dialog.SetCreateOrChange(CreateOrChange.Create); dialog.ShowDialog(this); }
            Reload(true);
        }

        /// <summary>Открывает штатный редактор активной задачи с исходным снимком.</summary>
        private void ChangeTask(object sender, EventArgs e)
        {
            if (!ReadyForOtherAction() || Program.UserType != UserType.Admin || table.Current == null) return;
            Program.Task = table.Current.Original;
            using (var dialog = new fmAddChangeTask())
            { dialog.GhangeNamebtnCreateTask("Изменить"); dialog.SetCreateOrChange(CreateOrChange.Change); dialog.ShowDialog(this); }
            Reload(true);
        }

        /// <summary>Возвращает только отмеченные видимые строки для групповых операций.</summary>
        private TaskTableRow[] Selected() => table.CheckedVisibleItems.ToArray();

        /// <summary>Применяет параметры существующего группового редактора к черновику отмеченных задач.</summary>
        private void GroupChange(object sender, EventArgs e)
        {
            if (Program.UserType != UserType.Admin || uncertain || Maintenance.ShutdownRequested) return;
            table.FinishEdit();
            var rows = Selected();
            if (rows.Length == 0) { ThemedMessageBox.Show(this, "Отметьте видимые задачи флажками."); return; }
            using (var dialog = new fmAddChangeTask(Program.delegatLoadRefreshForm))
            {
                dialog.GhangeNamebtnCreateTask("Изменить выбранные задачи");
                dialog.SetCreateOrChange(CreateOrChange.ChangeToSelectTasks);
                dialog.ShowDialog(this);
                if (dialog.ClickButton != ClickButton.Aplly) return;
                foreach (var row in rows)
                {
                    if (dialog.GetPriority().Enabled) row.Input[10] = dialog.GetPriority().Value.ToString();
                    if (dialog.GetStatus().Enabled) row.Input[9] = dialog.GetStatus().Text;
                    if (dialog.GetColor().Enabled) row.Input[8] = TaskTableRow.ColorText(dialog.GetColor().BackColor);
                    if (dialog.GetProject().Enabled) row.Input[7] = TaskProjectPaths.Format(dialog.TreeProjects);
                    if (dialog.GetPerson().Enabled) row.Input[5] = dialog.GetPerson().Text;
                }
            }
            Recheck();
        }

        /// <summary>Назначает проект или цвет активной либо отмеченной группе.</summary>
        private void EditSpecial(int field)
        {
            if (Program.UserType != UserType.Admin || uncertain || settings == null || Maintenance.ShutdownRequested) return;
            table.FinishEdit();
            var rows = Selected();
            if (rows.Length == 0 && !table.CheckedItems.Any() && table.Current != null) rows = new[] { table.Current };
            if (rows.Length == 0) { ThemedMessageBox.Show(this, "Отметьте видимые задачи флажками."); return; }
            EditSpecialFor(field, rows);
        }

        /// <summary>Использует штатный диалог для переданных строк.</summary>
        private void EditSpecialFor(int field, TaskTableRow[] rows)
        {
            if (Program.UserType != UserType.Admin || uncertain || settings == null || Maintenance.ShutdownRequested) return;
            try { if (fmExcelImport.EditGroupValue(this, rows, field, settings, Program.TaskColor)) Recheck(); }
            catch (Exception ex) when (IsRecoverable(ex)) { ReportError("Не удалось изменить параметр", ex); }
        }

        /// <summary>Заменяет выбранные ветви в черновике.</summary>
        private void ChooseProjects(object sender, EventArgs e) => EditSpecial((int)TaskField.Project);
        /// <summary>Назначает цвет в черновике.</summary>
        private void ChooseColor(object sender, EventArgs e) => EditSpecial((int)TaskField.Color);

        /// <summary>Добавляет ветви к прежним отметкам, а не заменяет принадлежность задачи.</summary>
        private void AddProjects(object sender, EventArgs e)
        {
            if (Program.UserType != UserType.Admin || uncertain || settings == null || Maintenance.ShutdownRequested) return;
            table.FinishEdit();
            var rows = Selected();
            if (rows.Length == 0) { ThemedMessageBox.Show(this, "Отметьте видимые задачи флажками."); return; }
            try
            {
                string paths;
                if (!TaskProjectPaths.Choose(this, settings.Tree, "", out paths) || paths.Length == 0) return;
                foreach (var row in rows)
                    row.Input[7] = string.IsNullOrEmpty(row.Input[7]) ? paths : row.Input[7] + ";" + paths;
                Recheck();
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ReportError("Не удалось добавить проекты", ex); }
        }

        /// <summary>Удаляет активную задачу или отмеченную группу только из базы после подтверждения.</summary>
        private void DeleteTasks(object sender, EventArgs e)
        {
            if (!ReadyForOtherAction() || Program.UserType != UserType.Admin) return;
            var selected = Selected();
            if (selected.Length == 0 && !table.CheckedItems.Any() && table.Current != null) selected = new[] { table.Current };
            var numbers = selected.Select(r => r.Original.Number).Distinct().ToArray();
            if (numbers.Length == 0) { ThemedMessageBox.Show(this, "Отметьте видимые задачи флажками."); return; }
            try
            {
                var expected = TaskStore.CaptureDeletion(snapshot, numbers);
                var visible = new HashSet<TaskTableRow>(table.VisibleItems);
                if (table.Items.Any(r => !visible.Contains(r) && expected.ContainsKey(r.Original.Number)))
                {
                    ThemedMessageBox.Show(this, "Удаление затрагивает скрытые связанные задачи. Снимите соответствующие фильтры.");
                    return;
                }
                int dependents = expected.Count - numbers.Length;
                string message = "Удалить видимые задачи из базы (" + numbers.Length + ")?";
                if (dependents > 0) message += "\nБудут разорваны связи непосредственных потомков: " + dependents + ". Даты сохранятся.";
                if (ThemedMessageBox.Show(this, message, "Удаление задач", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                Result result = Program.SaveProgramData(() => TaskStore.DeleteWithDirectDependents(
                    Program.ListTasksAllPersonToSave, numbers, expected), expected);
                if (result != Result.Sucess)
                {
                    if (result == Result.Error) { uncertain = true; SetControls(); }
                    ThemedMessageBox.Show(this, Program.SaveFailureMessage); return;
                }
                Reload(true);
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ReportError("Не удалось удалить задачи", ex); }
        }

        /// <summary>Переходит к сохранённой активной задаче в календаре.</summary>
        private void Locate(object sender, EventArgs e)
        {
            if (!ReadyForOtherAction() || table.Current == null) return;
            long id = table.Current.Original.Number;
            var task = Program.ListTasksAllPersonToSave.Tasks.FirstOrDefault(t => t.Number == id);
            if (task == null) { ThemedMessageBox.Show(this, "Обновите список."); return; }
            Program.Task = task; Form1Delegat.ScrollToDate(task.DateStart.Date);
            var button = Program.ListTaskButtons.TaskButtons.FirstOrDefault(t => t.Task.Number == id);
            if (button != null) button.SelectAllButtons();
            Close();
        }

        /// <summary>Экспортирует исключительно отмеченные видимые задачи.</summary>
        private void Export(object sender, EventArgs e)
        {
            if (!ReadyForOtherAction()) return;
            var rows = Selected();
            if (rows.Length == 0) { ThemedMessageBox.Show(this, "Отметьте задачи для экспорта флажками."); return; }
            int hidden = table.CheckedItems.Count() - rows.Length;
            if (hidden > 0 && ThemedMessageBox.Show(this, "Экспортировать выбранные видимые задачи (" + rows.Length +
                ")? Скрытые выбранные задачи (" + hidden + ") не будут экспортированы.", "Экспорт", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var export = new ListTasks(); export.SetTasks(rows.Select(r => r.Original).ToList());
            string path = Path.Combine(Path.GetDirectoryName(taskFile), DateTime.Now.ToString("dd MMMM yyyy HH-mm", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")) + ".xlsm");
            try
            {
                string template = Path.Combine(Dals.ProjectFolderPath, "шаблон.xlsm");
                var store = ExcelMappingStore.Load();
                if (store.Warning != null) ThemedMessageBox.Show(this, store.Warning);
                using (var dialog = new fmExcelMapping(true, template, store.Last(true), null, null, path, rows.Length))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK || Maintenance.ShutdownRequested) return;
                    ExportSelected(dialog.OutputPath, export, dialog.ExportPlan.OutputHash != null, dialog.ExportPlan);
                }
            }
            catch (Exception ex) when (IsRecoverable(ex)) { ReportError("Не удалось подготовить экспорт Excel", ex); }
        }

        /// <summary>Записывает книгу в рабочем потоке; все сообщения и открытие результата выполняет UI-поток.</summary>
        /// <param name="path">Целевой путь книги Excel.</param>
        /// <param name="export">Снимок точно выбранных задач.</param>
        /// <param name="overwrite">Подтверждённая замена существующей книги.</param>
        /// <param name="plan">Подтверждённая область и ревизии файлов Excel.</param>
        private void ExportSelected(string path, ListTasks export, bool overwrite, ExcelExportPlan plan)
        {
            Exception exportError = null; bool workerStarted = false;
            using (var progressForm = new fmProgressBar())
            {
                progressForm.SetTextMessege("Идет формирование файла Excel");
                var worker = new Thread(() =>
                {
                    try { Dals.ExelWriteListTasks(path, export, overwrite, plan); }
                    catch (Exception ex) when (IsRecoverable(ex)) { exportError = ex; Trace.WriteLine("TimeSchedule Excel export failed: " + ex); }
                    finally
                    {
                        try { progressForm.BeginInvoke(new Action(progressForm.Close)); }
                        catch (InvalidOperationException ex) { Trace.WriteLine("TimeSchedule Excel progress window closed: " + ex); }
                    }
                });
                worker.IsBackground = true;
                progressForm.Shown += (s, e) =>
                {
                    try { worker.Start(); workerStarted = true; }
                    catch (Exception ex) when (IsRecoverable(ex)) { exportError = ex; progressForm.Close(); }
                };
                progressForm.ShowDialog(this);
                if (workerStarted) worker.Join();
            }
            if (exportError != null) { ReportError("Не удалось сформировать файл Excel", exportError); return; }
            if (!workerStarted || Maintenance.ShutdownRequested) return;
            try { ExcelMappingStore.Remember(plan.Mapping); }
            catch (Exception ex) when (ExcelMappingStore.IsSettingsError(ex))
            { ReportError("Книга сохранена, но не удалось запомнить шаблон", ex); }
            if (ThemedMessageBox.Show(this, "Книга сохранена: " + path + "\nОткрыть её?", "Экспорт",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) when (IsRecoverable(ex)) { ReportError("Книга сохранена, но не открылась", ex); }
        }

        /// <summary>Записывает диагностическую причину и отображает её пользователю.</summary>
        private void ReportError(string title, Exception ex)
        {
            Trace.WriteLine("TimeSchedule task list: " + ex);
            ThemedMessageBox.Show(this, title + ": " + ex.Message);
        }

        /// <summary>Не преобразует критические исключения процесса в штатный отказ.</summary>
        private static bool IsRecoverable(Exception ex) => !(ex is OutOfMemoryException) &&
            !(ex is AccessViolationException) && !(ex is ThreadAbortException) && !(ex is StackOverflowException);

        /// <summary>Обычный выход требует подтверждения отмены черновика; обслуживание закрывает без запроса.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!Maintenance.ShutdownRequested && !e.Cancel)
            { table.FinishEdit(); if (!ConfirmDiscard()) e.Cancel = true; }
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
