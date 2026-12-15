using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
//using System.Drawing.Color;

namespace time_schedule
{
    enum TypeStartWork
    {
        DateStart,
        TaskBefor
    }
    public enum CreateOrChange
    {
        Create,
        Change,
        ChangeToSelectTasks
    }
    public partial class fmAddChangeTask : UnifiedWindowForm
    {
        Task thisTask = new Task();
        private DateTime FinishDateBeforeChange;
        /// <summary>Снимок именно открытой задачи, независимый от глобально выбранной задачи.</summary>
        private Task editorOriginal;
        /// <summary>Не пересчитывает исходные даты при заполнении существующей карточки.</summary>
        private bool loadingTaskDates;
        /// <summary>Панель новых полей, отсутствующая в режиме прежней групповой правки.</summary>
        private Panel metadataPanel;
        /// <summary>Только отображение назначения тегов; редактирование в отдельном окне.</summary>
        private TextBox metadataTags;
        /// <summary>Только краткое отображение комментария.</summary>
        private TextBox metadataComment;
        /// <summary>Независимый черновик упорядоченных тегов.</summary>
        private string[] draftTags = Array.Empty<string>();
        /// <summary>Справочник опубликован независимо от результата карточки.</summary>
        private bool catalogWasChanged;
        /// <summary>Независимый черновик комментария.</summary>
        private string draftComment = "";
        /// <summary>Явный выбор режима связи с предшественником.</summary>
        private ComboBox dependencyMode;
        /// <summary>Полный набор предшественников, изменяемый только после подтверждения выбора.</summary>
        private long[] draftPredecessors = Array.Empty<long>();
        /// <summary>Краткое отображение всех номеров предшественников.</summary>
        private TextBox predecessorNumbers;
        /// <summary>Исходная координата нижней команды копирования для группового режима.</summary>
        private int copyOriginalTop;
        /// <summary>Путь проекта, открытого в карточке.</summary>
        private string metadataProjectFile;
        /// <summary>Кнопка просмотра сохранённой истории существующей задачи.</summary>
        private Button journalButton;
        /// <summary>Отпечатки редактируемой задачи и её зависимых задач на момент открытия формы.</summary>
        private Dictionary<long, string> expectedTaskVersions = new Dictionary<long, string>();
        LoadRefreshForm thisloadRefreshForm;
        public TreeProjects TreeProjects
        {
            get; private set;
        } = new TreeProjects();
        public CreateOrChange CreateOrChange { get; private set; }
        public ClickButton ClickButton
        {
            get; private set;
        } = ClickButton.Cancel;
        private static List<string> Persons
        {
            get; set;
        } = new List<string>();
        bool IsFirstClickCmBxPerson = true;
        public fmAddChangeTask(LoadRefreshForm loadRefreshForm)
        {

            InitializeComponent();
            InitializeMetadataEditor();
            InitializeEditorTheme();
            thisloadRefreshForm = loadRefreshForm;
        }
        public fmAddChangeTask()
        {

            InitializeComponent();
            InitializeMetadataEditor();
            InitializeEditorTheme();
        }
        public NumericUpDown GetPriority()
        {
            return nUpDnPrioirity;
        }
        public ComboBox GetStatus()
        {
            return cmBxTaskStatus;
        }
        public ComboBox GetPerson()
        {
            return cmBxPerson;
        }
        public Button GetColor()
        {
            return bTnColor;
        }
        public TextBox GetProject()
        {
            return tBxProjects;
        }
        public void SetCreateOrChange(CreateOrChange createOrChange)
        {
            CreateOrChange = createOrChange;
            bool single = createOrChange != CreateOrChange.ChangeToSelectTasks;
            metadataPanel.Visible = single;
            journalButton.Visible = createOrChange == CreateOrChange.Change;
            btnCopyAnotherProject.Top = single ? metadataPanel.Bottom + 7 : copyOriginalTop + 29;
            journalButton.Top = btnCopyAnotherProject.Top;
            ClientSize = new Size(ClientSize.Width, btnCopyAnotherProject.Bottom + 14);
        }

