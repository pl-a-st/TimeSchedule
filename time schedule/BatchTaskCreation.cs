using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Новая задача, независимая от источника описания; ID действует только внутри пакета.</summary>
    internal sealed class BatchTaskSpec
    {
        /// <summary>Уникальный временный ID; отрицательные ID допустимы для строк без номера.</summary>
        internal long Id;
        /// <summary>Идентификатор предшественника внутри того же пакета, 0 — нет связи.</summary>
        internal long PredecessorId;
        /// <summary>Полный набор временных ссылок; null означает прежнее одиночное поле.</summary>
        internal long[] PredecessorIds;
        /// <summary>Режим связи; отсутствие значения классифицируется по подтверждённым датам.</summary>
        internal TaskDependencyMode Mode;
        /// <summary>Упорядоченные переносимые теги.</summary>
        internal string[] Tags;
        /// <summary>Переносимый комментарий.</summary>
        internal string Comment;
        /// <summary>Все ссылки, включая совместимость со старым контрактом.</summary>
        internal long[] Parents => PredecessorIds ?? (PredecessorId == 0 ? Array.Empty<long>() : new[] { PredecessorId });
        /// <summary>Источник для диагностики (например, номер строки), не сохраняется.</summary>
        internal string Source;
        /// <summary>Название новой задачи.</summary>
        internal string Name;
        /// <summary>Имя исполнителя до сопоставления с актуальным справочником.</summary>
        internal string Person;
        /// <summary>Подтверждённые границы задачи, включительно.</summary>
        internal DateTime Start, Finish;
        /// <summary>Заявленное количество рабочих дней; null означает вычислить.</summary>
        internal long? WorkingDays;
        /// <summary>Исходный цвет, без преобразований темы.</summary>
        internal Color Color = System.Drawing.Color.FromArgb(132, 151, 176);
        /// <summary>Штатный статус новой задачи.</summary>
        internal TaskStatus Status = TaskStatus.New;
        /// <summary>Штатный приоритет новой задачи.</summary>
        internal long Priority = 1;
        /// <summary>Путь существующей ветки дерева по текстам узлов; пустой — без привязки.</summary>
        internal string[] ProjectPath = new string[0];
        /// <summary>Необязательные штатные отметки нескольких проектов; null сохраняет прежний контракт одной ветки.</summary>
        internal string ProjectPaths;
        /// <summary>Создаёт независимую копию для неизменяемого подготовленного пакета.</summary>
        internal BatchTaskSpec Copy()
        {
            var copy = (BatchTaskSpec)MemberwiseClone();
            copy.ProjectPath = ProjectPath == null ? null : (string[])ProjectPath.Clone();
            copy.PredecessorIds = PredecessorIds?.ToArray();
            copy.Tags = Tags?.ToArray();
            return copy;
        }
    }

    /// <summary>Результат проверки одной строки без COM и интерфейса.</summary>
    internal sealed class BatchTaskCheck
    {
        /// <summary>Описание проверяемой задачи.</summary>
        internal BatchTaskSpec Spec;
        /// <summary>Причины, исключающие публикацию.</summary>
        internal readonly List<string> Errors = new List<string>();
        /// <summary>Вычисленная длительность в рабочих днях.</summary>
        internal long Days;
        /// <summary>Фактическое имя исполнителя в справочнике или имя создаваемого лица.</summary>
        internal string Person;
        /// <summary>Лицо отсутствует и будет создано.</summary>
        internal bool NewPerson;
        /// <summary>Подготовленное штатное дерево принадлежности задачи.</summary>
        internal TreeProjects Projects;
    }

    /// <summary>Предпросмотр привязан к одному физическому пути и снимку настроек.</summary>
    internal sealed class BatchTaskPlan
    {
        /// <summary>Полный путь Tasks.bin.</summary>
        internal string TaskFile;
        /// <summary>Проверенные строки в порядке исходного пакета.</summary>
        internal List<BatchTaskCheck> Rows;
        /// <summary>Ревизии календаря и общего дерева, использованные при проверке.</summary>
        internal BatchSettings Settings;
        /// <summary>Публикация разрешена только для непустого пакета без ошибок.</summary>
        internal bool IsValid => Rows.Count > 0 && Rows.All(r => r.Errors.Count == 0);
    }

    /// <summary>Результат одной попытки массового создания, включая соответствие временных и реальных номеров.</summary>
    internal sealed class BatchTaskResult
    {
        /// <summary>Успешно созданные или подготовленные к публикации номера; при Unknown требуют сверки.</summary>
        internal readonly Dictionary<long, long> Numbers = new Dictionary<long, long>();
        /// <summary>Имена новых исполнителей.</summary>
        internal readonly List<string> NewPersons = new List<string>();
        /// <summary>Создаваемые задачи, пригодные для сверки при неясном исходе.</summary>
        internal readonly List<Task> Tasks = new List<Task>();
        /// <summary>Итог публикации.</summary>
        internal BatchPublicationStatus Status = BatchPublicationStatus.NotPublished;
        /// <summary>Диагностика при отказе или неясном исходе.</summary>
        internal Exception Error;
    }

    /// <summary>Снимок существующих праздников и дерева проектов без использования глобального состояния UI.</summary>
    internal sealed class BatchSettings
    {
        /// <summary>Праздники, дополнительно к субботам и воскресеньям.</summary>
        internal HashSet<DateTime> Holidays;
        /// <summary>Штатное дерево проектной принадлежности.</summary>
        internal TreeProjects Tree;
        /// <summary>Точные ревизии исходных файлов.</summary>
        private readonly Dictionary<string, string> revisions = new Dictionary<string, string>();

        /// <summary>Читает настройки указанного хранилища; отсутствие файла отличается от ошибки.</summary>
        internal static BatchSettings Read(string file)
        {
            var result = new BatchSettings();
            string directory = Path.GetDirectoryName(Path.GetFullPath(file));
            result.Holidays = result.ReadHolidayCalendar(directory);
            byte[] tree = result.ReadFile(Path.Combine(directory, Constants.PROJECTS_LIST));
            result.Tree = tree == null ? new TreeProjects() : Deserialize<TreeProjects>(tree);
            return result;
        }

        /// <summary>Читает только рабочий календарь, не загружая несвязанное дерево проектов.</summary>
        internal static HashSet<DateTime> ReadHolidays(string file) =>
            new BatchSettings().ReadHolidayCalendar(Path.GetDirectoryName(Path.GetFullPath(file)));

        /// <summary>Использует прежние двоичные и текстовые источники и фиксирует ревизии для пакетных операций.</summary>
        private HashSet<DateTime> ReadHolidayCalendar(string directory)
        {
            byte[] binary = ReadFile(Path.Combine(directory, Constants.HOLYDAYS_BIN));
            var holidays = new ListHolidays();
            if (binary != null) holidays = Deserialize<ListHolidays>(binary);
            else
            {
                byte[] legacy = ReadFile(Path.Combine(directory, Constants.HOLYDAYS));
                if (legacy != null)
                    using (var reader = new StreamReader(new MemoryStream(legacy), Encoding.UTF8, true))
                    {
                        var lines = new List<string>();
                        string line;
                        while ((line = reader.ReadLine()) != null)
                            if (!string.IsNullOrWhiteSpace(line)) lines.Add(line);
                        holidays.SetHolidaysFromList(lines);
                    }
            }
            return new HashSet<DateTime>(holidays.Holidays.Select(d => d.Date));
        }

        /// <summary>Читает ровно те байты, для которых запоминается ревизия.</summary>
        private byte[] ReadFile(string file)
        {
            byte[] bytes = TaskStore.ReadOptionalBytes(file);
            revisions.Add(file, bytes == null ? "absent" : Hash(bytes));
            return bytes;
        }

        /// <summary>Проверяет неизменность календаря и дерева непосредственно перед записью.</summary>
        internal void Verify()
        {
            foreach (var pair in revisions)
                if (TaskStore.StrictRevision(pair.Key) != pair.Value)
                    throw new TaskConflictException("Календарь или дерево проектов изменились. Подготовьте предпросмотр заново.");
        }

        /// <summary>Вычисляет тот же SHA-256, что и TaskStore.</summary>
        private static string Hash(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }

        /// <summary>Читает существующий тип модели без изменения формата.</summary>
        private static T Deserialize<T>(byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes))
                return (T)new BinaryFormatter().Deserialize(stream);
        }
    }

    /// <summary>Подготовка и единая публикация новых задач; применима к Excel и будущим шаблонам.</summary>
    internal static class BatchTaskCreation
    {
        /// <summary>Максимум номерных полей и приоритета штатного редактора.</summary>
        internal const long MaxEditorNumber = 10000000;

        /// <summary>Подготавливает пакет только чтением текущих настроек и справочника.</summary>
        /// <param name="taskFile">Абсолютный путь Tasks.bin выбранного хранилища.</param>
        /// <param name="specs">Новые задачи, включая временные связи.</param>
        internal static BatchTaskPlan Prepare(string taskFile, IEnumerable<BatchTaskSpec> specs)
        {
            taskFile = Path.GetFullPath(taskFile);
            BatchSettings settings = BatchSettings.Read(taskFile);
            ListPersons persons = TaskStore.ReadPersons(Path.Combine(Path.GetDirectoryName(taskFile), Constants.PERSONS_BIN));
            return new BatchTaskPlan { TaskFile = taskFile, Settings = settings,
                Rows = Validate(specs.Select(s => s.Copy()), persons, settings) };
        }

        /// <summary>Проверяет содержания, даты, связи, исполнителей и проектную принадлежность.</summary>
        /// <param name="specs">Независимые описания новых задач.</param>
        /// <param name="persons">Снимок справочника.</param>
        /// <param name="settings">Снимок календаря и дерева.</param>
        private static List<BatchTaskCheck> Validate(IEnumerable<BatchTaskSpec> specs, ListPersons persons, BatchSettings settings)
        {
            var rows = specs.Select(s => new BatchTaskCheck { Spec = s }).ToList();
            var byId = rows.GroupBy(r => r.Spec.Id).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var row in rows)
            {
                ValidateRow(row, persons, settings);
                if (row.Spec.Id == 0 || byId[row.Spec.Id].Count != 1)
                    row.Errors.Add("Отсутствует уникальный временный номер.");
                var parents = row.Spec.Parents;
                if (!Enum.IsDefined(typeof(TaskDependencyMode), row.Spec.Mode) || parents.Distinct().Count() != parents.Length || parents.Contains(0))
                    row.Errors.Add("Недопустимый режим или повторяющиеся ссылки.");
                DateTime earliest = DateTime.MinValue;
                foreach (long predecessor in parents)
                {
                    if (predecessor == row.Spec.Id) row.Errors.Add("Ссылка задачи на саму себя.");
                    else if (!byId.ContainsKey(predecessor) || byId[predecessor].Count != 1)
                        row.Errors.Add("Предшественник отсутствует или неоднозначен в пакете.");
                    else
                    {
                        DateTime finish = byId[predecessor][0].Spec.Finish;
                        if (finish >= DateTimePicker.MinimumDateTime && finish <= DateTimePicker.MaximumDateTime)
                        {
                            DateTime next = TaskMetadata.FirstWorkingAfter(finish, settings.Holidays);
                            if (next > earliest) earliest = next;
                        }
                    }
                }
                if (parents.Length > 0 && earliest != DateTime.MinValue)
                {
                    if (row.Spec.Start < earliest || row.Spec.Mode == TaskDependencyMode.Hard && row.Spec.Start != earliest)
                        row.Errors.Add("Начало не соответствует режиму связи с последним предшественником.");
                    else if (row.Spec.Mode == TaskDependencyMode.Unspecified)
                        row.Spec.Mode = row.Spec.Start == earliest ? TaskDependencyMode.Hard : TaskDependencyMode.Soft;
                }
            }
            ValidateCycles(rows, byId);
            return rows;
        }

        /// <summary>Проверяет независимые поля строки и разрешает ссылки справочников.</summary>
        /// <param name="row">Строка и накапливаемые ошибки.</param>
        /// <param name="persons">Справочник исполнителей.</param>
        /// <param name="settings">Календарь и дерево.</param>
        private static void ValidateRow(BatchTaskCheck row, ListPersons persons, BatchSettings settings)
        {
            BatchTaskSpec s = row.Spec;
            if (string.IsNullOrWhiteSpace(s.Name)) row.Errors.Add("Не указано название задачи.");
            if (string.IsNullOrWhiteSpace(s.Person)) row.Errors.Add("Не указан исполнитель.");
            else ResolvePerson(row, persons);
            if (!Enum.IsDefined(typeof(TaskStatus), s.Status) || s.Priority < 0 || s.Priority > MaxEditorNumber ||
                s.Color.IsEmpty || s.Color.A != 255)
                row.Errors.Add("Недопустимые статус, приоритет или исходный RGB.");
            if (s.Start < DateTimePicker.MinimumDateTime || s.Finish > DateTimePicker.MaximumDateTime ||
                s.Start > s.Finish || s.Start.TimeOfDay != TimeSpan.Zero || s.Finish.TimeOfDay != TimeSpan.Zero)
                row.Errors.Add("Недопустимые границы дат.");
            else
            {
                row.Days = CountWorkingDays(s.Start, s.Finish, settings.Holidays);
                if (row.Days == 0) row.Errors.Add("В интервале нет рабочих дней.");
                if (s.WorkingDays.HasValue && s.WorkingDays.Value != row.Days)
                    row.Errors.Add("Длительность не совпадает с производственным календарём (" + row.Days + ").");
            }
            try
            {
                if (s.ProjectPaths == null) row.Projects = SelectProject(settings.Tree, s.ProjectPath);
                else
                {
                    if (TaskProjectPaths.Parse(s.ProjectPaths).Any(p => p.Length == 1 && p[0] == "Все"))
                        throw new InvalidDataException("Выберите конкретную ветку проекта.");
                    row.Projects = TaskProjectPaths.Build(settings.Tree, s.ProjectPaths);
                }
            }
            catch (InvalidDataException ex) { row.Errors.Add(ex.Message); }
        }

        /// <summary>Сопоставляет однозначное имя; в задаче использует фактическое написание PersonFamaly.</summary>
        /// <param name="row">Сопоставляемая задача.</param>
        /// <param name="persons">Актуальный список лиц.</param>
        private static void ResolvePerson(BatchTaskCheck row, ListPersons persons)
        {
            string name = row.Spec.Person.Trim();
            var matches = persons.Persons.Where(p => string.Equals(p.PersonFamaly?.Trim(), name,
                StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count > 1) row.Errors.Add("Неоднозначное имя исполнителя: " + name);
            else
            {
                row.NewPerson = matches.Count == 0;
                row.Person = row.NewPerson ? name : matches[0].PersonFamaly;
            }
        }

        /// <summary>Рабочий день по календарю штатного приложения.</summary>
        internal static bool IsWorkingDay(DateTime day, ICollection<DateTime> holidays) =>
            day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday && !holidays.Contains(day);

        /// <summary>Считает рабочие дни включительно, как Task.ChangeDateRange.</summary>
        /// <param name="start">Начало включительно.</param>
        /// <param name="finish">Окончание включительно.</param>
        /// <param name="holidays">Дополнительные нерабочие даты.</param>
        internal static long CountWorkingDays(DateTime start, DateTime finish, ICollection<DateTime> holidays)
        {
            long count = 0;
            for (DateTime day = start; day <= finish; day = day.AddDays(1))
                if (IsWorkingDay(day, holidays)) count++;
            return count;
        }

        /// <summary>Воспроизводит начало по предшественнику: второй рабочий день от окончания включительно (GetDateFinish(..., 2)).</summary>
        /// <param name="finish">Дата окончания предшественника.</param>
        /// <param name="holidays">Дополнительные нерабочие даты.</param>
        internal static DateTime EarliestSuccessor(DateTime finish, ICollection<DateTime> holidays)
        {
            int days = 0;
            while (days < 2)
            {
                if (IsWorkingDay(finish, holidays) && ++days == 2) return finish;
                if (finish >= DateTimePicker.MaximumDateTime) return DateTime.MaxValue;
                finish = finish.AddDays(1);
            }
            return finish;
        }

        /// <summary>Находит циклы итеративно, независимо от порядка строк и без глубокой рекурсии.</summary>
        /// <param name="rows">Все проверяемые строки.</param>
        /// <param name="byId">Индекс временных номеров с учётом дубликатов.</param>
        private static void ValidateCycles(List<BatchTaskCheck> rows, Dictionary<long, List<BatchTaskCheck>> byId)
        {
            var unique = rows.Where(r => byId[r.Spec.Id].Count == 1).ToDictionary(r => r.Spec.Id);
            var incoming = unique.ToDictionary(p => p.Key, p => p.Value.Spec.Parents.Where(unique.ContainsKey).Distinct().Count());
            var children = unique.Values.SelectMany(r => r.Spec.Parents.Where(unique.ContainsKey).Distinct()
                .Select(id => new { Parent = id, Child = r.Spec.Id })).ToLookup(x => x.Parent, x => x.Child);
            var ready = new Queue<long>(incoming.Where(p => p.Value == 0).Select(p => p.Key));
            while (ready.Count > 0)
                foreach (long child in children[ready.Dequeue()])
                    if (--incoming[child] == 0) ready.Enqueue(child);
            foreach (var item in incoming.Where(p => p.Value > 0))
                unique[item.Key].Errors.Add("Циклическая зависимость либо зависимость от цикла.");
        }

        /// <summary>Возвращает штатную структуру с отмеченной веткой; не создаёт ветки в общем дереве.</summary>
        /// <param name="source">Снимок общего дерева.</param>
        /// <param name="path">Путь ветки; пустой означает отсутствие привязки.</param>
        private static TreeProjects SelectProject(TreeProjects source, string[] path)
        {
            var result = new TreeProjects();
            if (path == null || path.Length == 0) return result;
            result.SetTreeViewProjects(source.ListTreeNode);
            foreach (TreeNode root in result.ListTreeNode) SetChecked(root, false);
            IEnumerable<TreeNode> nodes = result.ListTreeNode;
            TreeNode match = null;
            foreach (string part in path)
            {
                var matches = nodes.Where(n => n.Text == part).ToList();
                if (matches.Count != 1)
                    throw new InvalidDataException("Выбранная ветка проекта отсутствует или неоднозначна.");
                match = matches[0];
                nodes = match.Nodes.Cast<TreeNode>();
            }
            if (match.Text == "Все") throw new InvalidDataException("Выберите конкретную ветку проекта.");
            SetChecked(match, true);
            return result;
        }

        /// <summary>Согласует отметки выбранной ветки с семантикой дерева редактора.</summary>
        private static void SetChecked(TreeNode node, bool value)
        {
            node.Checked = value;
            foreach (TreeNode child in node.Nodes) SetChecked(child, value);
        }

        /// <summary>Повторно проверяет актуальный справочник под блокировками и публикует один пакет.</summary>
        /// <param name="plan">Ранее проверенный и подтверждённый предпросмотр.</param>
        internal static BatchTaskResult Commit(BatchTaskPlan plan)
        {
            var result = new BatchTaskResult();
            try
            {
                if (!plan.IsValid) throw new InvalidDataException("Пакет содержит ошибки или не содержит задач.");
                var specs = plan.Rows.Select(r => r.Spec.Copy()).ToList();
                TaskStore.UpdatePersonsAndTasks(plan.TaskFile, (people, tasks) =>
                {
                    plan.Settings.Verify();
                    var rows = plan.Rows.Select((r, i) => new BatchTaskCheck {
                        Spec = specs[i], Days = r.Days, Projects = r.Projects }).ToList();
                    for (int i = 0; i < rows.Count; i++)
                    {
                        ResolvePerson(rows[i], people);
                        if (rows[i].Errors.Count != 0 || (!plan.Rows[i].NewPerson &&
                            (rows[i].NewPerson || rows[i].Person != plan.Rows[i].Person)))
                            throw new TaskConflictException(rows[i].Spec.Source +
                                ": исполнитель изменился. Подготовьте предпросмотр заново.");
                    }
                    Append(rows, people, tasks, result);
                }, new Dictionary<long, string>(), null, publishPersonsOnlyIfAdded: true);
                result.Status = BatchPublicationStatus.Published;
            }
            catch (BatchPublicationException ex) { result.Status = ex.Status; result.Error = ex; }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is AccessViolationException) &&
                !(ex is System.Threading.ThreadAbortException) && !(ex is StackOverflowException))
            {
                result.Error = ex;
            }
            return result;
        }

        /// <summary>Присваивает номера из актуального максимума, создаёт отсутствующих лиц и восстанавливает связи.</summary>
        /// <param name="rows">Проверенные строки с подготовленной принадлежностью.</param>
        /// <param name="people">Актуальный справочник под блокировкой.</param>
        /// <param name="tasks">Актуальные задачи под блокировкой.</param>
        /// <param name="result">Накопитель номеров и создаваемых сущностей.</param>
        private static void Append(List<BatchTaskCheck> rows, ListPersons people, ListTasks tasks, BatchTaskResult result)
        {
            long max = tasks.Tasks.Select(t => t.Number).DefaultIfEmpty(0).Max();
            if (max < 0 || max > MaxEditorNumber - rows.Count)
                throw new InvalidDataException("Не хватает номеров в допустимом диапазоне редактора.");
            foreach (var row in rows) result.Numbers.Add(row.Spec.Id, ++max);
            foreach (var row in rows)
            {
                BatchTaskSpec s = row.Spec;
                ResolvePerson(row, people);
                if (row.Errors.Count != 0) throw new InvalidDataException(string.Join("; ", row.Errors));
                if (row.NewPerson)
                {
                    people.AddPerson(new Person(row.Person));
                    result.NewPersons.Add(row.Person);
                }
                var task = new Task(s.Status, s.Name, row.Person, result.Numbers[s.Id],
                    0,
                    s.Start, s.Finish, (s.Finish - s.Start).Days + 1, row.Days, s.Color, s.Priority);
                task.SetPredecessors(s.Parents.Select(id => result.Numbers[id]), s.Mode);
                task.SetTags(s.Tags);
                task.SetComment(s.Comment);
                task.SetTreeProject(row.Projects);
                tasks.AddTask(task);
                result.Tasks.Add(task);
            }
        }
    }
}
