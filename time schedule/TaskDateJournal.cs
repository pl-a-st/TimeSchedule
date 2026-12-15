using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace time_schedule
{
    /// <summary>Источник операции над датами, независимо от причины пользователя.</summary>
    internal enum DateJournalSource { Automatic, Card, Move, Resize, Table, Excel, Duplicate }

    /// <summary>Согласованные реквизиты одной интерактивной или автоматической операции.</summary>
    internal sealed class DateJournalIntent
    {
        /// <summary>Источник изменения.</summary>
        internal DateJournalSource Source;
        /// <summary>Общая причина, введённая пользователем.</summary>
        internal string Reason;
        /// <summary>Корневые задачи, непосредственно редактируемые пользователем.</summary>
        internal long[] Roots = Array.Empty<long>();
        /// <summary>Точный состав подтверждённых изменений таблицы, либо null для автоматической операции.</summary>
        internal HashSet<Guid> ApprovedTasks;
        /// <summary>Устойчивая идентичность источника и новой задачи при явном дублировании с историей.</summary>
        internal Guid DuplicateFrom, DuplicateTo;

        /// <summary>Читаемое название источника для журнала.</summary>
        internal static string Label(DateJournalSource source)
        {
            switch (source)
            {
                case DateJournalSource.Card: return "Карточка задачи";
                case DateJournalSource.Move: return "Перенос";
                case DateJournalSource.Resize: return "Изменение длительности";
                case DateJournalSource.Table: return "Таблица задач";
                case DateJournalSource.Excel: return "Импорт Excel";
                case DateJournalSource.Duplicate: return "Дублирование с историей";
                default: return "Автоматическая операция";
            }
        }
    }

    /// <summary>Неизменяемый снимок фактических дат и идентичности задачи до или после операции.</summary>
    [DataContract]
    internal sealed class DateJournalState
    {
        /// <summary>Идентификатор экземпляра, не переиспользуемый номер.</summary>
        [DataMember] internal Guid Id;
        /// <summary>Номер и название задачи на момент записи.</summary>
        [DataMember] internal long Number;
        [DataMember] internal string Name;
        /// <summary>Даты без часового пояса, в тиках календарного дня.</summary>
        [DataMember] internal long Start, Finish;
        /// <summary>Рабочая длительность.</summary>
        [DataMember] internal long Days;
        /// <summary>Связи и режим до или после операции, включая изменение без сдвига дат.</summary>
        [DataMember] internal long[] Predecessors;
        [DataMember] internal TaskDependencyMode Mode;

        /// <summary>Фиксирует значения до следующей изменяющей операции.</summary>
        internal static DateJournalState FromTask(Task task) => new DateJournalState {
            Id = task.PersistentId, Number = task.Number, Name = task.Name, Start = task.DateStart.Date.Ticks,
            Finish = task.DateFinish.Date.Ticks, Days = task.CountWorkingDays,
            Predecessors = task.Predecessors.ToArray(), Mode = task.DependencyMode };

        /// <summary>Определяет изменение хотя бы одной границы задачи.</summary>
        internal bool DatesDiffer(DateJournalState other) => Start != other.Start || Finish != other.Finish || Days != other.Days;
        /// <summary>Сравнивает связи независимо от изменений календарных дат.</summary>
        internal bool LinksDiffer(DateJournalState other) => Mode != other.Mode ||
            !(Predecessors ?? Array.Empty<long>()).SequenceEqual(other.Predecessors ?? Array.Empty<long>());
        /// <summary>Проверяет фактическое изменение наблюдаемых свойств.</summary>
        internal bool Differs(DateJournalState other) => DatesDiffer(other) || LinksDiffer(other);
    }

    /// <summary>Запись об одном изменившемся экземпляре задачи.</summary>
    [DataContract]
    internal sealed class DateJournalChange
    {
        /// <summary>Старое и окончательное сохранённое состояние.</summary>
        [DataMember] internal DateJournalState Before, After;
        /// <summary>Признак автоматического каскада от корневых задач.</summary>
        [DataMember] internal bool Cascade;
        /// <summary>Создание нового экземпляра с предысторией, а не исправление прежних дат.</summary>
        internal bool IsDuplication => Before.Id != After.Id;
        /// <summary>Название изменённых полей для обоих представлений журнала.</summary>
        internal string Changes
        {
            get
            {
                if (IsDuplication) return "Дублирование с историей";
                var fields = new List<string>();
                if (Before.Start != After.Start) fields.Add("Начало");
                if (Before.Finish != After.Finish) fields.Add("Окончание");
                if (Before.Days != After.Days) fields.Add("Длительность");
                if (Before.LinksDiffer(After)) fields.Add("Связи");
                return string.Join("; ", fields);
            }
        }
    }

    /// <summary>Один неделимый пакет истории с ссылками на предшествующие опубликованные пакеты.</summary>
    [DataContract]
    internal sealed class DateJournalBatch
    {
        /// <summary>Версия формата файла истории.</summary>
        [DataMember] internal int Version = 1;
        /// <summary>Адрес уже опубликованного блока; только для чтения графа истории, не сериализуется.</summary>
        internal string Hash;
        /// <summary>Контрольные суммы предыдущих опубликованных пакетов.</summary>
        [DataMember] internal string[] Parents = Array.Empty<string>();
        /// <summary>Общий идентификатор операции, связывающий все изменившиеся задачи.</summary>
        [DataMember] internal Guid OperationId = Guid.NewGuid();
        /// <summary>Время формирования публикации в UTC (тики).</summary>
        [DataMember] internal long UtcTicks;
        /// <summary>Учётная запись и согласованная причина.</summary>
        [DataMember] internal string Account, Reason;
        /// <summary>Источник и непосредственно редактируемые задачи.</summary>
        [DataMember] internal DateJournalSource Source;
        [DataMember] internal long[] Roots = Array.Empty<long>();
        /// <summary>Фактические изменения и явные события происхождения новых экземпляров.</summary>
        [DataMember] internal DateJournalChange[] Changes = Array.Empty<DateJournalChange>();
        /// <summary>Причина обязательна к предложению только при реальном изменении дат или длительности.</summary>
        internal bool HasDateChanges => Changes.Any(c => !c.IsDuplication && c.Before.DatesDiffer(c.After));
        /// <summary>Причина предлагается также при намеренном дублировании с предысторией.</summary>
        internal bool NeedsReason => HasDateChanges || Changes.Any(c => c.IsDuplication);

        /// <summary>Устанавливает согласованные реквизиты до записи, не меняя рассчитанные даты.</summary>
        internal void SetIntent(DateJournalIntent intent)
        {
            Source = intent?.Source ?? DateJournalSource.Automatic;
            Reason = string.IsNullOrWhiteSpace(intent?.Reason) ? "Не указана" : intent.Reason.Trim();
            Roots = intent?.Roots ?? Array.Empty<long>();
            if (intent?.ApprovedTasks != null && !intent.ApprovedTasks.SetEquals(Changes.Select(c => c.After.Id)))
                throw new TaskConflictException("Состав изменяемых дат отличается от подтверждённого. Повторите проверку.");
            var roots = new HashSet<long>(Roots);
            foreach (var change in Changes) change.Cascade = roots.Count > 0 && !roots.Contains(change.After.Number);
        }

        /// <summary>Фиксирует время и доступную учётную запись в момент публикации.</summary>
        internal void Stamp()
        {
            UtcTicks = DateTime.UtcNow.Ticks;
            try
            {
                using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                    Account = identity?.Name ?? Environment.UserName;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException || ex is InvalidOperationException ||
                ex is PlatformNotSupportedException || ex is UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.WriteLine("Не удалось получить полное имя Windows: " + ex.Message);
                Account = Environment.UserName;
            }
        }
    }

    /// <summary>Сравнение фактически сохранённых дат независимо от способа редактирования.</summary>
    internal static class TaskDateJournal
    {
        /// <summary>Снимает значения по устойчивой идентичности существующих задач.</summary>
        internal static Dictionary<Guid, DateJournalState> Capture(IEnumerable<Task> tasks) =>
            tasks.Where(t => t.PersistentId != Guid.Empty).Select(DateJournalState.FromTask).ToDictionary(t => t.Id);

        /// <summary>Формирует фактические изменения и только явно запрошенное событие дублирования с историей.</summary>
        internal static DateJournalBatch Compare(Dictionary<Guid, DateJournalState> before, IEnumerable<Task> tasks,
            DateJournalIntent intent = null)
        {
            var changes = new List<DateJournalChange>();
            var current = tasks.ToArray();
            foreach (Task task in current)
            {
                if (!before.TryGetValue(task.PersistentId, out DateJournalState old)) continue;
                var after = DateJournalState.FromTask(task);
                if (old.Differs(after)) changes.Add(new DateJournalChange { Before = old, After = after });
            }
            if (intent?.Source == DateJournalSource.Duplicate)
                changes.Add(PrepareDuplication(before, current, intent));
            if (changes.Count == 0)
            {
                if (intent?.ApprovedTasks?.Count > 0) throw new TaskConflictException("Подтверждённые изменения дат отсутствуют.");
                return null;
            }
            var batch = new DateJournalBatch { Changes = changes.ToArray(), Version = changes.Any(c => c.IsDuplication) ? 2 : 1 };
            batch.SetIntent(intent);
            return batch;
        }

        /// <summary>Создаёт событие происхождения новой задачи строго в той же публикации, что и сама копия.</summary>
        private static DateJournalChange PrepareDuplication(Dictionary<Guid, DateJournalState> before, Task[] current, DateJournalIntent intent)
        {
            if (intent.DuplicateTo == Guid.Empty || before.ContainsKey(intent.DuplicateTo) ||
                !before.TryGetValue(intent.DuplicateFrom, out DateJournalState original))
                throw new TaskConflictException("Не удалось определить исходную задачу и новую копию.");
            var duplicate = current.SingleOrDefault(t => t.PersistentId == intent.DuplicateTo);
            var source = current.SingleOrDefault(t => t.PersistentId == intent.DuplicateFrom);
            if (duplicate == null || source == null || original.Differs(DateJournalState.FromTask(source)))
                throw new TaskConflictException("Исходная задача или копия изменилась во время дублирования.");
            var after = DateJournalState.FromTask(duplicate);
            if (original.Differs(after))
                throw new TaskConflictException("Дублирование с историей должно сохранять исходные сроки и связи.");
            return new DateJournalChange { Before = original, After = after };
        }
    }
}
