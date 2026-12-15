using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Forms;

namespace time_schedule
{
    [Serializable]
    public enum TaskStatus
    {
        New,
        Active,
        Closed,
        To_approving
    }
    [Serializable]
    public enum TaskStatusRus
    {
        Новое = TaskStatus.New,
        В_работе = TaskStatus.Active,
        Закрыто = TaskStatus.Closed,
        На_согласовании = TaskStatus.To_approving
    }
    [Serializable]
    public enum DayOfWeekRus
    {
        Воскресенье = DayOfWeek.Sunday,
        Понедельник = DayOfWeek.Monday,
        Вторник = DayOfWeek.Tuesday,
        Среда = DayOfWeek.Wednesday,
        Четверг = DayOfWeek.Thursday,
        Пятница = DayOfWeek.Friday,
        Суббота = DayOfWeek.Saturday
    }
    [Serializable]
    public class DateTextBox
    {
        /// <summary>Дата рабочего столбца календаря.</summary>
        public DateTime Date { get; private set; }

        /// <summary>Экземпляр WinForms создаётся только при первом обращении к видимой дате.</summary>
        [NonSerialized]
        private TextBox textBox;

        /// <summary>Высота ячейки, используемая при отложенном создании контрола.</summary>
        [NonSerialized]
        private int textBoxHeight;

        /// <summary>Контрол даты; создаётся по требованию и сохраняет прежнюю идентичность экземпляра.</summary>
        public TextBox TextBox
        {
            get { return textBox ?? (textBox = CreateTextBox()); }
            private set { textBox = value; }
        }

        /// <summary>Показывает, материализован ли WinForms-контрол даты, без его создания.</summary>
        public bool HasCreatedTextBox => textBox != null;

        /// <summary>Абсолютная координата рабочего столбца до прокрутки.</summary>
        public int LocationX { get; set; } = 0;

        /// <summary>Состояние присоединения элемента календаря к панели.</summary>
        public Statuses.LoadingStatus LoadingStatus { get; private set; } = Statuses.LoadingStatus.NotReady;

        /// <summary>Сохраняет геометрию и дату без создания Windows-контрола.</summary>
        public DateTextBox(DateTime dateTime, int TextBoxHight, int locationX)
        {
            Date = dateTime.Date;
            LocationX = locationX;
            textBoxHeight = TextBoxHight;
        }

        /// <summary>Создаёт прежний визуальный элемент шкалы дат с тем же оформлением.</summary>
        private TextBox CreateTextBox()
        {
            TextBox box = new StyledCalendarDateTextBox();
            box.BorderStyle = BorderStyle.None;
            box.AutoSize = false;
            box.Multiline = true;
            box.TextAlign = HorizontalAlignment.Center;
            box.ReadOnly = true;
            ConfigureTextBox(box);
            return box;
        }

        /// <summary>Передаёт свободную ячейку новому столбцу без создания нового WinForms-контрола.</summary>
        /// <param name="box">Отсоединённый от панели и ранее созданный контрол даты.</param>
        internal void ReuseTextBox(TextBox box)
        {
            if (box == null)
                throw new ArgumentNullException(nameof(box));
            if (textBox != null)
                throw new InvalidOperationException("Ячейка календаря уже имеет контрол.");
            ConfigureTextBox(box);
            textBox = box;
        }

        /// <summary>Обновляет только зависящие от даты и геометрии свойства ячейки.</summary>
        /// <param name="box">Контрол, отображающий рабочую дату.</param>
        private void ConfigureTextBox(TextBox box)
        {
            box.Size = new Size(Constants.COLUMN_WITH, textBoxHeight);
            box.Text = Date.ToShortDateString() + "\n" + GetDayOfWeekRus(Date.DayOfWeek);
            box.BackColor = Date == DateTime.Now.Date
                ? Color.FromArgb(255, 255, 255) : Color.FromArgb(80, 80, 85);
            box.ForeColor = Date == DateTime.Now.Date
                ? Color.FromArgb(45, 45, 45) : Color.FromArgb(240, 240, 240);
            box.Location = new Point(LocationX, 0);
        }

        /// <summary>Обновляет состояние готовности ячейки к присоединению.</summary>
        public void SetLoadingStatus(Statuses.LoadingStatus loadingStatus)
        {
            LoadingStatus = loadingStatus;
        }

        /// <summary>Переводит системный день недели в используемое календарём наименование.</summary>
        private static DayOfWeekRus GetDayOfWeekRus(DayOfWeek dayOfWeek)
        {
            DayOfWeekRus dayOfWeekRus = (DayOfWeekRus)Enum.Parse(typeof(DayOfWeek), dayOfWeek.ToString(), true);
            return dayOfWeekRus;
        }
    }
    [Serializable]
    public class PoolTextBox
    {
        public List<DateTextBox> ListTextBoxes
        { get; private set; } = new List<DateTextBox>();
        public void SetNewLocationToButtons(int horizontalScroll)
        {
            foreach (DateTextBox dateTextBox in ListTextBoxes)
            {
                if (dateTextBox.LoadingStatus == Statuses.LoadingStatus.ReadyToLoad)
                {
                    dateTextBox.TextBox.Location = new Point(
                        dateTextBox.LocationX - horizontalScroll, dateTextBox.TextBox.Location.Y);
                }
            }
        }
        public void CalculateLoadingStatus(int horizontalScroll, int formWith, DateTime minDateStart)
        {
            DateTime minLoadDate = CalculateMinLoadDate(horizontalScroll, formWith, minDateStart);
            DateTime maxLoadDate = CalculateMaxLoadDate(formWith, minLoadDate);
            foreach (DateTextBox dateTextBox in ListTextBoxes)
            {
                if (IsReadyToLoad(minLoadDate, maxLoadDate, dateTextBox))
                    dateTextBox.SetLoadingStatus(Statuses.LoadingStatus.ReadyToLoad);
            }
        }
        private static Boolean IsReadyToLoad(DateTime minLoadDate, DateTime maxLoadDate, DateTextBox dateTextBox)
        {
            if (dateTextBox.LoadingStatus != Statuses.LoadingStatus.NotReady)
            {
                return false;
            }
            if (IsDateExsistInTargetRange(minLoadDate, maxLoadDate, dateTextBox))
            {
                return true;
            }
            return false;
        }
        private static Boolean IsDateExsistInTargetRange(DateTime minLoadDate, DateTime maxLoadDate, DateTextBox dateTextBox)
        {
            if (dateTextBox.Date >= minLoadDate && dateTextBox.Date <= maxLoadDate)
                return true;
            return false;
        }
        /// <summary>Находит левую границу видимых дат, завершая расчёт на максимально допустимой дате.</summary>
        /// <param name="horizontalScroll">Горизонтальное смещение календаря.</param>
        /// <param name="formWith">Ширина окна (исторический параметр).</param>
        /// <param name="minDateStart">Исходная минимальная дата календаря.</param>
        /// <returns>Дата начала видимой области, ограниченная диапазоном DateTime.</returns>
        private DateTime CalculateMinLoadDate(int horizontalScroll, int formWith, DateTime minDateStart)
        {
            int countDaysBeforScroll = horizontalScroll / Constants.COLUMN_WITH - 2;
            int reserve = formWith / 2 / Constants.COLUMN_WITH;
            DateTime minLoadDate = minDateStart;
            for (int i = 0; i < countDaysBeforScroll; i++)
            {
                if (minLoadDate.Date >= DateTime.MaxValue.Date)
                    break;
                minLoadDate = minLoadDate.AddDays(1);
                if (IsHolydays(minLoadDate))
                    i--;
            }
            return minLoadDate;
        }