        /// <summary>Размещает две компактные строки просмотра и выбор режима связи без изменения прежних контролов.</summary>
        private void InitializeMetadataEditor()
        {
            copyOriginalTop = btnCopyAnotherProject.Top;
            groupBox1.Height += 29;
            groupBox2.Height += 29;
            label3.Top += 29;
            dTmTaskDateStart.Top += 29;
            rBnDayStart.Top += 29;
            label4.Top += 29;
            dTmTaskDateFinish.Top += 29;
            rBnDayFinish.Top += 29;
            nUpDnPreviousTask.Visible = false;
            predecessorNumbers = new TextBox { Name = "predecessorNumbers", ReadOnly = true,
                Bounds = nUpDnPreviousTask.Bounds, TabStop = false };
            groupBox1.Controls.Add(predecessorNumbers);
            label6.Text = "После задач:";
            metadataPanel = new Panel { Bounds = new Rectangle(10, groupBox1.Bottom + 8, ClientSize.Width - 22, 47),
                Name = "metadataPanel", TabIndex = 30 };
            int right = 290;
            var tagsLabel = new Label { Text = "Теги", AutoSize = true, Location = new Point(0, 0) };
            var commentLabel = new Label { Text = "Комментарий", AutoSize = true, Location = new Point(right, 0) };
            metadataTags = new TextBox { Name = "metadataTags", AccessibleName = "Теги задачи", ReadOnly = true,
                Bounds = new Rectangle(0, 19, 244, 22), TabStop = false };
            metadataComment = new TextBox { Name = "metadataComment", AccessibleName = "Комментарий задачи", ReadOnly = true,
                Bounds = new Rectangle(right, 19, metadataPanel.Width - right - 34, 22), TabStop = false };
            var editTags = new Button { Text = "…", AccessibleName = "Просмотр и редактирование тегов", Bounds = new Rectangle(250, 18, 28, 24) };
            var editComment = new Button { Text = "…", AccessibleName = "Просмотр и редактирование комментария",
                Bounds = new Rectangle(metadataPanel.Width - 28, 18, 28, 24) };
            editTags.Click += (sender, args) => EditTaskTags();
            editComment.Click += (sender, args) => EditTaskComment();
            var modeLabel = new Label { Text = "Режим связи:", AutoSize = true, Location = new Point(6, 105) };
            dependencyMode = new ComboBox { Name = "dependencyMode", DropDownStyle = ComboBoxStyle.DropDownList,
                Bounds = new Rectangle(100, 100, 178, 24), Enabled = false };
            dependencyMode.Items.AddRange(new object[] { TaskMetadata.DependencyLabel(TaskDependencyMode.Hard),
                TaskMetadata.DependencyLabel(TaskDependencyMode.Soft) });
            dependencyMode.SelectedIndex = 1;
            dependencyMode.SelectedIndexChanged += (sender, args) => UpdateDependencyControls(true);
            groupBox1.Controls.AddRange(new Control[] { modeLabel, dependencyMode });
            metadataPanel.Controls.AddRange(new Control[] { tagsLabel, commentLabel, metadataTags,
                metadataComment, editTags, editComment });
            Controls.Add(metadataPanel);
            btnCopyAnotherProject.Top = metadataPanel.Bottom + 7;
            journalButton = new Button { Text = "Журнал изменений", Bounds = new Rectangle(10,
                btnCopyAnotherProject.Top, 170, btnCopyAnotherProject.Height), Enabled = false, Visible = false };
            journalButton.Click += (sender, args) => DateJournalDialogs.Open(this, metadataProjectFile, editorOriginal?.PersistentId);
            Controls.Add(journalButton);
            ClientSize = new Size(ClientSize.Width, btnCopyAnotherProject.Bottom + 14);
        }

        /// <summary>Загружает текущие назначения, не меняя сохранённый режим и даты.</summary>
        private void LoadMetadataEditor()
        {
            metadataProjectFile = Path.GetFullPath(Dals.TakeMainPathFile(Constants.TASKS_BIN));
            journalButton.Enabled = editorOriginal != null && editorOriginal.PersistentId != Guid.Empty;
            draftTags = editorOriginal == null ? Array.Empty<string>() : editorOriginal.Tags.ToArray();
            draftComment = editorOriginal == null ? "" : editorOriginal.Comment;
            loadingTaskDates = true;
            if (editorOriginal != null && editorOriginal.Predecessors.Count > 0 &&
                editorOriginal.DependencyMode == TaskDependencyMode.Unspecified)
                dependencyMode.Items.Add(TaskMetadata.DependencyLabel(TaskDependencyMode.Unspecified));
            dependencyMode.SelectedIndex = editorOriginal != null && editorOriginal.Predecessors.Count > 0
                ? ModeIndex(editorOriginal.DependencyMode) : 1;
            loadingTaskDates = false;
            UpdateDependencyControls(false);
            RefreshMetadataSummary();
        }

