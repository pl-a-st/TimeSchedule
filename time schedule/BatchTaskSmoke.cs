#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.Serialization.Formatters.Binary;
using DocumentFormat.OpenXml.Packaging;
using XL = DocumentFormat.OpenXml.Spreadsheet;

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
            Assert(rows.Count == 2 && rows[0].Errors.Count == 0 && rows[1].Errors.Count == 3, "Разбор Excel");
            object[,] d1904 = { { 1d, "Задача", 0d, 1d, 2d, "Новый", 0d } };
            Assert(ExcelTaskImport.Parse(d1904, true, CancellationToken.None)[0].Spec.Start ==
                new DateTime(1904, 1, 1), "Date1904");
            TestTableBatch(file);
            TestDateCascade();
            TestPartialDrafts(file);
            TestExcelRoundTrip(file);
            TestExcelMappings(file);
            TestExcelProfiles(folder);
            TestScopedOperations(file);
            TestRemovedPreview(file);
            TestMetadataExcel(Path.Combine(folder, "metadata-roundtrip"));
        }

        /// <summary>Проверяет перенос двух связей, режима и метаданных по явно назначенным колонкам Excel.</summary>
        /// <param name="folder">Отдельный тестовый каталог, не изменяющий исходный сценарий.</param>
        private static void TestMetadataExcel(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Constants.TASKS_BIN);
            var specs = Specs().ToList();
            specs.Add(new BatchTaskSpec { Id = 3, Name = "Вторая ветвь", Person = "Новый",
                Start = new DateTime(2026, 12, 4), Finish = new DateTime(2026, 12, 4), WorkingDays = 1 });
            specs[0].PredecessorIds = new long[] { 1, 3 };
            specs[0].Mode = TaskDependencyMode.Soft;
            specs[0].Tags = new[] { "А; Б", "Основной" };
            specs[0].Comment = "Запись 1\nЗапись 2";
            Assert(TaskMetadata.ExcelTagText(new[] { "Первый", "Второй" }) == "Первый; Второй",
                "Excel: разделитель тегов");
            var quotedTags = new[] { "А; Б", "Тег \"в кавычках\"", "Основной" };
            Assert(TaskMetadata.TagsFromExcel(TaskMetadata.ExcelTagText(quotedTags)).SequenceEqual(quotedTags),
                "Excel: обратимость составных тегов и кавычек");
            Assert(TaskMetadata.TagsFromExcel("А; Б\nОсновной").SequenceEqual(specs[0].Tags) &&
                TaskMetadata.TagsFromExcel("А; Б", true).SequenceEqual(new[] { "А; Б" }), "Excel: прежний построчный формат");
            var batch = BatchTaskCreation.Prepare(file, specs);
            Assert(batch.IsValid, "Метаданные: корректный пакет с двумя предшественниками");
            var result = BatchTaskCreation.Commit(batch);
            Assert(result.Status == BatchPublicationStatus.Published, "Метаданные: публикация пакета");
            var tasks = TaskStore.Read(file);
            var child = tasks.Tasks.Single(t => t.Name == "Вторая");
            Assert(child.Predecessors.SequenceEqual(new[] { result.Numbers[1], result.Numbers[3] }) &&
                child.Tags.SequenceEqual(specs[0].Tags) && child.Comment == specs[0].Comment, "Метаданные: перечитанный граф");
            string missing = Path.Combine(folder, "missing.xlsm"), output = Path.Combine(folder, "metadata.xlsm");
            var mapping = ExcelMapping.Standard(true);
            mapping.Id = "metadata"; mapping.Sheet = "Задачи"; mapping.CreateWithoutTemplate = true;
            Assert(mapping.Columns.Count == 12 && mapping.Columns.Single(c => c.Column == 6).Field == TaskField.PreviousList,
                "Excel: единый столбец всех предшественников в стандарте");
            var plan = ExcelTaskExport.Preview(missing, output, mapping, tasks.Tasks.Count, 0);
            ExcelTaskExport.Write(output, missing, tasks, false, plan);
            mapping.Export = false;
            mapping.Columns.RemoveAll(c => c.Field == TaskField.RecentDateChanges);
            var importedRows = ExcelTaskImport.Read(output, 0, CancellationToken.None, mapping).Rows;
            var raw = importedRows.Single(r => r.Values[1] == child.Name);
            Assert(raw.Values[(int)TaskField.Tags] == "\"А; Б\"; Основной", "Excel: физический разделитель в пользовательском экспорте");
            var rows = importedRows.Select(TaskTableRow.FromExcel).ToList();
            var row = rows.Single(r => r.Input[1] == child.Name);
            Assert(row.ImportAllPredecessors && TaskMetadata.ParsePredecessors(row.Input[6]).SequenceEqual(child.Predecessors) &&
                TaskMetadata.TagsFromText(row.Input[11]).SequenceEqual(child.Tags) && row.Input[12] == child.Comment &&
                TaskMetadata.ParseDependency(row.Input[13]) == child.DependencyMode, "Метаданные: Excel без потерь");
            string standardOutput = Path.Combine(folder, "metadata-standard.xlsm");
            ExcelTaskExport.Write(standardOutput, missing, tasks, false);
            var standardRaw = ExcelTaskImport.Read(standardOutput, 0, CancellationToken.None).Rows.Single(r => r.Values[1] == child.Name);
            Assert(standardRaw.Values[(int)TaskField.Tags] == raw.Values[(int)TaskField.Tags],
                "Excel: физический разделитель в стандартном экспорте");
            var standardRow = TaskTableRow.FromExcel(standardRaw);
            Assert(standardRow.ImportAllPredecessors && standardRow.Input[6] == row.Input[6] &&
                standardRow.Input[11] == row.Input[11] && standardRow.Input[12] == row.Input[12] && standardRow.Input[13] == row.Input[13],
                "Excel: стандартный экспорт и чтение всех метаданных");
            TestLegacyTagWorkbook(standardOutput, folder, standardRaw, child);
            // Имитация старой книги, где I–K заняты служебными данными.
            using (var book = SpreadsheetDocument.Open(standardOutput, true))
            {
                var sheet = book.WorkbookPart.WorksheetParts.First();
                var headers = sheet.Worksheet.Descendants<XL.Cell>().Where(c => new[] { "I1", "J1", "K1" }.Contains(c.CellReference.Value));
                foreach (var header in headers) header.InlineString = new XL.InlineString(new XL.Text("Служебное поле " + header.CellReference.Value));
                sheet.Worksheet.Save();
            }
            string revision = TaskStore.StrictRevision(standardOutput), shiftedOutput = Path.Combine(folder, "metadata-shifted.xlsm");
            var standardPlan = ExcelTaskExport.Preview(standardOutput, shiftedOutput, ExcelMapping.Standard(true), tasks.Tasks.Count, 0);
            Assert(standardPlan.Mapping.Columns.Where(c => c.Field == TaskField.Tags || c.Field == TaskField.Comment || c.Field == TaskField.Dependency)
                .Select(c => c.Column).SequenceEqual(new[] { 12, 13, 14 }), "Excel: занятые служебные столбцы обходятся");
            ExcelTaskExport.Write(shiftedOutput, standardOutput, tasks, false, standardPlan);
            Assert(TaskStore.StrictRevision(standardOutput) == revision, "Excel: исходная книга со служебными полями не изменена");
            using (var book = SpreadsheetDocument.Open(shiftedOutput, false))
            {
                var cells = book.WorkbookPart.WorksheetParts.First().Worksheet.Descendants<XL.Cell>();
                Assert(cells.Single(c => c.CellReference.Value == "I1").InlineString.InnerText == "Служебное поле I1",
                    "Excel: служебные данные не затёрты");
            }
            var shiftedRow = ExcelTaskImport.Read(shiftedOutput, 0, CancellationToken.None).Rows.Select(TaskTableRow.FromExcel)
                .Single(r => r.Input[1] == child.Name);
            Assert(shiftedRow.Input[6] == row.Input[6] && shiftedRow.Input[11] == row.Input[11],
                "Excel: импорт находит смещённые метаданные по заголовку");

            var settings = BatchSettings.Read(file);
            var snapshot = TaskStore.ReadProject(file, out ListPersons people);
            var prepared = TaskTableBatch.Prepare(file, rows, true, snapshot, people, settings, System.Drawing.Color.Gray);
            Assert(prepared.Valid && prepared.Changes.Single(c => c.Number == child.Number).Desired.Predecessors.SequenceEqual(child.Predecessors),
                "Метаданные: обратный импорт сохраняет обе связи");

        }

        /// <summary>Проверяет чтение прежней стандартной книги, в которой одиночный составной тег не имел кавычек.</summary>
        /// <param name="source">Стандартная книга, подготовленная текущим экспортом.</param>
        /// <param name="folder">Изолированный каталог уже существующего испытания.</param>
        /// <param name="row">Физический адрес ячейки тегов.</param>
        /// <param name="child">Задача, по которой проверяется чтение.</param>
        private static void TestLegacyTagWorkbook(string source, string folder, ExcelImportRow row, Task child)
        {
            string legacy = Path.Combine(folder, "metadata-legacy-tags.xlsm");
            File.Copy(source, legacy, true);
            using (var book = SpreadsheetDocument.Open(legacy, true))
            {
                var sheet = book.WorkbookPart.WorksheetParts.First();
                string address = row.Addresses[(int)TaskField.Tags];
                string headerAddress = address.TrimEnd("0123456789".ToCharArray()) + "1";
                var header = sheet.Worksheet.Descendants<XL.Cell>().Single(c => c.CellReference.Value == headerAddress);
                header.InlineString = new XL.InlineString(new XL.Text(ExcelMapping.LegacyTagHeader));
                var cell = sheet.Worksheet.Descendants<XL.Cell>().Single(c => c.CellReference.Value == address);
                cell.InlineString = new XL.InlineString(new XL.Text("А; Б"));
                sheet.Worksheet.Save();
            }
            var restored = ExcelTaskImport.Read(legacy, 0, CancellationToken.None).Rows.Select(TaskTableRow.FromExcel)
                .Single(r => r.Input[1] == child.Name);
            Assert(TaskMetadata.TagsFromText(restored.Input[(int)TaskField.Tags]).SequenceEqual(new[] { "А; Б" }),
                "Excel: прежний заголовок и одиночный составной тег");
        }

        /// <summary>Проверяет диагностику исключённых строк, точный пакет видимых задач и защиту скрытых зависимостей.</summary>
        /// <param name="file">Изолированное хранилище дымового теста.</param>
        private static void TestScopedOperations(string file)
        {
            var tasks = TaskStore.ReadProject(file, out ListPersons people);
            var settings = BatchSettings.Read(file);
            string person = people.Persons.First().PersonFamaly;
            var parent = new TaskTableRow(new[] { "90", "TS09 R5 скрытая", "04.12.2026", "04.12.2026",
                "1", person, "0", "", null, null, null }, source: 2);
            var child = new TaskTableRow(new[] { "91", "TS09 R5 видимая", "08.12.2026", "08.12.2026",
                "1", person, "90", "", null, null, null }, source: 3);
            var invalid = new TaskTableRow(new[] { "92", "TS09 R5 ошибка", "08.12.2026", "08.12.2026",
                "5", person, "0", "", null, null, null }, source: 4) { Checked = false };
            var rows = new[] { parent, child, invalid };
            var plan = TaskTableBatch.PrepareImportPreview(file, rows, tasks, people, settings, Program.TaskColor);
            Assert(plan.Valid && invalid.ErrorFields.Contains(TaskField.Days) && invalid.Action == "Исключена",
                "R5: выключенная строка проверяется и не блокирует пакет");
            parent.Checked = child.Checked = false;
            plan = TaskTableBatch.PrepareImportPreview(file, rows, tasks, people, settings, Program.TaskColor);
            Assert(!plan.Valid && plan.Changes.Count == 0 && invalid.ErrorFields.Contains(TaskField.Days),
                "R5: проверяются строки даже при полном снятии выбора");
            parent.Checked = child.Checked = true;
            TaskTableBatch.PrepareImportPreview(file, rows, tasks, people, settings, Program.TaskColor);
            var visible = new HashSet<TaskTableRow> { child };
            string before = child.Display[6];
            var scoped = TaskTableBatch.PrepareScoped(file, rows, visible, true, tasks, people, settings, Program.TaskColor);
            Assert(scoped.Valid && scoped.Changes.Count == 1 && scoped.Changes[0].Row.SourceRow == child.SourceRow &&
                scoped.Changes[0].Desired.TaskNumberAfter == 0 && child.Display[6] == before && parent.Checked,
                "R5: скрытый родитель исключён из записи без изменения флажка или предпросмотра");
            try
            {
                TaskTableDates.Edit(rows, new[] { parent }, (int)TaskField.Finish, "08.12.2026",
                    TaskDateMode.KeepOtherDate, true, tasks, settings, new HashSet<TaskTableRow> { parent });
                Assert(false, "R5: пересчёт скрытой зависимости должен быть запрещён");
            }
            catch (InvalidDataException)
            {
                Assert(parent.Input[3] == "04.12.2026" && child.Input[2] == "08.12.2026",
                    "R5: отказ без изменения обоих черновиков");
            }
            invalid.Checked = true;
            scoped = TaskTableBatch.PrepareScoped(file, rows, visible, true, tasks, people, settings, Program.TaskColor);
            Assert(scoped.Valid && scoped.Changes.Count == 1, "R5: скрытая ошибочная отмеченная строка не блокирует запись");
            var result = TaskTableBatch.Commit(scoped);
            tasks = TaskStore.ReadProject(file, out people);
            Assert(result.Error == null && result.Status == BatchPublicationStatus.Published &&
                tasks.Tasks.Any(t => t.Name == "TS09 R5 видимая" && t.TaskNumberAfter == 0) &&
                !tasks.Tasks.Any(t => t.Name == "TS09 R5 скрытая" || t.Name == "TS09 R5 ошибка"),
                "R5: фактически записана только видимая отмеченная задача");
            var first = TaskTableRow.FromTask(tasks.Tasks.First(t => t.Name == "Первая"));
            var second = TaskTableRow.FromTask(tasks.Tasks.First(t => t.Name == "Вторая"));
            first.Input[10] = "13"; second.Input[10] = "14";
            long prior = second.Original.Priority;
            var listPlan = TaskTableBatch.PrepareScoped(file, new[] { first, second },
                new HashSet<TaskTableRow> { first }, false, tasks, people, settings, Program.TaskColor);
            Assert(listPlan.Valid && listPlan.Changes.Count == 1 && TaskTableBatch.Commit(listPlan).Error == null,
                "R5: сохранение только видимых изменений списка");
            tasks = TaskStore.ReadProject(file, out people);
            Assert(tasks.Tasks.Single(t => t.Number == first.Original.Number).Priority == 13 &&
                tasks.Tasks.Single(t => t.Number == second.Original.Number).Priority == prior && second.Dirty,
                "R5: скрытый черновик не записан и не изменён");
        }

        /// <summary>Проверяет удаление черновика совпавшей задачи, отвязку временной ссылки и отсутствие удаления из базы.</summary>
        /// <param name="file">Изолированное хранилище дымового теста.</param>
        private static void TestRemovedPreview(string file)
        {
            var tasks = TaskStore.ReadProject(file, out ListPersons people);
            var settings = BatchSettings.Read(file);
            var original = tasks.Tasks.First(t => t.Name == "Первая");
            var removed = new TaskTableRow(TaskTableRow.Values(original), source: 2);
            var child = new TaskTableRow(new[] { "", "TS09 R6 оставшаяся", "10.12.2026", "10.12.2026",
                "1", original.PersonFamaly, original.Number.ToString(), "", null, null, null }, source: 3);
            var hidden = new TaskTableRow(new[] { "", "TS09 R6 скрытая", "10.12.2026", "10.12.2026",
                "3", original.PersonFamaly, "0", "", null, null, null }, source: 4);
            var rows = new[] { child, hidden };
            string before = CompactTaskStore.PublicationRevision(file);
            var full = TaskTableBatch.PrepareImportPreview(file, rows, tasks, people, settings, Program.TaskColor, new[] { removed });
            Assert(!full.Valid && child.Display[6] == "0" && child.Error.Length == 0 &&
                hidden.ErrorFields.Contains(TaskField.Days) && full.Changes.All(c => c.Row != removed) &&
                CompactTaskStore.PublicationRevision(file) == before,
                "R6: удалённая строка не проверяется и не записывается, оставшаяся отвязана");
            var visible = new HashSet<TaskTableRow> { child };
            var scoped = TaskTableBatch.PrepareScoped(file, rows, visible, true, tasks, people, settings,
                Program.TaskColor, new[] { removed });
            Assert(scoped.Valid && scoped.Changes.Count == 1 && scoped.Changes[0].Desired.TaskNumberAfter == 0,
                "R6: исключение ссылки сохранено при фильтрации");
            child.Checked = false;
            TaskTableBatch.PrepareImportPreview(file, rows, tasks, people, settings, Program.TaskColor, new[] { removed });
            Assert(child.Error.Length == 0, "R6: исключённая видимая строка проверяется с учётом удалённой");
            child.Checked = true;
            var missing = TaskTableBatch.PrepareImportPreview(file, new[] { child }, tasks, people, settings, Program.TaskColor);
            Assert(!missing.Valid && child.ErrorFields.Contains(TaskField.Previous),
                "R6: неизвестная ссылка без явного исключения остаётся ошибкой");
            Assert(TaskTableBatch.Commit(scoped).Error == null, "R6: публикация только оставшейся выбранной задачи");
            tasks = TaskStore.ReadProject(file, out people);
            Assert(tasks.Tasks.Any(t => t.Number == original.Number && t.Name == original.Name) &&
                tasks.Tasks.Any(t => t.Name == "TS09 R6 оставшаяся" && t.TaskNumberAfter == 0) &&
                !tasks.Tasks.Any(t => t.Name == "TS09 R6 скрытая"),
                "R6: удаление предпросмотра не удаляет совпавшую задачу базы");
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

        /// <summary>Проверяет черновики без обязательных полей, все три варианта расчёта и адресную диагностику.</summary>
        /// <param name="file">Изолированное хранилище с дополнительными праздничными днями 7 и 9 декабря.</param>
        private static void TestPartialDrafts(string file)
        {
            var tasks = TaskStore.ReadProject(file, out ListPersons people);
            var settings = BatchSettings.Read(file);
            string person = people.Persons.First().PersonFamaly;
            object[,] values = {
                { null, "Расчёт окончания", "04.12.2026", null, 2d, null, null },
                { null, "Расчёт начала", null, "08.12.2026", 2d, person, null },
                { null, "Расчёт дней", "04.12.2026", "08.12.2026", null, person, null },
                { null, "Конфликт", "04.12.2026", "08.12.2026", 3d, person, null },
                { null, "Неполная", null, null, 2d, person, null },
                { null, "Неверная дата", "не дата", "08.12.2026", 2d, person, null }
            };
            var rows = ExcelTaskImport.Parse(values, false, CancellationToken.None).Select(TaskTableRow.FromExcel).ToArray();
            Assert(rows[0].Input[3] == "" && rows[0].Input[5] == "" &&
                !rows[0].HasSourceError(TaskField.Finish), "Excel: пустые ячейки остаются вводом, не ошибками формата");
            string revision = CompactTaskStore.PublicationRevision(file);
            var plan = TaskTableBatch.Prepare(file, rows, true, tasks, people, settings, Program.TaskColor);
            Assert(!plan.Valid && rows[0].CalculatedFields.Contains(TaskField.Finish) &&
                rows[0].Display[3] == "08.12.2026" && rows[0].ErrorFields.SetEquals(new[] { TaskField.Person }),
                "Excel: дата вычисляется даже без исполнителя");
            Assert(rows[1].CalculatedFields.Contains(TaskField.Start) && rows[1].Display[2] == "04.12.2026" &&
                rows[2].CalculatedFields.Contains(TaskField.Days) && rows[2].Display[4] == "2",
                "Excel: начало и длительность по рабочему календарю");
            Assert(rows[3].Error == "Раб. дни — Ожидается 2 — Яч: C5; D5; E5" &&
                rows[3].ErrorFields.SetEquals(new[] { TaskField.Start, TaskField.Finish, TaskField.Days }),
                "Excel: адресная и сгруппированная диагностика");
            Assert(rows[4].ErrorFields.SetEquals(new[] { TaskField.Start, TaskField.Finish }) &&
                rows[5].ErrorFields.SetEquals(new[] { TaskField.Start }) &&
                !rows[5].CalculatedFields.Contains(TaskField.Start),
                "Excel: недостаток данных и неверная дата не подменяются расчётом");
            Assert(TaskTableBatch.Commit(plan).Status == BatchPublicationStatus.NotPublished &&
                CompactTaskStore.PublicationRevision(file) == revision, "Excel: неполный пакет не записывается");
            TaskTableDates.Edit(rows, new[] { rows[0] }, (int)TaskField.Person, person, TaskDateMode.KeepDays, true, tasks, settings);
            TaskTableDates.Edit(rows, new[] { rows[3] }, (int)TaskField.Days, "", TaskDateMode.CalculateDays, true, tasks, settings);
            TaskTableDates.Edit(rows, new[] { rows[4] }, (int)TaskField.Start, "04.12.2026", TaskDateMode.KeepDays, true, tasks, settings);
            TaskTableDates.Edit(rows, new[] { rows[5] }, (int)TaskField.Start, "04.12.2026", TaskDateMode.KeepOtherDate, true, tasks, settings);
            plan = TaskTableBatch.Prepare(file, rows, true, tasks, people, settings, Program.TaskColor);
            Assert(plan.Valid && rows[3].CalculatedFields.Contains(TaskField.Days) && rows[3].Display[4] == "2" &&
                rows[4].CalculatedFields.Contains(TaskField.Finish) && rows[4].Display[3] == "08.12.2026" &&
                rows.All(r => r.ErrorFields.Count == 0) && CompactTaskStore.PublicationRevision(file) == revision,
                "Excel: ручное заполнение, пересчёт и повторная проверка без записи");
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

        /// <summary>Проверяет нестандартный лист, строку 5, AA/XFD, двойное назначение, сохранение чужих данных и конфликт формул.</summary>
        /// <param name="file">Изолированное хранилище штатного Debug-сценария.</param>
        private static void TestExcelMappings(string file)
        {
            var tasks = TaskStore.ReadProject(file, out ListPersons people);
            string folder = Path.GetDirectoryName(file), template = Path.Combine(folder, "OpenXml-template.xlsm");
            string output = Path.Combine(folder, "Mapped.xlsm"), revised = Path.Combine(folder, "Mapped-revised.xlsm");
            var export = MakeMapping(true);
            Assert(ExcelMapping.ParseColumn("AA") == 26 && ExcelMapping.ColumnName(16383) == "XFD", "Excel: адреса");
            byte[] macro = { 0x54, 0x53, 0x30, 0x39 };
            using (var book = SpreadsheetDocument.Open(template, true))
            using (var stream = new MemoryStream(macro))
                book.WorkbookPart.AddNewPart<VbaProjectPart>().FeedData(stream);
            string before = TaskStore.StrictRevision(template);
            var plan = ExcelTaskExport.Preview(template, output, export, tasks.Tasks.Count, 0);
            Assert(plan.CreateSheet && plan.SheetName == "План", "Excel: новый лист");
            ExcelTaskExport.Write(output, template, tasks, false, plan);
            Assert(before == TaskStore.StrictRevision(template), "Excel: исходная книга не изменена");
            Assert(ExcelTaskImport.SheetNames(output).SequenceEqual(new[] { "Задачи", "План" }), "Excel: лист не первый");
            var import = MakeMapping(false);
            var read = ExcelTaskImport.Read(output, 0, CancellationToken.None, import).Rows;
            Assert(read.Count == tasks.Tasks.Count && read[0].Row == 5 && read[0].Addresses[1] == "AA5", "Excel: нестандартная область");
            for (int i = 0; i < read.Count; i++)
            {
                var row = TaskTableRow.FromExcel(read[i]);
                Assert(row.Input.Take(8).SequenceEqual(TaskTableRow.Values(tasks.Tasks[i]).Take(8)), "Excel: нестандартный round trip");
            }
            using (var book = SpreadsheetDocument.Open(output, true))
            {
                var workbook = book.WorkbookPart;
                using (var stream = workbook.VbaProjectPart.GetStream())
                using (var bytes = new MemoryStream())
                { stream.CopyTo(bytes); Assert(bytes.ToArray().SequenceEqual(macro), "Excel: сохранение бинарной части XLSM"); }
                var sheet = (WorksheetPart)workbook.GetPartById(workbook.Workbook.Sheets.Elements<XL.Sheet>().Last().Id.Value);
                var data = sheet.Worksheet.GetFirstChild<XL.SheetData>();
                var first = data.Elements<XL.Row>().Single(r => r.RowIndex.Value == 5);
                Assert(first.Elements<XL.Cell>().Single(c => c.CellReference.Value == "XFD5").InlineString.InnerText ==
                    tasks.Tasks[0].Name, "Excel: повтор поля в XFD");
                var extra = new XL.Row { RowIndex = 1000 };
                extra.Append(new XL.Cell { CellReference = "AA1000", CellValue = new XL.CellValue("17") });
                extra.Append(new XL.Cell { CellReference = "AB1000", CellFormula = new XL.CellFormula("1+1"), CellValue = new XL.CellValue("2") });
                data.Append(extra); sheet.Worksheet.Save();
            }
            export.WriteHeaders = false;
            export.Columns.Single(c => c.Column == 26).Header = "Не записывать";
            plan = ExcelTaskExport.Preview(output, revised, export, tasks.Tasks.Count, 0);
            Assert(!plan.CreateSheet && plan.Occupied > 0 && plan.Tail > 0, "Excel: предупреждение о данных");
            ExcelTaskExport.Write(revised, output, tasks, false, plan);
            using (var book = SpreadsheetDocument.Open(revised, false))
            {
                var workbook = book.WorkbookPart;
                var sheet = (WorksheetPart)workbook.GetPartById(workbook.Workbook.Sheets.Elements<XL.Sheet>().Last().Id.Value);
                var cells = sheet.Worksheet.Descendants<XL.Cell>().ToDictionary(c => c.CellReference.Value);
                Assert(cells["AA3"].InlineString.InnerText == "Название" && cells["AA1000"].CellValue.Text == "17" &&
                    cells["AB1000"].CellFormula.Text == "1+1", "Excel: заголовок, хвост и формула не изменились");
            }
            var conflicting = export.Copy(); conflicting.Columns.Add(new ExcelColumnMapping { Field = TaskField.Name, Column = 27 });
            bool blocked = false;
            try { ExcelTaskExport.Preview(output, revised, conflicting, tasks.Tasks.Count, 1000); }
            catch (InvalidDataException) { blocked = true; }
            Assert(blocked, "Excel: конфликт формулы заблокирован");
            string cleared = Path.Combine(folder, "Mapped-cleared.xlsm");
            plan = ExcelTaskExport.Preview(output, cleared, export, tasks.Tasks.Count, 1000);
            ExcelTaskExport.Write(cleared, output, tasks, false, plan);
            using (var book = SpreadsheetDocument.Open(cleared, false))
            {
                var workbook = book.WorkbookPart;
                var sheet = (WorksheetPart)workbook.GetPartById(workbook.Workbook.Sheets.Elements<XL.Sheet>().Last().Id.Value);
                var cells = sheet.Worksheet.Descendants<XL.Cell>().ToDictionary(c => c.CellReference.Value);
                Assert(cells["AA1000"].CellValue == null && cells["AB1000"].CellFormula != null, "Excel: ограниченная очистка");
            }
            string unchanged = TaskStore.StrictRevision(revised);
            var stale = ExcelTaskExport.Preview(output, revised, export, tasks.Tasks.Count, 0);
            using (var stream = new FileStream(revised, FileMode.Append, FileAccess.Write)) stream.WriteByte(0);
            string external = TaskStore.StrictRevision(revised);
            blocked = false;
            try { ExcelTaskExport.Write(revised, output, tasks, true, stale); } catch (IOException) { blocked = true; }
            Assert(blocked && unchanged != external && TaskStore.StrictRevision(revised) == external,
                "Excel: изменившийся результат не заменён");
            TestSheetSelectionAndExportModes(output, import, export, tasks);
            TestUnmappedFields(file, output, import, tasks, people);
            TestMappingErrors(output, import);
        }

        /// <summary>Проверяет выбор листа по номеру, создание вкладок и независимость результата от исходника.</summary>
        /// <param name="source">Тестовая книга с двумя рабочими листами.</param>
        /// <param name="import">Раскладка чтения данных.</param>
        /// <param name="export">Раскладка записи данных.</param>
        /// <param name="tasks">Снимок тестовых задач.</param>
        private static void TestSheetSelectionAndExportModes(string source, ExcelMapping import, ExcelMapping export, ListTasks tasks)
        {
            var numbered = import.Copy(); numbered.Sheet = null; numbered.SheetNumber = 2;
            Assert(ExcelTaskImport.Read(source, 0, CancellationToken.None, numbered).Rows.Count == tasks.Tasks.Count,
                "Excel: импорт второго рабочего листа по номеру");
            string folder = Path.GetDirectoryName(source), copy = Path.Combine(folder, "Mapped-copy.xlsm");
            string revision = TaskStore.StrictRevision(source);
            var profile = export.Copy(); profile.Sheet = null; profile.SheetNumber = 4;
            var plan = ExcelTaskExport.Preview(source, copy, profile, tasks.Tasks.Count, 0);
            Assert(plan.CreateSheet && plan.NewSheetNames.SequenceEqual(new[] { "Лист 3", "Лист 4" }),
                "Excel: недостающие листы создаются по порядку");
            ExcelTaskExport.Write(copy, source, tasks, false, plan);
            Assert(ExcelTaskImport.SheetNames(copy).SequenceEqual(new[] { "Задачи", "План", "Лист 3", "Лист 4" }) &&
                TaskStore.StrictRevision(source) == revision, "Excel: копия сохраняет листы и не изменяет шаблон");
            numbered.SheetNumber = 4;
            Assert(ExcelTaskImport.Read(copy, 0, CancellationToken.None, numbered).Rows.Count == tasks.Tasks.Count,
                "Excel: запись на четвёртый лист");
            numbered.SheetNumber = 2;
            Assert(ExcelTaskImport.Read(copy, 0, CancellationToken.None, numbered).Rows.Count == tasks.Tasks.Count,
                "Excel: ранее существующий лист сохранён");
            TestBlankExport(source, profile, numbered, tasks);
            foreach (bool withoutTemplate in new[] { false, true })
            {
                profile.CreateWithoutTemplate = withoutTemplate;
                bool blocked = false;
                try { ExcelTaskExport.Preview(source, source, profile, tasks.Tasks.Count, 0); }
                catch (IOException) { blocked = true; }
                Assert(blocked && TaskStore.StrictRevision(source) == revision, "Excel: запись в шаблон запрещена");
                blocked = false;
                var protectedPlan = ExcelTaskExport.Preview(source, Path.Combine(folder, "Unused-result.xlsm"), profile, tasks.Tasks.Count, 0);
                try { ExcelTaskExport.Write(source, source, tasks, true, protectedPlan); }
                catch (IOException) { blocked = true; }
                Assert(blocked && TaskStore.StrictRevision(source) == revision, "Excel: исполнитель защищает шаблон");
            }
        }

        /// <summary>Проверяет пустую книгу даже при повреждённом или отсутствующем шаблоне.</summary>
        /// <param name="source">Существующий шаблон, который не должен измениться.</param>
        /// <param name="export">Исходная раскладка экспорта, копируется перед изменением.</param>
        /// <param name="import">Раскладка импорта для проверки значений.</param>
        /// <param name="tasks">Снимок задач.</param>
        private static void TestBlankExport(string source, ExcelMapping export, ExcelMapping import, ListTasks tasks)
        {
            string folder = Path.GetDirectoryName(source), output = Path.Combine(folder, "Mapped-blank.xlsm");
            var profile = export.Copy(); profile.CreateWithoutTemplate = true; profile.SheetNumber = 2;
            string revision = TaskStore.StrictRevision(source);
            var plan = ExcelTaskExport.Preview(source, output, profile, tasks.Tasks.Count, 0);
            Assert(plan.TemplateHash == null && plan.NewSheetNames.SequenceEqual(new[] { "Лист 1", "Лист 2" }),
                "Excel: пустая книга не использует листы шаблона");
            ExcelTaskExport.Write(output, source, tasks, false, plan);
            Assert(ExcelTaskImport.SheetNames(output).SequenceEqual(new[] { "Лист 1", "Лист 2" }) &&
                TaskStore.StrictRevision(source) == revision, "Excel: отдельная пустая книга");
            using (var book = SpreadsheetDocument.Open(output, false))
                Assert(book.WorkbookPart.VbaProjectPart == null, "Excel: пустая книга не наследует макросы");
            Assert(ExcelTaskImport.Read(output, 0, CancellationToken.None, import).Rows.Count == tasks.Tasks.Count,
                "Excel: данные пустой книги читаются");
            string bad = Path.Combine(folder, "Broken-template.xlsm"), missing = Path.Combine(folder, "Missing-template.xlsm");
            File.WriteAllText(bad, "не книга Excel", System.Text.Encoding.UTF8);
            output = Path.Combine(folder, "Mapped-no-template.xlsm");
            plan = ExcelTaskExport.Preview(bad, output, profile, tasks.Tasks.Count, 0);
            ExcelTaskExport.Write(output, bad, tasks, false, plan);
            Assert(File.Exists(output), "Excel: повреждённый шаблон не нужен для пустой книги");
            output = Path.Combine(folder, "Mapped-missing-template.xlsm");
            plan = ExcelTaskExport.Preview(missing, output, profile, tasks.Tasks.Count, 0);
            ExcelTaskExport.Write(output, missing, tasks, false, plan);
            Assert(File.Exists(output), "Excel: пустая книга без файла шаблона");
            profile.CreateWithoutTemplate = false;
            bool blocked = false;
            try { ExcelTaskExport.Preview(missing, output, profile, tasks.Tasks.Count, 0); }
            catch (FileNotFoundException) { blocked = true; }
            Assert(blocked, "Excel: режим по шаблону требует существующий файл");
        }

        /// <summary>Проверяет отсутствие листа, неверную дату с реальным адресом и повторное физическое назначение.</summary>
        private static void TestMappingErrors(string path, ExcelMapping import)
        {
            var profile = import.Copy(); profile.Sheet = "Отсутствует";
            bool blocked = false;
            try { ExcelTaskImport.Read(path, 0, CancellationToken.None, profile); } catch (InvalidDataException) { blocked = true; }
            Assert(blocked, "Excel: не выбран произвольный лист");
            profile = import.Copy(); profile.Columns[1].Column = profile.Columns[0].Column;
            blocked = false;
            try { profile.Validate(); } catch (InvalidDataException) { blocked = true; }
            Assert(blocked, "Excel: повтор физического столбца");
            using (var book = SpreadsheetDocument.Open(path, true))
            {
                var workbook = book.WorkbookPart;
                var sheet = (WorksheetPart)workbook.GetPartById(workbook.Workbook.Sheets.Elements<XL.Sheet>().Last().Id.Value);
                var cell = sheet.Worksheet.Descendants<XL.Cell>().Single(c => c.CellReference.Value == "D5");
                cell.CellValue = null; cell.DataType = XL.CellValues.InlineString;
                cell.InlineString = new XL.InlineString(new XL.Text("не дата"));
                sheet.Worksheet.Save();
            }
            var invalid = ExcelTaskImport.Read(path, 0, CancellationToken.None, import, 1).Rows.Single();
            Assert(invalid.Errors.Any(e => e.StartsWith("D5:")), "Excel: адрес неверной даты");
        }

        /// <summary>Готовит согласованные нестандартные назначения; экспорт дублирует наименование.</summary>
        private static ExcelMapping MakeMapping(bool export)
        {
            var profile = ExcelMapping.Standard(export);
            profile.Columns.RemoveAll(c => c.Column >= 8);
            profile.Columns.Single(c => c.Field == TaskField.PreviousList).Field = TaskField.Previous;
            profile.Id = Guid.NewGuid().ToString("N"); profile.Name = "Тестовая раскладка"; profile.Sheet = "План";
            profile.FirstRow = 5; profile.HeaderRow = 3;
            int[] columns = { 5, 26, 3, 10, 7, 0, 4, 8 };
            for (int i = 0; i < columns.Length; i++) profile.Columns[i].Column = columns[i];
            profile.Columns[1].Header = "Название";
            if (export) profile.Columns.Add(new ExcelColumnMapping { Field = TaskField.Name, Column = 16383, Header = "Повтор" });
            profile.Validate();
            return profile;
        }

        /// <summary>Проверяет несопоставленные проект и связь, а также расчёт длительности без столбца дней.</summary>
        /// <param name="file">Изолированное хранилище.</param>
        /// <param name="book">Экспортированная тестовая книга.</param>
        /// <param name="import">Сопоставление её полей.</param>
        /// <param name="tasks">Согласованный снимок задач.</param>
        /// <param name="people">Согласованный снимок исполнителей.</param>
        private static void TestUnmappedFields(string file, string book, ExcelMapping import, ListTasks tasks, ListPersons people)
        {
            var missing = import.Copy(); missing.Columns.RemoveAll(c => c.Field == TaskField.Previous ||
                c.Field == TaskField.Project || c.Field == TaskField.Days);
            var rows = ExcelTaskImport.Read(book, 0, CancellationToken.None, missing).Rows.Select(TaskTableRow.FromExcel).ToList();
            var existing = tasks.Tasks.First(t => t.TaskNumberAfter != 0);
            var row = rows.Single(r => r.Input[0] == existing.Number.ToString());
            var plan = TaskTableBatch.Prepare(file, new[] { row }, true, tasks, people, BatchSettings.Read(file), Program.TaskColor);
            Assert(row.Input[6] == null && row.Input[7] == null && row.Input[4] == null && plan.Valid, "Excel: отсутствие назначения");
            var desired = plan.Changes.Single().Desired;
            Assert(desired.TaskNumberAfter == existing.TaskNumberAfter &&
                TaskProjectPaths.Format(desired.GetTreeProjects()) == TaskProjectPaths.Format(existing.GetTreeProjects()) &&
                desired.CountWorkingDays == existing.CountWorkingDays, "Excel: существующие связь, проект и календарь");
            row.Input[6] = ""; row.Input[7] = "";
            plan = TaskTableBatch.Prepare(file, new[] { row }, true, tasks, people, BatchSettings.Read(file), Program.TaskColor);
            Assert(plan.Valid && plan.Changes.Single().Desired.TaskNumberAfter == 0 &&
                TaskProjectPaths.Format(plan.Changes.Single().Desired.GetTreeProjects()) == "", "Excel: явно пустые связь и проект");
            missing.Columns.RemoveAll(c => c.Field == TaskField.Number);
            var fresh = TaskTableRow.FromExcel(ExcelTaskImport.Read(book, 0, CancellationToken.None, missing, 1).Rows.Single());
            plan = TaskTableBatch.Prepare(file, new[] { fresh }, true, tasks, people, BatchSettings.Read(file), Program.TaskColor);
            Assert(plan.Valid && plan.Changes.Single().Existing == null &&
                plan.Changes.Single().Number == tasks.Tasks.Max(t => t.Number) + 1, "Excel: новый номер без столбца");
            missing.Columns.RemoveAll(c => c.Field == TaskField.Person || c.Field == TaskField.Start);
            missing.Validate();
            var incomplete = TaskTableRow.FromExcel(ExcelTaskImport.Read(book, 0, CancellationToken.None, missing, 1).Rows.Single());
            Assert(incomplete.Input[5] == null && incomplete.Input[2] == null && incomplete.ExcelAddresses[5] == null &&
                incomplete.ExcelAddresses[2] == null, "Excel: частичная раскладка читается без фиктивных адресов");
            var partial = MakeMapping(false);
            partial.Columns.RemoveAll(c => c.Field != TaskField.Name);
            partial.Validate();
            string partialPath = Path.Combine(Path.GetDirectoryName(file), "PartialMappings.test.json");
            ExcelMappingStore.Save(partial, null, partialPath);
            Assert(ExcelMappingStore.Load(partialPath).Choices(false).Single(p => p.Id == partial.Id).Columns.Count == 1,
                "Excel: профиль с одним полем сохраняется");
        }

        /// <summary>Проверяет версионируемые персональные настройки на выделенном файле, не затрагивая документы пользователя.</summary>
        private static void TestExcelProfiles(string folder)
        {
            string path = Path.Combine(folder, "ExcelMappings.test.json");
            var import = MakeMapping(false); var export = MakeMapping(true);
            export.Sheet = null; export.SheetNumber = 3; export.CreateWithoutTemplate = true;
            ExcelMappingStore.Save(import, null, path); ExcelMappingStore.Save(export, null, path);
            ExcelMappingStore.Remember(import, path); ExcelMappingStore.Remember(export, path);
            var store = ExcelMappingStore.Load(path);
            Assert(store.Last(false).Id == import.Id && store.Last(true).Id == export.Id &&
                store.Last(true).Columns.Count == 9 && store.Last(true).SheetNumber == 3 && store.Last(true).CreateWithoutTemplate, "Excel: независимые последние профили");
            string stored = File.ReadAllText(path);
            Assert(stored.Contains("\"CreateWithoutTemplate\":true"), "Excel: новый параметр записан");
            File.WriteAllText(path, stored.Replace("\"CreateWithoutTemplate\":true", "\"WriteIntoTemplate\":true"),
                new System.Text.UTF8Encoding(false));
            Assert(!ExcelMappingStore.Load(path).Last(true).CreateWithoutTemplate,
                "Excel: устаревший режим записи не переносится в новый контракт");
            var renamed = import.Copy(); renamed.Name = "Переименован";
            ExcelMappingStore.Save(renamed, import, path);
            bool blocked = false;
            try { ExcelMappingStore.Save(import, import, path); } catch (IOException) { blocked = true; }
            Assert(blocked && ExcelMappingStore.Load(path).Last(false).Name == renamed.Name, "Excel: конфликт ревизии и переименование");
            ExcelMappingStore.Delete(renamed, path);
            Assert(ExcelMappingStore.Load(path).Last(false).IsStandard &&
                ExcelMappingStore.Load(path).Last(true).Id == export.Id, "Excel: удаление не меняет другой режим");
            var standardExport = ExcelMapping.Standard(true);
            standardExport.Sheet = null; standardExport.SheetNumber = 4; standardExport.CreateWithoutTemplate = true;
            ExcelMappingStore.Remember(standardExport, path);
            store = ExcelMappingStore.Load(path);
            Assert(store.Last(true).IsStandard && store.Last(true).SheetNumber == 4 &&
                store.Last(true).CreateWithoutTemplate, "Excel: последний стандартный экспорт сохраняет настройки");
            ExcelMappingStore.Remember(export, path);
            Assert(ExcelMappingStore.Load(path).Last(true).Id == export.Id, "Excel: возвращается последний пользовательский профиль");
            File.WriteAllText(path, "повреждённый JSON", new System.Text.UTF8Encoding(false));
            store = ExcelMappingStore.Load(path);
            Assert(store.Last(false).IsStandard && store.Last(true).IsStandard && store.Warning != null,
                "Excel: контролируемый возврат после порчи настроек");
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
