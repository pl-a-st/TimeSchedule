using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace time_schedule
{
    /// <summary>Персональные настройки Excel, отдельно от моделей общего хранилища.</summary>
    [DataContract]
    internal sealed class ExcelMappingStore
    {
        /// <summary>Версия формата файла.</summary>
        [DataMember] private int Version = 1;
        /// <summary>Независимые раскладки импорта и экспорта.</summary>
        [DataMember] private List<ExcelMapping> Profiles = new List<ExcelMapping>();
        /// <summary>Последние успешно использованные идентификаторы.</summary>
        [DataMember] private string LastImport, LastExport;
        /// <summary>Параметры листа и режима записи последнего стандартного экспорта.</summary>
        [DataMember(EmitDefaultValue = false)] private ExcelMapping LastStandardExport;
        /// <summary>Путь персонального файла.</summary>
        private static string PathName => Dals.TakeUserPath("ExcelMappings.json");
        /// <summary>Предупреждение при восстановлении стандартного выбора после ошибки.</summary>
        internal string Warning { get; private set; }

        /// <summary>Читает непротиворечивый опубликованный файл либо объясняет возврат к стандарту.</summary>
        internal static ExcelMappingStore Load(string path = null)
        {
            try { return Locked(path ?? PathName, Read); }
            catch (Exception ex) when (IsSettingsError(ex))
            {
                Trace.WriteLine("Excel profiles: " + ex);
                return new ExcelMappingStore { Warning = "Не удалось прочитать шаблоны Excel. Используется стандартный: " + ex.Message };
            }
        }

        /// <summary>Возвращает копии раскладок выбранного направления.</summary>
        internal ExcelMapping[] Choices(bool export) => new[] { ExcelMapping.Standard(export) }
            .Concat(Profiles.Where(p => p.Export == export).OrderBy(p => p.Name).Select(p => p.Copy())).ToArray();

        /// <summary>Восстанавливает последний успешный профиль, а не последний открытый редактор.</summary>
        internal ExcelMapping Last(bool export)
        {
            var profile = Choices(export).FirstOrDefault(p => p.Id == (export ? LastExport : LastImport))
                ?? ExcelMapping.Standard(export);
            if (export && profile.IsStandard && LastStandardExport != null)
            {
                profile.Sheet = LastStandardExport.Sheet;
                profile.SheetNumber = LastStandardExport.SheetNumber;
                profile.CreateWithoutTemplate = LastStandardExport.CreateWithoutTemplate;
            }
            return profile;
        }

        /// <summary>Сохраняет одну раскладку под блокировкой с проверкой исходной версии.</summary>
        /// <param name="profile">Новая раскладка.</param>
        /// <param name="original">Прочитанная ревизия либо null для создания.</param>
        /// <param name="path">Изолированный путь для диагностики; null — персональные настройки.</param>
        internal static void Save(ExcelMapping profile, ExcelMapping original, string path = null)
        {
            profile.Validate();
            if (profile.IsStandard) throw new InvalidDataException("Стандартный шаблон нельзя изменить.");
            Mutate(store =>
            {
                var old = store.Profiles.FirstOrDefault(p => p.Id == profile.Id);
                CheckRevision(old, original);
                if (store.Profiles.Any(p => p.Id != profile.Id && p.Export == profile.Export &&
                    string.Equals(p.Name, profile.Name, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(profile.Name, "Стандартный", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Шаблон с таким именем уже существует.");
                if (old != null) store.Profiles.Remove(old);
                store.Profiles.Add(profile.Copy());
            }, path);
        }

        /// <summary>Удаляет только подтверждённую пользовательскую раскладку.</summary>
        internal static void Delete(ExcelMapping original, string path = null)
        {
            if (original.IsStandard) throw new InvalidDataException("Стандартный шаблон нельзя удалить.");
            Mutate(store =>
            {
                var old = store.Profiles.FirstOrDefault(p => p.Id == original.Id);
                CheckRevision(old, original);
                store.Profiles.Remove(old);
                if (store.LastImport == old.Id) store.LastImport = ExcelMapping.StandardId;
                if (store.LastExport == old.Id) store.LastExport = ExcelMapping.StandardId;
            }, path);
        }

        /// <summary>Запоминает успешное использование; удалённый другим экземпляром профиль не восстанавливает.</summary>
        internal static void Remember(ExcelMapping profile, string path = null)
        {
            Mutate(store =>
            {
                string id = profile.IsStandard || store.Profiles.Any(p => p.Id == profile.Id)
                    ? profile.Id : ExcelMapping.StandardId;
                if (profile.Export)
                {
                    store.LastExport = id;
                    if (profile.IsStandard) store.LastStandardExport = profile.Copy();
                }
                else store.LastImport = id;
            }, path);
        }

        /// <summary>Отличает штатную ошибку настроек от критического сбоя процесса.</summary>
        internal static bool IsSettingsError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is SerializationException || ex is InvalidDataContractException || ex is InvalidDataException ||
            ex is System.Xml.XmlException || ex is FormatException || ex is ArgumentException ||
            ex is NotSupportedException || ex is System.Security.SecurityException;

        /// <summary>Запрещает потерю изменений, сделанных после открытия редактора в другом экземпляре.</summary>
        /// <param name="actual">Профиль под файловой блокировкой.</param>
        /// <param name="original">Профиль на момент открытия редактора.</param>
        private static void CheckRevision(ExcelMapping actual, ExcelMapping original)
        {
            if ((actual == null) != (original == null) ||
                (actual != null && !Bytes(actual, typeof(ExcelMapping)).SequenceEqual(Bytes(original, typeof(ExcelMapping)))))
                throw new IOException("Шаблон изменён другим экземпляром. Откройте настройки заново.");
        }

        /// <summary>Сериализует отдельный объект для публикации или проверки ревизии.</summary>
        /// <param name="value">Объект настроек или профиля.</param>
        /// <param name="type">Контракт сериализации.</param>
        private static byte[] Bytes(object value, Type type)
        {
            using (var stream = new MemoryStream())
            { new DataContractJsonSerializer(type).WriteObject(stream, value); return stream.ToArray(); }
        }

        /// <summary>Читает и проверяет существующий файл; повреждённый файл не перезаписывается автоматически.</summary>
        private static ExcelMappingStore Read(string path)
        {
            if (!File.Exists(path)) return new ExcelMappingStore();
            ExcelMappingStore store;
            using (var stream = File.OpenRead(path))
                store = (ExcelMappingStore)new DataContractJsonSerializer(typeof(ExcelMappingStore)).ReadObject(stream);
            if (store == null || store.Version != 1 || store.Profiles == null ||
                store.Profiles.Any(p => p == null || p.IsStandard) ||
                store.Profiles.Select(p => p.Id).Distinct().Count() != store.Profiles.Count)
                throw new InvalidDataException("Неизвестный либо повреждённый формат шаблонов Excel.");
            foreach (var profile in store.Profiles) profile.Validate();
            if (store.LastStandardExport != null)
            {
                if (!store.LastStandardExport.IsStandard || !store.LastStandardExport.Export)
                    throw new InvalidDataException("Неверные настройки последнего стандартного экспорта.");
                store.LastStandardExport.Validate();
            }
            if (store.Profiles.GroupBy(p => p.Export).Any(group =>
                group.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != group.Count()) ||
                store.Profiles.Any(p => string.Equals(p.Name, "Стандартный", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("В файле шаблонов есть повторяющиеся или зарезервированные имена.");
            if ((store.LastImport != null && store.LastImport != ExcelMapping.StandardId &&
                !store.Profiles.Any(p => !p.Export && p.Id == store.LastImport)) ||
                (store.LastExport != null && store.LastExport != ExcelMapping.StandardId &&
                !store.Profiles.Any(p => p.Export && p.Id == store.LastExport)))
                store.Warning = "Последний шаблон отсутствует. Выбран стандартный.";
            return store;
        }

        /// <summary>Перечитывает настройки под общей блокировкой и атомарно публикует изменение.</summary>
        /// <param name="action">Локальное изменение перечитанной версии.</param>
        /// <param name="file">Путь диагностики либо null для личных настроек.</param>
        private static void Mutate(Action<ExcelMappingStore> action, string file)
        {
            Locked(file ?? PathName, path =>
            {
                var store = Read(path); action(store);
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    { var bytes = Bytes(store, typeof(ExcelMappingStore)); output.Write(bytes, 0, bytes.Length); output.Flush(true); }
                    if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
                }
                finally
                {
                    if (File.Exists(temp))
                        try { File.Delete(temp); } catch (IOException ex) { Trace.WriteLine(ex); }
                        catch (UnauthorizedAccessException ex) { Trace.WriteLine(ex); }
                }
                return true;
            });
        }

        /// <summary>Сериализует обращения экземпляров к одному персональному файлу, включая разные сеансы Windows.</summary>
        /// <param name="path">Файл персональных настроек.</param>
        /// <param name="action">Операция под межпроцессной блокировкой.</param>
        private static T Locked<T>(string path, Func<string, T> action)
        {
            var watch = Stopwatch.StartNew();
            FileStream gate;
            while (true)
            {
                try { gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); break; }
                catch (IOException) when (watch.ElapsedMilliseconds < 2000) { Thread.Sleep(50); }
            }
            using (gate) return action(path);
        }
    }
}