        /// <summary>Отображает метаданные кратко, не допускает свободный ввод в карточке.</summary>
        private void RefreshMetadataSummary()
        {
            metadataTags.Text = string.Join("; ", draftTags);
            metadataComment.Text = string.Join(" ", draftComment.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Открывает справочник и упорядоченные назначения текущей задачи.</summary>
        private void EditTaskTags()
        {
            try
            {
                using (var dialog = new TaskTagsEditor(metadataProjectFile, draftTags, Program.UserType == UserType.Admin, catalogChanged: RebaseCatalogChange))
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    { draftTags = dialog.Tags; RefreshMetadataSummary(); }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is System.Runtime.Serialization.SerializationException)
            {
                System.Diagnostics.Trace.WriteLine("TimeSchedule tag editor: " + ex);
                ThemedMessageBox.Show(this, "Не удалось открыть справочник тегов: " + ex.Message);
            }
        }

        /// <summary>Согласует черновик карточки с собственной публикацией справочника, не принимая сторонние изменения.</summary>
        /// <param name="before">Снимок подтверждённых назначений до правки.</param>
        /// <param name="after">Опубликованный снимок после правки справочника.</param>
        /// <param name="oldTag">Прежнее имя.</param>
        /// <param name="newTag">Новое имя или null при удалении.</param>
        private void RebaseCatalogChange(ListTasks before, ListTasks after, string oldTag, string newTag)
        {
            draftTags = TaskMetadata.ReplaceTag(draftTags, oldTag, newTag);
            var prior = before.Tasks.ToDictionary(t => t.Number);
            catalogWasChanged = true;
            foreach (var task in after.Tasks.Where(t => prior.ContainsKey(t.Number) &&
                prior[t.Number].Tags.Contains(oldTag, StringComparer.OrdinalIgnoreCase)))
                if (expectedTaskVersions.TryGetValue(task.Number, out string expected) &&
                    expected == TaskStore.Fingerprint(prior[task.Number]))
                {
                    expectedTaskVersions[task.Number] = TaskStore.Fingerprint(task);
                    if (editorOriginal?.Number == task.Number) editorOriginal = task;
                }
            RefreshMetadataSummary();
        }

        /// <summary>Открывает полный текст и принимает его только после подтверждения отдельной формы.</summary>
        private void EditTaskComment()
        {
            using (var dialog = new TaskCommentEditor(draftComment, Program.UserType == UserType.Admin))
                if (dialog.ShowDialog(this) == DialogResult.OK)
                { draftComment = dialog.Comment; RefreshMetadataSummary(); }
        }

        /// <summary>Передаёт черновик в модель только при сохранении или явном копировании.</summary>
        /// <param name="task">Новая или заменяющая запись.</param>
        private void ApplyMetadataEditor(Task task)
        {
            task.SetTags(draftTags);
            task.SetComment(draftComment);
        }

        /// <summary>Индекс строки комбобокса для сохранённого режима.</summary>
        private static int ModeIndex(TaskDependencyMode mode) => mode == TaskDependencyMode.Hard ? 0 :
            mode == TaskDependencyMode.Soft ? 1 : 2;

        /// <summary>Выбранный режим, независимый от текста комбобокса.</summary>
        private TaskDependencyMode SelectedDependencyMode => dependencyMode.SelectedIndex == 0 ? TaskDependencyMode.Hard :
            dependencyMode.SelectedIndex == 1 ? TaskDependencyMode.Soft : TaskDependencyMode.Unspecified;

        /// <summary>Обновляет доступность ручной даты; при явном выборе жёсткой связи совмещает начало с границей.</summary>
        /// <param name="align">Разрешить сдвиг только при действии пользователя, не при загрузке.</param>
        private void UpdateDependencyControls(bool align)
        {
            if (dependencyMode == null || loadingTaskDates) return;
            bool admin = Program.UserType == UserType.Admin;
            bool linked = rBnPreviousTask.Checked && draftPredecessors.Length > 0;
            dependencyMode.Enabled = admin && linked;
            dTmTaskDateStart.Enabled = admin && (!linked || SelectedDependencyMode == TaskDependencyMode.Soft);
            if (align && linked && TryEarliestStart(draftPredecessors, out DateTime earliest) &&
                (SelectedDependencyMode == TaskDependencyMode.Hard || dTmTaskDateStart.Value.Date < earliest))
                AlignStart(earliest);
        }

        /// <summary>Определяет границу по последнему окончанию всех выбранных задач текущего снимка.</summary>
        /// <param name="numbers">Номера предшественников.</param>
        /// <param name="earliest">Первый допустимый рабочий день.</param>
        private bool TryEarliestStart(long[] numbers, out DateTime earliest)
        {
            earliest = default(DateTime);
            var parents = Program.ListTasksAllPersonToSave.Tasks.Where(t => numbers.Contains(t.Number)).ToArray();
            if (parents.Length != numbers.Length || parents.Length == 0) return false;
            DateTime finish = parents.Max(t => t.DateFinish);
            if (finish >= dTmTaskDateStart.MaxDate) return false;
            earliest = TaskMetadata.FirstWorkingAfter(finish, Program.listNonWorkingDays.NonWorkingDays);
            return earliest >= dTmTaskDateStart.MinDate && earliest <= dTmTaskDateStart.MaxDate;
        }

        /// <summary>Переносит начало, не допуская обратного интервала при заданном окончании.</summary>
        /// <param name="earliest">Новая ранняя дата начала.</param>
        private void AlignStart(DateTime earliest)
        {
            if (rBnDayFinish.Checked && earliest > dTmTaskDateFinish.Value.Date)
                rBnWorksDay.Checked = true;
            dTmTaskDateStart.Value = earliest;
        }

        /// <summary>Отображает номера и наименования всех предшественников без возможности свободного ввода.</summary>
        private void RefreshPredecessors()
        {
            var numbers = new HashSet<long>(draftPredecessors);
            var names = Program.ListTasksAllPersonToSave.Tasks.Where(t => numbers.Contains(t.Number))
                .ToDictionary(t => t.Number, t => t.Name);
            predecessorNumbers.Text = string.Join("; ", draftPredecessors);
            tBxPreviousTask.Text = string.Join("; ", draftPredecessors.Select(n =>
                names.TryGetValue(n, out string name) ? name : "№ " + n + " (не найдена)"));
        }

        private void radioButton1_CheckedChanged(object sender, EventArgs e)
        {
            if (rBnWorksDay.Checked)
            {
                nUpDnCounWorkDay.Enabled = true;
                dTmTaskDateFinish.Enabled = false;
            }
            if (!rBnWorksDay.Checked)
            {
                nUpDnCounWorkDay.Enabled = false;
                dTmTaskDateFinish.Enabled = true;
            }
            WorkDaysDatesCalculate();
        }
        private void ControlToReadOnly(Control control)
        {
            if (control is Button || control is RadioButton)
                control.Enabled = false;
            if (control is TextBox)
                (control as TextBox).ReadOnly = true;
            if (control is NumericUpDown)
            {
                (control as NumericUpDown).ReadOnly = true;
                (control as NumericUpDown).Increment = 0;
            }
            if (control is DateTimePicker)
            {
                (control as DateTimePicker).Enabled = false;
            }
            if (control is ComboBox && control != cmBxTaskStatus)
            {
                (control as ComboBox).DropDownStyle = ComboBoxStyle.DropDownList;
                for (int i = 0; i < (control as ComboBox).Items.Count; i++)
                {
                    if ((control as ComboBox).Items[i].ToString() != (control as ComboBox).Text)
                    {
                        (control as ComboBox).Items.RemoveAt(i);
                        i--;
                    }
                }
            }
            if (control is GroupBox)
            {
                foreach (Control controlInGbx in (control as GroupBox).Controls)
                {
                    ControlToReadOnly(controlInGbx);
                }
            }

        }
        private void ControlToNotEnabled(Control control)
        {
            if (control is RadioButton)
                control.Enabled = false;
            if (control is TextBox)
                (control as TextBox).Enabled = false;
            if (control is NumericUpDown)
            {
                (control as NumericUpDown).Enabled = false;
            }
            if (control is DateTimePicker)
            {
                (control as DateTimePicker).Enabled = false;
            }
            if (control is ComboBox)
            {
                (control as ComboBox).Enabled = false;
            }
            if (control is GroupBox)
            {
                foreach (Control controlInGbx in (control as GroupBox).Controls)
                {
                    ControlToNotEnabled(controlInGbx);
                }
            }

        }

        private void fmAddTask_Load(object sender, EventArgs e)
        {

            foreach (int element in Enum.GetValues(typeof(TaskStatusRus)))
            {
                cmBxTaskStatus.Items.Add(((TaskStatusRus)element).ToString().Replace('_', ' '));
            }
            if (CreateOrChange != CreateOrChange.ChangeToSelectTasks)
            {
                FinishDateBeforeChange = Program.ListTasksAllPersonToSave.GetMaxDateFinishTasks();

                bTnColor.FlatStyle = FlatStyle.Flat;
                if (CreateOrChange == CreateOrChange.Change)
                {
                    thisloadRefreshForm?.Invoke();
                    LoadFmAddTaskToCangeTask();
                }
                if (CreateOrChange == CreateOrChange.Create)
                    LoadFmAddTaskToCreateTask();
                LoadMetadataEditor();
                if (Program.UserType != UserType.Admin)
                {
                    foreach (Control control in WindowContentControls)
                    {
                        ControlToReadOnly(control);
                    }
                    cmBxTaskStatus.Enabled = true;
                    btnCreateTask.Enabled = true;
                    btnCancel.Enabled = true;
                    journalButton.Enabled = editorOriginal != null && editorOriginal.PersistentId != Guid.Empty;
                }
                
            }
            Thread thread = new Thread(WtriteComboBoxThread);
            thread.Start(this);
            if (CreateOrChange == CreateOrChange.ChangeToSelectTasks)
            {
                foreach (Control control in WindowContentControls)
                {
                    ControlToNotEnabled(control);
                }

                TreeProjects.GetTreeFromFile();
                AddCheckBoxForEnabled(cmBxTaskStatus);
                AddCheckBoxForEnabled(nUpDnPrioirity);
                AddCheckBoxForEnabled(tBxProjects);
                AddCheckBoxForEnabled(cmBxPerson);
                AddCheckBoxForEnabled(bTnColor);
                bTnColor.Enabled = false;
                btnCopyAnotherProject.Enabled = false;
            }
            PushTBxProjects();
            this.TopLevel = true;
        }
        delegate void WriteCmBx();
        private void WriteToCmBxPerson(ComboBox comboBox, string[] stringArray)
        {
            comboBox.Items.AddRange(stringArray);
        }

        private void PushTBxProjects()
        {
            tBxProjects.Clear();
            foreach (TreeNode treeNode in TreeProjects.ListTreeNode)
            {
                if (treeNode.Checked)
                {
                    tBxProjects.Text += "<" + treeNode.Text + "> ";
                    break;
                }
                PushTBxProjects(treeNode);
            }
        }
        private void PushTBxProjects(TreeNode treeNode)
        {
            foreach (TreeNode chTreeNode in treeNode.Nodes)
            {
                if (chTreeNode.Checked)
                {
                    tBxProjects.Text += "<" + chTreeNode.Text + "> ";
                }
                else
                {
                    PushTBxProjects(chTreeNode);
                }
            }

        }
        private void AddCheckBoxForEnabled(Control control)
        {
            CheckBox checkBox = new CheckBox();
            checkBox.Text = string.Empty;

            checkBox.Width = 13;
            control.Width -= (checkBox.Width + 5);
            checkBox.Location = new Point(
                control.Location.X + control.Width + 5,
                control.Location.Y);
            control.Parent.Controls.Add(checkBox);
            checkBox.MouseClick += CheckBox_MouseClick;
            void CheckBox_MouseClick(object sender, MouseEventArgs e)
            {
                if (checkBox.Checked)
                {
                    control.Enabled = true;
                }
                if (!checkBox.Checked)
                {
                    control.Enabled = false;
                }
            }
        }



        private void LoadFmAddTaskToCreateTask()
        {
            if (cmBxTaskStatus.Items.Count > 0)
                cmBxTaskStatus.Text = cmBxTaskStatus.Items[0].ToString();
            if (cmBxPerson.Items.Count > 0)
                cmBxPerson.Text = cmBxPerson.Items[0].ToString();
            if (Program.Person.PersonFamaly != string.Empty)
                cmBxPerson.Text = Program.Person.PersonFamaly;
            rBnWorksDay.Checked = true;
            rBnDayStart.Checked = true;
            nUpDnPreviousTask.Enabled = false;
            tBxPreviousTask.Enabled = false;
            bTnColor.BackColor = Program.TaskColor;
            TreeProjects.GetTreeFromFile();

        }
        private void LoadFmAddTaskToCangeTask()
        {
            editorOriginal = Program.Task;
            nUpDnTaskNumber.Visible = true;
            nUpDnTaskNumber.Value = Program.Task.Number;
            lBlTaskNum.Visible = true;
            tBxTaskName.Text = Program.Task.Name;
            bTnColor.BackColor = Program.Task.Color;
            cmBxPerson.Items.Add(Program.Task.PersonFamaly);
            cmBxPerson.Text = Program.Task.PersonFamaly;
            cmBxTaskStatus.Text = (
                (TaskStatusRus)Enum.Parse(
                    typeof(TaskStatus),
                    Program.Task.Status.ToString(),
                    true)
                ).ToString().Replace('_', ' ');
            loadingTaskDates = true;
            rBnDayStart.Checked = true;
            draftPredecessors = Program.Task.Predecessors.ToArray();
            nUpDnPrioirity.Value = Program.Task.Priority;
            if (draftPredecessors.Length > 0) rBnPreviousTask.Checked = true;
            RefreshPredecessors();
            rBnWorksDay.Checked = true;
            nUpDnCounWorkDay.Value = Program.Task.CountWorkingDays;
            dTmTaskDateStart.Value = Program.Task.DateStart.Date;
            dTmTaskDateFinish.Value = Program.Task.DateFinish.Date;
            loadingTaskDates = false;
            TreeProjects.GetTreeFromTask(Program.Task);
            try
            {
                expectedTaskVersions = TaskStore.CaptureWithDependents(
                    Program.ListTasksAllPersonToSave, Program.Task.Number);
                expectedTaskVersions[Program.Task.Number] = TaskStore.Fingerprint(Program.Task);
            }
            catch (TaskConflictException ex)
            {
                btnCreateTask.Enabled = false;
                ThemedMessageBox.Show(ex.Message);
            }
        }
        public void WorkDaysDatesCalculate()
        {
            if (loadingTaskDates) return;
            if (rBnDayFinish.Checked)
            {
                thisTask = new Task(dTmTaskDateStart.Value.Date, dTmTaskDateFinish.Value.Date);
                nUpDnCounWorkDay.Value = thisTask.CountWorkingDays;
            }
            if (rBnWorksDay.Checked)
            {
                thisTask = new Task(dTmTaskDateStart.Value.Date, Convert.ToInt32(nUpDnCounWorkDay.Value));
                dTmTaskDateFinish.Value = thisTask.DateFinish;
            }
        }
        private void dTTaskDateStart_ValueChanged(object sender, EventArgs e)
        {
            if (!loadingTaskDates && rBnPreviousTask.Checked && draftPredecessors.Length > 0 &&
                TryEarliestStart(draftPredecessors, out DateTime earliest) &&
                dTmTaskDateStart.Value.Date < earliest)
            {
                AlignStart(earliest);
                return;
            }
            Program.listNonWorkingDays.NonWorkDaysWrite(
                dTmTaskDateStart.Value.Date,
                dTmTaskDateFinish.Value.Date
                );
            WorkDaysDatesCalculate();
        }
        private void taskDateFinishCalculate()
        {

        }

        private void nUpDnCounWorkDay_ValueChanged(object sender, EventArgs e)
        {
            WorkDaysDatesCalculate();
        }

        private void dTmTaskDateFinish_ValueChanged(object sender, EventArgs e)
        {
            Program.listNonWorkingDays.NonWorkDaysWrite(
                dTmTaskDateStart.Value.Date,
                dTmTaskDateFinish.Value.Date
                );
            WorkDaysDatesCalculate();
        }

        private void rBnDayStart_CheckedChanged(object sender, EventArgs e)
        {

        }

        private void rBnDayFinish_CheckedChanged(object sender, EventArgs e)
        {

        }

        private void rBtPreviousTask_CheckedChanged(object sender, EventArgs e)
        {
            if (!rBnPreviousTask.Checked)
            {
                dTmTaskDateStart.Enabled = true;
                if (!loadingTaskDates)
                {
                    draftPredecessors = Array.Empty<long>();
                    if (predecessorNumbers != null) RefreshPredecessors();
                    if (dependencyMode != null) dependencyMode.SelectedIndex = 1;
                }
                btnPreviousTask.Enabled = false;
                nUpDnPreviousTask.Enabled = false;
            }
            if (rBnPreviousTask.Checked)
            {
                btnPreviousTask.Enabled = true;
                dTmTaskDateStart.Enabled = false;
            }
            UpdateDependencyControls(false);
        }
        /// <summary>Выбирает исходный RGB в палитре без записи в задачу до подтверждения редактора.</summary>
        private void bTnColor_Click(object sender, EventArgs e)
        {
            using (var palette = new TaskColorPaletteForm(bTnColor.BackColor))
            {
                palette.PositionBeforeShow(this);
                if (palette.ShowDialog(this) != DialogResult.OK) return;
                bTnColor.BackColor = palette.SelectedColor;
                Program.TaskColor = palette.SelectedColor;
            }
        }
        private void WriteNewNonWorkigDays()
        {
            Program.listNonWorkingDays.NonWorkingDays.Sort();
            int newCountDaysAfterChange = (dTmTaskDateFinish.Value.Date - FinishDateBeforeChange).Days;
            if (newCountDaysAfterChange < 0)
                return;
            const int DIFFRENCE_QUANTITY_LAST_INDEX = 1;
            int lastIndex = Program.listNonWorkingDays.NonWorkingDays.Count - DIFFRENCE_QUANTITY_LAST_INDEX;
            DateTime newMaxDateFinish =
                Program.listNonWorkingDays.NonWorkingDays[lastIndex].AddDays(newCountDaysAfterChange);
            Program.listNonWorkingDays.NonWorkDaysWrite(FinishDateBeforeChange, newMaxDateFinish);
        }
        /// <summary>Сохраняет одну задачу или передаёт массовый выбор вызывающей форме.</summary>
        private void btnCreateChangeTask_Click(object sender, EventArgs e)
        {
            ClickButton = ClickButton.Aplly;
            if (CreateOrChange == CreateOrChange.ChangeToSelectTasks)
            {
                this.Close();
                return;
            }
            if (IsTBxTaskNameEmpty())
            {
                return;
            }
            if (!string.Equals(metadataProjectFile, Path.GetFullPath(Dals.TakeMainPathFile(Constants.TASKS_BIN)), StringComparison.OrdinalIgnoreCase))
            {
                ClickButton = ClickButton.Cancel;
                ThemedMessageBox.Show(this, "Проект изменился. Откройте карточку заново.");
                return;
            }
            bool linked = rBnPreviousTask.Checked && draftPredecessors.Length > 0;
            if (rBnPreviousTask.Checked && !linked)
            {
                ClickButton = ClickButton.Cancel;
                ThemedMessageBox.Show(this, "Выберите предшественника или режим «По дате начала».");
                return;
            }
            if (linked && SelectedDependencyMode == TaskDependencyMode.Unspecified &&
                (editorOriginal == null || !editorOriginal.Predecessors.SequenceEqual(draftPredecessors) ||
                 editorOriginal.DependencyMode != TaskDependencyMode.Unspecified ||
                 editorOriginal.DateStart != dTmTaskDateStart.Value.Date || editorOriginal.DateFinish != dTmTaskDateFinish.Value.Date))
            {
                ClickButton = ClickButton.Cancel;
                ThemedMessageBox.Show(this, "Выберите жёсткую или мягкую связь.");
                return;
            }
            if (linked && (editorOriginal == null || !editorOriginal.Predecessors.SequenceEqual(draftPredecessors) ||
                editorOriginal.DependencyMode != SelectedDependencyMode || editorOriginal.DateStart != dTmTaskDateStart.Value.Date ||
                editorOriginal.DateFinish != dTmTaskDateFinish.Value.Date) &&
                (!TryEarliestStart(draftPredecessors, out DateTime earliest) ||
                dTmTaskDateStart.Value.Date < earliest ||
                SelectedDependencyMode == TaskDependencyMode.Hard && dTmTaskDateStart.Value.Date != earliest))
            {
                ClickButton = ClickButton.Cancel;
                ThemedMessageBox.Show(this, "Дата начала не соответствует выбранным предшественникам. Уточните связи или дату начала.");
                return;
            }
            if (CreateOrChange == CreateOrChange.Change && editorOriginal != null &&
                editorOriginal.DateFinish != dTmTaskDateFinish.Value.Date)
                WriteNewNonWorkigDays();
            var result = Program.SaveProgramData(PushNewTaskInListTasks, expectedTaskVersions,
                new DateJournalIntent { Source = DateJournalSource.Card,
                    Roots = editorOriginal == null ? Array.Empty<long>() : new[] { editorOriginal.Number } });
            if (result == Result.Sucess)
            {
                Program.fmMain.ShowProgressbarAndMakeRefresh();
                this.Close();
                return;
            }
            ClickButton = ClickButton.Cancel;
            if (result != Result.Canceled)
                ThemedMessageBox.Show("Не удалось сохранить изменения. " + Program.SaveFailureMessage);
        }

        /// <summary>Создаёт задачу либо изменяет выбранную в рамках подтверждённого снимка.</summary>
        private void PushNewTaskInListTasks()
        {
            Task task = new Task();
            if (CreateOrChange == CreateOrChange.Create)
            {
                task = GetTaskForCreateChange(Program.ListTasksAllPersonToSave.GetNextNumForTask());
                task.GetTreeProjects().SetTreeViewProjects(TreeProjects.ListTreeNode);
                ApplyMetadataEditor(task);
                task.SetPredecessors(draftPredecessors, SelectedDependencyMode);
                Program.ListTasksAllPersonToSave.AddTask(task);
                if (task.Predecessors.Count != 0)
                    ValidateCardDependencies(task);
            }
            if (CreateOrChange == CreateOrChange.Change)
            {
                RewriteTasks();
            }
        }

        /// <summary>Заменяет выбранную задачу, сохраняя её исходный цвет при редактировании без прав администратора.</summary>
        private void RewriteTasks()
        {
            Task task = GetTaskForCreateChange(Convert.ToInt32(nUpDnTaskNumber.Value));
            task.GetTreeProjects().SetTreeViewProjects(TreeProjects.ListTreeNode);
            bool found = false;
            for (int i = 0; i < Program.ListTasksAllPersonToSave.Tasks.Count; i++)
            {
                if (Program.ListTasksAllPersonToSave.Tasks[i].Number == nUpDnTaskNumber.Value)
                {
                    Task previous = Program.ListTasksAllPersonToSave.Tasks[i];
                    task.CopyMetadataFrom(previous, true);
                    bool linksChanged = !previous.Predecessors.SequenceEqual(draftPredecessors) ||
                        draftPredecessors.Length > 0 && previous.DependencyMode != SelectedDependencyMode;
                    if (linksChanged) task.SetPredecessors(draftPredecessors, SelectedDependencyMode);
                    ApplyMetadataEditor(task);
                    if (Program.UserType != UserType.Admin)
                        task.SetTaskColor(previous.Color);
                    Program.ListTasksAllPersonToSave.Tasks[i] = task;
                    if (linksChanged || previous.DateStart != task.DateStart || previous.DateFinish != task.DateFinish)
                        ValidateCardDependencies(task);
                    found = true;
                    break;
                }
            }
            if (!found)
                throw new TaskConflictException("Редактируемая задача удалена другим пользователем.");
        }

        private Boolean IsTBxTaskNameEmpty()
        {
            if (tBxTaskName.Text == "" && CreateOrChange != CreateOrChange.ChangeToSelectTasks)
            {
                ThemedMessageBox.Show(
                    "Использвание пустых наименований задач недопустимо!",
                    "Предупреждение",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return true;
            }
            return false;
        }
        /// <summary>Проверяет новый снимок и применяет единый расчёт зависимых дат без рекурсии.</summary>
        /// <param name="task">Уже подготовленная корневая запись в актуальном снимке под блокировкой.</param>
        private void ValidateCardDependencies(Task task)
        {
            var graph = TaskDependencyGraph.ForDateChange(Program.ListTasksAllPersonToSave.Tasks, task.Number);
            var holidays = BatchSettings.ReadHolidays(Dals.TakeMainPathFile(Constants.TASKS_BIN));
            if (task.Predecessors.Count != 0)
            {
                DateTime earliest = graph.EarliestStart(task, holidays);
                if (task.DependencyMode == TaskDependencyMode.Unspecified ||
                    task.DateStart < earliest || task.DependencyMode == TaskDependencyMode.Hard && task.DateStart != earliest)
                    throw new InvalidDataException("Начало задачи не соответствует режиму связи. Допустимая дата: " + earliest.ToShortDateString());
            }
            foreach (TaskDependencyDateChange change in graph.Calculate(new[] { task.Number }, holidays))
            {
                if (!expectedTaskVersions.ContainsKey(change.Number))
                    throw new TaskConflictException("Появилась новая зависимая задача. Откройте карточку заново.");
                Task dependent = Program.ListTasksAllPersonToSave.Tasks.Single(t => t.Number == change.Number);
                dependent.ApplyVerifiedDateRange(change.Start, change.Finish, change.WorkingDays);
            }
        }
        /// <summary>Собирает значения карточки, сохраняя исходную длительность при неизменных датах.</summary>
        /// <param name="numTask">Номер создаваемой или редактируемой задачи.</param>
        private Task GetTaskForCreateChange(long numTask)
        {
            TaskStatus taskStatus =
                (TaskStatus)Enum.Parse(
                                        typeof(TaskStatusRus),
                                        cmBxTaskStatus.Text.Replace(' ', '_'),
                                        true
                                        );
            return new Task
                (
                taskStatus,
                tBxTaskName.Text,
                cmBxPerson.Text,
                numTask,
                draftPredecessors.FirstOrDefault(),
                dTmTaskDateStart.Value.Date,
                dTmTaskDateFinish.Value.Date,
                editorOriginal != null && editorOriginal.DateStart == dTmTaskDateStart.Value.Date &&
                    editorOriginal.DateFinish == dTmTaskDateFinish.Value.Date
                    ? editorOriginal.CountDays : (dTmTaskDateFinish.Value.Date - dTmTaskDateStart.Value.Date).Days + 1,
                Convert.ToInt32(nUpDnCounWorkDay.Value),
                bTnColor.BackColor,
                Convert.ToInt32(nUpDnPrioirity.Value)
                );
        }
        private void cmBxPerson_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        /// <summary>Выбирает несколько предшественников из полного проекта, не изменяя глобально выбранную задачу.</summary>
        private void btnPreviousTask_Click(object sender, EventArgs e)
        {
            try
            {
                var snapshot = Program.ListTasksAllPersonToSave;
                long self = editorOriginal?.Number ?? 0;
                using (var dialog = new TaskPredecessorEditor(snapshot.Tasks, BatchSettings.Read(metadataProjectFile).Tree, new[] { self }, draftPredecessors))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    long[] selected = dialog.Numbers;
                    if (selected.Length > 0 && !TryEarliestStart(selected, out _))
                    {
                        ThemedMessageBox.Show(this, "Начало после предшественников находится вне диапазона календаря.");
                        return;
                    }
                    bool first = draftPredecessors.Length == 0;
                    draftPredecessors = selected;
                    if (selected.Length == 0) rBnDayStart.Checked = true;
                    if (first || SelectedDependencyMode == TaskDependencyMode.Unspecified)
                        dependencyMode.SelectedIndex = 1;
                    RefreshPredecessors();
                    UpdateDependencyControls(true);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is InvalidOperationException ||
                ex is UnauthorizedAccessException || ex is System.Runtime.Serialization.SerializationException)
            {
                System.Diagnostics.Trace.WriteLine("TimeSchedule predecessors: " + ex);
                ThemedMessageBox.Show(this, "Не удалось выбрать предшественников: " + ex.Message);
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            this.TopMost = false;
            this.Close();
        }

        private void nUpDnCounWorkDay_KeyUp(object sender, KeyEventArgs e)
        {
            WorkDaysDatesCalculate();
        }

        private void label8_Click(object sender, EventArgs e)
        {

        }

        private void addPerson_Click(object sender, EventArgs e)
        {
            fmAddPerson fmAddPerson = new fmAddPerson();

            fmAddPerson.ShowDialog();

            cmBxPerson.Items.Clear();
            foreach (Person person in Program.listPersons.Persons)
            {
                cmBxPerson.Items.Add(person.PersonFamaly);
            }
            if (fmAddPerson.CreatePerson == CreatePerson.yes)
                cmBxPerson.Text = fmAddPerson.GetPersonName();
        }

        /// <summary>Обновляет календарь после независимой публикации справочника даже при отмене карточки.</summary>
        private void fmAddTask_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (catalogWasChanged && !Maintenance.ShutdownRequested)
                Program.fmMain.LoadRefreshForm(Statuses.ProgressBar.Use);
        }

        /// <summary>Копирует задачу в выбранный проект через штатную согласованную публикацию.</summary>
        private void btnCopyAnotherMainPath_Click(object sender, EventArgs e)
        {
            string folderName;
            using (var dialog = new fmMainPathChoise())
            {
                dialog.ShowDialog(this);
                folderName = dialog.SetTBxAddress().Text;
                if (string.IsNullOrWhiteSpace(folderName) || dialog.ChoiceIsMade == ChoiceIsMade.no) return;
            }
            if (IsTBxTaskNameEmpty()) return;
            try
            {
                if (!Directory.Exists(folderName))
                    throw new DirectoryNotFoundException("Папка выбранного проекта не найдена.");
                Task draft = GetTaskForCreateChange(0);
                ApplyMetadataEditor(draft);
                draft.SetPredecessors(Array.Empty<long>(), TaskDependencyMode.Unspecified);
                draft.SetTreeProject(TreeProjects);
                string target = Path.Combine(Path.GetFullPath(folderName), Constants.TASKS_BIN);
                TaskStore.UpdatePersonsAndTasks(target, (people, tasks) => AppendCopiedTask(draft, people, tasks),
                    new Dictionary<long, string>(), null, publishPersonsOnlyIfAdded: true);
                ThemedMessageBox.Show("Задача успешно скопирована.");
                Program.fmMain.LoadRefreshForm(Statuses.ProgressBar.Use);
            }
            catch (BatchPublicationException ex)
            {
                System.Diagnostics.Trace.WriteLine("TimeSchedule copy task: " + ex);
                ThemedMessageBox.Show("Результат копирования: " + ex.Message);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is InvalidOperationException || ex is ArgumentException ||
                ex is System.Runtime.Serialization.SerializationException)
            {
                System.Diagnostics.Trace.WriteLine("TimeSchedule copy task: " + ex);
                ThemedMessageBox.Show("Не удалось скопировать задачу: " + ex.Message);
            }
        }

        /// <summary>Добавляет независимую копию без межпроектных ссылок и без идентификатора исходной задачи.</summary>
        private static void AppendCopiedTask(Task draft, ListPersons people, ListTasks tasks)
        {
            const string fallback = "Нераспределено";
            if (!people.Persons.Any(p => p.PersonFamaly == fallback))
                people.AddPerson(new Person(fallback));
            string person = people.Persons.Any(p => p.PersonFamaly == draft.PersonFamaly) ? draft.PersonFamaly : fallback;
            long number = tasks.GetNextNumForTask();
            if (number <= 0 || number > BatchTaskCreation.MaxEditorNumber)
                throw new InvalidDataException("Не удалось выделить допустимый номер задачи.");
            var copy = new Task(draft.Status, draft.Name, person, number, 0,
                draft.DateStart, draft.DateFinish, draft.CountDays, draft.CountWorkingDays, draft.Color, draft.Priority);
            copy.CopyMetadataFrom(draft, false);
            copy.SetTreeProject(draft.GetTreeProjects());
            tasks.AddTask(copy);
        }

        /// <summary>Выбирает проекты; массовый черновик не записывает общее дерево до подтверждения.</summary>
        private void button2_Click(object sender, EventArgs e)
        {
            fmProjectTree fmProjectTree = new fmProjectTree();
            fmProjectTree.StartPosition = FormStartPosition.CenterParent;


            if (CreateOrChange == CreateOrChange.Change)
            {
                fmProjectTree.SetTreeView(TreeProjects);
                fmProjectTree.SetHasLoad(HasLoad.Yes);
                fmProjectTree.ShowDialog();
                if (fmProjectTree.ClickButton == ClickButton.Aplly)
                {
                    TreeProjects.SetTreeViewProjects(fmProjectTree.projectTreeView);
                    TreeProjects.SaveTree();
                }

            }
            if (CreateOrChange == CreateOrChange.Create ||
                CreateOrChange == CreateOrChange.ChangeToSelectTasks)
            {
                string fullFileName = Dals.TakeMainPathFile(Constants.PROJECTS_LIST);
                TreeProjects.GetTreeFromFile();

                fmProjectTree.SetTreeView(TreeProjects);
                fmProjectTree.SetHasLoad(HasLoad.Yes);
                if (CreateOrChange == CreateOrChange.ChangeToSelectTasks)
                    fmProjectTree.SetSelectionOnly();
                fmProjectTree.ShowDialog();
                if (fmProjectTree.ClickButton == ClickButton.Aplly)
                {
                    TreeProjects.SetTreeViewProjects(fmProjectTree.projectTreeView);
                    if (CreateOrChange != CreateOrChange.ChangeToSelectTasks)
                        TreeProjects.SaveTree();
                }

            }
            PushTBxProjects();
        }

        private void cmBxPerson_KeyUp(object sender, KeyEventArgs e)
        {
        }

        private void cmBxPerson_Click(object sender, EventArgs e)
        {
        }

        private void fmAddChangeTask_Shown(object sender, EventArgs e)
        {

        }
        private void WtriteComboBoxThread(object fmAddChangeTask)
        {
            //fmAddChangeTask newFmAddChangeTask = (fmAddChangeTask as fmAddChangeTask);
            //newFmAddChangeTask.BeginInvoke(new Action(delegate () { newFmAddChangeTask.СustomizeСmBxPerson(); }));
            BeginInvoke(new Action(delegate () { (fmAddChangeTask as fmAddChangeTask).СustomizeСmBxPerson(); }));
        }
        private void СustomizeСmBxPerson()
        {
            if (Program.UserType == UserType.Admin && IsFirstClickCmBxPerson)
            {
                cmBxPerson.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
                cmBxPerson.AutoCompleteSource = AutoCompleteSource.ListItems;
                Persons.Clear();
                foreach (Person person in Program.listPersons.Persons)
                {
                    Persons.Add(person.PersonFamaly);
                }
                WriteToCmBxPerson(cmBxPerson, Persons.ToArray());
                IsFirstClickCmBxPerson = false;
            }
        }
        private void fmAddChangeTask_Activated(object sender, EventArgs e)
        {

        }
    }
}
