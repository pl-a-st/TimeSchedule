#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.Serialization.Formatters.Binary;

namespace time_schedule
{
    /// <summary>Изолированная диагностическая проверка сервиса и парсера на копии нового хранилища.</summary>
    internal static class BatchTaskSmoke
    {
        /// <summary>Запускает сценарий только в специально созданном временном каталоге.</summary>
        /// <param name="args">Явный Debug-режим и изолированный путь в TEMP.</param>
        internal static int Run(string[] args)
        {
            string mode = args[0];
            string folder = args.Length == 2 ? Path.GetFullPath(args[1]) :
                Path.Combine(Path.GetTempPath(), "TimeSchedule-batch-smoke-" + Guid.NewGuid().ToString("N"));
            if (!Path.GetFileName(folder).StartsWith("TimeSchedule-batch-smoke-", StringComparison.Ordinal) ||
                !string.Equals(Path.GetDirectoryName(folder).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                return 2;
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Constants.TASKS_BIN);
            string log;
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
                log = Path.Combine(folder, "smoke-" + process.Id + ".log");
            try
            {
                if (mode == "--batch-smoke-worker") Worker(file);
                else if (mode == "--batch-smoke-verify") VerifyConcurrent(file);
                else if (mode == "--batch-smoke-pause-before" || mode == "--batch-smoke-pause-after")
                    PauseAtPublication(file, mode.EndsWith("-after", StringComparison.Ordinal));
                else if (mode == "--batch-smoke-check-crash-before" || mode == "--batch-smoke-check-crash-after")
                    VerifyCrash(file, mode.EndsWith("-after", StringComparison.Ordinal));
                else Test(file);
                File.AppendAllText(log, mode + " PASS" + Environment.NewLine, new System.Text.UTF8Encoding(true));
                return 0;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is AccessViolationException) &&
                !(ex is ThreadAbortException) && !(ex is StackOverflowException))
            {
                File.AppendAllText(log, mode + " FAIL " + ex + Environment.NewLine, new System.Text.UTF8Encoding(true));
                return 1;
            }
        }

        /// <summary>Формирует переставленную цепочку, один новый исполнитель, праздник понедельника.</summary>
        private static BatchTaskSpec[] Specs()
        {
            return new[] {
                new BatchTaskSpec { Id = 2, PredecessorId = 1, Name = "Вторая", Person = "Новый",
                    Start = new DateTime(2026, 12, 8), Finish = new DateTime(2026, 12, 8), WorkingDays = 1 },
                new BatchTaskSpec { Id = 1, Name = "Первая", Person = "Новый",
                    Start = new DateTime(2026, 12, 4), Finish = new DateTime(2026, 12, 4), WorkingDays = 1 }
            };
        }

