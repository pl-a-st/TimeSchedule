#if DEBUG
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using XL = DocumentFormat.OpenXml.Spreadsheet;

namespace time_schedule
{
    /// <summary>Проверяет миграцию и метаданные на изолированных каталогах без доступа к рабочему проекту.</summary>
    internal static class TaskMetadataSmoke
    {
        /// <summary>Запускает сценарии и оставляет результат в отдельной диагностической папке TEMP.</summary>
        internal static int Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "TimeSchedule-ts11-smoke-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string log = Path.Combine(root, "smoke.log");
            try
            {
                VerifyLegacy(root, "text");
                VerifyLegacy(root, "binary");
                VerifyLegacy(root, "compact-v1");
                VerifyGraph();
                VerifyJournal(root);
                VerifyDuplicationJournal(root);
                VerifyPredecessorTable();
                VerifyFolderPreferences(root);
                VerifyTimestampFilters();
                File.WriteAllText(log, "TS11 storage and graph PASS", new UTF8Encoding(true));
                return 0;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException) &&
                !(ex is AccessViolationException) && !(ex is System.Threading.ThreadAbortException))
            {
                File.WriteAllText(log, "TS11 FAIL: " + ex, new UTF8Encoding(true));
                return 1;
            }
        }

        /// <summary>Создаёт набор старых задач: без связи, жёсткая, с резервом и отсутствующей ссылкой.</summary>
        private static ListTasks Fixture()
        {
            var result = new ListTasks();
            result.AddTask(NewTask(1, 0, 4));
            result.AddTask(NewTask(2, 1, 8));
            result.AddTask(NewTask(3, 1, 10));
            result.AddTask(NewTask(4, 99, 11));
            return result;
        }

        /// <summary>Формирует однодневную задачу в декабре 2026 года.</summary>
        private static Task NewTask(long number, long previous, int day)
        {
            DateTime date = new DateTime(2026, 12, day);
            return new Task(TaskStatus.New, "Задача " + number, "Исполнитель", number, previous,
                date, date, 1, 1, Color.FromArgb(132, 151, 176), 1);
        }

        /// <summary>Проверяет реальный путь TaskStore.Read и последующую публикацию расширенных свойств.</summary>
        private static void VerifyLegacy(string root, string format)
        {
            string folder = Path.Combine(root, format);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Constants.TASKS_BIN);
            var expected = Fixture();
            var holidays = new ListHolidays();
            holidays.Holidays.Add(new DateTime(2026, 12, 7));
            using (var stream = File.Create(Path.Combine(folder, Constants.HOLYDAYS_BIN)))
                new BinaryFormatter().Serialize(stream, holidays);
            string source;
            if (format == "text")
            {
                source = Path.Combine(folder, Constants.TASKS);
                File.WriteAllLines(source, expected.GetListForSave(), new UTF8Encoding(true));
            }
            else if (format == "binary")
            {
                source = file;
                var selector = new SurrogateSelector();
                selector.AddSurrogate(typeof(Task), new StreamingContext(StreamingContextStates.All), new LegacyTaskWriter());
                using (var stream = File.Create(source))
                    new BinaryFormatter { SurrogateSelector = selector }.Serialize(stream, expected);
            }
            else source = WriteCompactV1(file, expected);
            byte[] baseline = File.ReadAllBytes(source);
            ListTasks loaded = TaskStore.Read(file);
            Assert(loaded.Tasks.Count == expected.Tasks.Count, format + ": количество задач");
            for (int i = 0; i < expected.Tasks.Count; i++)
            {
                Task old = expected.Tasks[i], actual = loaded.Tasks[i];
                Assert(actual.Number == old.Number && actual.Name == old.Name && actual.DateStart == old.DateStart &&
                    actual.DateFinish == old.DateFinish && actual.CountWorkingDays == old.CountWorkingDays &&
                    actual.TaskNumberAfter == old.TaskNumberAfter, format + ": исходные поля");
                Assert(actual.Tags.Count == 0 && actual.Comment == "" && actual.PersistentId != Guid.Empty,
                    format + ": значения по умолчанию");
            }
            Assert(loaded.Tasks[0].Predecessors.Count == 0, format + ": независимая задача");
            Assert(loaded.Tasks[1].DependencyMode == TaskDependencyMode.Hard, format + ": праздник и жёсткая связь");
            Assert(loaded.Tasks[2].DependencyMode == TaskDependencyMode.Soft, format + ": резерв");
            Assert(loaded.Tasks[3].DependencyMode == TaskDependencyMode.Unspecified &&
                loaded.Tasks[3].Predecessors.SequenceEqual(new long[] { 99 }), format + ": некорректная связь сохранена");
            if (format != "compact-v1") Assert(File.ReadAllBytes(source).SequenceEqual(baseline), format + ": источник не изменён");
            else
            {
                string backup = CompactTaskStore.BackupDirectory(file);
                Assert(Directory.GetDirectories(backup, "*.snapshot").Any(d => File.ReadAllBytes(Path.Combine(d, "HEAD")).SequenceEqual(baseline)),
                    format + ": сохранён оригинальный манифест");
            }

            var identity = loaded.Tasks[2].PersistentId;
            var expectedVersions = TaskStore.Capture(loaded, new long[] { 3 });
            TaskStore.Update(file, current =>
            {
                Task task = current.Tasks.Single(t => t.Number == 3);
                task.SetTags(new[] { " СМ-42 ", "см-42", "  КД   изделия ", "" });
                task.SetComment("Строка 1\r\nСтрока 2");
                task.SetPredecessors(new long[] { 1, 2 }, TaskDependencyMode.Soft);
            }, expectedVersions);
            Task reread = TaskStore.Read(file).Tasks.Single(t => t.Number == 3);
            Assert(reread.PersistentId == identity && reread.Tags.SequenceEqual(new[] { "СМ-42", "КД изделия" }) &&
                reread.Comment == "Строка 1\r\nСтрока 2" && reread.Predecessors.SequenceEqual(new long[] { 1, 2 }) &&
                reread.DependencyMode == TaskDependencyMode.Soft, format + ": повторное чтение версии 2");
            Assert(TaskStore.ReadTagCatalog(file).SequenceEqual(new[] { "СМ-42", "КД изделия" }),
                format + ": каталог содержит назначения");
            if (format == "compact-v1") VerifyV2CatalogUpgrade(file, reread.PersistentId);
            TaskStore.Update(file, current => current.MergeTagCatalog(new[] { "Резерв", "резерв" }),
                new Dictionary<long, string>());
            Assert(TaskStore.ReadTagCatalog(file).SequenceEqual(new[] { "СМ-42", "КД изделия", "Резерв" }),
                format + ": независимый тег сохранён без назначения");
            ListTasks beforeRemove = TaskStore.Read(file);
            TaskStore.Update(file, current => current.Tasks.Single(t => t.Number == 3).SetTags(Array.Empty<string>()),
                TaskStore.Capture(beforeRemove, new long[] { 3 }));
            Assert(TaskStore.ReadTagCatalog(file).SequenceEqual(new[] { "СМ-42", "КД изделия", "Резерв" }),
                format + ": отвязка не удаляет значения из общего справочника");
            ListTasks catalogSnapshot = TaskStore.Read(file);
            TaskStore.Update(file, current => current.Tasks.Single(t => t.Number == 3).SetTags(new[] { "СМ-42", "КД изделия" }),
                TaskStore.Capture(catalogSnapshot, new long[] { 3 }));
            catalogSnapshot = TaskStore.Read(file);
            var renamed = TaskStore.ChangeTagCatalog(file, catalogSnapshot, "СМ-42", "Изделие 42");
            Assert(renamed.Tasks.Single(t => t.Number == 3).Tags.SequenceEqual(new[] { "Изделие 42", "КД изделия" }) &&
                TaskStore.ReadTagCatalog(file).Contains("Изделие 42") && !TaskStore.ReadTagCatalog(file).Contains("СМ-42"),
                format + ": глобальное переименование сохраняет порядок");
            bool collision = false;
            try { TaskStore.ChangeTagCatalog(file, renamed, "Изделие 42", "КД изделия"); }
            catch (InvalidOperationException) { collision = true; }
            Assert(collision, format + ": запрещено объединять разные теги неявно");
            bool staleCatalog = false;
            try { TaskStore.ChangeTagCatalog(file, catalogSnapshot, "СМ-42", null); }
            catch (TaskConflictException) { staleCatalog = true; }
            Assert(staleCatalog, format + ": устаревшее подтверждение не публикуется");
            TaskStore.ChangeTagCatalog(file, renamed, "Изделие 42", null);
            ListTasks deleted = TaskStore.Read(file);
            Assert(deleted.Tasks.Single(t => t.Number == 3).Tags.SequenceEqual(new[] { "КД изделия" }) &&
                !deleted.TagCatalog.Contains("Изделие 42"), format + ": удаление из HEAD и назначений, новый основной тег");
        }

        /// <summary>В изолированной копии воспроизводит HEAD V2 над актуальными сегментами и проверяет миграцию справочника.</summary>
        /// <param name="file">Файл задач отдельного тестового проекта.</param>
        /// <param name="identity">Идентификатор задачи с тегами, который не должен измениться.</param>
        private static void VerifyV2CatalogUpgrade(string file, Guid identity)
        {
            string root = CompactTaskStore.StoreDirectory(file), head = Path.Combine(root, "HEAD");
            var segments = Directory.GetFiles(Path.Combine(root, "segments")).ToDictionary(x => x, File.ReadAllBytes);
            byte[] data = File.ReadAllBytes(head), payload;
            using (var buffer = new MemoryStream(data, 0, data.Length - 32, false))
            using (var reader = new BinaryReader(buffer))
            {
                reader.ReadInt32(); Assert(reader.ReadInt32() == 4, "Новый манифест V4");
                reader.ReadInt64(); reader.ReadInt32(); reader.ReadString();
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++) { reader.ReadInt64(); reader.ReadString(); }
                payload = data.Take((int)buffer.Position).ToArray();
            }
            Buffer.BlockCopy(BitConverter.GetBytes(2), 0, payload, 4, 4);
            byte[] previous;
            using (var sha = SHA256.Create()) previous = payload.Concat(sha.ComputeHash(payload)).ToArray();
            File.WriteAllBytes(head, previous);
            ListTasks upgraded = TaskStore.Read(file);
            Assert(upgraded.Tasks.Single(t => t.Number == 3).PersistentId == identity &&
                upgraded.TagCatalog.SequenceEqual(new[] { "СМ-42", "КД изделия" }), "Миграция V2 без потери назначений");
            Assert(segments.All(p => File.ReadAllBytes(p.Key).SequenceEqual(p.Value)), "V2: сегменты не переписаны");
            Assert(Directory.GetDirectories(CompactTaskStore.BackupDirectory(file), "*.snapshot").Any(d =>
                File.ReadAllBytes(Path.Combine(d, "HEAD")).SequenceEqual(previous)), "V2: предыдущий манифест сохранён");
        }

        /// <summary>Проверяет единую публикацию дат, связей, причин, отмену и сохранение истории после восстановления.</summary>
        private static void VerifyJournal(string root)
        {
            string folder = Path.Combine(root, "journal");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Constants.TASKS_BIN);
            var baseline = TaskStore.Update(file, current =>
            {
                current.AddTask(NewTask(1, 0, 4));
                current.AddTask(NewTask(2, 0, 8));
            }, new Dictionary<long, string>());
            Guid id = baseline.Tasks[0].PersistentId;
            var expected = TaskStore.Capture(baseline, new long[] { 1, 2 });
            string backup = TaskStore.CreateBackup(file);
            string revision = CompactTaskStore.PublicationRevision(file);
            Assert(TaskStore.ReadJournal(file, null, out _).Count == 0, "Создание не создаёт историю дат");
            VerifyJournalCancellation(file, expected, revision);
            var intent = new DateJournalIntent { Source = DateJournalSource.Move, Roots = new long[] { 1 } };
            int prompts = 0;
            TaskStore.Update(file, MoveJournalFixture, expected, intent, batch =>
            {
                prompts++;
                Assert(TaskStore.Read(file).Tasks[0].DateStart == baseline.Tasks[0].DateStart, "Диалог вне блокировки, HEAD прежний");
                intent.Reason = "Перенос испытаний"; batch.SetIntent(intent); return true;
            });
            var history = TaskStore.ReadJournal(file, null, out _);
            Assert(prompts == 1 && history.Count == 1 && history[0].Changes.Length == 2 &&
                history[0].Changes.Single(c => c.After.Number == 2).Cascade && history[0].Reason == "Перенос испытаний" &&
                history[0].UtcTicks > 0 && !string.IsNullOrEmpty(history[0].Account), "Общий пакет и фактические реквизиты");
            VerifyJournalFailures(file);
            VerifyJournalRestore(file, backup, id);
        }

        /// <summary>Неодобренный пакет не публикует ни задачи, ни историю.</summary>
        private static void VerifyJournalCancellation(string file, Dictionary<long, string> expected, string revision)
        {
            bool canceled = false;
            try { TaskStore.Update(file, MoveJournalFixture, expected, new DateJournalIntent(), b => false); }
            catch (EarlyExitException) { canceled = true; }
            Assert(canceled && CompactTaskStore.PublicationRevision(file) == revision &&
                TaskStore.ReadJournal(file, null, out _).Count == 0, "Отмена без публикации");
        }

        /// <summary>Формирует два точных итоговых изменения для проверки общей причины.</summary>
        private static void MoveJournalFixture(ListTasks tasks)
        {
            foreach (Task task in tasks.Tasks)
                task.ApplyVerifiedDateRange(task.DateStart.AddDays(1), task.DateFinish.AddDays(1), task.CountWorkingDays);
        }

        /// <summary>Проверяет no-op, отказ до HEAD и конфликт во время согласования.</summary>
        private static void VerifyJournalFailures(string file)
        {
            var current = TaskStore.Read(file);
            var expected = TaskStore.Capture(current, new long[] { 1, 2 });
            string before = CompactTaskStore.PublicationRevision(file);
            TaskStore.Update(file, tasks => { }, expected);
            Assert(CompactTaskStore.PublicationRevision(file) == before, "Пустая операция не меняет HEAD");
            CompactTaskStore.BatchCommitFaultProbe = after => { if (!after) throw new IOException("Отказ до HEAD"); };
            bool failed = false;
            try { TaskStore.Update(file, MoveJournalFixture, expected); }
            catch (IOException) { failed = true; }
            finally { CompactTaskStore.BatchCommitFaultProbe = null; }
            Assert(failed && before == CompactTaskStore.PublicationRevision(file) &&
                TaskStore.ReadJournal(file, null, out _).Count == 1, "Непубликованный блок не виден в журнале");
            bool conflict = false;
            try
            {
                TaskStore.Update(file, MoveJournalFixture, expected, new DateJournalIntent(), batch =>
                {
                    TaskStore.Update(file, tasks => tasks.Tasks[0].SetPriority(3), expected);
                    return true;
                });
            }
            catch (TaskConflictException) { conflict = true; }
            Assert(conflict && TaskStore.ReadJournal(file, null, out _).Count == 1, "Конкурирующий HEAD блокирует публикацию согласованных дат");
        }

        /// <summary>Восстановление не стирает историю, повторный номер не наследует журнал удалённого экземпляра.</summary>
        private static void VerifyJournalRestore(string file, string backup, Guid id)
        {
            TaskStore.Restore(file, backup, TaskStore.Revision(file));
            var current = TaskStore.Read(file);
            Assert(current.Tasks[0].DateStart == new DateTime(2026, 12, 4) &&
                TaskStore.ReadJournal(file, id, out _).Count == 1, "Архив возвращает даты, но не удаляет более позднюю историю");
            TaskStore.Update(file, tasks =>
            {
                tasks.Tasks.RemoveAll(t => t.Number == 1);
                tasks.AddTask(NewTask(1, 0, 7));
            }, TaskStore.Capture(current, new long[] { 1 }));
            var replacement = TaskStore.Read(file).Tasks.Single(t => t.Number == 1);
            Assert(replacement.PersistentId != id &&
                TaskStore.ReadJournal(file, replacement.PersistentId, out _).Count == 0 &&
                TaskStore.ReadJournal(file, id, out HashSet<Guid> active).Count == 1 && !active.Contains(id), "История удалённого экземпляра сохранена отдельно");
        }

        /// <summary>Проверяет наследование ровно на момент копирования, отмену и выгрузку неизменяемой истории.</summary>
        private static void VerifyDuplicationJournal(string root)
        {
            string folder = Path.Combine(root, "journal-duplication");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Constants.TASKS_BIN);
            var baseline = TaskStore.Update(file, tasks => tasks.AddTask(NewTask(1, 0, 4)), new Dictionary<long, string>());
            Guid original = baseline.Tasks[0].PersistentId;
            for (int i = 1; i <= 6; i++) MoveHistoryTask(file, 1, "Перенос " + i);
            var before = TaskStore.Read(file);
            string revision = CompactTaskStore.PublicationRevision(file);
            bool canceled = false;
            try { DuplicateHistoryTask(file, 1, 2, true, false); }
            catch (EarlyExitException) { canceled = true; }
            Assert(canceled && CompactTaskStore.PublicationRevision(file) == revision, "Отмена дублирования без публикации");
            var duplicate = DuplicateHistoryTask(file, 1, 2, true, true);
            var index = TaskStore.ReadJournalIndex(file, out _);
            Assert(duplicate.PersistentId != original && duplicate.DateStart == before.Tasks[0].DateStart &&
                index.All.Length == 7 && index.ForTask(original).Length == 6 &&
                index.ForTask(duplicate.PersistentId).Length == 7 &&
                index.Latest(duplicate.PersistentId).Change.IsDuplication, "Копия с отдельным событием и предысторией");
            VerifyHistoryExcel(folder, duplicate, index);
            string frozen = index.RecentDates(duplicate.PersistentId);
            MoveHistoryTask(file, 1, "Новый срок оригинала");
            Assert(TaskStore.ReadJournalIndex(file, out _).RecentDates(duplicate.PersistentId) == frozen, "Предыстория копии неизменна");
            MoveHistoryTask(file, 2, "Возобновление");
            var plain = DuplicateHistoryTask(file, 2, 3, false, true);
            var nested = DuplicateHistoryTask(file, 2, 4, true, true);
            index = TaskStore.ReadJournalIndex(file, out _);
            Assert(index.ForTask(plain.PersistentId).Length == 0 && index.ForTask(nested.PersistentId).Length == 9 &&
                index.All.Length == 10 && !index.RecentDates(nested.PersistentId).Contains("Новый срок оригинала") &&
                index.RecentDates(nested.PersistentId).Contains("Возобновление"), "Обычная копия, цепочка копий и физически единичные записи");
            string backup = TaskStore.CreateBackup(file);
            MoveHistoryTask(file, 1, "После резервной копии");
            TaskStore.Restore(file, backup, TaskStore.Revision(file));
            index = TaskStore.ReadJournalIndex(file, out _);
            Assert(index.ForTask(nested.PersistentId).Length == 9 && index.ForTask(original).Length == 8,
                "Объединение ветвей при восстановлении сохраняет точную предысторию");
        }

        /// <summary>Публикует один реальный сдвиг на неделю с конкретной причиной.</summary>
        private static void MoveHistoryTask(string file, long number, string reason)
        {
            var current = TaskStore.Read(file);
            TaskStore.Update(file, tasks =>
            {
                var task = tasks.Tasks.Single(t => t.Number == number);
                task.ApplyVerifiedDateRange(task.DateStart.AddDays(7), task.DateFinish.AddDays(7), task.CountWorkingDays);
            }, TaskStore.Capture(current, new[] { number }), new DateJournalIntent { Source = DateJournalSource.Move,
                Roots = new[] { number }, Reason = reason }, null);
        }

        /// <summary>Воспроизводит штатный атомарный путь создания копии с согласованием вне блокировки.</summary>
        private static Task DuplicateHistoryTask(string file, long source, long number, bool history, bool approve)
        {
            var current = TaskStore.Read(file);
            var intent = new DateJournalIntent { Source = history ? DateJournalSource.Duplicate : DateJournalSource.Automatic };
            var result = TaskStore.Update(file, tasks =>
            {
                var original = tasks.Tasks.Single(t => t.Number == source);
                var copy = new Task(original.Status, original.Name, original.PersonFamaly, number, original.TaskNumberAfter,
                    original.DateStart, original.DateFinish, original.CountDays, original.CountWorkingDays, original.Color, original.Priority);
                copy.CopyMetadataFrom(original, false);
                copy.EnsurePersistentId();
                tasks.AddTask(copy);
                if (history)
                {
                    intent.DuplicateFrom = original.PersistentId;
                    intent.DuplicateTo = copy.PersistentId;
                    intent.Roots = new[] { number };
                }
            }, TaskStore.Capture(current, new[] { source }), intent, batch =>
            {
                Assert(TaskStore.Read(file).Tasks.All(t => t.Number != number), "Причина запрашивается до публикации копии");
                if (!approve) return false;
                intent.Reason = "Прерывание работ";
                batch.SetIntent(intent);
                return true;
            });
            return result.Tasks.Single(t => t.Number == number);
        }

        /// <summary>Проверяет пять строк в одной ячейке, отдельный лист, защиту книги и невозможность сопоставить историю при импорте.</summary>
        private static void VerifyHistoryExcel(string folder, Task task, DateJournalIndex index)
        {
            var tasks = new ListTasks();
            tasks.AddTask(task);
            string template = Path.Combine(folder, "missing.xlsm"), output = Path.Combine(folder, "journal.xlsm");
            var mapping = ExcelMapping.Standard(true);
            mapping.CreateWithoutTemplate = true;
            var plan = ExcelTaskExport.Preview(template, output, mapping, 1, 0, true);
            plan.Journal = index;
            ExcelTaskExport.Write(output, template, tasks, false, plan);
            using (var book = SpreadsheetDocument.Open(output, false))
            {
                var workbook = book.WorkbookPart;
                var sheets = workbook.Workbook.Sheets.Elements<XL.Sheet>().ToArray();
                var taskSheet = (WorksheetPart)workbook.GetPartById(sheets[0].Id.Value);
                var history = taskSheet.Worksheet.Descendants<XL.Cell>().Single(c => c.CellReference.Value == "L2");
                Assert(history.InlineString.InnerText.Split('\n').Length == 5 &&
                    history.InlineString.InnerText.Contains("Причина: Перенос 6") &&
                    !history.InlineString.InnerText.Contains("Причина: Перенос 1") &&
                    !history.InlineString.InnerText.Contains("Прерывание работ"), "Excel: пять фактических изменений сроков одной задачи");
                var journalSheet = (WorksheetPart)workbook.GetPartById(sheets[1].Id.Value);
                Assert(sheets.Length == 2 && sheets[1].Name.Value == plan.JournalSheetName &&
                    journalSheet.Worksheet.Descendants<XL.Row>().Count() == 8, "Excel: полная история выбранной копии");
            }
            var imported = ExcelTaskImport.Read(output, 0, System.Threading.CancellationToken.None).Rows.Single();
            Assert(imported.Addresses[(int)TaskField.RecentDateChanges] == null, "Excel: физическая ячейка истории не читается как поле задачи");
            Assert(ExcelTaskExport.Preview(template, Path.Combine(folder, "without-journal.xlsm"), mapping, 1, 0).JournalSheetName == null,
                "Excel: без отметки дополнительный лист не планируется");
            mapping.CreateWithoutTemplate = false;
            var next = ExcelTaskExport.Preview(output, Path.Combine(folder, "next.xlsm"), mapping, 1, 0, true);
            Assert(next.JournalSheetName != plan.JournalSheetName, "Excel: лист журнала шаблона не заменяется");
            Assert(!ExcelMapping.Standard(false).Columns.Any(c => c.Field == TaskField.RecentDateChanges), "История отсутствует в стандартном импорте");
            mapping.Export = false;
            bool blocked = false;
            try { mapping.Validate(); }
            catch (InvalidDataException) { blocked = true; }
            Assert(blocked, "Недопустимо явное назначение истории при импорте");
        }

        /// <summary>Формирует двоичную запись прежней структуры без добавленного поля metadata.</summary>
        private sealed class LegacyTaskWriter : ISerializationSurrogate
        {
            /// <summary>Записывает реальные прежние сериализуемые поля Task по их исходным именам.</summary>
            public void GetObjectData(object obj, SerializationInfo info, StreamingContext context)
            {
                var fields = FormatterServices.GetSerializableMembers(typeof(Task), context)
                    .OfType<System.Reflection.FieldInfo>().Where(f => f.Name != "metadata").ToArray();
                foreach (var field in fields) info.AddValue(field.Name, field.GetValue(obj), field.FieldType);
            }

            /// <summary>Чтение выполняет обычный штатный BinaryFormatter без суррогата.</summary>
            public object SetObjectData(object obj, SerializationInfo info, StreamingContext context, ISurrogateSelector selector)
            {
                throw new NotSupportedException("Суррогат предназначен только для записи тестового источника.");
            }
        }

        /// <summary>Формирует независимую минимальную запись в старом формате сегмента и манифеста.</summary>
        private static string WriteCompactV1(string file, ListTasks source)
        {
            string root = CompactTaskStore.StoreDirectory(file);
            string segments = Path.Combine(root, "segments");
            Directory.CreateDirectory(segments);
            byte[] payload;
            using (var stream = new MemoryStream())
            {
                using (var header = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    header.Write(0x31534754); header.Write(1);
                }
                using (var zipped = new DeflateStream(stream, CompressionLevel.Fastest, true))
                using (var w = new BinaryWriter(zipped, Encoding.UTF8, true))
                {
                    w.Write(source.Tasks.Count);
                    for (int i = 0; i < source.Tasks.Count; i++)
                    {
                        Task t = source.Tasks[i];
                        w.Write(i); w.Write((int)t.Status);
                        w.Write(true); w.Write(t.Name);
                        w.Write(t.Number); w.Write(true); w.Write(t.PersonFamaly);
                        w.Write(t.TaskNumberAfter);
                        w.Write(t.DateStart.Ticks); w.Write((byte)t.DateStart.Kind);
                        w.Write(t.DateFinish.Ticks); w.Write((byte)t.DateFinish.Kind);
                        w.Write(t.CountDays); w.Write(t.CountWorkingDays);
                        w.Write((byte)3); w.Write(t.Color.ToArgb());
                        w.Write(t.Priority); w.Write(t.PlaceInSynchTask);
                        w.Write(true); w.Write(0);
                        w.Write(true); w.Write("");
                        w.Write(true); w.Write(0);
                    }
                }
                payload = stream.ToArray();
            }
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(payload)).Replace("-", "");
            File.WriteAllBytes(Path.Combine(segments, "part-00000000-" + hash + ".tseg"), payload);
            string path = Path.Combine(root, "HEAD");
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(0x31534854); writer.Write(1); writer.Write(1L);
                writer.Write(128); writer.Write("absent"); writer.Write(1);
                writer.Write(0L); writer.Write(hash); writer.Flush();
                byte[] content = stream.ToArray();
                using (var sha = SHA256.Create()) File.WriteAllBytes(path, content.Concat(sha.ComputeHash(content)).ToArray());
            }
            return path;
        }

        /// <summary>Проверяет слияние ветвей, резерв, отсутствие мутаций и отказ циклического графа.</summary>
        private static void VerifyGraph()
        {
            var first = NewTask(1, 0, 4);
            var second = NewTask(2, 0, 8);
            var third = NewTask(3, 0, 9);
            var fourth = NewTask(4, 0, 11);
            third.SetPredecessors(new long[] { 1, 2 }, TaskDependencyMode.Hard);
            fourth.SetPredecessors(new long[] { 3 }, TaskDependencyMode.Soft);
            var dates = new HashSet<DateTime>();
            var graph = new TaskDependencyGraph(new[] { fourth, third, first, second });
            first.ApplyVerifiedDateRange(new DateTime(2026, 12, 10), new DateTime(2026, 12, 10), 1);
            var changes = graph.Calculate(new long[] { 1 }, dates);
            Assert(changes.Count == 2 && changes[0].Number == 3 && changes[0].Start == new DateTime(2026, 12, 11) &&
                changes[1].Number == 4 && changes[1].Start == new DateTime(2026, 12, 14), "Каскад слияния и исчерпание резерва");
            Assert(third.DateStart == new DateTime(2026, 12, 9), "Предпросмотр не изменил исходные данные");
            first.ApplyVerifiedDateRange(new DateTime(2026, 12, 7), new DateTime(2026, 12, 7), 1);
            Assert(graph.Calculate(new long[] { 1 }, dates).Count == 0, "Резерв сохранён при раннем завершении");
            second.ApplyVerifiedDateRange(new DateTime(2026, 12, 7), new DateTime(2026, 12, 7), 1);
            changes = graph.Calculate(new long[] { 1, 2 }, dates);
            Assert(changes.Count == 1 && changes[0].Number == 3 && changes[0].Start == new DateTime(2026, 12, 8),
                "Жёсткая задача сдвинута назад, нежёсткая не сдвинута");
            Assert(TaskMetadata.FirstWorkingAfter(new DateTime(2026, 12, 5), dates) == new DateTime(2026, 12, 7),
                "Первый рабочий день после завершения в выходной");
            var disconnected = NewTask(50, 99, 11);
            var scoped = TaskDependencyGraph.ForDateChange(new[] { disconnected, fourth, third, first, second }, 1);
            Assert(scoped.Affected(new long[] { 1 }).Select(t => t.Number).SequenceEqual(new long[] { 1, 3, 4 }),
                "Некорректная независимая связь не блокирует расчёт другого дерева");
            first.SetTags(new[] { " Главный ", "главный", "Второй" });
            first.SetComment("Первая строка\r\nВторая строка");
            Assert(CalendarCanvas.TaskCaption(first, false) == "✎ " + first.Name && first.Name == "Задача 1",
                "Признак комментария не изменяет имя");
            Assert(CalendarCanvas.TaskCaption(first, true) == "✎ Главный | Задача 1" &&
                first.Name == "Задача 1" && first.Tags.Count == 2, "Основной тег влияет только на отображение");
            first.SetTags(new[] { "Второй", "Главный" });
            Assert(CalendarCanvas.TaskCaption(first, true) == "✎ Второй | Задача 1", "Префикс соответствует первому тегу");
            first.SetTags(new[] { "Главный", "Второй" });
            Assert(CalendarCanvas.TaskHint(first).Contains("Теги: Главный; Второй") &&
                CalendarCanvas.TaskHint(first).Contains(first.Comment), "Подсказка содержит метаданные");
            first.SetPredecessors(new long[] { 4 }, TaskDependencyMode.Hard);
            bool cycle = false;
            try { new TaskDependencyGraph(new[] { first, second, third, fourth }); }
            catch (InvalidDataException) { cycle = true; }
            Assert(cycle, "Циклическая зависимость блокируется");
        }

        /// <summary>Проверяет представление полного списка, фильтрацию, смену связей и удаление второго предшественника.</summary>
        private static void VerifyPredecessorTable()
        {
            var first = NewTask(1, 0, 4);
            var second = NewTask(2, 0, 8);
            var child = NewTask(3, 0, 9);
            var tasks = new ListTasks();
            foreach (Task task in new[] { first, second, child }) tasks.AddTask(task);
            var settings = new BatchSettings { Holidays = new HashSet<DateTime>(), Tree = new TreeProjects() };
            var row = TaskTableRow.FromTask(child);
            var items = new List<TaskTableRow> { row };
            TaskTableDates.Edit(items, new[] { row }, (int)TaskField.Previous, "1; 2", TaskDateMode.KeepDays, false, tasks, settings);
            Assert(row.Input[(int)TaskField.Previous] == "1; 2" && row.Input[2] == "09.12.2026", "Первичное назначение сохраняет допустимую дату");
            var people = new ListPersons();
            people.AddPerson(new Person("Исполнитель"));
            var plan = TaskTableBatch.Prepare(Path.Combine(Path.GetTempPath(), Constants.TASKS_BIN), items, false,
                tasks, people, settings, Color.Gray);
            Assert(plan.Valid && plan.Changes.Single().Desired.Predecessors.SequenceEqual(new long[] { 1, 2 }) &&
                plan.Changes.Single().Desired.DependencyMode == TaskDependencyMode.Soft, "Новые связи сохраняются мягкими без потери вторых номеров");
            child.SetPredecessors(TaskMetadata.ParsePredecessors(row.Input[(int)TaskField.Previous]), TaskDependencyMode.Hard);
            Assert(TaskTableRow.FromTask(child).Display[(int)TaskField.Previous] == "1; 2", "Таблица показывает оба номера");
            var filter = new TaskColumnCriterion { Kind = TaskFilterKind.Predecessors, Chosen = new HashSet<string> { "2" } };
            Assert(filter.Matches("1; 2") && !filter.Matches("1"), "Фильтр по второму предшественнику");
            filter.Chosen.Add("1"); filter.AllTags = true;
            Assert(filter.Matches("1; 2") && !filter.Matches("1") && !filter.Matches("0"), "Фильтр И по предшественникам");
            filter.AllTags = false;
            Assert(filter.Matches("1") && filter.Matches("2") && !filter.Matches("0"), "Фильтр ИЛИ по предшественникам");
            string hint = CalendarCanvas.TaskHint(child, predecessorNames: new Dictionary<long, string> { { 1, first.Name }, { 2, second.Name } });
            Assert(hint.Contains("№1 — " + first.Name) && hint.Contains("№2 — " + second.Name), "Подсказка содержит оба номера и названия");
            var expected = TaskStore.CaptureDeletion(tasks, new long[] { 2 });
            Assert(expected.ContainsKey(3), "При удалении второго предшественника потомок включён в проверку");
            TaskStore.DeleteWithDirectDependents(tasks, new long[] { 2 }, expected, settings.Holidays);
            Assert(child.Predecessors.SequenceEqual(new long[] { 1 }) && child.DependencyMode == TaskDependencyMode.Soft &&
                child.DateStart == new DateTime(2026, 12, 9), "При удалении сохраняются остальные связи и подтверждённая дата");
        }

        /// <summary>Проверяет изолированное хранение предпочтений без изменения документов пользователя и рабочего проекта.</summary>
        private static void VerifyFolderPreferences(string root)
        {
            string folder = Path.Combine(root, "dir preferences");
            Directory.CreateDirectory(folder);
            string state = Path.Combine(folder, "settings.txt");
            PersonalPreferenceFiles.Write(state, new[] { "Первая папка" });
            PersonalPreferenceFiles.Update(state, values => values.Concat(new[] { "Вторая папка" }).ToArray());
            Assert(PersonalPreferenceFiles.Read(state).SequenceEqual(new[] { "Первая папка", "Вторая папка" }),
                "Персональные настройки: атомарное обновление и кириллица");
            Assert(PersonalPreferenceFiles.ProjectSelectionName(folder) == PersonalPreferenceFiles.ProjectSelectionName(folder.ToUpperInvariant()) &&
                PersonalPreferenceFiles.ProjectSelectionName(folder) != PersonalPreferenceFiles.ProjectSelectionName(Path.Combine(folder, "other")),
                "Разные установки не смешивают выбранную директорию");
            Assert(Dals.ResolveProjectFolder("Проект", folder) == Path.Combine(folder, "Проект"), "Прежний относительный путь зависит от EXE");
            string hidden = Directory.CreateDirectory(Path.Combine(folder, "Скрытая папка")).FullName;
            File.SetAttributes(hidden, File.GetAttributes(hidden) | FileAttributes.Hidden);
            File.WriteAllBytes(Path.Combine(folder, "пример.tpl"), new byte[] { 1, 2, 3 });
            var entries = FolderChoiceEntry.Read(folder, "*.tpl");
            Assert(entries.Single(r => !r.IsFile).IsHidden &&
                entries.Single(r => r.IsFile).Length == 3 && entries.Single(r => r.IsFile).Extension == ".tpl",
                "Свойства каталога и подходящего файла читаются единым снимком");
            Assert(FolderChoiceEntry.Read(folder, null).All(r => !r.IsFile), "Режим папок не показывает файлы");
            File.WriteAllBytes(Path.Combine(folder, "Книга.xlsx"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(folder, "Книга.xlsm"), new byte[] { 2 });
            var excelFiles = FolderChoiceEntry.Read(folder, "*.xlsx;*.xlsm;*.xlsx").Where(r => r.IsFile).ToArray();
            Assert(excelFiles.Length == 2 && excelFiles.Any(r => r.Name == "Книга.xlsx") && excelFiles.Any(r => r.Name == "Книга.xlsm"),
                "Несколько масок без дублей и добавочных знаков");
            Assert(fmFolderChoice.NameWithExtension("Новая книга", ".xlsm") == "Новая книга.xlsm" &&
                fmFolderChoice.NameWithExtension("Новая книга.xlsx", ".xlsm") == "Новая книга.xlsm",
                "Имя книги приводится к прежнему формату результата");
            bool rejected = false;
            try { fmFolderChoice.NameWithExtension("CON.xlsm", ".xlsm"); }
            catch (InvalidDataException) { rejected = true; }
            Assert(rejected, "Зарезервированные имена не принимаются");
            var withoutTags = NewTask(50, 0, 4);
            Assert(CalendarCanvas.TaskCaption(withoutTags, true) == withoutTags.Name, "Без тегов не добавляется пустой префикс");
            var row = TaskTableRow.FromTask(withoutTags);
            row.Display[(int)TaskField.Tags] = "Первый\nВторой";
            string raw = row.Display[(int)TaskField.Name];
            string presented = TaskMetadata.NameWithMainTag(raw, TaskMetadata.TagsFromText(row.Display[(int)TaskField.Tags]));
            Assert(presented == "Первый | " + raw && row.Input[(int)TaskField.Name] == raw &&
                row.Display[(int)TaskField.Name] == raw && withoutTags.Name == raw,
                "Представление основного тега не меняет редактируемые поля");
        }

        /// <summary>Проверяет диапазон временных отметок на границах суток и точном времени, не изменяя строгие даты задач.</summary>
        private static void VerifyTimestampFilters()
        {
            var filter = new TaskColumnCriterion { Kind = TaskFilterKind.Timestamp, From = "15.12.2026", To = "15.12.2026" };
            Assert(filter.Matches("15.12.2026 00:00:00") && filter.Matches("15.12.2026 23:59:59") &&
                !filter.Matches("14.12.2026 23:59:59") && !filter.Matches("16.12.2026 00:00:00"),
                "Диапазон даты включает весь крайний день");
            filter.From = "15.12.2026 10:30:45"; filter.To = "15.12.2026 10:30:46";
            Assert(filter.Matches("15.12.2026 10:30:45") && filter.Matches("15.12.2026 10:30:46") &&
                !filter.Matches("15.12.2026 10:30:44") && !filter.Matches("15.12.2026 10:30:47"),
                "Границы времени включительны с точностью до секунды");
            filter.Chosen = new HashSet<string> { "15.12.2026 10:30:46" };
            Assert(!filter.Matches("15.12.2026 10:30:45") && filter.Matches("15.12.2026 10:30:46") &&
                !filter.Matches("") && !TaskColumnCriterion.ValidValue("15.12.2026 25:00:00", TaskFilterKind.Timestamp),
                "Отметки значений совместны с диапазоном, неверное время не принимается");
            Assert(!TaskColumnCriterion.TryDate("15.12.2026 10:30:45", out _) &&
                TaskColumnCriterion.TryDate("15.12.2026", out _), "Формат редактируемых дат задач не расширен");
        }

        /// <summary>Останавливает сценарий с однозначным названием нарушенного условия.</summary>
        private static void Assert(bool condition, string description)
        {
            if (!condition) throw new InvalidDataException(description);
        }
    }
}
#endif