        /// <summary>Использует те же выходные и нерабочие дни, что и построение календарных столбцов.</summary>
        private static bool IsHolydays(DateTime date)
        {
            return date.DayOfWeek == DayOfWeek.Saturday ||
                date.DayOfWeek == DayOfWeek.Sunday ||
                Program.listNonWorkingDays.NonWorkingDays.Contains(date.Date);
        }
        /// <summary>Определяет правую границу загрузки дат с резервом в одну ширину окна для прокрутки.</summary>
        /// <param name="formWith">Ширина формы в пикселях.</param>
        /// <param name="minLoadDate">Начальная дата диапазона загрузки.</param>
        /// <returns>Последняя дата диапазона, в котором нужно материализовать ячейки шкалы.</returns>
        private DateTime CalculateMaxLoadDate(int formWith, DateTime minLoadDate)
        {
            int reserve = formWith / 2 / Constants.COLUMN_WITH;
            int countDaysAfterScroll = formWith / Constants.COLUMN_WITH + 2 * reserve;
            DateTime maxLoadDate = minLoadDate;
            for (int i = 0; i < countDaysAfterScroll; i++)
            {
                if (maxLoadDate == DateTime.MaxValue)
                    break;
                maxLoadDate = maxLoadDate.AddDays(1);
                if (IsHolydays(maxLoadDate))
                {
                    i--;
                }
            }
            return maxLoadDate;
        }
    }
    [Serializable]
    /// <summary>
    /// Исполнители
    /// </summary>
    public class Person
    {
        public Person(string personFamaly)
        {
            PersonFamaly = personFamaly;
        }
        public Person(string allParamTab, List<Task> tasks)
        {
            string[] allParam = allParamTab.Split('\t');
            const int NAME_STRING = 0;
            const int NUM_TASK_STRING_AFTER = 1;
            PersonFamaly = allParam[NAME_STRING];
            if (allParam.Length > NUM_TASK_STRING_AFTER)
            {
                for (int i = NUM_TASK_STRING_AFTER; i < allParam.Length; i++)
                {
                    foreach (Task task in tasks)
                    {
                        if (task.Number == Convert.ToInt32(allParam[i]))
                        {
                            AddTasks(task);
                            break;
                        }
                    }
                }
            }
        }
        /// <summary>
        /// Фамилия
        /// </summary>
        public string PersonFamaly
        { get; private set; }
        /// <summary>
        /// Задает фамилию исполнителя
        /// </summary>
        /// <param name="personName">фамилия</param>
        public void SetPersonFamaly(string personFamaly)
        {
            PersonFamaly = personFamaly;
        }
        public ListTasks ListTask
        { get; private set; } = new ListTasks();
        /// <summary>
        /// Список задач исполнителя
        /// </summary>
        /// <param name="task">задача</param>
        public void AddTasks(Task task)
        {
            ListTask.Tasks.Add(task);
        }
        public string GetStringForSave()
        {
            string stringForSave = string.Empty;
            PersonFamaly = PersonFamaly.Replace("\t", " ");
            stringForSave += PersonFamaly;
            foreach (Task task in ListTask.Tasks)
            {
                stringForSave = stringForSave + "\t" + task.Number;
            }
            return stringForSave;
        }
        public void setTasks(ListTasks listTasksAllPerson)
        {
            ListTask.Tasks.Clear();
            foreach (Task task in listTasksAllPerson.Tasks)
            {
                if (task.PersonFamaly == PersonFamaly)
                    AddTasks(task);
            }
        }
        public int GetMaxCountSynchTask(ListTasks listTasksAllPerson)
        {
            setTasks(listTasksAllPerson);
            int CountDaysSynchTask1 = 1;
            ListTask.AssingPlace();
            foreach (Task task in ListTask.Tasks)
            {
                if (task.PlaceInSynchTask + 1 > CountDaysSynchTask1)
                    CountDaysSynchTask1 = task.PlaceInSynchTask + 1;
            }
            return CountDaysSynchTask1;
        }
    }
    [Serializable]
    public class ListPersons
    {
        public List<Person> Persons
        { get; private set; } = new List<Person>();
        public void AddPerson(Person person)
        {
            Persons.Add(person);
        }
        public List<string> GetListForSave()
        {
            List<string> listForSave = new List<string>();
            foreach (Person person in Persons)
            {
                listForSave.Add(person.GetStringForSave());
            }
            return listForSave;
        }
        public void SetPersonsFromList(List<string> listString, List<Task> tasks)
        {
            foreach (string stringAllParamTab in listString)
            {
                Person person = new Person(stringAllParamTab, tasks);
                person.setTasks(Program.ListTasksAllPersonToSave);
                AddPerson(person);
            }
        }
        public void SetPersonList(List<Person> ListPerson)
        {
            Persons = ListPerson;
        }
    }
    [Serializable]
    public class ListTasks
    {
        public List<Task> Tasks
        { get; private set; } = new List<Task>();
        /// <summary>Независимый справочник тегов текущего проекта, в том числе ещё не назначенных задачам.</summary>
        [System.Runtime.Serialization.OptionalField]
        private string[] tagCatalog;
        /// <summary>Канонические названия тегов с сохранением первого написания.</summary>
        internal IReadOnlyList<string> TagCatalog => tagCatalog ?? Array.Empty<string>();
        /// <summary>Объединяет справочник с назначенными тегами, не удаляя неиспользуемые значения.</summary>
        /// <param name="tags">Дополнительные значения опубликованного справочника.</param>
        internal void MergeTagCatalog(IEnumerable<string> tags)
        {
            tagCatalog = TaskMetadata.NormalizeTags(TagCatalog.Concat(tags ?? Enumerable.Empty<string>())
                .Concat(Tasks.SelectMany(t => t.Tags)));
        }
        /// <summary>Признак явной правки справочника в текущей транзакции; не сериализуется.</summary>
        [NonSerialized] internal bool TagCatalogEdited;

        /// <summary>Заменяет или удаляет запись справочника вместе со всеми назначениями, сохраняя порядок.</summary>
        /// <param name="oldTag">Имя существующего тега.</param>
        /// <param name="newTag">Новое имя; null означает удаление.</param>
        internal void ChangeCatalogTag(string oldTag, string newTag)
        {
            foreach (var task in Tasks.Where(t => t.Tags.Contains(oldTag, StringComparer.OrdinalIgnoreCase)))
                task.SetTags(TaskMetadata.ReplaceTag(task.Tags, oldTag, newTag));
            tagCatalog = TaskMetadata.ReplaceTag(TagCatalog, oldTag, newTag);
            TagCatalogEdited = true;
        }

        public void SetTasks(List<Task> tasks)
        {
            Tasks = tasks.GetRange(0, tasks.Count);
        }
        /// <summary>
        /// Список задач исполнителя
        /// </summary>
        /// <param name="task">задача</param>
        public void AddTask(Task task)
        {
            Tasks.Add(task);
        }
        public List<string> GetListForSave()
        {
            List<string> listForSave = new List<string>();
            foreach (Task task in Tasks)
            {
                listForSave.Add(task.GetStringForSave());
            }
            return listForSave;
        }
        public void SetTasksFromList(List<string> listStrings)
        {
            foreach (string stringAllParamTab in listStrings)
            {
                Task task = new Task(stringAllParamTab);
                AddTask(task);
            }
        }
        public long GetNextNumForTask()
        {
            long nextNumForTask = 0;
            foreach (Task task in Tasks)
            {
                if (task.Number > nextNumForTask)
                    nextNumForTask = task.Number;
            }
            return nextNumForTask + 1;
        }
        public DateTime GetMinDateStartTasks()
        {
            DateTime dateStartTasks = DateTime.MaxValue.AddDays(-1);
            foreach (Task task in Tasks)
            {
                if (task.DateStart < dateStartTasks)
                    dateStartTasks = task.DateStart;
            }
            return dateStartTasks;
        }
        public DateTime GetMaxDateFinishTasks()
        {
            DateTime dateFinishTasks = DateTime.MinValue;
            foreach (Task task in Tasks)
            {
                if (task.DateFinish > dateFinishTasks)
                    dateFinishTasks = task.DateFinish;
            }
            return dateFinishTasks;
        }
        private List<List<Task>> GetListsSynckTasks()
        {
            foreach (Task task in Tasks)
            {
                task.SetPlaceInSynhTask(0);
            }
            List<List<Task>> listSynckTasks = new List<List<Task>>();
            for (int i = 0; i < Tasks.Count; i++)
            {
                List<Task> synckTasks = new List<Task>();
                synckTasks.Add(Tasks[i]);
                for (int j = 0; j < Tasks.Count; j++)
                {
                    if (i != j)
                    {
                        if ((Tasks[i].DateStart.Date >= Tasks[j].DateStart.Date && Tasks[i].DateStart.Date <= Tasks[j].DateFinish.Date) ||
                    (Tasks[i].DateStart.Date <= Tasks[j].DateStart.Date && Tasks[i].DateFinish.Date >= Tasks[j].DateStart.Date)
                    )
                        {
                            synckTasks.Add(Tasks[j]);
                        }
                    }
                }
                listSynckTasks.Add(synckTasks);
            }
            return listSynckTasks;
        }
        private void SetPlaceAfterChange(List<List<Task>> listSynckTasks, List<Task> synckTasks, Task changedTask)
        {
            for (int i = 0; i < listSynckTasks.Count; i++)
            {
                if (listSynckTasks[i] != synckTasks && listSynckTasks[i].Contains(changedTask))
                {
                    for (int j = 0; j < listSynckTasks[i].Count; j++)
                    {
                        if (changedTask != listSynckTasks[i][j])
                        {
                            if (changedTask.PlaceInSynchTask == listSynckTasks[i][j].PlaceInSynchTask)
                            {
                                if (changedTask.Priority >= listSynckTasks[i][j].Priority)
                                {
                                    changedTask.SetPlaceInSynhTask(changedTask.PlaceInSynchTask + 1);
                                    SetPlaceAfterChange(listSynckTasks, listSynckTasks[i], changedTask);
                                }

                                if (changedTask.Priority < listSynckTasks[i][j].Priority)
                                {
                                    listSynckTasks[i][j].SetPlaceInSynhTask(listSynckTasks[i][j].PlaceInSynchTask + 1);
                                    SetPlaceAfterChange(listSynckTasks, listSynckTasks[i], listSynckTasks[i][j]);
                                }

                            }
                        }
                    }
                }
            }
        }
        private void downPlaceAfterChange(List<List<Task>> listsSynckTasks)
        {
            for (int i = 0; i < Tasks.Count; i++)
            {

                if (DownPlaceAfterChange(listsSynckTasks, Tasks[i]))
                {
                    Tasks[i].SetPlaceInSynhTask(Tasks[i].PlaceInSynchTask - 1);
                    downPlaceAfterChange(listsSynckTasks);
                }

            }
        }
        private bool DownPlaceAfterChange(List<List<Task>> listsSynckTasks, Task task)
        {
            foreach (List<Task> synchTasks in listsSynckTasks)
            {
                if (synchTasks[0] == task)
                {
                    foreach (Task targetTask in synchTasks)
                    {
                        if (targetTask != task)
                        {
                            if (task.PlaceInSynchTask == 0 || targetTask.PlaceInSynchTask == (task.PlaceInSynchTask - 1))
                            {
                                return false;
                            }
                        }
                        if (synchTasks.Count <= 1)
                        {
                            return false;
                        }


                    }
                }

            }
            return true;

        }
        public void AssingPlace()
        {
            List<List<Task>> listsSynckTasks = GetListsSynckTasks();
            foreach (List<Task> synckTasks in listsSynckTasks)
            {
                for (int i = 0; i < synckTasks.Count; i++)
                {
                    for (int j = i + 1; j < synckTasks.Count; j++)
                    {
                        if (synckTasks[i].PlaceInSynchTask == synckTasks[j].PlaceInSynchTask)
                        {
                            if (synckTasks[i].Priority >= synckTasks[j].Priority)
                            {
                                synckTasks[i].SetPlaceInSynhTask(synckTasks[i].PlaceInSynchTask + 1);
                                SetPlaceAfterChange(listsSynckTasks, synckTasks, synckTasks[i]);
                            }
                            if (synckTasks[i].Priority < synckTasks[j].Priority)
                            {
                                synckTasks[j].SetPlaceInSynhTask(synckTasks[j].PlaceInSynchTask + 1);
                                SetPlaceAfterChange(listsSynckTasks, synckTasks, synckTasks[j]);
                            }

                        }
                    }
                }

            }
            downPlaceAfterChange(listsSynckTasks);
            // прописать метод
        }
    }
    [Serializable]
    public class ListHolidays
    {
        public List<DateTime> Holidays
        { get; private set; } = new List<DateTime>();
        public List<DateTime> GetHolidays()
        {
            return Holidays;
        }
        public List<string> GetListForSave()
        {
            List<string> listForSave = new List<string>();
            foreach (DateTime dateTime in Holidays)
            {
                string strForSave = string.Empty;
                strForSave += dateTime;
                listForSave.Add(strForSave);
            }
            return listForSave;
        }
        public void SetHolidaysFromList(List<string> listStrings)
        {
            List<DateTime> holidaysFromList = new List<DateTime>();
            foreach (string str in listStrings)
            {
                holidaysFromList.Add(Convert.ToDateTime(str));
            }
            Holidays.AddRange(holidaysFromList);
        }
    }
    [Serializable]
    public class ListNonWorkingDays
    {
        public List<DateTime> NonWorkingDays
        { get; private set; } = new List<DateTime>();
        public void AddNonWorkingDay(DateTime dateTime)
        {
            if (!NonWorkingDays.Contains(dateTime))
                NonWorkingDays.Add(dateTime);
        }
        public void AddNonWorkingDay(List<DateTime> listDateTime)
        {
            foreach (DateTime dateTime in listDateTime)
            {
                if (!NonWorkingDays.Contains(dateTime))
                    NonWorkingDays.Add(dateTime);
            }
        }
        public void NonWorkDaysWrite(DateTime вeginningPeriod, DateTime endPeriod)
        {
            for (int i = 0; вeginningPeriod.AddDays(i) <= endPeriod; i++)
            {
                if (вeginningPeriod.AddDays(i).DayOfWeek == DayOfWeek.Sunday ||
                    вeginningPeriod.AddDays(i).DayOfWeek == DayOfWeek.Saturday)
                    Program.listNonWorkingDays.NonWorkingDays.Add(вeginningPeriod.AddDays(i));
            }
        }

    }
    [Serializable]
    /// <summary>
    /// Задачи
    /// </summary>
    public class Task
    {
        public TaskStatus Status { get; private set; }
        public string Name { get; private set; }
        public long Number { get; private set; }
        public string PersonFamaly { get; private set; }
        /// <summary>Прежний номер первой связи; сохраняется в BinaryFormatter-контракте старых проектов.</summary>
        public long TaskNumberAfter { get; private set; }
        /// <summary>Дополнительные данные TS-11; отсутствие поля допустимо при чтении Tasks.bin старой версии.</summary>
        [System.Runtime.Serialization.OptionalField]
        private TaskMetadata metadata;