        /// <summary>Проверяет синтетические правила, no-write preview, mapping, фактический перечитанный результат.</summary>
        private static void Test(string file)
        {
            string folder = Path.GetDirectoryName(file);
            Assert(!TaskStore.HasTaskData(file), "Нужна пустая тестовая папка");
            var holidays = new ListHolidays();
            holidays.Holidays.Add(new DateTime(2026, 12, 7));
            using (var output = File.Create(Path.Combine(folder, Constants.HOLYDAYS_BIN)))
                new BinaryFormatter().Serialize(output, holidays);

            var tree = new TreeProjects();
            tree.ListTreeNode.Add(new System.Windows.Forms.TreeNode("Проект A"));
            using (var output = File.Create(Path.Combine(folder, Constants.PROJECTS_LIST)))
                new BinaryFormatter().Serialize(output, tree);
            var input = Specs();
            input[0].ProjectPath = new[] { "Проект A" };
            var plan = BatchTaskCreation.Prepare(file, input);
            Assert(plan.IsValid && plan.Rows.All(r => r.NewPerson), "План и праздник");
            Assert(!TaskStore.HasTaskData(file) && !File.Exists(Path.Combine(folder, Constants.PERSONS_BIN)),
                "Предпросмотр не меняет сущности");
            var invalid = Specs();
            invalid[1].PredecessorId = 2;
            Assert(!BatchTaskCreation.Prepare(file, invalid).IsValid, "Цикл");
            invalid = Specs();
            invalid[1].Id = 2;
            Assert(!BatchTaskCreation.Prepare(file, invalid).IsValid, "Дубликат");
            invalid = Specs();
            invalid[0].Start = new DateTime(2026, 12, 7);
            Assert(!BatchTaskCreation.Prepare(file, invalid).IsValid, "Праздник и связь");
            invalid = Specs();
            invalid[0].PredecessorId = 444;
            Assert(!BatchTaskCreation.Prepare(file, invalid).IsValid, "Внешняя ссылка");
            invalid = Specs();
            invalid[0].WorkingDays = 2;
            Assert(!BatchTaskCreation.Prepare(file, invalid).IsValid, "Противоречие E");

            var result = BatchTaskCreation.Commit(plan);
            Assert(result.Status == BatchPublicationStatus.Published && result.Error == null, "Публикация: " + result.Error);
            Assert(result.NewPersons.Count == 1 && result.Tasks.Count == 2, "Один исполнитель и две задачи");
            ListPersons people;
            ListTasks saved = TaskStore.ReadProject(file, out people);
            Assert(saved.Tasks.Count == 2 && people.Persons.Count == 1, "Перечитывание");
            Assert(saved.Tasks.Single(t => t.Name == "Вторая").TaskNumberAfter ==
                result.Numbers[1], "Внутренняя связь в переставленной цепочке");
            Assert(saved.Tasks.Single(t => t.Name == "Вторая").GetTreeProjects().ListTreeNode.Single().Checked,
                "Проектная принадлежность");
            var obsolete = BatchTaskCreation.Prepare(file, Specs());
            holidays.Holidays.Add(new DateTime(2026, 12, 9));
            using (var output = File.Create(Path.Combine(folder, Constants.HOLYDAYS_BIN)))
                new BinaryFormatter().Serialize(output, holidays);
            Assert(BatchTaskCreation.Commit(obsolete).Status == BatchPublicationStatus.NotPublished,
                "Изменившиеся настройки требуют нового предпросмотра");
            string revision = TaskStore.StrictRevision(Path.Combine(folder, Constants.PERSONS_BIN));
            var second = BatchTaskCreation.Commit(BatchTaskCreation.Prepare(file, Specs()));
            Assert(second.Error == null && second.NewPersons.Count == 0, "Повторное создание новых задач");
            Assert(revision == TaskStore.StrictRevision(Path.Combine(folder, Constants.PERSONS_BIN)),
                "Справочник не переписан");

            TestPublicationFaults(file);

            object[,] values = { { 1d, "Задача", 46360d, 46360d, 1d, "Новый", 0d },
                { null, "Неполная", "не дата", null, 1.5d, null, -1d },
                { null, null, null, null, null, null, null } };
            var rows = ExcelTaskImport.Parse(values, false, CancellationToken.None);
            Assert(rows.Count == 2 && rows[0].Errors.Count == 0 && rows[1].Errors.Count >= 4, "Разбор Excel");
            object[,] d1904 = { { 1d, "Задача", 0d, 1d, 2d, "Новый", 0d } };
            Assert(ExcelTaskImport.Parse(d1904, true, CancellationToken.None)[0].Spec.Start ==
                new DateTime(1904, 1, 1), "Date1904");
            TestTableBatch(file);
            TestDateCascade();
            TestExcelRoundTrip(file);
        }

