using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace time_schedule
{
    /// <summary>Небольшие персональные текстовые настройки, независимые от файлов проекта.</summary>
    internal static class PersonalPreferenceFiles
    {
        /// <summary>Отличает ошибки чтения и публикации настроек от критических исключений процесса.</summary>
        internal static bool IsError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException;

        /// <summary>Различает установки одного EXE в разных каталогах, не меняя прежние имена настроек проектов.</summary>
        internal static string ProjectSelectionPath(string installation) => Dals.TakeUserPath(ProjectSelectionName(installation));

        /// <summary>Вычисляет устойчивое имя настройки без обращения к пользовательской папке.</summary>
        internal static string ProjectSelectionName(string installation)
        {
            string key = Path.GetFullPath(installation).TrimEnd('\\', '/').ToUpperInvariant();
            using (var sha = SHA256.Create())
                return "ProjectSelection." + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "") + ".txt";
        }

        /// <summary>Читает согласованный файл или null, если настройка ещё не создана.</summary>
        internal static string[] Read(string path)
        {
            try
            {
                using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    var lines = new List<string>();
                    string line;
                    while ((line = reader.ReadLine()) != null) lines.Add(line);
                    return lines.ToArray();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        /// <summary>Публикует настройку одновременно для всех экземпляров одного пользователя.</summary>
        internal static void Write(string path, IEnumerable<string> values) => Update(path, _ => values.ToArray());

        /// <summary>Перечитывает настройки под файловой блокировкой, чтобы не терять изменения других экземпляров.</summary>
        /// <param name="path">Физический путь персонального файла.</param>
        /// <param name="change">Преобразование актуального содержимого.</param>
        internal static string[] Update(string path, Func<string[], string[]> change)
        {
            using (var gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                string[] values = change(Read(path) ?? Array.Empty<string>());
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(true)))
                    {
                        foreach (string value in values) writer.WriteLine(value);
                        writer.Flush(); stream.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
                    return values;
                }
                finally
                {
                    if (File.Exists(temp))
                        try { File.Delete(temp); }
                        catch (Exception ex) when (IsError(ex)) { Trace.WriteLine("Удаление временных настроек: " + ex); }
                }
            }
        }
    }

    /// <summary>Персональные настройки отображения календаря, не входящие в модель задачи.</summary>
    internal static class CalendarDisplayPreferences
    {
        /// <summary>Имя независимой настройки пользователя.</summary>
        private const string FileName = "Calendar.MainTag.txt";
        /// <summary>Текущее состояние отображения в данном процессе.</summary>
        internal static bool ShowMainTag { get; private set; }

        /// <summary>Восстанавливает отметку при запуске; при отсутствии сохраняет прежний вид.</summary>
        internal static void Load()
        {
            string value = PersonalPreferenceFiles.Read(Dals.TakeUserPath(FileName))?.FirstOrDefault();
            ShowMainTag = bool.TryParse(value, out bool enabled) && enabled;
        }

        /// <summary>Применяет режим только после успешного сохранения персональной настройки.</summary>
        internal static void SetShowMainTag(bool enabled)
        {
            PersonalPreferenceFiles.Write(Dals.TakeUserPath(FileName), new[] { enabled.ToString() });
            ShowMainTag = enabled;
        }
    }

    /// <summary>Независимая персональная настройка основного тега для открытых таблиц задач.</summary>
    internal static class TableDisplayPreferences
    {
        /// <summary>Отдельно от настройки календаря.</summary>
        private const string FileName = "TaskTable.MainTag.txt";
        /// <summary>Настройка прочитана для данного процесса.</summary>
        private static bool loaded;
        /// <summary>Применённый режим таблиц.</summary>
        internal static bool ShowMainTag { get; private set; }
        /// <summary>Синхронизирует представление открытых таблиц одного процесса.</summary>
        internal static event EventHandler Changed;

        /// <summary>Загружает режим при первом открытии таблицы.</summary>
        internal static void Load()
        {
            if (loaded) return;
            string value = PersonalPreferenceFiles.Read(Dals.TakeUserPath(FileName))?.FirstOrDefault();
            ShowMainTag = bool.TryParse(value, out bool enabled) && enabled;
            loaded = true;
        }

        /// <summary>Изменяет режим после атомарной публикации настройки пользователя.</summary>
        internal static void SetShowMainTag(bool enabled)
        {
            PersonalPreferenceFiles.Write(Dals.TakeUserPath(FileName), new[] { enabled.ToString() });
            ShowMainTag = enabled; loaded = true;
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    /// <summary>Избранное и последние подтверждённые места общего файлового диалога.</summary>
    internal static class FolderChoicePreferences
    {
        /// <summary>Список последних мест ограничен, избранное хранится независимо.</summary>
        private const int RecentLimit = 12;
        /// <summary>Персональные списки абсолютных путей.</summary>
        private const string FavoritesFile = "FolderChoice.Favorites.txt", RecentFile = "FolderChoice.Recent.txt", HiddenFile = "FolderChoice.Hidden.txt";
        /// <summary>Нормализует сравнение папок Windows, включая корни дисков и UNC.</summary>
        internal static bool SamePath(string a, string b) => string.Equals(a?.TrimEnd('\\', '/'), b?.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        /// <summary>Отображает только сохранённые полные адреса, не проверяя существование по сети на UI-потоке.</summary>
        private static string[] Paths(string[] lines) => (lines ?? Array.Empty<string>()).Where(p =>
            !string.IsNullOrWhiteSpace(p) && Path.IsPathRooted(p)).ToArray();
        /// <summary>Возвращает пользовательские избранные папки.</summary>
        internal static string[] Favorites() => Paths(PersonalPreferenceFiles.Read(Dals.TakeUserPath(FavoritesFile)));
        /// <summary>Возвращает недавние подтверждённые папки от новых к старым.</summary>
        internal static string[] Recent() => Paths(PersonalPreferenceFiles.Read(Dals.TakeUserPath(RecentFile)));
        /// <summary>Переключает точную папку, сохраняя добавления других экземпляров программы.</summary>
        internal static string[] ToggleFavorite(string path)
        {
            return PersonalPreferenceFiles.Update(Dals.TakeUserPath(FavoritesFile), values =>
            {
                var folders = Paths(values);
                return folders.Any(p => SamePath(p, path)) ? folders.Where(p => !SamePath(p, path)).ToArray() :
                    folders.Concat(new[] { path }).ToArray();
            });
        }
        /// <summary>Удаляет только запись об избранной папке, даже когда каталог недоступен.</summary>
        internal static string[] RemoveFavorite(string path) => PersonalPreferenceFiles.Update(Dals.TakeUserPath(FavoritesFile),
            values => Paths(values).Where(p => !SamePath(p, path)).ToArray());
        /// <summary>Запоминает успешное подтверждение и удаляет дубликаты с тем же путём.</summary>
        internal static void Remember(string path) => PersonalPreferenceFiles.Update(Dals.TakeUserPath(RecentFile),
            values => new[] { path }.Concat(Paths(values).Where(p => !SamePath(p, path))).Take(RecentLimit).ToArray());
        /// <summary>Возвращает прежний режим видимости скрытых объектов.</summary>
        internal static bool ShowHidden() => bool.TryParse(PersonalPreferenceFiles.Read(Dals.TakeUserPath(HiddenFile))?.FirstOrDefault(), out bool value) && value;
        /// <summary>Сохраняет видимость скрытых объектов независимо от выбранной папки.</summary>
        internal static void RememberHidden(bool value) => PersonalPreferenceFiles.Write(Dals.TakeUserPath(HiddenFile), new[] { value.ToString() });
    }
}
