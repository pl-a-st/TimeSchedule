using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Снимок свойств файлового объекта; обращения к сети выполняются при чтении, не при рисовании и фильтрации.</summary>
    internal sealed class FolderChoiceEntry
    {
        /// <summary>Полный путь и вид объекта.</summary>
        internal string Path;
        internal bool IsFile;
        /// <summary>Прочитанные атрибуты; null при отсутствии доступа к дополнительным сведениям.</summary>
        internal FileAttributes? Attributes;
        /// <summary>Даты в локальном времени, полученные вместе с перечислением.</summary>
        internal DateTime? Modified, Created;
        /// <summary>Размер файла в байтах; для папок не вычисляется.</summary>
        internal long? Length;
        /// <summary>Имя объекта без добавочных знаков; вид определяется отдельным столбцом.</summary>
        internal string Name => System.IO.Path.GetFileName(Path);
        /// <summary>Режим скрытых объектов; неизвестные атрибуты не скрывают доступный путь.</summary>
        internal bool IsHidden => Attributes.HasValue && (Attributes.Value & FileAttributes.Hidden) != 0;
        /// <summary>Код расширения для фильтра файлов.</summary>
        internal string Extension => IsFile ? System.IO.Path.GetExtension(Path) : "";
        /// <summary>Читаемые признаки файловой системы.</summary>
        internal string AttributeText
        {
            get
            {
                if (!Attributes.HasValue) return "";
                var names = new List<string>();
                AddAttribute(names, FileAttributes.Directory, "Папка");
                AddAttribute(names, FileAttributes.Hidden, "Скрытый");
                AddAttribute(names, FileAttributes.System, "Системный");
                AddAttribute(names, FileAttributes.ReadOnly, "Только чтение");
                AddAttribute(names, FileAttributes.Archive, "Архивный");
                AddAttribute(names, FileAttributes.ReparsePoint, "Точка повторной обработки");
                AddAttribute(names, FileAttributes.Compressed, "Сжатый");
                AddAttribute(names, FileAttributes.Encrypted, "Зашифрованный");
                return names.Count == 0 ? "Обычный" : string.Join("; ", names);
            }
        }

        /// <summary>Добавляет только установленный файловый признак.</summary>
        private void AddAttribute(List<string> names, FileAttributes flag, string text)
        {
            if ((Attributes.Value & flag) != 0) names.Add(text);
        }

        /// <summary>Получает свойства перечисленного объекта, сохраняя возможность выбора при ошибке отдельных реквизитов.</summary>
        private static FolderChoiceEntry FromInfo(FileSystemInfo info, bool file)
        {
            var entry = new FolderChoiceEntry { Path = info.FullName, IsFile = file };
            try
            {
                entry.Attributes = info.Attributes;
                entry.Modified = info.LastWriteTime;
                entry.Created = info.CreationTime;
                if (file) entry.Length = ((FileInfo)info).Length;
            }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            { Trace.WriteLine("TimeSchedule folder properties: " + info.FullName + "; " + ex.Message); }
            return entry;
        }

        /// <summary>Перечисляет свойства на рабочем потоке; размер папок и содержимое файлов не читаются.</summary>
        /// <param name="folder">Проверенный абсолютный каталог.</param>
        /// <param name="pattern">Маска файлов открываемого формата или null в режиме папки.</param>
        internal static FolderChoiceEntry[] Read(string folder, string pattern)
        {
            var info = new DirectoryInfo(folder);
            var directories = info.EnumerateDirectories().Select(d => FromInfo(d, false))
                .OrderBy(d => d.Path, StringComparer.CurrentCultureIgnoreCase);
            var files = pattern == null ? Enumerable.Empty<FolderChoiceEntry>() :
                pattern.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).SelectMany(mask => info.EnumerateFiles(mask))
                    .GroupBy(f => f.FullName, StringComparer.OrdinalIgnoreCase).Select(g => FromInfo(g.First(), true))
                    .OrderBy(f => f.Path, StringComparer.CurrentCultureIgnoreCase);
            return directories.Concat(files).ToArray();
        }

        /// <summary>Единообразный формат даты для текстового поиска и хронологической сортировки общей таблицы.</summary>
        internal static string DateText(DateTime? date) => date?.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture) ?? "";
    }

    /// <summary>Адаптер каталога к общей интерактивной таблице без флажков и редактирования файловых объектов.</summary>
    internal sealed class FolderChoiceTable : SharedTaskTable<FolderChoiceEntry>
    {
        /// <summary>Открытие папки либо подлежащего выбору файла.</summary>
        internal event Action<FolderChoiceEntry> EntryActivated;
        /// <summary>Навигация на уровень выше.</summary>
        internal event Action ParentRequested;
        /// <summary>Явное выделение видимой строки, в отличие от отсутствия выбора.</summary>
        internal FolderChoiceEntry Selection => Current != null && Highlighted.Contains(Current) ? Current : null;
        /// <summary>Отличает ввод клавиш в сетке от ввода поисковых строк.</summary>
        internal bool HasGridFocus => GridFocused;

        /// <summary>Раздельная настройка состава столбцов в режимах каталогов и файлов.</summary>
        internal FolderChoiceTable(bool fileMode) : base(Columns(fileMode), r => false, (r, value) => { },
            fileMode ? "FolderChoice.file.layout.txt" : "FolderChoice.folder.layout.txt", false, true, true) { }

        /// <summary>Создаёт независимую схему свойств файлового объекта с согласованными начальными столбцами.</summary>
        private static TableColumn<FolderChoiceEntry>[] Columns(bool fileMode) => new[]
        {
            new TableColumn<FolderChoiceEntry> { Key = "Name", Title = "Наименование", Width = 260,
                Minimum = 110, Editable = false, AlwaysVisible = true, Value = r => r.Name },
            Column("Modified", "Дата изменения", 156, r => FolderChoiceEntry.DateText(r.Modified), false, TaskFilterKind.Timestamp),
            Column("Type", "Тип объекта", 105, r => r.IsFile ? "Файл" : "Папка", !fileMode),
            new TableColumn<FolderChoiceEntry> { Key = "Size", Title = "Размер, байт", Width = 112, Editable = false,
                InitiallyHidden = !fileMode, Kind = TaskFilterKind.Number, Value = r => r.Length?.ToString(CultureInfo.InvariantCulture) ?? "" },
            Column("Created", "Дата создания", 156, r => FolderChoiceEntry.DateText(r.Created), true, TaskFilterKind.Timestamp),
            Column("Extension", "Расширение файла", 128, r => r.Extension, true),
            Column("Path", "Полный путь", 350, r => r.Path, true),
            Column("Attributes", "Атрибуты", 175, r => r.AttributeText, true)
        };

        /// <summary>Описывает текстовое свойство с независимым поиском и фильтром.</summary>
        private static TableColumn<FolderChoiceEntry> Column(string key, string title, int width,
            Func<FolderChoiceEntry, string> value, bool hidden = false, TaskFilterKind kind = TaskFilterKind.Text) => new TableColumn<FolderChoiceEntry>
            { Key = key, Title = title, Width = width, Editable = false, Value = value, InitiallyHidden = hidden, Kind = kind };

        /// <summary>Показывает новый снимок с восстановлением только действительно указанной строки.</summary>
        internal void ShowEntries(FolderChoiceEntry[] entries, string path, bool keepFilters)
        {
            if (!keepFilters) ResetFilters();
            SetViewRows(entries, entries.FirstOrDefault(e => FolderChoicePreferences.SamePath(e.Path, path)));
        }

        /// <summary>Снимает выделение, чтобы подтвердить сам открытый каталог.</summary>
        internal void ClearChoice() => SelectViewRow(null);

        /// <summary>Явный выбор файла мышью в режиме сохранения.</summary>
        internal event Action<FolderChoiceEntry> EntryClicked;

        /// <summary>Отличает явный выбор пользователя от программного выделения при навигации и фильтрации.</summary>
        protected override void RowClicked(FolderChoiceEntry row) => EntryClicked?.Invoke(row);

        /// <summary>Двойной щелчок вызывает навигацию вместо редактирования.</summary>
        protected override bool OpenReadOnlyCell(FolderChoiceEntry row, string key)
        {
            EntryActivated?.Invoke(row);
            return true;
        }

        /// <summary>Обрабатывает Enter и Backspace только в сетке, оставляя поисковые поля обычными редакторами.</summary>
        protected override void HandleGridKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Back)
            {
                e.Handled = e.SuppressKeyPress = true;
                ParentRequested?.Invoke();
            }
            else if (e.KeyCode == Keys.Enter && Selection != null)
            {
                e.Handled = e.SuppressKeyPress = true;
                EntryActivated?.Invoke(Selection);
            }
        }

        /// <summary>Папки и файлы открываются только как объекты навигации.</summary>
        protected override void EditRows(FolderChoiceEntry[] rows, int field) { }
        /// <summary>Групповой перенос значений файловых свойств не поддерживается.</summary>
        protected override void CopyValue(FolderChoiceEntry source, FolderChoiceEntry[] targets, int field) { }
    }
}