        /// <summary>Проверяет рабочий календарь, оба режима и пересчёт цепочки независимо от порядка строк.</summary>
        private static void TestDateCascade()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime>() };
            var root = new TaskTableRow(new[] { "10", "Первая", "04.12.2026", "04.12.2026", "1", "Тест", "0", "", null, null, null }, source: 2);
            var child = new TaskTableRow(new[] { "20", "Следующая", "07.12.2026", "07.12.2026", "1", "Тест", "10", "", null, null, null }, source: 3);
            var last = new TaskTableRow(new[] { "30", "Третья", "08.12.2026", "08.12.2026", "1", "Тест", "20", "", null, null, null }, source: 4);
            var rows = new[] { last, child, root };
            TaskTableDates.Edit(rows, new[] { root }, (int)TaskField.Finish, "08.12.2026", TaskDateMode.KeepOtherDate, true, null, settings);
            Assert(root.Input[4] == "3" && child.Input[2] == "09.12.2026" && last.Input[2] == "10.12.2026", "Каскад после изменения окончания");
            TaskTableDates.Edit(rows, new[] { root }, (int)TaskField.Start, "07.12.2026", TaskDateMode.KeepDays, true, null, settings);
            Assert(root.Input[3] == "09.12.2026" && child.Input[2] == "10.12.2026" && last.Input[2] == "11.12.2026", "Сохранение длительности");
            child.Checked = false;
            TaskTableDates.Edit(rows, new[] { root }, (int)TaskField.Finish, "11.12.2026", TaskDateMode.KeepDays, true, null, settings);
            Assert(root.Input[2] == "09.12.2026" && child.Input[2] == "10.12.2026" && last.Input[2] == "11.12.2026", "Исключённая связь не пересчитывается");
        }

        /// <summary>Проверяет чтение сохранённого XLSM и отсутствие изменений исходного шаблона.</summary>
        /// <param name="file">Изолированное хранилище тестового запуска.</param>
        private static void TestExcelRoundTrip(string file)
        {
            var tasks = TaskStore.ReadProject(file, out ListPersons people);
            string folder = Path.GetDirectoryName(file);
            string template = Path.Combine(folder, "OpenXml-template.xlsm");
            string output = Path.Combine(folder, "OpenXml-export.xlsm");
            ExcelTaskExport.Write(template, Path.Combine(folder, "not-existing.xlsm"), tasks, false);
            string before = TaskStore.StrictRevision(template);
            ExcelTaskExport.Write(output, template, tasks, false);
            var rows = ExcelTaskImport.Read(output, 0, CancellationToken.None).Rows;
            Assert(before == TaskStore.StrictRevision(template) && rows.Count == tasks.Tasks.Count, "Open XML: шаблон и количество строк");
            for (int i = 0; i < rows.Count; i++)
            {
                var task = tasks.Tasks[i];
                var row = TaskTableRow.FromExcel(rows[i]);
                Assert(rows[i].Errors.Count == 0 && row.Input.Take(8).SequenceEqual(TaskTableRow.Values(task).Take(8)), "Open XML: обратимость A–H");
            }
        }

        /// <summary>Проверяет общий редактор: сопоставление, точные номера, исключение, проект и конкурентный конфликт.</summary>
        /// <param name="file">То же изолированное хранилище существующей диагностики.</param>
        private static void TestTableBatch(string file)
        {
            ListPersons people;
            var saved = TaskStore.ReadProject(file, out people);
            var settings = BatchSettings.Read(file);
            var first = saved.Tasks.First(t => t.Name == "Первая");
            var occupied = saved.Tasks.First(t => t.Name == "Вторая");
            var matched = new TaskTableRow(TaskTableRow.Values(first), source: 2);
            matched.Input[10] = "7";
            var collision = new TaskTableRow(new[] { occupied.Number.ToString(), "Новая задача", "08.12.2026",
                "08.12.2026", "1", "Тест нового редактора", "0", "Проект A", "#112233", null, null }, source: 3);
            long max = saved.Tasks.Max(t => t.Number);
            long free = max + 10, newChild = max + 2;
            var child = new TaskTableRow(new[] { free.ToString(), "Потомок", "10.12.2026", "10.12.2026",
                "1", "Тест нового редактора", occupied.Number.ToString(), "", null, null, null }, source: 4);
            var input = new[] { matched, collision, child };
            string before = CompactTaskStore.PublicationRevision(file);
            var plan = TaskTableBatch.Prepare(file, input, true, saved, people, settings, Program.TaskColor);
            Assert(plan.Valid && plan.Changes[0].Existing.Number == first.Number &&
                plan.Changes[0].Changed && plan.Changes[1].Number == max + 1 &&
                plan.Changes[2].Number == newChild && plan.Changes[2].Desired.TaskNumberAfter == max + 1 &&
                child.Before[0] == free.ToString() && child.Display[0] == newChild.ToString() &&
                child.Before[6] == occupied.Number.ToString() && child.Display[6] == (max + 1).ToString(),
                "Таблица: совпадение, конфликт номера и восстановленная связь");
            Assert(before == CompactTaskStore.PublicationRevision(file), "Таблица: предпросмотр без записи");
            collision.Checked = false;
            var excluded = TaskTableBatch.Prepare(file, input, true, saved, people, settings, Program.TaskColor);
            Assert(excluded.Valid && excluded.Changes.Single(c => c.Row == child).Desired.TaskNumberAfter == 0 &&
                excluded.Changes.Single(c => c.Row == child).Number == max + 1,
                "Таблица: исключение и отвязка");
            collision.Checked = true;
            plan = TaskTableBatch.Prepare(file, input, true, saved, people, settings, Program.TaskColor);
            var capture = TaskStore.Capture(saved, new[] { first.Number });
            TaskStore.Update(file, current => current.Tasks.Single(t => t.Number == first.Number).SetPriority(6), capture);
            Assert(TaskTableBatch.Commit(plan).Status == BatchPublicationStatus.NotPublished,
                "Таблица: чужое изменение не перезаписывается");
            saved = TaskStore.ReadProject(file, out people);
            plan = TaskTableBatch.Prepare(file, input, true, saved, people, settings, Program.TaskColor);
            var result = TaskTableBatch.Commit(plan);
            Assert(result.Error == null && result.Status == BatchPublicationStatus.Published && result.NewPersons.Count == 1,
                "Таблица: пакетная публикация " + result.Error);
            saved = TaskStore.ReadProject(file, out people);
            Assert(saved.Tasks.Single(t => t.Number == first.Number).Priority == 7 &&
                saved.Tasks.Single(t => t.Number == occupied.Number).Name == "Вторая" &&
                saved.Tasks.Single(t => t.Number == newChild).TaskNumberAfter ==
                    saved.Tasks.Single(t => t.Name == "Новая задача").Number &&
                saved.Tasks.Single(t => t.Name == "Новая задача").Color.ToArgb() == System.Drawing.Color.FromArgb(17, 34, 51).ToArgb(),
                "Таблица: перечитывание номера, связи, обновления и цвета");
            var row = TaskTableRow.FromTask(saved.Tasks.Single(t => t.Number == newChild));
            row.Input[1] = "Потомок изменён";
            var editor = TaskTableBatch.Prepare(file, new[] { row }, false, saved, people, settings, Program.TaskColor);
            Assert(editor.Valid && TaskTableBatch.Commit(editor).Error == null, "Таблица: редактирование списка");
            var tree = new TreeProjects();
            var root = new System.Windows.Forms.TreeNode("A/Б");
            root.Nodes.Add(new System.Windows.Forms.TreeNode("В;Г\\Д") { Checked = true });
            root.Nodes.Add(new System.Windows.Forms.TreeNode("Другая") { Checked = true });
            tree.ListTreeNode.Add(root);
            string paths = TaskProjectPaths.Format(tree);
            Assert(TaskProjectPaths.Format(TaskProjectPaths.Build(tree, paths)) == paths,
                "Таблица: обратимые пути нескольких проектов");
            TestProjectFilter();
        }

        /// <summary>Проверяет иерархический отбор, отсутствующие ветви, восстановление выбора и неизменность общего дерева.</summary>
        private static void TestProjectFilter()
        {
            var source = new TreeProjects();
            var root = new System.Windows.Forms.TreeNode("Все");
            root.Nodes.Add(new System.Windows.Forms.TreeNode("Отдел") { Checked = true });
            source.ListTreeNode.Add(root);
            var selected = new TaskProjectPaths.FilterCriterion("Все/Отдел/Старый", true, false);
            var values = new[] { "Все/Отдел/Старый", "Все/Отдел/Старый/Архив", "Все/Отдел/Старый2", "Чужой/Отдел", "", "Все/" };
            var filterTree = TaskProjectPaths.BuildFilterTree(source, values, selected, out bool invalid);
            var department = filterTree.ListTreeNode[0].Nodes[0];
            Assert(invalid && department.Nodes[0].Text == "Старый" && department.Nodes[0].Checked &&
                department.Nodes[0].Nodes[0].Checked && !department.Nodes[1].Checked &&
                !string.IsNullOrEmpty(department.Nodes[0].ToolTipText) &&
                filterTree.ListTreeNode.Count == 2 && source.ListTreeNode.Count == 1 &&
                root.Nodes[0].Nodes.Count == 0 && root.Nodes[0].Checked,
                "Фильтр проекта: временные ветви и независимость исходного дерева");
            Assert(TaskProjectPaths.Format(filterTree) == selected.SelectedPaths &&
                selected.Matches(values[0]) && selected.Matches(values[1]) && selected.Matches("Все/Отдел") &&
                !selected.Matches(values[2]) && !selected.Matches(values[3]) &&
                selected.Matches(values[4]) && !selected.Matches(values[5]),
                "Фильтр проекта: пересечение путей по полным компонентам");
            var escaped = new TaskProjectPaths.FilterCriterion(@"Все/А\/Б/Г\;Д", false, true);
            Assert(escaped.Matches(@"Все/А\/Б/Г\;Д;Чужой") &&
                !escaped.Matches("Все/А/Б/Г") && !escaped.Matches("") && escaped.Matches("Все/"),
                "Фильтр проекта: экранирование, несколько ветвей и ошибки формата");
            var reopened = TaskProjectPaths.BuildFilterTree(source, new string[0], selected, out invalid);
            Assert(!invalid && TaskProjectPaths.Format(reopened) == selected.SelectedPaths,
                "Фильтр проекта: восстановление временной выбранной ветви без строк");
        }

        /// <summary>Проверяет компенсацию до HEAD и сохранение справочника после уже опубликованного HEAD.</summary>
        private static void TestPublicationFaults(string file)
        {
            string personFile = Path.Combine(Path.GetDirectoryName(file), Constants.PERSONS_BIN);
            string beforePeople = TaskStore.StrictRevision(personFile);
            string beforeHead = CompactTaskStore.PublicationRevision(file);
            var specs = Specs();
            foreach (var spec in specs) spec.Person = "Исполнитель для отказа";
            var plan = BatchTaskCreation.Prepare(file, specs);
            CompactTaskStore.BatchCommitFaultProbe = after =>
            {
                if (!after) throw new IOException("Smoke: ошибка перед HEAD");
            };
            try
            {
                var failed = BatchTaskCreation.Commit(plan);
                Assert(failed.Status == BatchPublicationStatus.NotPublished, "Отказ перед HEAD");
                Assert(beforePeople == TaskStore.StrictRevision(personFile) &&
                    beforeHead == CompactTaskStore.PublicationRevision(file), "Компенсация и прежний HEAD");
            }
            finally { CompactTaskStore.BatchCommitFaultProbe = null; }
            CompactTaskStore.BatchCommitFaultProbe = after =>
            {
                if (after) throw new IOException("Smoke: ошибка после HEAD");
            };
            try
            {
                var published = BatchTaskCreation.Commit(BatchTaskCreation.Prepare(file, specs));
                Assert(published.Status == BatchPublicationStatus.Published && published.Error != null, "Отказ после HEAD");
                ListPersons people;
                ListTasks tasks = TaskStore.ReadProject(file, out people);
                Assert(people.Persons.Any(p => p.PersonFamaly == specs[0].Person) &&
                    tasks.Tasks.Count(t => t.PersonFamaly == specs[0].Person) == 2, "Опубликованные задачи и лицо не откатываются");
            }
            finally { CompactTaskStore.BatchCommitFaultProbe = null; }
        }

        /// <summary>Одна независимая операция чистого добавления в общий тестовый каталог.</summary>
        private static void Worker(string file)
        {
            // Пятница → вторник также допустима без дополнительного праздника.
            var result = BatchTaskCreation.Commit(BatchTaskCreation.Prepare(file, Specs()));
            Assert(result.Error == null && result.Status == BatchPublicationStatus.Published, "Worker: " + result.Error);
        }

        /// <summary>Проверяет итог двух независимых процессов без потери чужих данных и связей.</summary>
        private static void VerifyConcurrent(string file)
        {
            ListPersons people;
            ListTasks saved = TaskStore.ReadProject(file, out people);
            Assert(people.Persons.Count == 1 && saved.Tasks.Count == 4, "Конкурентные количества");
            Assert(saved.Tasks.Select(t => t.Number).Distinct().Count() == 4, "Новые уникальные номера");
            foreach (Task second in saved.Tasks.Where(t => t.Name == "Вторая"))
                Assert(saved.Tasks.Any(t => t.Name == "Первая" && t.Number == second.TaskNumberAfter),
                    "Внутрипакетная связь");
            Assert(saved.Tasks.Where(t => t.Name == "Вторая").Select(t => t.TaskNumberAfter).Distinct().Count() == 2,
                "Независимые цепочки");
        }

        /// <summary>Останавливает только синтетический Debug-процесс в заданной точке для испытания аварии.</summary>
        /// <param name="file">Только новый тестовый Tasks.bin.</param>
        /// <param name="after">Остановиться после HEAD вместо точки до HEAD.</param>
        private static void PauseAtPublication(string file, bool after)
        {
            Assert(!TaskStore.HasTaskData(file), "Аварийная проверка требует пустого тестового каталога");
            CompactTaskStore.BatchCommitFaultProbe = published =>
            {
                if (published != after) return;
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(file), "paused.flag"), after ? "after" : "before");
                Thread.Sleep(Timeout.Infinite);
            };
            try { Worker(file); }
            finally { CompactTaskStore.BatchCommitFaultProbe = null; }
            throw new InvalidOperationException("Не достигнута точка аварийного испытания");
        }

        /// <summary>Перечитывает только тестовое хранилище после внешней остановки Debug-испытания.</summary>
        /// <param name="file">Путь тестового хранилища остановленного процесса.</param>
        /// <param name="after">Ожидается опубликованный HEAD.</param>
        private static void VerifyCrash(string file, bool after)
        {
            ListPersons people;
            ListTasks tasks = TaskStore.ReadProject(file, out people);
            Assert(people.Persons.Count == 1, "При аварии между файлами возможна публикация только Persons.bin");
            Assert(tasks.Tasks.Count == (after ? 2 : 0), "HEAD соответствует точке аварии");
            if (after)
                Assert(tasks.Tasks.Single(t => t.Name == "Вторая").TaskNumberAfter ==
                    tasks.Tasks.Single(t => t.Name == "Первая").Number, "Связь сохранена после HEAD");
        }

        /// <summary>Останавливает проверку с конкретной диагностикой при нарушении инварианта.</summary>
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
#endif