        /// <summary>Стабильный идентификатор экземпляра задачи после публикации в хранилище.</summary>
        internal Guid PersistentId => metadata?.Id ?? Guid.Empty;

        /// <summary>Упорядоченные теги; первый является основным.</summary>
        internal IReadOnlyList<string> Tags => metadata?.Tags ?? Array.Empty<string>();

        /// <summary>Единый редактируемый комментарий, независимо от наименования.</summary>
        internal string Comment => metadata?.Comment ?? string.Empty;

        /// <summary>Полный список предшественников с восстановлением старой одиночной связи.</summary>
        internal IReadOnlyList<long> Predecessors => metadata?.Predecessors ??
            (TaskNumberAfter == 0 ? Array.Empty<long>() : new[] { TaskNumberAfter });

        /// <summary>Режим привязки; старые связи до классификации имеют значение Unspecified.</summary>
        internal TaskDependencyMode DependencyMode => metadata?.Mode ?? TaskDependencyMode.Unspecified;

        /// <summary>Инициализирует дополнительные данные без изменения прежних полей.</summary>
        private TaskMetadata Metadata()
        {
            if (metadata == null)
                metadata = new TaskMetadata { Predecessors = TaskNumberAfter == 0 ? Array.Empty<long>() : new[] { TaskNumberAfter } };
            return metadata;
        }

        /// <summary>Назначает идентификатор при первой публикации, не заменяя существующий.</summary>
        internal void EnsurePersistentId()
        {
            if (PersistentId == Guid.Empty) Metadata().Id = Guid.NewGuid();
        }

        /// <summary>Восстанавливает идентификатор из опубликованной записи.</summary>
        internal void SetPersistentId(Guid id)
        {
            if (id == Guid.Empty) throw new ArgumentException("Пустой идентификатор задачи.", nameof(id));
            Metadata().Id = id;
        }

        /// <summary>Сохраняет уникальные теги в порядке, определённом пользователем.</summary>
        internal void SetTags(IEnumerable<string> tags) => Metadata().Tags = TaskMetadata.NormalizeTags(tags);

        /// <summary>Сохраняет комментарий целиком; null равнозначен пустому тексту.</summary>
        internal void SetComment(string comment) => Metadata().Comment = comment ?? string.Empty;

        /// <summary>Устанавливает полный набор связей и общий режим; не пересчитывает даты.</summary>
        internal void SetPredecessors(IEnumerable<long> predecessors, TaskDependencyMode mode)
        {
            long[] values = predecessors == null ? Array.Empty<long>() : predecessors.ToArray();
            if (!Enum.IsDefined(typeof(TaskDependencyMode), mode) || values.Any(n => n <= 0 || n == Number) ||
                values.Distinct().Count() != values.Length)
                throw new ArgumentException("Некорректный список предшественников или режим.");
            Metadata().Predecessors = values;
            Metadata().Mode = values.Length == 0 ? TaskDependencyMode.Unspecified : mode;
            TaskNumberAfter = values.FirstOrDefault();
        }

        /// <summary>Восстанавливает метаданные записи, сохраняя диагностируемую старую некорректную связь.</summary>
        internal void RestoreMetadata(Guid id, string[] tags, string comment, long[] predecessors, TaskDependencyMode mode)
        {
            if (id == Guid.Empty || !Enum.IsDefined(typeof(TaskDependencyMode), mode) ||
                predecessors == null || predecessors.FirstOrDefault() != TaskNumberAfter ||
                predecessors.Distinct().Count() != predecessors.Length ||
                mode != TaskDependencyMode.Unspecified && predecessors.Length == 0)
                throw new System.IO.InvalidDataException("Некорректные метаданные задачи № " + Number);
            if (!TaskMetadata.NormalizeTags(tags).SequenceEqual(tags))
                throw new System.IO.InvalidDataException("Некорректные теги задачи № " + Number);
            metadata = new TaskMetadata { Id = id, Tags = tags, Comment = comment,
                Predecessors = predecessors, Mode = mode };
        }

        /// <summary>Устанавливает классификацию старой связи, сохраняя даже некорректную исходную ссылку.</summary>
        internal void ClassifyLegacyDependency(TaskDependencyMode mode) => Metadata().Mode = mode;

