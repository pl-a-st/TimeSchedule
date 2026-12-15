using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace time_schedule
{
    /// <summary>Порционное неизменяемое хранилище истории, адресуемое контрольной суммой из HEAD.</summary>
    internal static class TaskDateJournalStore
    {
        /// <summary>Имя каталога пакетов в текущем хранилище и общем архиве резервных снимков.</summary>
        private const string JournalDirectory = "date-journal";
        /// <summary>Безопасное ограничение одного пакета, не всей истории.</summary>
        private const int MaxBatchBytes = 256 * 1024 * 1024;

        /// <summary>Публикует неизменяемые байты в основном каталоге и независимом архиве до публикации HEAD.</summary>
        internal static string Append(string legacyFile, string previous, DateJournalBatch batch)
        {
            if (batch == null) return previous ?? "";
            batch.Parents = string.IsNullOrEmpty(previous) ? Array.Empty<string>() : new[] { previous };
            batch.Stamp();
            return StoreBatch(legacyFile, batch);
        }

        /// <summary>Объединяет подтверждённые ветви при восстановлении, не создавая событий изменения дат.</summary>
        internal static string Merge(string legacyFile, string current, string archived)
        {
            if (string.IsNullOrEmpty(current)) return archived ?? "";
            if (string.IsNullOrEmpty(archived) || current == archived) return current;
            var batch = new DateJournalBatch { Parents = new[] { current, archived }, UtcTicks = DateTime.UtcNow.Ticks };
            return StoreBatch(legacyFile, batch);
        }

        /// <summary>Проверяет корректность ссылки, не загружая предыдущие записи.</summary>
        internal static bool IsHash(string hash) => hash != null && hash.Length == 64 &&
            hash.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f' || c >= 'A' && c <= 'F');

        /// <summary>Проверяет наличие и целостность верхнего блока в архиве резервных снимков.</summary>
        internal static void VerifyBackupRoot(string legacyFile, string hash)
        {
            if (string.IsNullOrEmpty(hash)) return;
            string archive = PathName(CompactTaskStore.BackupDirectory(legacyFile), hash);
            if (!File.Exists(archive)) RestoreBackupChain(legacyFile, hash);
            ReadFile(archive, hash);
        }

        /// <summary>Воссоздаёт отсутствующий общий архив из доступных неизменяемых блоков (только после утраты архива).</summary>
        private static void RestoreBackupChain(string legacyFile, string hash)
        {
            var pending = new Stack<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            pending.Push(hash);
            while (pending.Count != 0)
            {
                string next = pending.Pop();
                if (!seen.Add(next)) continue;
                string archive = PathName(CompactTaskStore.BackupDirectory(legacyFile), next);
                byte[] data = File.Exists(archive) ? ReadFile(archive, next) :
                    ReadFile(PathName(CompactTaskStore.StoreDirectory(legacyFile), next), next);
                foreach (string parent in Decode(data).Parents) pending.Push(parent);
                if (next != hash) WriteBlock(archive, next, data);
            }
            byte[] root = ReadFile(PathName(CompactTaskStore.StoreDirectory(legacyFile), hash), hash);
            WriteBlock(PathName(CompactTaskStore.BackupDirectory(legacyFile), hash), hash, root);
        }

        /// <summary>Читает все опубликованные пакеты только при открытии журнала, исключая дубли общих предков.</summary>
        internal static IEnumerable<DateJournalBatch> Read(string legacyFile, string hash, bool includeEmpty = false)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pending = new Stack<string>();
            if (!string.IsNullOrEmpty(hash)) pending.Push(hash);
            while (pending.Count > 0)
            {
                string next = pending.Pop();
                if (!seen.Add(next)) continue;
                var batch = ReadBatch(legacyFile, next);
                batch.Hash = next;
                foreach (string parent in batch.Parents) pending.Push(parent);
                if (includeEmpty || batch.Changes.Length > 0) yield return batch;
            }
        }

        /// <summary>Проверяет целостность доступных пакетов перед восстановлением выбранной истории.</summary>
        internal static void VerifyChain(string legacyFile, string hash)
        {
            foreach (var batch in Read(legacyFile, hash)) { }
        }

        /// <summary>Записывает одинаковые байты в оба каталога, возвращая ссылку для нового HEAD.</summary>
        private static string StoreBatch(string legacyFile, DateJournalBatch batch)
        {
            byte[] data;
            using (var stream = new MemoryStream())
            {
                Serializer().WriteObject(stream, batch);
                if (stream.Length > MaxBatchBytes) throw new InvalidDataException("Слишком большой пакет истории дат.");
                data = stream.ToArray();
            }
            string hash = Hash(data);
            WriteBlock(PathName(CompactTaskStore.StoreDirectory(legacyFile), hash), hash, data);
            WriteBlock(PathName(CompactTaskStore.BackupDirectory(legacyFile), hash), hash, data);
            return hash;
        }

        /// <summary>Читает основной блок либо его неизменяемую резервную копию.</summary>
        private static DateJournalBatch ReadBatch(string legacyFile, string hash)
        {
            byte[] data;
            try { data = ReadFile(PathName(CompactTaskStore.StoreDirectory(legacyFile), hash), hash); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                System.Diagnostics.Trace.WriteLine("Основной блок журнала недоступен: " + ex.Message);
                data = ReadFile(PathName(CompactTaskStore.BackupDirectory(legacyFile), hash), hash);
            }
            return Decode(data);
        }

        /// <summary>Проверяет версию, структуру и значения неизменяемого пакета.</summary>
        private static DateJournalBatch Decode(byte[] data)
        {
            using (var stream = new MemoryStream(data, false))
            {
                var batch = (DateJournalBatch)Serializer().ReadObject(stream);
                if (batch == null || (batch.Version != 1 && batch.Version != 2) || batch.Parents == null || batch.Changes == null ||
                    batch.Parents.Length > 2 || batch.Parents.Any(p => !IsHash(p)) ||
                    batch.UtcTicks <= 0 || batch.UtcTicks > DateTime.MaxValue.Ticks ||
                    batch.Changes.Any(c => !ValidChange(batch, c)))
                    throw new InvalidDataException("Некорректный блок журнала дат.");
                return batch;
            }
        }

        /// <summary>Старые пакеты содержат только изменения одного экземпляра; V2 также допускает происхождение копии.</summary>
        private static bool ValidChange(DateJournalBatch batch, DateJournalChange change)
        {
            if (change?.Before == null || change.After == null || change.Before.Id == Guid.Empty ||
                change.After.Id == Guid.Empty || !ValidState(change.Before) || !ValidState(change.After)) return false;
            if (change.IsDuplication)
                return batch.Version == 2 && batch.Source == DateJournalSource.Duplicate && !change.Before.Differs(change.After);
            return change.Before.Differs(change.After);
        }

        /// <summary>Проверяет календарные границы и режим исторической задачи.</summary>
        private static bool ValidState(DateJournalState state) => state.Start >= 0 && state.Start <= DateTime.MaxValue.Ticks &&
            state.Finish >= 0 && state.Finish <= DateTime.MaxValue.Ticks && Enum.IsDefined(typeof(TaskDependencyMode), state.Mode);

        /// <summary>Формирует безопасный физический путь по полной контрольной сумме.</summary>
        private static string PathName(string root, string hash)
        {
            if (!IsHash(hash)) throw new InvalidDataException("Некорректная ссылка на блок журнала.");
            return Path.Combine(root, JournalDirectory, hash.ToLowerInvariant() + ".json");
        }

        /// <summary>Считывает ограниченный блок, проверяя контрольную сумму.</summary>
        private static byte[] ReadFile(string path, string hash)
        {
            if (new FileInfo(path).Length > MaxBatchBytes) throw new InvalidDataException("Слишком большой блок журнала дат.");
            byte[] data = File.ReadAllBytes(path);
            if (!string.Equals(Hash(data), hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Нарушена целостность блока журнала дат: " + path);
            return data;
        }

        /// <summary>Атомарно добавляет неизменяемый блок; повторное использование допустимо только при совпадении байтов.</summary>
        private static void WriteBlock(string path, string hash, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path)) { ReadFile(path, hash); return; }
            string temporary = path + ".pending-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { file.Write(data, 0, data.Length); file.Flush(true); }
                File.Move(temporary, path);
                ReadFile(path, hash);
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                { System.Diagnostics.Trace.WriteLine("Не удалось удалить временный блок журнала: " + ex.Message); }
            }
        }

        /// <summary>Контракт допускает крупную группу задач, размер блока ограничивается отдельно.</summary>
        private static DataContractJsonSerializer Serializer() => new DataContractJsonSerializer(typeof(DateJournalBatch),
            new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = int.MaxValue });

        /// <summary>Полная SHA-256 контрольная сумма неизменяемого содержимого.</summary>
        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
