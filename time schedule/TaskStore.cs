using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Ошибка согласования: сохранённая задача изменилась или исчезла после открытия редактора.</summary>
    public sealed class TaskConflictException : IOException
    {
        /// <summary>Создаёт исключение с описанием конфликта для пользователя.</summary>
        public TaskConflictException(string message) : base(message) { }
    }

    /// <summary>Подтверждённый либо неопределённый исход публикации пакета.</summary>
    public enum BatchPublicationStatus { NotPublished, Published, Unknown }

    /// <summary>Сохраняет исходную диагностику, не скрывая возможную публикацию HEAD.</summary>
    public sealed class BatchPublicationException : IOException
    {
        /// <summary>Результат контрольного наблюдения под блокировками.</summary>
        public BatchPublicationStatus Status { get; }

        /// <summary>Создаёт ошибку с результатом публикации и первичной причиной.</summary>
        public BatchPublicationException(BatchPublicationStatus status, string message, Exception inner)
            : base(message, inner) { Status = status; }
    }

    /// <summary>
    /// Согласованный доступ к компактному хранилищу задач и двоичному списку исполнителей.
    /// Синхронизация между компьютерами требует общего файла блокировки.
    /// </summary>
    public static class TaskStore
    {
        /// <summary>
        /// Проверяет наличие задач; каталог компактного хранилища без HEAD
        /// также требует попытки чтения, чтобы сообщить об ошибке, а не скрыть её.
        /// </summary>
        public static bool HasTaskData(string file)
        {
            return Directory.Exists(CompactTaskStore.StoreDirectory(file)) || File.Exists(file) ||
                File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), Constants.TASKS));
        }

        /// <summary>Определяет принадлежность файла к основному списку задач.</summary>
        private static bool IsTaskFile(string file)
        {
            return string.Equals(Path.GetFileName(file), Constants.TASKS_BIN,
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Число попыток открытия сетевого файла блокировки.</summary>
        private const int LockAttempts = 40;
        /// <summary>Пауза между попытками при занятости файла блокировки (мс).</summary>
        private const int LockDelayMs = 150;
        /// <summary>Имя файла синхронизации; удалять его во время работы клиентов нельзя.</summary>
        private const string LockSuffix = ".lock";
        /// <summary>Формат меток неизменяемого отсутствующего файла.</summary>
        private const string MissingRevision = "absent";

        /// <summary>Необязательный получатель обезличенных измерений времени чтения и сохранения.</summary>
        public static Action<string> TimingSink { get; set; }

        /// <summary>Отправляет замер только при явном подключении диагностики.</summary>
        private static void ReportTiming(string data)
        {
            Action<string> sink = TimingSink;
            if (sink == null) return;
            try { sink(data); }
            catch (Exception ex) when (!(ex is OutOfMemoryException) &&
                !(ex is ThreadAbortException) && !(ex is AccessViolationException))
            {
                // Диагностический получатель не вправе превращать уже выполненный commit в отказ.
                Debug.WriteLine("Ошибка получателя замеров TS-01: " + ex.Message);
            }
        }

        /// <summary>Записывает детали компактной публикации через общий безопасный диагностический канал.</summary>
        internal static void ReportCompactTiming(string data)
        {
            ReportTiming("compact " + data);
        }

        /// <summary>Захватывает файловую блокировку на SMB/другой общей файловой системе.</summary>
        /// <param name="file">Путь защищаемого файла.</param>
        /// <param name="admit">Проверять обслуживание при допуске записи.</param>
        private static FileStream Acquire(string file, bool admit = false)
        {
            if (admit) Maintenance.CheckAdmission(Path.GetDirectoryName(Path.GetFullPath(file)));
            string lockFile = file + LockSuffix;
            IOException last = null;
            for (int attempt = 0; attempt < LockAttempts; attempt++)
            {
                FileStream acquired;
                try
                {
                    acquired = new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException ex)
                {
                    last = ex;
                    if (attempt != LockAttempts - 1)
                        Thread.Sleep(LockDelayMs);
                    continue;
                }
                try
                {
                    if (admit) Maintenance.CheckAdmission(Path.GetDirectoryName(Path.GetFullPath(file)));
                    return acquired;
                }
                catch
                {
                    acquired.Dispose();
                    throw;
                }
            }
            throw new IOException("Не удалось получить блокировку общей папки: " + lockFile, last);
        }

        /// <summary>Читает проверенную опубликованную ревизию компактного хранилища задач.</summary>
        public static ListTasks Read(string file)
        {
            Stopwatch sw = Stopwatch.StartNew();
            ListTasks result;
            long waitMs;
            using (Acquire(file))
            {
                waitMs = sw.ElapsedMilliseconds;
                result = CompactTaskStore.ReadLocked(file);
            }
            if (TimingSink != null)
                ReportTiming("read tasks=" + result.Tasks.Count + " storage=" +
                    "compact" + " lock-wait-ms=" + waitMs +
                    " deserialize-ms=" + (sw.ElapsedMilliseconds - waitMs));
            return result;
        }

        /// <summary>Читает только общий справочник тегов текущего проекта под штатной блокировкой.</summary>
        /// <param name="file">Абсолютный путь файла задач.</param>
        internal static string[] ReadTagCatalog(string file)
        {
            using (Acquire(file)) return CompactTaskStore.ReadTagCatalogLocked(file);
        }

        /// <summary>Публикует подтверждённое переименование или удаление общего тега атомарно.</summary>
        /// <param name="file">Файл задач конкретного проекта.</param>
        /// <param name="before">Снимок, по которому пользователь подтвердил число назначений.</param>
        /// <param name="oldTag">Старая запись справочника.</param>
        /// <param name="newTag">Новое имя либо null для удаления.</param>
        internal static ListTasks ChangeTagCatalog(string file, ListTasks before, string oldTag, string newTag)
        {
            var affected = before.Tasks.Where(t => t.Tags.Contains(oldTag, StringComparer.OrdinalIgnoreCase))
                .ToDictionary(t => t.Number, t => Fingerprint(t));
            return Update(file, current =>
            {
                if (!current.TagCatalog.Contains(oldTag, StringComparer.OrdinalIgnoreCase) ||
                    !before.TagCatalog.SequenceEqual(current.TagCatalog))
                    throw new TaskConflictException("Справочник изменился. Повторите операцию.");
                if (newTag != null && current.TagCatalog.Any(t =>
                    string.Equals(t, newTag, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(t, oldTag, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Тег с таким именем уже существует.");
                if (!new HashSet<long>(affected.Keys).SetEquals(current.Tasks.Where(t =>
                    t.Tags.Contains(oldTag, StringComparer.OrdinalIgnoreCase)).Select(t => t.Number)))
                    throw new TaskConflictException("Назначения тега изменились. Повторите операцию.");
                current.ChangeCatalogTag(oldTag, newTag);
            }, affected);
        }

        /// <summary>Читает два связанных файла в согласованном с записью порядке блокировок.</summary>
        public static ListTasks ReadProject(string taskFile, out ListPersons people)
            => ReadProject(taskFile, out people, out _, false);

        /// <summary>Получает также корень истории, согласованный с задачами в той же ревизии.</summary>
        /// <param name="taskFile">Путь хранилища проекта.</param>
        /// <param name="people">Согласованный справочник исполнителей.</param>
        /// <param name="journalHash">Корень истории в опубликованной ревизии задач.</param>
        /// <param name="includeJournal">Читать корень только для потребителя истории.</param>
        internal static ListTasks ReadProject(string taskFile, out ListPersons people, out string journalHash, bool includeJournal = true)
        {
            Stopwatch sw = Stopwatch.StartNew();
            string personFile = Path.Combine(Path.GetDirectoryName(taskFile), Constants.PERSONS_BIN);
            ListTasks tasks;
            long waitMs, tasksMs;
            using (Acquire(personFile))
            using (Acquire(taskFile))
            {
                waitMs = sw.ElapsedMilliseconds;
                tasks = CompactTaskStore.ReadLocked(taskFile);
                journalHash = includeJournal ? CompactTaskStore.ReadJournalHashLocked(taskFile) : null;
                tasksMs = sw.ElapsedMilliseconds - waitMs;
                people = ReadOrImportPersons(personFile);
            }
            if (TimingSink != null)
                ReportTiming("read-project tasks=" + tasks.Tasks.Count + " storage=" +
                    "compact" + " lock-wait-ms=" + waitMs +
                    " tasks-deserialize-ms=" + tasksMs + " persons-deserialize-ms=" +
                    (sw.ElapsedMilliseconds - waitMs - tasksMs));
            return tasks;
        }

        /// <summary>
        /// Получает ревизию для явного восстановления, даже если текущий HEAD повреждён.
        /// Не запускает миграцию или чтение повреждённых сегментов.
        /// </summary>
        public static string RevisionForRestore(string file)
        {
            using (Acquire(file))
                return IsTaskFile(file)
                    ? CompactTaskStore.CurrentRevision(file) : RevisionUnsafe(file);
        }

        /// <summary>Получает версию файла для проверки перед подтверждённым восстановлением.</summary>
        public static string Revision(string file)
        {
            using (Acquire(file, true))
            {
                if (IsTaskFile(file))
                {
                    CompactTaskStore.InitializeLocked(file); // миграция только под межмашинной блокировкой
                    return CompactTaskStore.CurrentRevision(file);
                }
                return RevisionUnsafe(file);
            }
        }

        /// <summary>Под межмашинной блокировкой выбирает проверенную резервную ревизию HEAD без записи данных.</summary>
        internal static CompactHeadRecoveryInfo FindCompactHeadRecovery(string taskFile)
        {
            using (Acquire(taskFile))
                return CompactTaskStore.FindHeadRecoveryLocked(taskFile);
        }

        /// <summary>Явно восстанавливает выбранную ревизию HEAD с защитой от конкурирующих изменений.</summary>
        internal static ListTasks RestoreCompactHead(string taskFile, CompactHeadRecoveryInfo approved)
        {
            using (Acquire(taskFile, true))
                return CompactTaskStore.RestoreHeadLocked(taskFile, approved);
        }

        /// <summary>Сохраняет изменение поверх актуального снимка с проверкой ранее показанных задач.</summary>
        /// <param name="file">Полный путь Tasks.bin выбранного проекта.</param>
        /// <param name="change">Изменение текущего списка; вызывается ровно один раз.</param>
        /// <param name="expected">Отпечатки всех существующих задач, которые разрешено менять или удалять.</param>
        public static ListTasks Update(string file, Action<ListTasks> change, IDictionary<long, string> expected)
        {
            return Update(file, change, expected, null, null);
        }

        /// <summary>Подготавливает точные изменения под блокировкой, согласует причину вне неё и проверяет ревизию перед записью.</summary>
        /// <param name="file">Абсолютный путь файла задач.</param>
        /// <param name="change">Однократная мутация свежего снимка.</param>
        /// <param name="expected">Версии разрешённых к изменению задач.</param>
        /// <param name="intent">Общие реквизиты операции.</param>
        /// <param name="approve">Диалог согласования фактических изменений; null для автоматической записи.</param>
        internal static ListTasks Update(string file, Action<ListTasks> change, IDictionary<long, string> expected,
            DateJournalIntent intent, Func<DateJournalBatch, bool> approve)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            Stopwatch sw = Stopwatch.StartNew();
            ListTasks current;
            Dictionary<long, string> hashes;
            DateJournalBatch journal;
            string revision = null;
            BatchSettings settings = null;
            long waitMs, readMs, checkMs, changeMs, verifyMs, writeMs = 0;
            using (Acquire(file, true))
            {
                waitMs = sw.ElapsedMilliseconds;
                current = CompactTaskStore.ReadLocked(file, out hashes);
                readMs = sw.ElapsedMilliseconds - waitMs;
                var original = Fingerprints(current);
                ValidateExpected(original, expected);
                var dates = TaskDateJournal.Capture(current.Tasks);
                checkMs = sw.ElapsedMilliseconds - waitMs - readMs;
                change(current);
                changeMs = sw.ElapsedMilliseconds - waitMs - readMs - checkMs;
                ValidateChanges(original, current, expected);
                journal = TaskDateJournal.Compare(dates, current.Tasks, intent);
                verifyMs = sw.ElapsedMilliseconds - waitMs - readMs - checkMs - changeMs;
                if (journal == null || !journal.NeedsReason || approve == null)
                {
                    CompactTaskStore.CommitLocked(file, current, hashes, journal);
                    writeMs = sw.ElapsedMilliseconds - waitMs - readMs - checkMs - changeMs - verifyMs;
                }
                else
                {
                    revision = CompactTaskStore.PublicationRevision(file);
                    settings = BatchSettings.Read(file);
                }
            }
            if (settings != null)
            {
                if (!approve(journal)) throw new EarlyExitException();
                writeMs = PublishApprovedUpdate(file, current, hashes, journal, revision, settings, ref waitMs);
            }
            ReportUpdateTiming(current, waitMs, readMs, checkMs, changeMs, verifyMs, writeMs);
            return current;
        }

        /// <summary>Повторно допускает только согласованную ревизию после модального окна.</summary>
        private static long PublishApprovedUpdate(string file, ListTasks tasks, Dictionary<long, string> hashes,
            DateJournalBatch journal, string revision, BatchSettings settings, ref long waitMs)
        {
            var sw = Stopwatch.StartNew();
            using (Acquire(file, true))
            {
                waitMs += sw.ElapsedMilliseconds;
                settings.Verify();
                if (CompactTaskStore.PublicationRevision(file) != revision)
                    throw new TaskConflictException("Пока согласовывалась причина, задачи были изменены. Обновите данные и повторите операцию.");
                long writing = sw.ElapsedMilliseconds;
                CompactTaskStore.CommitLocked(file, tasks, hashes, journal);
                return sw.ElapsedMilliseconds - writing;
            }
        }

        /// <summary>Диагностика сохранения без времени ввода причины пользователем.</summary>
        private static void ReportUpdateTiming(ListTasks tasks, long waitMs, long readMs, long checkMs, long changeMs, long verifyMs, long writeMs)
        {
            if (TimingSink != null) ReportTiming("save tasks=" + tasks.Tasks.Count + " storage=compact lock-wait-ms=" + waitMs +
                " deserialize-ms=" + readMs + " check-ms=" + checkMs + " change-ms=" + changeMs + " verify-ms=" + verifyMs +
                " serialize-publish-backup-ms=" + writeMs);
        }

        /// <summary>Читает историю опубликованного снимка вне блокировки; идентичности активных задач фиксирует одновременно с HEAD.</summary>
        internal static List<DateJournalBatch> ReadJournal(string file, Guid? taskId, out HashSet<Guid> active)
        {
            var index = ReadJournalIndex(file, out active);
            return (taskId.HasValue ? index.ForTask(taskId.Value) : index.All).Select(r => r.Batch).Distinct().ToList();
        }

        /// <summary>Снимок полного графа истории; блокировка нужна только для согласования корня и активных ID.</summary>
        internal static DateJournalIndex ReadJournalIndex(string file, out HashSet<Guid> active)
        {
            string hash;
            using (Acquire(file))
            {
                hash = CompactTaskStore.ReadJournalHashLocked(file);
                active = new HashSet<Guid>(CompactTaskStore.ReadLocked(file).Tasks.Select(t => t.PersistentId));
            }
            return DateJournalIndex.Read(file, hash);
        }

        /// <summary>
        /// Создаёт резервную копию только опубликованного состояния под общей файловой блокировкой.
        /// Не использует потенциально устаревший список задач из интерфейса.
        /// </summary>
        public static string CreateBackup(string file)
        {
            using (Acquire(file, true))
                return CompactTaskStore.CreateBackupLocked(file);
        }

        /// <summary>Восстанавливает компактный либо исторический архив с проверкой актуальной ревизии.</summary>
        public static ListTasks Restore(string file, string backupFile, string expectedRevision)
        {
            using (Acquire(file, true))
            {
                if (Directory.Exists(backupFile))
                    return CompactTaskStore.RestoreBackupLocked(file, backupFile, expectedRevision);

                CompactTaskStore.ReadLocked(file);
                string actualRevision = CompactTaskStore.CurrentRevision(file);
                if (actualRevision != expectedRevision)
                    throw new TaskConflictException("За время выбора резервной копии задачи были изменены. Обновите список и повторите восстановление.");
                ListTasks backup = ReadExisting<ListTasks>(backupFile);
                Fingerprints(backup);
                CompactTaskStore.CommitLocked(file, backup);
                return backup;
            }
        }

        /// <summary>Согласует запись общего производственного календаря или дерева с пакетной публикацией задач.</summary>
        /// <param name="taskFile">Путь Tasks.bin того же хранилища.</param>
        /// <param name="write">Короткая запись одного вспомогательного файла без UI.</param>
        internal static MethodResultStatus WriteProjectSettings(string taskFile, Func<MethodResultStatus> write)
        {
            using (Acquire(taskFile, true)) return write();
        }

        /// <summary>
        /// Изменяет исполнителей и задачи под общими файловыми блокировками,
        /// проверяет исходные ревизии и согласованно публикует оба хранилища.
        /// Порядок блокировок: Persons.bin, затем Tasks.bin; общей атомарности нет.
        /// </summary>
        /// <param name="taskFile">Путь к Tasks.bin, определяющий каталог проекта.</param>
        /// <param name="change">Действие, изменяющее оба списка под блокировками.</param>
        /// <param name="expected">Ожидаемые отпечатки задач.</param>
        /// <param name="expectedPersonsRevision">Ожидаемая ревизия Persons.bin или null.</param>
        /// <returns>Список задач после успешного сохранения.</returns>
        public static ListTasks UpdatePersonsAndTasks(string taskFile, Action<ListPersons, ListTasks> change,
            IDictionary<long, string> expected, string expectedPersonsRevision = null)
        {
            return UpdatePersonsAndTasks(taskFile, change, expected, expectedPersonsRevision, false);
        }

        /// <summary>Вариант чистого добавления без лишней публикации неизменного справочника.</summary>
        /// <param name="taskFile">Путь Tasks.bin.</param>
        /// <param name="change">Мутация под двумя блокировками.</param>
        /// <param name="expected">Допустимые изменения существующих задач.</param>
        /// <param name="expectedPersonsRevision">Ожидаемая ревизия справочника или null.</param>
        /// <param name="publishPersonsOnlyIfAdded">Только для добавления: пропускает запись справочника при неизменном числе лиц.</param>
        /// <param name="intent">Согласованные реквизиты и состав журнала.</param>
        internal static ListTasks UpdatePersonsAndTasks(string taskFile, Action<ListPersons, ListTasks> change,
            IDictionary<long, string> expected, string expectedPersonsRevision, bool publishPersonsOnlyIfAdded, DateJournalIntent intent = null)
        {
            string personFile = Path.Combine(Path.GetDirectoryName(taskFile), Constants.PERSONS_BIN);
            using (Acquire(personFile, true))
            using (Acquire(taskFile, true))
            {
                if (expectedPersonsRevision != null && RevisionUnsafe(personFile) != expectedPersonsRevision)
                    throw new TaskConflictException("Список исполнителей изменён другим пользователем. Обновите список.");
                ListPersons people = ReadOrImportPersons(personFile);
                ListTasks tasks = CompactTaskStore.ReadLocked(taskFile);
                Dictionary<long, string> before = Fingerprints(tasks);
                ValidateExpected(before, expected);
                var oldDates = TaskDateJournal.Capture(tasks.Tasks);
                int previousCount = people.Persons.Count;
                change(people, tasks);
                ValidateChanges(before, tasks, expected);
                var journal = TaskDateJournal.Compare(oldDates, tasks.Tasks, intent);
                if (publishPersonsOnlyIfAdded && previousCount == people.Persons.Count)
                    CommitWithOutcome(taskFile, tasks, journal);
                else
                    PublishPersonsAndTasksLocked(personFile, taskFile, people, tasks, journal);
                return tasks;
            }
        }

        /// <summary>
        /// Публикует сначала Persons.bin, затем компактную ревизию задач в уже взятых
        /// блокировках. При ошибке до публикации задач компенсирует изменение Persons.bin.
        /// </summary>
        /// <param name="personFile">Путь к файлу исполнителей.</param>
        /// <param name="taskFile">Путь к Tasks.bin, определяющий каталог компактного хранилища.</param>
        /// <param name="people">Подготовленный список исполнителей.</param>
        /// <param name="tasks">Подготовленный список задач.</param>
        /// <param name="journal">Пакет истории того же снимка.</param>
        private static void PublishPersonsAndTasksLocked(string personFile, string taskFile,
            ListPersons people, ListTasks tasks, DateJournalBatch journal)
        {
            byte[] previousPeople = ReadOptionalBytes(personFile);
            string previousHash = previousPeople == null ? MissingRevision : Hash(previousPeople);
            string personTemp = Stage(personFile, people);
            try
            {
                string stagedHash = Hash(File.ReadAllBytes(personTemp));
                try { PublishStaged(personFile, personTemp); }
                catch (Exception ex) when (IsPublicationError(ex))
                {
                    string actual;
                    try { actual = StrictRevision(personFile); }
                    catch (Exception check) when (IsPublicationError(check))
                    {
                        throw new BatchPublicationException(BatchPublicationStatus.Unknown,
                            "Не удалось проверить публикацию исполнителей. Не повторяйте импорт до проверки данных.",
                            new AggregateException(ex, check));
                    }
                    if (actual != stagedHash)
                        throw new BatchPublicationException(actual == previousHash ?
                            BatchPublicationStatus.NotPublished : BatchPublicationStatus.Unknown,
                            "Не удалось подтвердить публикацию исполнителей.", ex);
                }
                try { CommitWithOutcome(taskFile, tasks, journal); }
                catch (BatchPublicationException ex) when (ex.Status == BatchPublicationStatus.NotPublished)
                {
                    try { RestorePersonsAfterFailedCommit(personFile, previousPeople); }
                    catch (Exception rollback) when (IsPublicationError(rollback))
                    {
                        throw new BatchPublicationException(BatchPublicationStatus.Unknown,
                            "Задачи не опубликованы; восстановление списка исполнителей не подтверждено.",
                            new AggregateException(ex, rollback));
                    }
                    throw;
                }
                Prune(personFile);
            }
            finally { TryDelete(personTemp); }
        }

        /// <summary>Определяет исход ошибки публикации по строгой ревизии HEAD под удерживаемой блокировкой.</summary>
        /// <param name="taskFile">Путь Tasks.bin под удерживаемой блокировкой.</param>
        /// <param name="tasks">Снимок для согласованной публикации.</param>
        /// <param name="journal">Изменения дат и связей того же пакета.</param>
        private static void CommitWithOutcome(string taskFile, ListTasks tasks, DateJournalBatch journal)
        {
            string before;
            try { before = CompactTaskStore.PublicationRevision(taskFile); }
            catch (Exception ex) when (IsPublicationError(ex))
            {
                throw new BatchPublicationException(BatchPublicationStatus.NotPublished,
                    "Не удалось прочитать HEAD до записи задач.", ex);
            }
            try { CompactTaskStore.CommitLocked(taskFile, tasks, null, journal); }
            catch (Exception ex) when (IsPublicationError(ex))
            {
                BatchPublicationStatus status;
                try
                {
                    status = CompactTaskStore.PublicationRevision(taskFile) == before
                        ? BatchPublicationStatus.NotPublished : BatchPublicationStatus.Published;
                }
                catch (Exception check) when (IsPublicationError(check))
                {
                    throw new BatchPublicationException(BatchPublicationStatus.Unknown,
                        "Не удалось проверить HEAD после ошибки. Не повторяйте импорт до сверки данных.",
                        new AggregateException(ex, check));
                }
                throw new BatchPublicationException(status, status == BatchPublicationStatus.Published
                    ? "HEAD изменён; проверьте сохранённые задачи, не повторяйте операцию."
                    : "HEAD не изменён; задачи не опубликованы.", ex);
            }
        }

        /// <summary>Перечень штатных ошибок записи; критические исключения процесса не преобразуются.</summary>
        private static bool IsPublicationError(Exception ex) =>
            !(ex is OutOfMemoryException) && !(ex is ThreadAbortException) &&
            !(ex is AccessViolationException) && !(ex is StackOverflowException);

        /// <summary>Читает необязательный файл, отличая отсутствие от ошибки доступа.</summary>
        internal static byte[] ReadOptionalBytes(string file)
        {
            try { return File.ReadAllBytes(file); }
            catch (FileNotFoundException) { return null; }
        }

        /// <summary>Строго вычисляет версию файла, включая однозначное отсутствие.</summary>
        internal static string StrictRevision(string file)
        {
            byte[] bytes = ReadOptionalBytes(file);
            return bytes == null ? MissingRevision : Hash(bytes);
        }

        /// <summary>
        /// Возвращает прежние байты Persons.bin или удаляет вновь созданный файл,
        /// когда публикация изменений задач не состоялась.
        /// </summary>
        /// <param name="personFile">Путь к файлу исполнителей.</param>
        /// <param name="previousPeople">Прежнее содержимое файла или null, если его не было.</param>
        private static void RestorePersonsAfterFailedCommit(string personFile, byte[] previousPeople)
        {
            if (previousPeople == null)
                File.Delete(personFile);
            else
            {
                string rollback = StageBytes(personFile, previousPeople);
                try { PublishStaged(personFile, rollback); }
                finally { TryDelete(rollback); }
            }
        }

        /// <summary>Сохраняет изменение Persons.bin без перезаписи устаревшего списка из UI.</summary>
        public static ListPersons UpdatePersons(string file, Action<ListPersons> change,
            string expectedRevision = null)
        {
            using (Acquire(file, true))
            {
                if (expectedRevision != null && RevisionUnsafe(file) != expectedRevision)
                    throw new TaskConflictException("Список исполнителей был изменён. Обновите его и повторите действие.");
                ListPersons people = ReadOrImportPersons(file);
                change(people);
                Publish(file, people);
                return people;
            }
        }

        /// <summary>Читает текущую версию Persons.bin под блокировкой для отображения.</summary>
        public static ListPersons ReadPersons(string file)
        {
            using (Acquire(file)) return ReadOrImportPersons(file);
        }

        /// <summary>Читает список и его версию в одной критической секции.</summary>
        public static ListPersons ReadPersonsWithRevision(string file, out string revision)
        {
            using (Acquire(file))
            {
                ListPersons result = ReadOrImportPersons(file);
                revision = RevisionUnsafe(file);
                return result;
            }
        }

        /// <summary>Отпечатки только выбранных задач по сохранённой модели, без временного UI-размещения.</summary>
        public static Dictionary<long, string> Capture(ListTasks tasks, IEnumerable<long> numbers)
        {
            var required = new HashSet<long>(numbers);
            var result = new Dictionary<long, string>();
            foreach (Task task in tasks.Tasks)
                if (required.Contains(task.Number)) result.Add(task.Number, Fingerprint(task));
            if (result.Count != required.Count)
                throw new TaskConflictException("Часть выбранных задач отсутствует. Обновите список.");
            return result;
        }

        /// <summary>Фиксирует версии удаляемых задач и их непосредственных потомков, остающихся в проекте.</summary>
        /// <param name="tasks">Снимок задач, на основе которого пользователь подтверждает удаление.</param>
        /// <param name="numbers">Номера всех удаляемых задач.</param>
        /// <returns>Отпечатки удаляемых задач и потомков, связи которых предстоит разорвать.</returns>
        internal static Dictionary<long, string> CaptureDeletion(ListTasks tasks, IEnumerable<long> numbers)
        {
            var deleted = new HashSet<long>(numbers);
            var affected = new HashSet<long>(deleted);
            foreach (Task task in tasks.Tasks)
                if (!deleted.Contains(task.Number) && task.Predecessors.Any(deleted.Contains))
                    affected.Add(task.Number);
            return Capture(tasks, affected);
        }

        /// <summary>Под общей блокировкой удаляет выбранные задачи и отсоединяет их оставшихся непосредственных потомков.</summary>
        /// <param name="tasks">Актуальный список внутри операции TaskStore.Update.</param>
        /// <param name="numbers">Номера задач, удаление которых подтвердил пользователь.</param>
        /// <param name="expected">Подтверждённые отпечатки удаляемых задач и отсоединяемых потомков.</param>
        /// <param name="holidays">Календарь именно удаляемых задач для классификации оставшихся связей.</param>
        internal static void DeleteWithDirectDependents(ListTasks tasks, IEnumerable<long> numbers,
            IDictionary<long, string> expected, ICollection<DateTime> holidays)
        {
            var deleted = new HashSet<long>(numbers);
            if (deleted.Count == 0)
                return;

            var existing = new HashSet<long>(tasks.Tasks.Select(task => task.Number));
            if (deleted.Any(number => !existing.Contains(number)))
                throw new TaskConflictException("Одна из удаляемых задач больше не существует. Обновите список.");

            var dependents = tasks.Tasks.Where(task => !deleted.Contains(task.Number) &&
                task.Predecessors.Any(deleted.Contains)).ToArray();
            if (dependents.Any(task => !expected.ContainsKey(task.Number)))
                throw new TaskConflictException("После подтверждения удаления появились новые зависимые задачи. " +
                    "Удаление отменено. Обновите список и повторите операцию.");

            var byNumber = tasks.Tasks.ToDictionary(t => t.Number);
            foreach (Task dependent in dependents)
            {
                long[] remaining = dependent.Predecessors.Where(n => !deleted.Contains(n)).ToArray();
                var mode = dependent.DependencyMode;
                if (remaining.Length > 0 && mode == TaskDependencyMode.Hard && remaining.All(byNumber.ContainsKey))
                {
                    DateTime earliest = TaskMetadata.FirstWorkingAfter(remaining.Max(n => byNumber[n].DateFinish), holidays);
                    if (dependent.DateStart > earliest) mode = TaskDependencyMode.Soft;
                }
                dependent.SetPredecessors(remaining, mode);
            }
            tasks.Tasks.RemoveAll(task => deleted.Contains(task.Number));
        }

        /// <summary>Получает отпечатки задачи и всех её рекурсивно зависимых задач из исходного снимка.</summary>
        public static Dictionary<long, string> CaptureWithDependents(ListTasks tasks, long number)
        {
            var ids = new HashSet<long> { number };
            bool added;
            do
            {
                added = false;
                foreach (Task task in tasks.Tasks)
                    if (task.Predecessors.Any(ids.Contains) && ids.Add(task.Number)) added = true;
            } while (added);
            return Capture(tasks, ids);
        }

        /// <summary>Вычисляет устойчивый отпечаток сохраняемых полей задачи, исключая UI-раскладку.</summary>
        public static string Fingerprint(Task task)
        {
            var b = new StringBuilder();
            Append(b, task.Number.ToString(CultureInfo.InvariantCulture));
            Append(b, task.Name);
            Append(b, task.PersonFamaly);
            Append(b, ((int)task.Status).ToString(CultureInfo.InvariantCulture));
            Append(b, task.TaskNumberAfter.ToString(CultureInfo.InvariantCulture));
            Append(b, task.PersistentId.ToString("D"));
            Append(b, ((int)task.DependencyMode).ToString(CultureInfo.InvariantCulture));
            Append(b, task.Predecessors.Count.ToString(CultureInfo.InvariantCulture));
            foreach (long predecessor in task.Predecessors)
                Append(b, predecessor.ToString(CultureInfo.InvariantCulture));
            Append(b, task.Tags.Count.ToString(CultureInfo.InvariantCulture));
            foreach (string tag in task.Tags) Append(b, tag);
            Append(b, task.Comment);
            Append(b, task.DateStart.ToBinary().ToString(CultureInfo.InvariantCulture));
            Append(b, task.DateFinish.ToBinary().ToString(CultureInfo.InvariantCulture));
            Append(b, task.CountDays.ToString(CultureInfo.InvariantCulture));
            Append(b, task.CountWorkingDays.ToString(CultureInfo.InvariantCulture));
            Append(b, task.Color.ToArgb().ToString(CultureInfo.InvariantCulture));
            Append(b, task.Priority.ToString(CultureInfo.InvariantCulture));
            if (task.PoolProjects != null && task.PoolProjects.Projects != null)
                foreach (Project project in task.PoolProjects.Projects)
                {
                    Append(b, project.Name);
                    Append(b, project.Address);
                }
            Append(b, "projects-end");
            if (task.GetTreeProjects().ListTreeNode != null)
                foreach (TreeNode node in task.GetTreeProjects().ListTreeNode)
                    AppendNode(b, node);
            Append(b, "tree-end");
            return Hash(Encoding.UTF8.GetBytes(b.ToString()));
        }

        /// <summary>Записывает строку с длиной, чтобы избежать неоднозначного склеивания полей.</summary>
        private static void Append(StringBuilder b, string value)
        {
            value = value ?? "<null>";
            b.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
        }

        /// <summary>Учитывает структуру дерева, отметки и сохранённые параметры узлов.</summary>
        private static void AppendNode(StringBuilder b, TreeNode node)
        {
            Append(b, "node");
            Append(b, node.Name);
            Append(b, node.Text);
            Append(b, node.Checked ? "1" : "0");
            Append(b, node.Tag == null ? null : node.Tag.GetType().FullName + ":" + node.Tag);
            Append(b, node.ImageIndex.ToString(CultureInfo.InvariantCulture));
            Append(b, node.ImageKey);
            Append(b, node.ToolTipText);
            foreach (TreeNode child in node.Nodes) AppendNode(b, child);
            Append(b, "end-node");
        }

        /// <summary>Возвращает контрольную сумму SHA-256 для двоичной последовательности.</summary>
        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }

        /// <summary>Проверяет, что исходные версии всех затрагиваемых задач актуальны.</summary>
        private static void ValidateExpected(IDictionary<long, string> before, IDictionary<long, string> expected)
        {
            if (expected == null) throw new ArgumentNullException(nameof(expected));
            foreach (var entry in expected)
            {
                string currentFingerprint;
                if (!before.TryGetValue(entry.Key, out currentFingerprint) || currentFingerprint != entry.Value)
                    throw new TaskConflictException("Задача № " + entry.Key + " изменена или удалена другим пользователем. Ваши данные не сохранены. Обновите список и повторите изменение.");
            }
        }

        /// <summary>Не допускает изменения непроверенных задач и дублирования номеров.</summary>
        private static void ValidateChanges(Dictionary<long, string> before, ListTasks after,
            IDictionary<long, string> expected)
        {
            var now = Fingerprints(after);
            foreach (var entry in before)
                if ((!now.ContainsKey(entry.Key) || now[entry.Key] != entry.Value) && !expected.ContainsKey(entry.Key))
                    throw new TaskConflictException("Изменение затронуло задачу № " + entry.Key + " вне подтверждённого снимка. Сохранение отменено.");
        }

        /// <summary>Формирует отпечатки и отклоняет дубли номеров в исходном или новом списке.</summary>
        private static Dictionary<long, string> Fingerprints(ListTasks tasks)
        {
            var result = new Dictionary<long, string>();
            foreach (Task task in tasks.Tasks)
            {
                if (result.ContainsKey(task.Number))
                    throw new InvalidDataException("В Tasks.bin повторяется номер задачи: " + task.Number);
                result.Add(task.Number, Fingerprint(task));
            }
            return result;
        }

        /// <summary>Поддерживает старый Persons.txt при первом сохранении проекта.</summary>
        private static ListPersons ReadOrImportPersons(string file)
        {
            byte[] bytes = ReadOptionalBytes(file);
            if (bytes != null)
            {
                using (var stream = new MemoryStream(bytes))
                {
                    var current = (ListPersons)new BinaryFormatter().Deserialize(stream);
                    if (current == null) throw new InvalidDataException("Пустой справочник исполнителей.");
                    return current;
                }
            }
            var people = new ListPersons();
            string legacy = Path.Combine(Path.GetDirectoryName(file), Constants.PERSONS);
            try
            {
                foreach (string line in File.ReadAllLines(legacy).Where(s => !string.IsNullOrWhiteSpace(s)))
                    people.AddPerson(new Person(line.Split('\t')[0]));
            }
            catch (FileNotFoundException) { }
            return people;
        }

        /// <summary>Строго десериализует файл; пустота, порча и недоступность являются ошибкой.</summary>
        private static T ReadExisting<T>(string file)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length == 0) throw new InvalidDataException("Файл пуст: " + file);
                var value = (T)new BinaryFormatter().Deserialize(stream);
                if (value == null) throw new InvalidDataException("Файл не содержит объекта: " + file);
                return value;
            }
        }

        /// <summary>Получает хеш текущей публикации только внутри файловой блокировки.</summary>
        private static string RevisionUnsafe(string file)
        {
            return File.Exists(file) ? Hash(File.ReadAllBytes(file)) : MissingRevision;
        }

        /// <summary>Сериализует полную новую версию в отдельный файл на том же томе.</summary>
        private static string Stage<T>(string target, T obj)
        {
            string temp = target + ".pending-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    new BinaryFormatter().Serialize(stream, obj);
                    stream.Flush(true);
                }
                return temp;
            }
            catch { TryDelete(temp); throw; }
        }

        /// <summary>Готовит двоичную копию для компенсационного восстановления.</summary>
        private static string StageBytes(string target, byte[] contents)
        {
            string temp = target + ".pending-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(contents, 0, contents.Length);
                    stream.Flush(true);
                }
                return temp;
            }
            catch { TryDelete(temp); throw; }
        }

        /// <summary>
        /// Публикует готовую сериализацию, при диагностике отдельно измеряет стадии,
        /// а временный файл удаляет при любом исходе операции.
        /// </summary>
        private static void Publish<T>(string file, T obj)
        {
            Stopwatch timing = TimingSink == null ? null : Stopwatch.StartNew();
            string temp = Stage(file, obj);
            long stageMs = timing == null ? 0 : timing.ElapsedMilliseconds;
            try
            {
                PublishStaged(file, temp);
                long replaceMs = timing == null ? 0 : timing.ElapsedMilliseconds - stageMs;
                Prune(file);
                if (timing != null)
                    ReportTiming("publish stage-ms=" + stageMs + " replace-ms=" + replaceMs +
                        " prune-ms=" + (timing.ElapsedMilliseconds - stageMs - replaceMs));
            }
            finally { TryDelete(temp); }
        }

        /// <summary>
        /// Публикует только через атомарную замену на поддерживающей её ФС.
        /// При отсутствии File.Replace отказывает, не выполняя неатомарную перезапись.
        /// </summary>
        private static string PublishStaged(string file, string temp)
        {
            if (!File.Exists(file))
            {
                File.Move(temp, file); // новый файл на той же ФС
                return null;
            }
            string backupDir = Path.Combine(Path.GetDirectoryName(file), "BackUp", Path.GetFileName(file));
            Directory.CreateDirectory(backupDir);
            string backup = Path.Combine(backupDir,
                DateTime.Now.ToString("yyyy-MM-dd HH_mm_ss_fffffff", CultureInfo.InvariantCulture) + " " + Guid.NewGuid().ToString("N"));
            File.Replace(temp, file, backup); // на поддерживаемых SMB/NTFS замена без промежуточной пустоты
            return backup;
        }

        /// <summary>Сокращает число старых резервных копий без влияния на результат commit.</summary>
        private static void Prune(string file)
        {
            try
            {
                string dir = Path.Combine(Path.GetDirectoryName(file), "BackUp", Path.GetFileName(file));
                if (!Directory.Exists(dir)) return;
                foreach (FileInfo backup in new DirectoryInfo(dir).GetFiles()
                    .OrderByDescending(f => f.CreationTimeUtc).Skip(Constants.MAX_BACKUP_FILESES))
                    backup.Delete();
            }
            catch (IOException) { /* резервные копии остаются; успешная публикация не отменяется */ }
            catch (UnauthorizedAccessException) { /* сохранённые задачи не откатываем */ }
            catch (System.Security.SecurityException ex) { Trace.WriteLine("TimeSchedule backup pruning: " + ex); }
        }

        /// <summary>Пытается удалить только вспомогательный файл после завершения операции.</summary>
        private static void TryDelete(string file)
        {
            if (string.IsNullOrEmpty(file)) return;
            try { if (File.Exists(file)) File.Delete(file); }
            catch (IOException) { /* оставшийся .pending не читается как основной */ }
            catch (UnauthorizedAccessException) { /* удаляется администратором после проверки */ }
            catch (System.Security.SecurityException ex) { Trace.WriteLine("TimeSchedule temporary cleanup: " + ex); }
        }
    }
}