        /// <summary>Копирует свойства задачи; при создании независимой копии не наследует её идентификатор.</summary>
        internal void CopyMetadataFrom(Task source, bool preserveIdentity)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            metadata = new TaskMetadata {
                Id = preserveIdentity ? source.PersistentId : Guid.Empty,
                Tags = source.Tags.ToArray(), Comment = source.Comment,
                Predecessors = source.Predecessors.ToArray(), Mode = source.DependencyMode
            };
            TaskNumberAfter = metadata.Predecessors.FirstOrDefault();
        }
        public DateTime DateStart { get; private set; }
        public DateTime DateFinish { get; private set; }
        public long CountDays { get; private set; }
        public long CountWorkingDays { get; private set; }
        public Color Color { get; private set; }
        public long Priority { get; private set; }
        public int PlaceInSynchTask { get; private set; } = 0;
        public PoolProjects PoolProjects { get; private set; } = new PoolProjects();
        private TreeProjects TreeProjects = new TreeProjects();
        public TreeProjects GetTreeProjects()
        {
            if (TreeProjects == null)
                TreeProjects = new TreeProjects();
            return TreeProjects;
        }
        public void SetTreeProject(TreeProjects treeProjects)
        {
            TreeProjects.SetTreeViewProjects(treeProjects.ListTreeNode);
        }
        public Task()
        { }
        public Task(string allParamTab)
        {
            string[] allParam = allParamTab.Split('\t');
            const int TASK_NAME = 0;
            const int PERSON_FAMALY = 1;
            const int TASK_STATUS = 2;
            const int TASK_NUMBER = 3;
            const int TASK_NUMBER_AFTER = 4;
            const int DATE_START = 5;
            const int DATE_FINISH = 6;
            const int COUNT_DAYS = 7;
            const int COUNT_WORKING_DAYS = 8;
            const int TASK_COLOR = 9;
            const int PRIORITY = 10;
            Name = allParam[TASK_NAME];
            PersonFamaly = allParam[PERSON_FAMALY];
            if (allParam[TASK_STATUS] != "")
                Status = (TaskStatus)Enum.Parse(typeof(TaskStatus), allParam[TASK_STATUS], true);
            if (allParam[TASK_NUMBER] != "")
                Number = Convert.ToInt32(allParam[TASK_NUMBER]);
            if (allParam[TASK_NUMBER_AFTER] != "")
                TaskNumberAfter = Convert.ToInt32(allParam[TASK_NUMBER_AFTER]);
            if (allParam[DATE_START] != "")
                DateStart = Convert.ToDateTime(allParam[DATE_START]);
            if (allParam[DATE_FINISH] != "")
                DateFinish = Convert.ToDateTime(allParam[DATE_FINISH]);
            if (allParam[COUNT_DAYS] != "")
                CountDays = Convert.ToInt32(allParam[COUNT_DAYS]);
            if (allParam[COUNT_WORKING_DAYS] != "")
                CountWorkingDays = Convert.ToInt32(allParam[COUNT_WORKING_DAYS]);
            if (allParam[TASK_COLOR] != "")
                Color = Color.FromArgb(Convert.ToInt32(allParam[TASK_COLOR]));
            if (allParam.Length > 10 && allParam[PRIORITY] != "")
                Priority = Convert.ToInt32(allParam[PRIORITY]);
        }
        public Task(DateTime dateStart, long countWorksDays)
        {
            dateStart = dateStart.Date;
            SetDateStart(dateStart);
            SetCountWorkingDays(countWorksDays);
            Program.listNonWorkingDays.NonWorkDaysWrite(dateStart, dateStart.AddDays(countWorksDays));
            SetCountDays(Program.listNonWorkingDays);
            SetDateFinish();

        }
        public Task(DateTime dateStart, DateTime dateFinish)
        {
            dateStart = dateStart.Date;
            dateFinish = dateFinish.Date;
            SetDateStart(dateStart);
            SetDateFinish(dateFinish);
            SetCountDays();
            SetCountWorkingDays(Program.listNonWorkingDays);
        }
        public Task(
                TaskStatus taskStatus, string taskName,
                string personFamaly, long taskNumber,
                long taskNumberAfter, DateTime dateStart,
                DateTime dateFinish, long countDays,
                long countWorkingDays, Color taskColor,
                long priority
            )
        {
            Status = taskStatus;
            Name = taskName;
            PersonFamaly = personFamaly;
            Number = taskNumber;
            TaskNumberAfter = taskNumberAfter;
            DateStart = dateStart;
            DateFinish = dateFinish;
            CountDays = countDays;
            CountWorkingDays = countWorkingDays;
            Color = taskColor;
            Priority = priority;
        }

        public void SetTaskName(string taskName)
        {
            Name = taskName;
        }
        public void SetTaskStatus(TaskStatus taskStatus)
        {
            Status = taskStatus;
        }
        static public DateTime GetDateFinish(DateTime dateStart, int workDayCount)
        {
            Task task = new Task(dateStart, workDayCount);
            return task.DateFinish;
        }
        /// <summary>Изменяет границы задачи, сохраняя обе даты точно и пересчитывая длительность в рабочих днях.</summary>
        /// <param name="dateStart">Новая дата начала, включая этот день.</param>
        /// <param name="dateFinish">Новая дата окончания, включая этот день.</param>
        public void ChangeDateRange(DateTime dateStart, DateTime dateFinish)
        {
            dateStart = dateStart.Date;
            dateFinish = dateFinish.Date;
            if (dateStart > dateFinish)
                throw new ArgumentOutOfRangeException(nameof(dateStart),
                    "Начало задачи не может быть позже её окончания.");

            long countWorkingDays = 0;
            for (DateTime day = dateStart; day <= dateFinish; day = day.AddDays(1))
            {
                if (day.DayOfWeek != DayOfWeek.Saturday &&
                    day.DayOfWeek != DayOfWeek.Sunday &&
                    !Program.listNonWorkingDays.NonWorkingDays.Contains(day))
                    countWorkingDays++;
            }
            if (countWorkingDays == 0)
                throw new ArgumentOutOfRangeException(nameof(dateFinish),
                    "Интервал задачи должен включать хотя бы один рабочий день.");

            DateStart = dateStart;
            DateFinish = dateFinish;
            CountDays = (dateFinish - dateStart).Days + 1;
            CountWorkingDays = countWorkingDays;
        }

        /// <summary>Применяет уже проверенные границы и длительность по снимку календаря хранилища.</summary>
        /// <param name="start">Начальная дата включительно.</param>
        /// <param name="finish">Конечная дата включительно.</param>
        /// <param name="workingDays">Число рабочих дней, проверенное до публикации.</param>
        internal void ApplyVerifiedDateRange(DateTime start, DateTime finish, long workingDays)
        {
            DateStart = start;
            DateFinish = finish;
            CountDays = (finish - start).Days + 1;
            CountWorkingDays = workingDays;
        }

        public void ChangeDatesAndCountDays(DateTime dateStart, long countWorksDays)
        {
            dateStart = dateStart.Date;
            SetDateStart(dateStart);
            SetCountWorkingDays(countWorksDays);
            Program.listNonWorkingDays.NonWorkDaysWrite(dateStart, dateStart.AddDays(CountDays + 2));
            SetCountDays(Program.listNonWorkingDays);
            SetDateFinish();
        }

        public void SetPersonName(Person person)
        {
            PersonFamaly = person.PersonFamaly;
        }
        public void SetPersonFamaly(string personFamaly)
        {
            PersonFamaly = personFamaly;
        }

        public void SetTaskNumber(ListTasks listTask)
        {
            Number = listTask.Tasks.Count;
        }

        /// <summary>Штатный одиночный выбор предшественника; полный редактор использует SetPredecessors.</summary>
        public void SetTaskNumberAfter(Task task) => SetSinglePredecessor(task.Number);

        /// <summary>Штатный одиночный выбор предшественника по номеру.</summary>
        public void SetTaskNumberAfter(int number) => SetSinglePredecessor(number);

        /// <summary>Не сокращает список при повторной установке уже выбранного первого номера.</summary>
        private void SetSinglePredecessor(long number)
        {
            if (number == TaskNumberAfter) return;
            SetPredecessors(number == 0 ? Array.Empty<long>() : new[] { number }, TaskDependencyMode.Unspecified);
        }

        public void SetDateStart(DateTime dateStart)
        {
            DateStart = dateStart;
        }

        private void SetDateFinish(DateTime dateFinish)
        {
            DateFinish = dateFinish;
        }
        public void SetDateFinish()
        {
            DateTime dateTime = DateStart;
            DateFinish = dateTime.AddDays(CountDays - 1);
        }

        private void SetCountDays()
        {
            CountDays = (DateFinish - DateStart).Days + 1;
        }
        public void SetCountDays(long countDays)
        {
            CountDays = countDays;
        }
        public void SetCountDays(ListNonWorkingDays listNonWorkingDays)
        {
            DateTime dateTime = DateStart;
            CountDays = CountWorkingDays;
            for (int i = 0; i < CountDays; i++)
            {
                if (listNonWorkingDays.NonWorkingDays.Contains(dateTime.AddDays(i)))
                {
                    CountDays++;
                }
                if (
                    i == CountDays - 1
                    && (listNonWorkingDays.NonWorkingDays.Contains(dateTime.AddDays(i)))
                    )
                {
                    int k = 1;
                    while (
                        listNonWorkingDays.NonWorkingDays.Contains(dateTime.AddDays(i + k)))
                    {
                        CountDays++;
                        k++;
                    }
                }
            }
        }

