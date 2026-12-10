using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace time_schedule
{
    /// <summary>Одно назначение смыслового поля физическому столбцу книги.</summary>
    [DataContract]
    internal sealed class ExcelColumnMapping
    {
        /// <summary>Устойчивый ключ поля задачи.</summary>
        [DataMember] internal TaskField Field;
        /// <summary>Номер столбца Excel от нуля.</summary>
        [DataMember] internal int Column;
        /// <summary>Индивидуальный заголовок при экспорте.</summary>
        [DataMember] internal string Header;
    }

    /// <summary>Именованная раскладка одного направления; стандарт не сохраняется в пользовательский файл.</summary>
    [DataContract]
    internal sealed class ExcelMapping
    {
        /// <summary>Встроенный идентификатор стандартной раскладки.</summary>
        internal const string StandardId = "standard";
        /// <summary>Предельный номер строки Excel.</summary>
        internal const int MaxRow = 1048576;
        /// <summary>Количество доступных столбцов Excel.</summary>
        internal const int ColumnCount = 16384;
        /// <summary>Названия восьми поддерживаемых смысловых полей.</summary>
        internal static readonly string[] Labels = { "Номер", "Наименование", "Начало", "Окончание",
            "Рабочие дни", "Исполнитель", "Начать после №", "Проект" };
        /// <summary>Идентификатор, не меняется при переименовании.</summary>
        [DataMember] internal string Id;
        /// <summary>Отображаемое имя.</summary>
        [DataMember] internal string Name;
        /// <summary>Направление раскладки.</summary>
        [DataMember] internal bool Export;
        /// <summary>Имя рабочего листа; стандарт использует прежний выбор.</summary>
        [DataMember] internal string Sheet;
        /// <summary>Порядковый номер рабочего листа от единицы; ноль означает выбор по имени (старые профили).</summary>
        [DataMember(EmitDefaultValue = false)] internal int SheetNumber;
        /// <summary>Создавать новую пустую книгу, не используя штатный XLSM-шаблон.</summary>
        [DataMember(EmitDefaultValue = false)] internal bool CreateWithoutTemplate;
        /// <summary>Первая строка данных от единицы.</summary>
        [DataMember] internal int FirstRow = 2;
        /// <summary>Записывать заголовки при экспорте.</summary>
        [DataMember] internal bool WriteHeaders = true;
        /// <summary>Строка заголовков при экспорте.</summary>
        [DataMember] internal int HeaderRow = 1;
        /// <summary>Назначения, включая повторение поля при экспорте.</summary>
        [DataMember] internal List<ExcelColumnMapping> Columns = new List<ExcelColumnMapping>();
        /// <summary>Признак встроенной раскладки с прежней семантикой.</summary>
        internal bool IsStandard => Id == StandardId;

        /// <summary>Создаёт независимую стандартную раскладку.</summary>
        internal static ExcelMapping Standard(bool export) => new ExcelMapping {
            Id = StandardId, Name = "Стандартный", Export = export,
            Columns = Labels.Select((v, i) => new ExcelColumnMapping { Field = (TaskField)i, Column = i, Header = v }).ToList()
        };

        /// <summary>Копирует раскладку без общей изменяемой коллекции.</summary>
        internal ExcelMapping Copy() => new ExcelMapping { Id = Id, Name = Name, Export = Export, Sheet = Sheet,
            SheetNumber = SheetNumber, CreateWithoutTemplate = CreateWithoutTemplate,
            FirstRow = FirstRow, WriteHeaders = WriteHeaders, HeaderRow = HeaderRow,
            Columns = Columns.Select(c => new ExcelColumnMapping { Field = c.Field, Column = c.Column, Header = c.Header }).ToList() };

        /// <summary>Проверяет имя, диапазоны, однозначность импорта и уникальность физических столбцов.</summary>
        internal void Validate(int count = 0)
        {
            if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Id))
                throw new InvalidDataException("Укажите имя шаблона.");
            if (SheetNumber < 0 || SheetNumber > MaxRow) throw new InvalidDataException("Недопустимый номер рабочего листа.");
            if (SheetNumber == 0 && (!IsStandard || !string.IsNullOrEmpty(Sheet))) ValidateSheet(Sheet);
            if (FirstRow < 1 || FirstRow > MaxRow || count < 0 || (long)FirstRow + count - 1 > MaxRow)
                throw new InvalidDataException("Данные выходят за пределы строк Excel.");
            if (HeaderRow < 1 || HeaderRow > MaxRow || (Export && WriteHeaders && HeaderRow >= FirstRow))
                throw new InvalidDataException("Строка заголовков должна быть раньше первой строки данных.");
            if (Columns == null || Columns.Count == 0 || Columns.Any(c => c == null || (int)c.Field < 0 ||
                (int)c.Field >= Labels.Length || c.Column < 0 || c.Column >= ColumnCount))
                throw new InvalidDataException("Назначьте допустимые столбцы A–XFD.");
            if (Columns.Select(c => c.Column).Distinct().Count() != Columns.Count)
                throw new InvalidDataException("Один столбец Excel назначен несколько раз.");
            if (!Export && Columns.Select(c => c.Field).Distinct().Count() != Columns.Count)
                throw new InvalidDataException("Каждое поле импорта назначается не более одного раза.");
            if (Export && WriteHeaders && Columns.Any(c => (c.Header ?? "").Length > 32767))
                throw new InvalidDataException("Слишком длинный заголовок Excel.");
        }

        /// <summary>Определяет индекс рабочего листа согласно явному способу выбора, без подстановки отсутствующего листа.</summary>
        internal int ResolveSheetIndex(string[] names, int fallback = 0)
        {
            if (SheetNumber > 0) return SheetNumber - 1;
            return string.IsNullOrEmpty(Sheet) && IsStandard ? fallback :
                Array.FindIndex(names, n => string.Equals(n, Sheet, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Проверяет имя нового или существующего листа средствами общих ограничений Excel.</summary>
        internal static void ValidateSheet(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 31 || name.IndexOfAny(new[] { ':', '\\', '/', '?', '*', '[', ']' }) >= 0 ||
                name.Any(char.IsControl) || name.StartsWith("'") || name.EndsWith("'"))
                throw new InvalidDataException("Укажите допустимое имя листа Excel (до 31 символа).");
        }

        /// <summary>Преобразует буквенное назначение в номер столбца от нуля, не принимая адреса ячеек.</summary>
        internal static int ParseColumn(string text)
        {
            text = (text ?? "").Trim().ToUpperInvariant();
            if (text.Length < 1 || text.Length > 3 || text.Any(c => c < 'A' || c > 'Z'))
                throw new InvalidDataException("Допустимы столбцы A–XFD: " + text);
            int index = ExcelTaskImport.ColumnIndex(text);
            if (index < 0 || index >= ColumnCount) throw new InvalidDataException("Столбец за пределами Excel: " + text);
            return index;
        }

        /// <summary>Формирует буквенную часть адреса любого допустимого столбца.</summary>
        internal static string ColumnName(int column)
        {
            if (column < 0 || column >= ColumnCount) throw new ArgumentOutOfRangeException(nameof(column));
            string name = "";
            for (int n = column + 1; n > 0; n = (n - 1) / 26) name = (char)('A' + (n - 1) % 26) + name;
            return name;
        }

        /// <summary>Показывает точные адреса назначенных полей в строке.</summary>
        internal static string Address(int column, int row) => ColumnName(column) + row.ToString(CultureInfo.InvariantCulture);
        /// <summary>Имя для штатных списков выбора.</summary>
        public override string ToString() => Name;
    }
}
