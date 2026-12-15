using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Объединенный каталог, настройка и публикация нового проекта.</summary>
    public sealed partial class TemplateProjectForm : TemplateDraftForm
    {
        /// <summary>Путь текущего хранилища и каталог.</summary>
        private readonly string file;
        /// <summary>Файлы шаблонов.</summary>
        private readonly ProjectTemplateStore store;
        /// <summary>Предотвращает повторную отправку при успешной или неопределённой записи.</summary>
        private bool submitted;
        /// <summary>Необходимо однократное обновление главного окна.</summary>
        private bool refreshRequired;
        /// <summary>Необходимо обновить главное окно, в том числе после явного пополнения справочника.</summary>
        internal bool NeedsRefresh { get => refreshRequired || PersonsChanged; private set => refreshRequired = value; }

        /// <summary>Создаёт интерфейс каталога без обращения к хранилищу.</summary>
        public TemplateProjectForm() { InitializeComponent(); }

        /// <summary>Открывает главное окно TS-07.</summary>
        internal TemplateProjectForm(string file) : this()
        {
            InitializeDraft(file, true);
            this.file = file; store = new ProjectTemplateStore(file);
            btnCreate.Click += (s, e) => Safe(() => OpenEditor(new ProjectTemplate(), null));
            btnExtract.Click += (s, e) => Safe(Extract);
            btnCopy.Click += (s, e) => Safe(CopyTemplate);
            btnOpen.Click += (s, e) => Safe(OpenTemplateFile);
            btnEdit.Click += (s, e) => Safe(() => { if (SelectedEntry() != null) OpenEditor(SelectedEntry().Template, SelectedEntry()); });
            btnChoose.Click += (s, e) => Safe(ChooseTarget);
            btnTree.Click += (s, e) => Safe(EditProjectTree);
            catalog.SelectedIndexChanged += (s, e) => { if (!loading) Safe(SelectTemplate); };
            Reload(); if (template == null) { accept.Enabled = false; btnEdit.Enabled = btnCopy.Enabled = false; }
        }

        /// <summary>Создаёт независимую копию выбранного файла.</summary>
        private void CopyTemplate()
        {
            var selected = SelectedEntry();
            if (selected == null) return;
            var copy = selected.Template.Copy(true);
            Directory.CreateDirectory(store.DirectoryPath);
            string path;
            using (var dialog = new fmFolderChoice { InitialDirectory = Path.GetDirectoryName(selected.Path), Text = "Копирование шаблона",
                InitialName = copy.Name, FileNameFor = ProjectTemplateStore.FileNameFor })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                copy.Name = dialog.SelectedName;
                path = Path.Combine(dialog.SelectedPath, ProjectTemplateStore.FileNameFor(copy.Name));
            }
            store.Save(copy, null, path);
            Reload(path);
        }

        /// <summary>Выбирает папку, а имя файла однозначно задаётся названием шаблона.</summary>
        /// <param name="owner">Владелец диалога.</param>
        /// <param name="initialDirectory">Стандартный каталог.</param>
        /// <param name="name">Название шаблона.</param>
        internal static string ChooseTemplatePath(IWin32Window owner, string initialDirectory, string name)
        {
            string filename = ProjectTemplateStore.FileNameFor(name);
            Directory.CreateDirectory(initialDirectory);
            using (var dialog = new fmFolderChoice { InitialDirectory = initialDirectory, Text = "Сохранение шаблона — " + name })
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK) return null;
                string path = ProjectTemplateStore.NormalizePath(Path.Combine(dialog.SelectedPath, filename));
                if (File.Exists(path)) throw new IOException("Файл уже существует. Выберите другую папку или название.");
                return path;
            }
        }

        /// <summary>Подключает ранее перенесённый файл, не меняя его содержимого.</summary>
        private void OpenTemplateFile()
        {
            using (var dialog = new fmFolderChoice { Text = "Открыть файл шаблона проекта",
                FilePattern = "*.template.json", InitialDirectory = store.DirectoryPath })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = ProjectTemplateStore.NormalizePath(dialog.SelectedPath);
                store.Register(path);
                Reload(path);
            }
        }

        /// <summary>Применяет проект ко всем строкам текущего черновика.</summary>
        private void ChooseTarget()
        {
            if (!TaskProjectPaths.Choose(this, settings.Tree, defaultProject, out string value)) return;
            defaultProject = value; target.Text = value;
            foreach (var row in plan) row.ProjectPaths = value;
            if (template != null) RefreshDraft();
        }

        /// <summary>Явная отдельная операция штатного редактора общего дерева.</summary>
        private void EditProjectTree()
        {
            if (!Confirm("Изменения дерева проектов сохраняются отдельно от формирования задач. Продолжить?")) return;
            settings.Verify();
            using (var dialog = new fmProjectTree())
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.SetTreeView(settings.Tree);
                dialog.SetHasLoad(HasLoad.Yes);
                dialog.ShowDialog(this);
                if (dialog.ClickButton != ClickButton.Aplly) return;
                settings.Verify();
                var tree = new TreeProjects();
                tree.SetTreeViewProjects(dialog.GetTreeView());
                tree.SaveTree();
            }
            settings = BatchSettings.Read(file); table.ProjectTree = settings.Tree; NeedsRefresh = true;
            if (template != null) RefreshDraft();
        }

        /// <summary>Текущая доступная запись либо null.</summary>
        private TemplateEntry SelectedEntry()
        {
            var entry = catalog.SelectedItem as TemplateEntry;
            return entry != null && entry.Error == null ? entry : null;
        }
        /// <summary>Перечитывает каталог после явной операции редактирования.</summary>
        private void Reload(string preferred = null)
        {
            string path = preferred ?? (catalog.SelectedItem as TemplateEntry)?.Path;
            var entries = store.Read();
            loading = true;
            try
            {
                catalog.Items.Clear();
                catalog.DisplayMember = "DisplayName";
                catalog.Items.AddRange(entries.Cast<object>().ToArray());
                var selected = entries.FirstOrDefault(e => ProjectTemplateStore.SamePath(e.Path, path));
                if (selected != null) catalog.SelectedItem = selected;
                else if (catalog.Items.Count > 0) catalog.SelectedIndex = 0;
            }
            finally { loading = false; }
            SelectTemplate();
        }
        /// <summary>Смена выбранного шаблона начинает новый изолированный план.</summary>
        private void SelectTemplate()
        {
            var entry = catalog.SelectedItem as TemplateEntry;
            templatePath.Text = entry?.Path ?? "";
            btnEdit.Enabled = btnCopy.Enabled = entry != null && entry.Error == null;
            if (entry == null) { template = null; details.Text = message.Text = ""; plan.Clear(); RefreshDraft(); return; }
            if (entry.Error != null) { template = null; details.Text = message.Text = ""; plan.Clear(); RefreshDraft(); ThemedMessageBox.Show(this, entry.Error); return; }
            template = entry.Template.Copy(); plan.Clear(); SelectDirection(template.Direction); details.Text = string.IsNullOrWhiteSpace(template.Description) ? "Описание не задано." : template.Description; Recalculate();

        }
        /// <summary>Открывает редактирование и затем перечитывает список файлов.</summary>
        private void OpenEditor(ProjectTemplate draft, TemplateEntry entry, DateTime? example = null)
        {
            using (var dialog = new TemplateEditorForm(file, draft, entry, example))
            {
                var result = dialog.ShowDialog(this);
                if (dialog.PersonsChanged)
                {
                    persons = dialog.persons; NeedsRefresh = true;
                    if (template != null) RefreshDraft();
                }
                if (result == DialogResult.OK) Reload(dialog.SavedPath);
            }
        }
        /// <summary>Извлекает выбранные ветви из полного согласованного снимка.</summary>
        private void Extract()
        {
            if (!TaskProjectPaths.Choose(this, settings.Tree, "", out string path) || string.IsNullOrWhiteSpace(path)) return;
            if (TaskProjectPaths.Parse(path).Any(p => p.Length == 1 && p[0] == "Все"))
                throw new InvalidDataException("Выберите конкретный проект, а не корень дерева.");
            var snapshot = TaskStore.ReadProject(file, out ListPersons ignored).Tasks;
            var criterion = new TaskProjectPaths.FilterCriterion(path, false, false);
            var matched = snapshot.Where(t => criterion.Matches(TaskProjectPaths.Format(t.GetTreeProjects()))).ToList();
            if (matched.Count == 0) { ThemedMessageBox.Show(this, "В выбранных проектах нет задач."); return; }
            var tasks = SelectSourceTasks(matched, path, snapshot);
            if (tasks == null || tasks.Count == 0) return;
            var draft = new ProjectTemplate { Name = string.Concat(TaskProjectPaths.Parse(path).First().Last().Select(c => ProjectTemplateStore.InvalidNameChar(c) ? '_' : c)) };
            var ids = tasks.Select((t, i) => new { t.Number, Id = (long)i + 1 }).ToDictionary(t => t.Number, t => t.Id);
            DateTime last = tasks.Max(t => t.DateFinish);
            bool comments = ThemedMessageBox.Show(this, "Включить комментарии исходных задач в переносимый шаблон?",
                "Создание шаблона", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            foreach (var t in tasks)
            {
                var row = new TemplateTask { Id = ids[t.Number], Name = t.Name, Person = t.PersonFamaly, Days = t.CountWorkingDays, Priority = t.Priority, Argb = t.Color.ToArgb() };
                row.Tags = t.Tags.ToArray();
                row.Comment = comments ? t.Comment : null;
                row.Previous.AddRange(t.Predecessors.Where(ids.ContainsKey).Select(n => ids[n]));
                row.Mode = row.Previous.Count == 0 ? TaskDependencyMode.Unspecified : t.DependencyMode;
                if (row.Mode == TaskDependencyMode.Soft)
                {
                    DateTime earliest = TaskMetadata.FirstWorkingAfter(tasks.Where(p => t.Predecessors.Contains(p.Number)).Max(p => p.DateFinish), settings.Holidays);
                    row.Offset = t.DateStart < earliest ? 0 : BatchTaskCreation.CountWorkingDays(earliest, t.DateStart, settings.Holidays) - 1;
                    row.Placement = TemplatePlacement.Automatic;
                }
                if (row.Previous.Count == 0 && !tasks.Any(x => x.Predecessors.Contains(t.Number)))
                {
                    row.Offset = Math.Max(0, BatchTaskCreation.CountWorkingDays(t.DateFinish, last, settings.Holidays) - 1);
                    row.Placement = row.Offset > 0 ? TemplatePlacement.BeforeFinish : TemplatePlacement.Automatic;
                }
                draft.Tasks.Add(row);
            }
            ThemedMessageBox.Show(this, "Внешние связи не переносятся. Сохранены внутренние предшественники, режимы и теги.");
            OpenEditor(draft, null, last);
        }
        /// <summary>Позволяет исключать найденные задачи и явно управлять учетом дочерних ветвей.</summary>
        /// <param name="matched">Задачи выбранной ветви.</param>
        /// <param name="path">Путь ветви проекта.</param>
        /// <param name="allTasks">Полный снимок для фильтра по предшественникам.</param>
        private List<Task> SelectSourceTasks(List<Task> matched, string path, IEnumerable<Task> allTasks)
        {
            using (var dialog = new TemplateSourceForm(matched, path, settings.Tree, allTasks))
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedTasks : null;
        }

        /// <summary>Публикует итоговые даты, связи и принадлежность через TS-06.</summary>
        internal override void AcceptDraft()
        {
            if (submitted || Maintenance.ShutdownRequested || Program.UserType != UserType.Admin) return;
            settings.Verify();
            var batch = BatchTaskCreation.Prepare(file, TemplateSchedule.Specs(plan, settings));
            if (!batch.IsValid)
            {
                ThemedMessageBox.Show(this, string.Join("\r\n", batch.Rows.Where(r => r.Errors.Count > 0).Select(r => r.Spec.Name + ": " + string.Join("; ", r.Errors))));
                return;
            }
            if (!Confirm("Создать задач: " + batch.Rows.Count + ". Новые исполнители: " + string.Join(", ", batch.Rows.Where(r => r.NewPerson).Select(r => r.Person).Distinct()) + "?")) return;
            submitted = true; accept.Enabled = false;
            var result = BatchTaskCreation.Commit(batch);
            if (result.Status == BatchPublicationStatus.Published)
            { NeedsRefresh = true; ThemedMessageBox.Show(this, "Создано задач: " + result.Numbers.Count); DialogResult = DialogResult.OK; Close(); }
            else if (result.Status == BatchPublicationStatus.Unknown)
            { NeedsRefresh = true; ThemedMessageBox.Show(this, "Результат записи не определён. Проверьте календарь перед повторным созданием."); Close(); }
            else
            { submitted = false; accept.Enabled = true; ThemedMessageBox.Show(this, result.Error?.Message ?? "Не удалось создать проект."); }
        }
    }
}