        private void SetCountWorkingDays(long countWorkingDays)
        {
            CountWorkingDays = countWorkingDays;
        }
        private void SetCountWorkingDays(ListNonWorkingDays listNonWorkingDays)
        {
            CountWorkingDays = CountDays;
            DateTime date = DateStart;
            while (date <= DateFinish)
            {
                if (listNonWorkingDays.NonWorkingDays.Contains(date))
                    CountWorkingDays--;
                date = date.AddDays(1);
            }
        }
        public void SetTaskColor(Color taskColor)
        {
            Color = taskColor;
        }
        public string GetStringForSave()
        {
            string stringForSave = string.Empty;
            Name = Name.Replace("\t", " ");
            stringForSave += Name;
            PersonFamaly = PersonFamaly.Replace("\t", " "); ;
            stringForSave += "\t";
            stringForSave += PersonFamaly;
            stringForSave += "\t";
            stringForSave += Status;
            stringForSave += "\t";
            stringForSave += Number;
            stringForSave += "\t";
            stringForSave += TaskNumberAfter;
            stringForSave += "\t";
            stringForSave += DateStart;
            stringForSave += "\t";
            stringForSave += DateFinish;
            stringForSave += "\t";
            stringForSave += CountDays;
            stringForSave += "\t";
            stringForSave += CountWorkingDays;
            stringForSave += "\t";
            stringForSave += Color.ToArgb();
            stringForSave += "\t";
            stringForSave += Priority;
            return stringForSave;
        }
        public void SetPriority(int newPriority)
        {
            Priority = newPriority;
        }
        public void SetPlaceInSynhTask(int placeInSynchTask)
        {
            PlaceInSynchTask = placeInSynchTask;
        }
    }
    [Serializable]
    public class ListTaskButton
    {
        public List<TaskButton> TaskButtons
        { get; private set; } = new List<TaskButton>();
        public void AddTaskButtons(TaskButton taskButton)
        {
            TaskButtons.Add(taskButton);
        }
        /// <summary>Вычисляет общие границы диапазона один раз и создаёт геометрию задач без WinForms-контролов.</summary>
        public void AddTaskButtons(ListTasks listTasks, ListPersonButton listPersonButton)
        {
            DateTime minDateStart = listTasks.GetMinDateStartTasks();
            DateTime maxDateFinish = listTasks.GetMaxDateFinishTasks();
            foreach (Task task in listTasks.Tasks)
            {
                TaskButton taskButton = new TaskButton(task, listPersonButton, minDateStart, maxDateFinish);
                AddTaskButtons(taskButton);
            }
        }
        /// <summary>При первом попадании задачи в диапазон создаёт её контролы и сдвигает их в координаты панели.</summary>
        public void SetNewLocationToButtons(int verticalScroll, int horizontalScroll)
        {
            foreach (TaskButton taskButton in TaskButtons)
            {
                if (taskButton.LoadingStatus == Statuses.LoadingStatus.ReadyToLoad)
                {
                    taskButton.MaterializeButtons();
                    foreach (Button button in taskButton.Buttons)
                    {
                        button.Location = new Point(button.Location.X - horizontalScroll, button.Location.Y - verticalScroll);
                    }
                }
            }
        }
        public void CalculateLoadingStatus(int horizontalScroll, int formWith, DateTime minDateStart)
        {
            DateTime minLoadDate = CalculateMinLoadDate(horizontalScroll, formWith, minDateStart);
            DateTime maxLoadDate = CalculateMaxLoadDate(formWith, minLoadDate);
            foreach (TaskButton taskButton in TaskButtons)
            {
                if (IsReadyToLoad(minLoadDate, maxLoadDate, taskButton))
                    taskButton.SetLoadingStatus(Statuses.LoadingStatus.ReadyToLoad);
            }
        }
        private static Boolean IsReadyToLoad(DateTime minLoadDate, DateTime maxLoadDate, TaskButton taskButton)
        {
            if (taskButton.LoadingStatus != Statuses.LoadingStatus.NotReady)
            {
                return false;
            }
            if (IsDateExsistInTargetRange(minLoadDate, maxLoadDate, taskButton))
            {
                return true;
            }
            return false;
        }
        private static Boolean IsDateExsistInTargetRange(DateTime minLoadDate, DateTime maxLoadDate, TaskButton taskButton)
        {
            if (taskButton.Task.DateStart >= minLoadDate && taskButton.Task.DateStart <= maxLoadDate)
                return true;
            if (taskButton.Task.DateFinish >= minLoadDate && taskButton.Task.DateFinish <= maxLoadDate)
                return true;
            if (taskButton.Task.DateStart <= minLoadDate && taskButton.Task.DateFinish >= maxLoadDate)
                return true;
            return false;
        }
        /// <summary>Находит левую границу видимых дат, завершая расчёт на максимально допустимой дате.</summary>
        /// <param name="horizontalScroll">Горизонтальное смещение календаря.</param>
        /// <param name="formWith">Ширина окна (исторический параметр).</param>
        /// <param name="minDateStart">Исходная минимальная дата календаря.</param>
        /// <returns>Дата начала видимой области, ограниченная диапазоном DateTime.</returns>
        private DateTime CalculateMinLoadDate(int horizontalScroll, int formWith, DateTime minDateStart)
        {
            int countDaysBeforScroll = horizontalScroll / Constants.COLUMN_WITH - 1;
            int reserve = formWith / 2 / Constants.COLUMN_WITH;
            DateTime minLoadDate = minDateStart;
            for (int i = 0; i < countDaysBeforScroll; i++)
            {
                if (minLoadDate.Date >= DateTime.MaxValue.Date)
                    break;
                minLoadDate = minLoadDate.AddDays(1);
                if (IsHolydays(minLoadDate))
                    i--;
            }
            return minLoadDate;
        }

        /// <summary>Использует те же выходные и нерабочие дни, что и построение календарных столбцов.</summary>
        private static bool IsHolydays(DateTime date)
        {
            return date.DayOfWeek == DayOfWeek.Saturday ||
                date.DayOfWeek == DayOfWeek.Sunday ||
                Program.listNonWorkingDays.NonWorkingDays.Contains(date.Date);
        }
        private DateTime CalculateMaxLoadDate(int formWith, DateTime minLoadDate)
        {
            int reserve = formWith / 2 / Constants.COLUMN_WITH;
            int countDaysAfterScroll = formWith / Constants.COLUMN_WITH;
            DateTime maxLoadDate = minLoadDate;

            for (int i = 0; i < countDaysAfterScroll; i++)
            {
                if (maxLoadDate == DateTime.MaxValue)
                    break;
                maxLoadDate = maxLoadDate.AddDays(1);
                if (IsHolydays(maxLoadDate))
                {
                    i--;
                }
            }
            return maxLoadDate;
        }
    }
    [Serializable]
    public class TaskButton
    {
        /// <summary>Геометрия ещё не показанных сегментов задачи, без графических и оконных ресурсов.</summary>
        [NonSerialized]
        private List<Rectangle> pendingSegments = new List<Rectangle>();

        /// <summary>Количество сегментов, рассчитанных для задачи до создания WinForms-кнопок.</summary>
        [NonSerialized]
        private int plannedButtonCount;

        /// <summary>Границы сегментов, попадающие на утолщённую линию начала недели.</summary>
        [NonSerialized]
        private List<bool> rightWeekSeparators = new List<bool>();

        /// <summary>Полное количество запланированных визуальных сегментов задачи.</summary>
        public int PlannedButtonCount => plannedButtonCount;

        /// <summary>Геометрия для изолированного эксперимента рисования без создания кнопок.</summary>
        internal IEnumerable<Rectangle> CanvasPilotSegments => pendingSegments ?? Enumerable.Empty<Rectangle>();

        /// <summary>Ссылочная модель задачи, используемая календарём.</summary>
        public Task Task
        { get; private set; }
        public List<Button> Buttons
        { get; private set; } = new List<Button>();
        public bool isDown
        {
            get;
            private set;
        } = false;
        public Point MouseLocation
        {
            get;
            private set;
        }
        public Statuses.LoadingStatus LoadingStatus
        {
            get; private set;
        } = Statuses.LoadingStatus.NotReady;
        public void SetTask(Task task)
        {
            Task = task;
        }
        public void SetLoadingStatus(Statuses.LoadingStatus loadingStatus)
        {
            LoadingStatus = loadingStatus;
        }
        /// <summary>Сохраняет геометрию сегмента и толщину линии у его правой границы.</summary>
        private void PlanButton(int locationX, int locationY, int width, int height, DateTime lastDay, ICollection<DateTime> holidays)
        {
            pendingSegments.Add(new Rectangle(locationX, locationY, width, height));
            rightWeekSeparators.Add(IsNextVisibleDayMonday(lastDay, holidays));
            plannedButtonCount++;
        }

        /// <summary>Определяет, начинается ли следующая отображаемая колонка с понедельника.</summary>
        private static bool IsNextVisibleDayMonday(DateTime lastDay, ICollection<DateTime> holidays)
        {
            if (lastDay.Date >= DateTime.MaxValue.Date)
                return false;
            DateTime next = lastDay.Date.AddDays(1);
            while (next.DayOfWeek == DayOfWeek.Saturday ||
                next.DayOfWeek == DayOfWeek.Sunday ||
                holidays.Contains(next))
            {
                if (next.Date >= DateTime.MaxValue.Date)
                    return false;
                next = next.AddDays(1);
            }
            return next.DayOfWeek == DayOfWeek.Monday;
        }

        /// <summary>Возвращает толщину правой линии для обычного режима и Canvas без пересчёта дат при Paint.</summary>
        internal bool IsRightWeekSeparator(int index)
        {
            return rightWeekSeparators != null && index >= 0 &&
                index < rightWeekSeparators.Count && rightWeekSeparators[index];
        }

        /// <summary>Определяет внутренний недельный стык между сегментами одной задачи.</summary>
        /// <param name="index">Индекс сегмента, заканчивающегося перед следующей неделей.</param>
        internal bool IsWeekSplit(int index)
        {
            return index >= 0 && index + 1 < plannedButtonCount &&
                IsRightWeekSeparator(index);
        }

        /// <summary>Создаёт стандартные WinForms-кнопки только при первой необходимости отображения задачи.</summary>
        public void MaterializeButtons()
        {
            if (pendingSegments == null)
                return;
            foreach (Rectangle segment in pendingSegments)
                AddButton(segment.X, segment.Y, segment.Width, segment.Height);
            pendingSegments = null;
        }

        /// <summary>Создаёт и настраивает один интерактивный сегмент задачи, сохраняя прежние обработчики.</summary>
        public void AddButton(int locationX, int locationY, int with, int height)
        {
            Button button = new Button();
            int segmentIndex = Buttons.Count;
            button.Bounds = ThemeVisuals.TaskBandBounds(
                new Rectangle(locationX, locationY, with, height), 0, 0,
                Task.PlaceInSynchTask == 0 && locationY > 0,
                IsRightWeekSeparator(segmentIndex),
                IsWeekSplit(segmentIndex - 1), IsWeekSplit(segmentIndex));
            button.Text = CalendarCanvas.TaskCaption(Task);
            button.BackColor = ThemeVisuals.TaskDisplayColor(Task.Color);
            button.ForeColor = ThemeVisuals.TaskTextColor(Task);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.BorderColor = Color.DimGray;
            button.Click += Button_Click;

            button.MouseHover += Button_MouseHover;
            button.MouseDown += Button_MouseDown;
            button.MouseUp += Button_MouseUp;
            button.MouseLeave += Button_MouseLeave;
            if (Task.Status == TaskStatus.Closed)
                button.Font = new Font(button.Font.FontFamily, button.Font.Size, FontStyle.Strikeout);
            if (Task.Status == TaskStatus.Active)
                button.Font = new Font(button.Font.FontFamily, button.Font.Size, FontStyle.Underline);
            if (Task.Status == TaskStatus.To_approving)
            {
                button.Font = new Font(button.Font.FontFamily, button.Font.Size, FontStyle.Italic | FontStyle.Underline);
            }
            if (
                ((Task.Status == TaskStatus.New) && Task.DateStart.Date < DateTime.Now.Date) ||
                (Task.DateFinish.Date < DateTime.Now.Date) && (Task.Status != TaskStatus.Closed)
                )
            {
                button.Font = new Font(button.Font.FontFamily, button.Font.Size, button.Font.Style);
            }
            void Button_MouseDown(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left)
                {
                    return;
                }
                Program.fmMain.SetPlForDate().HorizontalScroll.Value = Program.fmMain.SetPlMain().HorizontalScroll.Value;
                isDown = true;
                if (Program.UserType == UserType.Admin)
                {
                    Thread thread = new Thread(CursorAndWidth, 0);
                    thread.Start(button);
                }
            }
            if (Buttons.Count != 0)
                ThemeVisuals.ApplyTaskButtonCorners(Buttons[Buttons.Count - 1], Buttons.Count == 1, false);
            ThemeVisuals.ApplyTaskButtonCorners(button, Buttons.Count == 0, true);
            Buttons.Add(button);
        }
        /// <summary>Заполняет общую подсказку формы при наведении на конкретный сегмент задачи.</summary>
        private void Button_MouseHover(object sender, EventArgs e)
        {
            Program.fmMain.RegisterTaskToolTip((Button)sender, Task);
        }

        private void CursorAndWidth(object button)
        {
            Thread.Sleep(250);
            if (isDown)
            {
                (button as Button).BeginInvoke(new Action(delegate () { (button as Button).Width = Constants.COLUMN_WITH; }));
                Program.fmMain.BeginInvoke(new Action(delegate () { Program.fmMain.Cursor = Cursors.NoMove2D; }));
            }

        }
        /// <summary>Переносит задачу после подтверждения исходной версии и решения по зависимостям.</summary>
        /// <param name="sender">Кнопка перемещаемой задачи.</param>
        /// <param name="e">Аргументы события ухода указателя.</param>
        private void Button_MouseLeave(object sender, EventArgs e)
        {
            if (isDown && Program.UserType == UserType.Admin)
            {
                (PersonButton, DateTime) PDT = SetNewDateAndPerson(
                    Program.fmMain.SetPlMain().PointToClient(MouseLocation),
                    Program.ListPersonButton,
                    Program.PoolTextBox);
                if (PDT.Item1.Person != null && PDT.Item2 != DateTime.MinValue)
                {
                    Dictionary<long, string> expected;
                    try
                    {
                        expected = TaskStore.CaptureWithDependents(Program.ListTasksAllPersonToSave, Task.Number);
                        expected[Task.Number] = TaskStore.Fingerprint(Task);
                    }
                    catch (TaskConflictException ex)
                    {
                        ThemedMessageBox.Show(ex.Message);
                        isDown = false;
                        return;
                    }
                    StatusToChangeDateAfter dependencyDecision = StatusToChangeDateAfter.Undefined;
                    if (expected.Count > 1)
                    {
                        dependencyDecision = AskDependencyDecision();
                        if (dependencyDecision == StatusToChangeDateAfter.Cancel)
                        {
                            isDown = false;
                            return;
                        }
                    }
                    Result resultOfSaving = Program.SaveProgramData(ChangeTaskes, expected,
                        new DateJournalIntent { Source = DateJournalSource.Move, Roots = new[] { Task.Number } });
                    if (resultOfSaving == Result.Sucess)
                    {
                        Program.fmMain.ShowProgressbarAndMakeRefresh();
                        Program.fmMain.SetPlMain().Focus();
                        isDown = false;
                        return;
                    }
                    if (resultOfSaving == Result.Canceled)
                    {
                        Program.fmMain.SetPlMain().Focus();
                        isDown = false;
                        Program.fmMain.ShowProgressbarAndMakeRefresh();
                        return;
                    }
                    ThemedMessageBox.Show(Program.SaveFailureMessage);
                    Program.fmMain.SetPlMain().Focus();
                    isDown = false;

                    void ChangeTaskes()
                    {
                        Task targetTask = GetTaskInNewListTasks(new Task());
                        GhengePersonDatetimeInTask(PDT, targetTask);
                        StatusToChangeDateAfter status = dependencyDecision;
                        ChekAndChangeTaskAfter(targetTask, ref status, expected);
                    }
                }
            }
            isDown = false;
        }

        private void GhengePersonDatetimeInTask((PersonButton, DateTime) PDT, Task TargetTask)
        {
            string personFamaly = PDT.Item1.Person.PersonFamaly;
            DateTime newDateStartTask = PDT.Item2;
            TargetTask.SetPersonFamaly(PDT.Item1.Person.PersonFamaly);
            TargetTask.ChangeDatesAndCountDays(PDT.Item2.Date, Task.CountWorkingDays);
            var graph = TaskDependencyGraph.ForDateChange(Program.ListTasksAllPersonToSave.Tasks, TargetTask.Number);
            if (TargetTask.Predecessors.Count > 0)
            {
                DateTime earliest = graph.EarliestStart(TargetTask, BatchSettings.ReadHolidays(Dals.TakeMainPathFile(Constants.TASKS_BIN)));
                if (TargetTask.DependencyMode == TaskDependencyMode.Unspecified || TargetTask.DateStart < earliest ||
                    TargetTask.DependencyMode == TaskDependencyMode.Hard && TargetTask.DateStart != earliest)
                    throw new System.IO.InvalidDataException("Начало не соответствует выбранному режиму связи.");
            }
        }

        /// <summary>Находит переносимую задачу в свежем списке или сообщает о конфликте.</summary>
        private Task GetTaskInNewListTasks(Task targetTask)
        {
            foreach (Task task in Program.ListTasksAllPersonToSave.Tasks)
                if (task.Number == Task.Number)
                    return task;
            throw new TaskConflictException("Перемещаемая задача удалена другим пользователем.");
        }
        enum StatusToChangeDateAfter
        {
            Undefined,
            Change,
            NotChange,
            Cancel
        }
        /// <summary>Запрашивает решение о связанных задачах до захвата общей файловой блокировки.</summary>
        private StatusToChangeDateAfter AskDependencyDecision()
        {
            using (var dialog = new frmWithRadioButton())
            {
                dialog.SetLable("К задаче привязаны другие задачи. Что сделать?");
                dialog.AddRaioButton("Изменить даты всех связанныхы задач");
                dialog.AddRaioButton("Разорвать связи только с перемещаемой задачей (сохранить остальные связи и даты)");
                dialog.ShowDialog();
                if (dialog.WasClickInfrmWithRadioButton != WasClickInfrmWithRadioButton.Ok)
                    return StatusToChangeDateAfter.Cancel;
                return dialog.GetTextSelectedRadio() == "Изменить даты всех связанныхы задач"
                    ? StatusToChangeDateAfter.Change : StatusToChangeDateAfter.NotChange;
            }
        }

        /// <summary>Изменяет только те зависимые задачи, версии которых вошли в подтверждённый снимок.</summary>
        private void ChekAndChangeTaskAfter(Task task, ref StatusToChangeDateAfter statusToChangeDateAfter,
            IDictionary<long, string> expected)
        {
            var tasks = Program.ListTasksAllPersonToSave.Tasks;
            var graph = TaskDependencyGraph.ForDateChange(tasks, task.Number);
            var affected = graph.Affected(new[] { task.Number });
            if (affected.Any(t => !expected.ContainsKey(t.Number)))
                throw new TaskConflictException("Появились новые зависимые задачи. Повторите перенос после обновления календаря.");
            var holidays = BatchSettings.ReadHolidays(Dals.TakeMainPathFile(Constants.TASKS_BIN));
            if (statusToChangeDateAfter == StatusToChangeDateAfter.Change)
            {
                foreach (var date in graph.Calculate(new[] { task.Number }, holidays))
                    tasks.Single(t => t.Number == date.Number).ApplyVerifiedDateRange(date.Start, date.Finish, date.WorkingDays);
            }
            else if (statusToChangeDateAfter == StatusToChangeDateAfter.NotChange)
            {
                var byNumber = tasks.ToDictionary(t => t.Number);
                foreach (Task dependent in affected.Where(t => t.Predecessors.Contains(task.Number)))
                {
                    long[] remaining = dependent.Predecessors.Where(n => n != task.Number).ToArray();
                    var mode = dependent.DependencyMode;
                    if (remaining.Length > 0 && mode == TaskDependencyMode.Hard &&
                        dependent.DateStart > TaskMetadata.FirstWorkingAfter(remaining.Max(n => byNumber[n].DateFinish), holidays))
                        mode = TaskDependencyMode.Soft;
                    dependent.SetPredecessors(remaining, mode);
                }
            }
        }

        /// <summary>Определяет цель переноса по уже отображённым контролам даты и исполнителя.</summary>
        private (PersonButton, DateTime) SetNewDateAndPerson(Point point, ListPersonButton listPersonButton, PoolTextBox poolTextBox)
        {
            var targetPersonButton = new PersonButton();
            var dateTime = DateTime.MinValue;
            foreach (PersonButton personButton in listPersonButton.PersonButtons)
            {
                if (point.Y >= personButton.Button.Location.Y &&
                    point.Y <= personButton.Button.Location.Y + personButton.Button.Height)
                {
                    targetPersonButton = personButton;
                    break;
                }
            }
            int locX = 0;
            foreach (DateTextBox dateTextBox in poolTextBox.ListTextBoxes)
            {
                if (dateTextBox.LoadingStatus == Statuses.LoadingStatus.Loaded &&
                    point.X >= dateTextBox.TextBox.Location.X &&
                    point.X <= dateTextBox.TextBox.Location.X + dateTextBox.TextBox.Width)
                {
                    locX = dateTextBox.TextBox.Location.X;
                    dateTime = dateTextBox.Date.Date;
                    break;
                }

            }
            return (targetPersonButton, dateTime);
        }
        private void Button_MouseUp(object sender, MouseEventArgs e)
        {
            MouseLocation = Control.MousePosition;
            Program.fmMain.Cursor = Cursors.Default;
        }
        /// <summary>Открывает редактор задачи тем же способом, что и прежняя WinForms-кнопка.</summary>
        private void Button_Click(object sender, EventArgs e)
        {
            OpenEditor();
        }

        /// <summary>Предоставляет общую точку открытия редактора для кнопки и холста.</summary>
        internal void OpenEditor()
        {
            //Program.fmMain.SetPlForDate().AutoScroll = false;
            isDown = false;
            fmAddChangeTask fmAddTask = new fmAddChangeTask();
            Program.fmMain.ShowProgressbarAndMakeRefresh();
            fmAddTask.GhangeNamebtnCreateTask("Изменить");
            fmAddTask.SetCreateOrChange(CreateOrChange.Change);
            fmAddTask.StartPosition = FormStartPosition.CenterScreen;
            Program.Task = Task;
            Program.fmMain.TopLevel = true;
            fmAddTask.Show(Program.fmMain);
            //Program.fmMain.SetPlForDate().AutoScroll = true;
            //Dals.WriteObjectToMainPathFile(Constants.TASKS_BIN, Program.ListTasksAllPersonToSave);
        }
        /// <summary>Рассчитывает многочастную полосу задачи без создания Windows-кнопок.</summary>
        public TaskButton(Task task, ListPersonButton listPersonButton, DateTime minDateStart, DateTime maxDateFinish)
        {
            Task = task;
            int locationY = 0;
            foreach (PersonButton personButton in listPersonButton.PersonButtons)
            {
                if (personButton.Person.PersonFamaly == task.PersonFamaly)
                {
                    locationY = personButton.Button.Location.Y;
                }
            }
            locationY += Task.PlaceInSynchTask * Constants.ROW_HIGHT;

            PlanSegments(locationY, minDateStart, maxDateFinish, Program.listNonWorkingDays.NonWorkingDays);
        }

        /// <summary>Планирует те же сегменты на отдельном календаре без глобальной модели.</summary>
        internal TaskButton(Task task, int rowY, DateTime minDateStart, DateTime maxDateFinish, ICollection<DateTime> holidays)
        {
            Task = task;
            PlanSegments(rowY, minDateStart, maxDateFinish, holidays);
        }

        /// <summary>Общая геометрия полосы по календарю вызывающей стороны.</summary>
        private void PlanSegments(int locationY, DateTime minDateStart, DateTime maxDateFinish, ICollection<DateTime> holidays)
        {
            int locationX = 0, width = 0;
            DateTime dateTime = minDateStart;
            while ((dateTime.Date != Task.DateStart.Date) && (dateTime < maxDateFinish))
            {
                if (
                    dateTime.DayOfWeek != DayOfWeek.Saturday &&
                    dateTime.DayOfWeek != DayOfWeek.Sunday &&
                    !holidays.Contains(dateTime.Date)
                    )
                    locationX += Constants.COLUMN_WITH;
                dateTime = dateTime.AddDays(1);
            }
            int numberOfDay = 0;
            do
            {

                if (
                    dateTime.DayOfWeek != DayOfWeek.Sunday &&
                    dateTime.DayOfWeek != DayOfWeek.Saturday &&
                    !holidays.Contains(dateTime.Date))
                {
                    width += Constants.COLUMN_WITH;
                    numberOfDay++;
                    if ((numberOfDay >= 4 &&
                        dateTime.DayOfWeek == DayOfWeek.Friday ||
                        numberOfDay > 13 ||
                        dateTime.Date == Task.DateFinish.Date) &&
                        dateTime.AddDays(3).Date != Task.DateFinish.Date)
                    {
                        PlanButton(locationX, locationY, width, Constants.ROW_HIGHT, dateTime, holidays);
                        locationX += width;
                        width = 0;
                        numberOfDay = 0;
                    }
                }

                dateTime = dateTime.AddDays(1);

            }
            while ((dateTime.Date <= Task.DateFinish.Date) && (dateTime.Date <= maxDateFinish));
        }
        public void SelectAllButtons()
        {
            foreach (Button button in Buttons)
            {
                SelectButton(button);
            }
        }
        private async void SelectButton(Button button)
        {
            Color startBorderColor = button.FlatAppearance.BorderColor;
            button.BringToFront();
            while (true)
            {
                button.Height += 8;
                button.Width += 8;
                button.Location = new Point(button.Location.X - 4, button.Location.Y - 4);
                button.FlatAppearance.BorderSize = 2;
                button.FlatAppearance.BorderColor = Color.FromArgb(184, 6, 6);
                await System.Threading.Tasks.Task.Delay(280);
                button.Height -= 8;
                button.Width -= 8;
                button.Location = new Point(button.Location.X + 4, button.Location.Y + 4);
                button.FlatAppearance.BorderSize = 1;
                button.FlatAppearance.BorderColor = startBorderColor;
                await System.Threading.Tasks.Task.Delay(280);
            }
        }
    }
    [Serializable]
    public class ListPersonButton
    {
        public List<PersonButton> PersonButtons
        { get; private set; } = new List<PersonButton>();
        public void ListPersonButtonsAdd(PersonButton personButton)
        {
            PersonButtons.Add(personButton);
        }
        public void LoadListPersonButtons(List<Person> persons, ListTasks listTasksAllPerson, int hightRowForTasks, Form1 form1)
        {
            foreach (Person person in persons)
            {
                PersonButton personButton = new PersonButton(person, listTasksAllPerson, hightRowForTasks, form1);
                ListPersonButtonsAdd(personButton);
            }
        }
    }
    [Serializable]
    public class PersonButton
    {
        public PersonButton()
        {

        }
        public PersonButton(Person person, ListTasks listTasksAllPerson, int hightRowForTasks, Form1 form1)
        {
            Person = person;
            Person.setTasks(listTasksAllPerson);
            Button.Text = person.PersonFamaly;
            Button.FlatStyle = FlatStyle.Flat;
            Button.FlatAppearance.BorderSize = 0;

            Button.ForeColor = Color.FromArgb(240, 240, 245);
            Button.FlatAppearance.BorderColor = Color.FromArgb(200, 200, 200);
            Button.BackColor = Color.FromArgb(80, 80, 85);
            Button.Height = GetHightBooton(listTasksAllPerson, hightRowForTasks);
            Button.BringToFront();
            Button.Click += PersonButton_Click;
            //Form1 form = new Form1();
            Button.Width = form1.GetPersonButtonWith();
            Form1 = form1;
        }
        private Form1 Form1;
        public void SetLocation(int locationХ, int locationY)
        {
            Button.Location = new Point(locationХ, locationY);
        }
        private void PersonButton_Click(object sender, EventArgs e)
        {
            Program.Person = Person;
            using (var fmTasks = new fmTasks(Form1))
            {
                fmTasks.SetFmTasksStatusLoad(TaskLoadFor.LoadForPerson);
                fmTasks.Text = "Исполнитель: " + Person.PersonFamaly + " — задачи";
                fmTasks.ShowDialog(Form1);
            }
        }
        public Button Button
        { get; private set; } = new Button();
        public Panel Panel
        { get; private set; } = new Panel();
        public Person Person
        { get; private set; }
        public List<Pen> ListMinHorizontLine
        { get; private set; } = new List<Pen>();
        public Pen BigHorizontLine
        { get; private set; } = new Pen(Color.Black, Constants.MIN_ROW_HIGHT);
        public void LoadLinesPerson(ref Panel panel, ListTasks listTasksAllPerson, PaintEventArgs e)
        {
            int height = Button.Height;
            int locationY = Button.Location.Y;
            int length = (listTasksAllPerson.GetMaxDateFinishTasks() - listTasksAllPerson.GetMinDateStartTasks()).Days * Constants.ROW_HIGHT;
            Graphics graphics = panel.CreateGraphics();
            while (height > 0)
            {
                Pen pen = new Pen(Color.LightGray, Constants.LINE_HIGHT);
                graphics.DrawLine(pen, 0, locationY, length, locationY);
                height -= Constants.COLUMN_WITH;
                locationY += Constants.COLUMN_WITH;
            }
            Pen bigLine = new Pen(Color.LightGray, Constants.MIN_ROW_HIGHT);
            graphics.DrawLine(bigLine, 0, locationY, length, locationY);
            graphics.Dispose();
        }
        private int GetHightBooton(ListTasks listTasksAllPerson, int hightRowForTasks)
        {
            int maxCountSynchTask = Person.GetMaxCountSynchTask(listTasksAllPerson);
            return maxCountSynchTask * hightRowForTasks;
        }

    }
    [Serializable]
    public class Project
    {
        public string Name
        { get; private set; }
        public void SetName(string name)
        {
            Name = name;
        }
        public string Address
        { get; private set; }
        public void SetAddress(string address)
        {
            Address = address;
        }
        public Project(string name, string address)
        {
            Name = name;
            Address = address;
        }
        public Project()
        { }
        public string GetStringForSave()
        {
            string stringForSave = string.Empty;
            stringForSave += Name + "\t" + Address;
            return stringForSave;
        }
        public Project(string stringFromFile)
        {
            const int NAME = 0;
            const int ADDRESS = 1;
            string[] arrPfarmetersForProject = stringFromFile.Split('\t');
            Name = arrPfarmetersForProject[NAME];
            Address = arrPfarmetersForProject[ADDRESS];
        }
    }
    [Serializable]
    public class PoolProjects
    {
        public List<Project> Projects
        { get; private set; } = new List<Project>();
        public List<string> GetListForSave()
        {
            List<string> listForSave = new List<string>();
            foreach (Project project in Projects)
            {
                listForSave.Add(project.GetStringForSave());
            }
            return listForSave;
        }
        public void Add(Project project)
        {
            Projects.Add(project);
        }
        public PoolProjects(List<string> listStringFromFile)
        {
            foreach (string stringFromFile in listStringFromFile)
            {
                Projects.Add(new Project(stringFromFile));
            }
        }
        public PoolProjects()
        {
        }
    }
    [Serializable]
    public class TreeProjects
    {
        public List<TreeNode> ListTreeNode
        {
            get; private set;
        } = new List<TreeNode>();
        public TreeProjects()
        {

        }
        private string Name;
        public void SetName(string name)
        {
            Name = name;
        }
        public string GetName()
        {
            if (Name == null)
            {
                Name = string.Empty;
            }
            return Name;
        }
        private void CloneTreeView(TreeNode ChangeTreeNode, TreeNode CopyTreeNode)
        {
            ChangeTreeNode.Nodes.Add(CopyTreeNode.Clone() as TreeNode);
            foreach (TreeNode chTreeNode in CopyTreeNode.Nodes)
            {
                CloneTreeView(ChangeTreeNode.LastNode, chTreeNode);
            }
        }
        public void SetTreeViewProjects(TreeView treeView)
        {
            ListTreeNode.Clear();
            foreach (TreeNode treeNode in treeView.Nodes)
            {
                ListTreeNode.Add(treeNode.Clone() as TreeNode);
                if (treeNode.IsExpanded)
                {
                    ListTreeNode.Last().Tag = true;
                }
            }
        }
        public void SetTreeViewProjects(List<TreeNode> treeNodes)
        {
            ListTreeNode.Clear();
            foreach (TreeNode treeNode in treeNodes)
            {
                ListTreeNode.Add(treeNode.Clone() as TreeNode);
            }
        }
        public void SaveTree()
        {
            Dals.WriteObjectToMainPathFile(Constants.PROJECTS_LIST, this);
        }
        public void SaveSettingsTree()
        {
            Dals.WriteObjectToUserPathFile(Constants.PROJECTS_LIST, this);
        }
        public void GetTreeFromTask(Task task)
        {
            TreeProjects mainTree = GetMainTree();
            TreeProjects settingsTree = GetSettingsTreeFromTask(task);
            TreeProjects resultTree = GetResultTree(mainTree, settingsTree);
            CheckChekedChilde(resultTree);
            this.ListTreeNode = resultTree.ListTreeNode;
        }
        private TreeProjects GetSettingsTreeFromTask(Task task)
        {
            TreeProjects settingsTree = new TreeProjects();
            settingsTree.SetTreeViewProjects(task.GetTreeProjects().ListTreeNode);

            return settingsTree;
        }
        public void GetTreeFromFile()
        {
            TreeProjects mainTree = GetMainTree();
            TreeProjects settingsTree = GetSettingsTreeFromFile();
            TreeProjects resultTree = GetResultTree(mainTree, settingsTree);
            CheckChekedChilde(resultTree);
            this.ListTreeNode = resultTree.ListTreeNode;
        }

        private static TreeProjects GetResultTree(TreeProjects mainTree, TreeProjects settingsTree)
        {
            TreeProjects resultTree = new TreeProjects();
            if (mainTree.ListTreeNode != null && settingsTree.ListTreeNode != null)
            {
                foreach (TreeNode mainNode in mainTree.ListTreeNode)
                {
                    bool isMainNodeInSettings = false;
                    foreach (TreeNode settingsNode in settingsTree.ListTreeNode)
                    {
                        if (mainNode.Text == settingsNode.Text)
                        {
                            resultTree.ListTreeNode.Add(settingsNode.Clone() as TreeNode);
                            resultTree.ListTreeNode.Last().Nodes.Clear();
                            isMainNodeInSettings = true;
                            CheckAndCloneTeeNodes(resultTree.ListTreeNode.Last(), mainNode, settingsNode);
                            break;
                        }
                    }
                    if (!isMainNodeInSettings)
                    {
                        resultTree.ListTreeNode.Add(mainNode.Clone() as TreeNode);
                    }
                }
            }
            if (mainTree.ListTreeNode != null && settingsTree.ListTreeNode == null)
            {
                resultTree.ListTreeNode = mainTree.ListTreeNode.GetRange(0, mainTree.ListTreeNode.Count);
            }
            return resultTree;
        }

        /// <summary>
        /// Загружает сохранённый отбор проектов и восстанавливает безопасный выбор «Все»,
        /// если файл настроек пуст либо содержит дерево без единого отмеченного узла.
        /// </summary>
        private static TreeProjects GetSettingsTreeFromFile()
        {
            TreeProjects settingsTree = new TreeProjects();
            settingsTree.SetTreeViewProjects(Dals.binReadUserPathFileToObject(settingsTree, Constants.PROJECTS_LIST).ListTreeNode);
            if (settingsTree.ListTreeNode == null || settingsTree.ListTreeNode.Count == 0 ||
                !HasCheckedProject(settingsTree.ListTreeNode))
            {
                settingsTree.ListTreeNode = new List<TreeNode>();
                TreeNode treeNode = new TreeNode("Все");
                treeNode.Checked = true;
                settingsTree.ListTreeNode.Add(treeNode);
                settingsTree.SaveSettingsTree();
            }
            return settingsTree;
        }

        /// <summary>Возвращает true, если в сохранённом дереве отмечен хотя бы один проект.</summary>
        /// <param name="nodes">Корневые узлы сохранённого дерева.</param>
        private static bool HasCheckedProject(IEnumerable<TreeNode> nodes)
        {
            if (nodes == null) return false;
            foreach (TreeNode node in nodes)
            {
                if (node.Checked || HasCheckedProject(node.Nodes.Cast<TreeNode>()))
                    return true;
            }
            return false;
        }

        public static TreeProjects GetMainTree()
        {
            TreeProjects mainTree = new TreeProjects();
            mainTree.SetTreeViewProjects(Dals.binReadMainPathFileToObject(mainTree, Constants.PROJECTS_LIST).ListTreeNode);
            if (mainTree.ListTreeNode != null)
            {
                foreach (TreeNode treeNode in mainTree.ListTreeNode)
                {
                    ClearSettings(treeNode);
                }
            }
            return mainTree;
        }

        private static void CheckAndCloneTeeNodes(TreeNode resultTree, TreeNode mainNode, TreeNode settingsNode)
        {
            foreach (TreeNode chMainNode in mainNode.Nodes)
            {
                bool isChMainNodeInChSetting = false;
                foreach (TreeNode chSettingsNode in settingsNode.Nodes)
                {
                    if (chMainNode.Text == chSettingsNode.Text)
                    {
                        resultTree.Nodes.Add(chSettingsNode.Clone() as TreeNode);
                        resultTree.LastNode.Nodes.Clear();
                        isChMainNodeInChSetting = true;
                        CheckAndCloneTeeNodes(resultTree.LastNode, chMainNode, chSettingsNode);
                        break;
                    }

                }
                if (!isChMainNodeInChSetting)
                {
                    resultTree.Nodes.Add(chMainNode.Clone() as TreeNode);
                }
            }
        }

        private static void ClearSettings(TreeNode treeNode)
        {
            treeNode.Checked = false;
            treeNode.Tag = null;
            treeNode.ExpandAll();
            foreach (TreeNode chTreeNode in treeNode.Nodes)
            {
                ClearSettings(chTreeNode);
            }

        }
        private void CheckChekedChilde(TreeProjects treeProjects)
        {
            foreach (TreeNode node in treeProjects.ListTreeNode)
            {
                ApllyCheckedToChilde(node);
            }
        }
        private void ApllyCheckedToChilde(TreeNode node)
        {


            foreach (TreeNode chNode in node.Nodes)
            {
                if (node.Checked)
                    chNode.Checked = node.Checked;
                ApllyCheckedToChilde(chNode);
            }

        }
        public static List<TreeNode> AddCheckedFromListNodeToResultListNode(List<TreeNode> targetTreeView, List<TreeNode> patternTreeView)
        {
            List<TreeNode> resultTreeView = new List<TreeNode>();
            resultTreeView.AddRange(targetTreeView);
            foreach (TreeNode patternTreeNode in patternTreeView)
            {
                foreach (TreeNode resultTreeNode in resultTreeView)
                {
                    if (patternTreeNode.Text == resultTreeNode.Text)
                    {
                        if (patternTreeNode.Checked)
                        {
                            resultTreeNode.Checked = true;
                            AddCheckedFromTreeNodeToResultTreeNode(resultTreeNode, patternTreeNode);
                            break;
                        }
                    }
                    AddCheckedFromTreeNodeToResultTreeNode(resultTreeNode, patternTreeNode);
                }
            }
            return resultTreeView;
        }
        public static void AddCheckedFromTreeNodeToResultTreeNode(TreeNode resultTreeView, TreeNode patternTreeView)
        {
            foreach (TreeNode patternTreeNode in patternTreeView.Nodes)
            {
                foreach (TreeNode resultTreeNode in resultTreeView.Nodes)
                {
                    if (patternTreeNode.Text == resultTreeNode.Text)
                    {
                        if (patternTreeNode.Checked)
                        {
                            resultTreeNode.Checked = true;
                            AddCheckedFromTreeNodeToResultTreeNode(resultTreeNode, patternTreeNode);
                            break;
                        }

                    }
                    AddCheckedFromTreeNodeToResultTreeNode(resultTreeNode, patternTreeNode);
                }
            }
        }
    }
}