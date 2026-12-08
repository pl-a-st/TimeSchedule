using System;
using System.Runtime.InteropServices;

namespace TimeScheduleAdmin
{
    /// <summary>Выбор существующей папки через современный системный диалог Windows.</summary>
    public static class MaintenanceFolderDialog
    {
        /// <summary>CLSID стандартного диалога открытия Windows.</summary>
        private static readonly Guid FileOpenDialogClass = new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
        /// <summary>HRESULT отмены пользователем, не являющийся ошибкой.</summary>
        private const int Cancelled = unchecked((int)0x800704C7);
        /// <summary>Формат абсолютного файлового пути выбранного элемента.</summary>
        private const uint FileSystemPath = 0x80058000;

        /// <summary>Флаги IFileDialog для выбора одной папки без изменения рабочего каталога.</summary>
        [Flags]
        private enum FileDialogOptions : uint
        {
            /// <summary>Не изменять рабочий каталог процесса.</summary>
            NoChangeDirectory = 0x8,
            /// <summary>Выбирать папки, а не файлы.</summary>
            PickFolders = 0x20,
            /// <summary>Возвращать только элементы с файловым путём.</summary>
            ForceFileSystem = 0x40,
            /// <summary>Множественный выбор; отключается для однозначной области обслуживания.</summary>
            AllowMultiSelect = 0x200,
            /// <summary>Путь обязан существовать.</summary>
            PathMustExist = 0x800,
            /// <summary>Выбираемый элемент обязан существовать.</summary>
            FileMustExist = 0x1000
        }

        /// <summary>Открывает диалог на UI-потоке; отмена не меняет прежний путь и состояние метки.</summary>
        /// <param name="owner">Дескриптор окна утилиты.</param>
        /// <param name="title">Подсказка о требуемой папке.</param>
        /// <param name="initialFolder">Текущий введённый путь, если он доступен.</param>
        /// <param name="warning">Диагностика невозможности открыть начальную папку, не блокирующая выбор другой.</param>
        /// <returns>Файловый путь выбранной папки либо null при отмене.</returns>
        public static string Select(IntPtr owner, string title, string initialFolder, out string warning)
        {
            warning = null;
            object instance = Activator.CreateInstance(Type.GetTypeFromCLSID(FileOpenDialogClass));
            try
            {
                var dialog = (IFileDialog)instance;
                FileDialogOptions options;
                dialog.GetOptions(out options);
                dialog.SetOptions((options | FileDialogOptions.PickFolders | FileDialogOptions.ForceFileSystem |
                    FileDialogOptions.PathMustExist | FileDialogOptions.FileMustExist | FileDialogOptions.NoChangeDirectory) & ~FileDialogOptions.AllowMultiSelect);
                dialog.SetTitle(title);
                dialog.SetOkButtonLabel("Выбрать папку");
                warning = SetInitialFolder(dialog, initialFolder);
                int result = dialog.Show(owner);
                if (result == Cancelled) return null;
                Marshal.ThrowExceptionForHR(result);
                return ReadSelectedPath(dialog);
            }
            finally { Marshal.ReleaseComObject(instance); }
        }

        /// <summary>Предлагает текущую папку при повторном открытии, сохраняя возможность выбрать другой путь при её недоступности.</summary>
        /// <param name="dialog">Текущая сессия системного диалога.</param>
        /// <param name="path">Путь из поля утилиты.</param>
        /// <returns>Сообщение о недоступности начальной папки либо null.</returns>
        private static string SetInitialFolder(IFileDialog dialog, string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return null;
            IShellItem item = null;
            try
            {
                Guid interfaceId = typeof(IShellItem).GUID;
                int result = SHCreateItemFromParsingName(path.Trim(), IntPtr.Zero, ref interfaceId, out item);
                if (result >= 0) result = dialog.SetFolder(item);
                return result < 0
                    ? "Не удалось открыть начальную папку: " + path + Environment.NewLine +
                        Marshal.GetExceptionForHR(result)
                    : null;
            }
            finally { if (item != null) Marshal.ReleaseComObject(item); }
        }

        /// <summary>Получает выбранный абсолютный путь и освобождает выделенную Shell память.</summary>
        /// <param name="dialog">Успешно завершённый системный диалог.</param>
        private static string ReadSelectedPath(IFileDialog dialog)
        {
            IShellItem item = null;
            IntPtr name = IntPtr.Zero;
            try
            {
                dialog.GetResult(out item);
                item.GetDisplayName(FileSystemPath, out name);
                string path = Marshal.PtrToStringUni(name);
                if (String.IsNullOrWhiteSpace(path))
                    throw new InvalidOperationException("Системный диалог не вернул путь к папке.");
                return path;
            }
            finally
            {
                if (name != IntPtr.Zero) Marshal.FreeCoTaskMem(name);
                if (item != null) Marshal.ReleaseComObject(item);
            }
        }

        /// <summary>Создаёт Shell-элемент из файлового пути для начального положения диалога.</summary>
        /// <param name="path">Абсолютный путь начальной папки.</param>
        /// <param name="bindContext">Необязательный контекст связывания Shell.</param>
        /// <param name="interfaceId">Идентификатор запрошенного интерфейса.</param>
        /// <param name="item">Полученный Shell-элемент.</param>
        /// <returns>Системный HRESULT.</returns>
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHCreateItemFromParsingName([MarshalAs(UnmanagedType.LPWStr)] string path,
            IntPtr bindContext, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        /// <summary>Первые методы IFileDialog в точном порядке ABI; неиспользуемые слоты сохранены до GetResult.</summary>
        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            /// <summary>Показывает модальный диалог; код отмены возвращается явно.</summary>
            [PreserveSig] int Show(IntPtr owner);
            /// <summary>Слот установки типов файлов (режим выбора папки не использует).</summary>
            void SetFileTypes(uint count, IntPtr filter);
            /// <summary>Слот установки индекса типа файлов.</summary>
            void SetFileTypeIndex(uint index);
            /// <summary>Слот получения индекса типа файлов.</summary>
            void GetFileTypeIndex(out uint index);
            /// <summary>Слот регистрации обработчика событий.</summary>
            void Advise(IntPtr events, out uint cookie);
            /// <summary>Слот снятия регистрации обработчика.</summary>
            void Unadvise(uint cookie);
            /// <summary>Устанавливает параметры диалога.</summary>
            void SetOptions(FileDialogOptions options);
            /// <summary>Читает штатные параметры перед изменением.</summary>
            void GetOptions(out FileDialogOptions options);
            /// <summary>Слот назначения папки по умолчанию.</summary>
            void SetDefaultFolder(IShellItem item);
            /// <summary>Задаёт начальную папку.</summary>
            [PreserveSig] int SetFolder(IShellItem item);
            /// <summary>Слот получения открытой папки.</summary>
            void GetFolder(out IShellItem item);
            /// <summary>Слот получения текущего выбора.</summary>
            void GetCurrentSelection(out IShellItem item);
            /// <summary>Слот задания текста имени.</summary>
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            /// <summary>Слот чтения текста имени.</summary>
            void GetFileName(out IntPtr name);
            /// <summary>Задаёт заголовок окна.</summary>
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            /// <summary>Задаёт подпись кнопки подтверждения.</summary>
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            /// <summary>Слот подписи поля имени.</summary>
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            /// <summary>Возвращает окончательно выбранный элемент.</summary>
            void GetResult(out IShellItem item);
        }

        /// <summary>Первые методы IShellItem до получения файлового пути включительно.</summary>
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            /// <summary>Слот получения связанного обработчика.</summary>
            void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid interfaceId, out IntPtr result);
            /// <summary>Слот получения родительского элемента.</summary>
            void GetParent(out IShellItem parent);
            /// <summary>Возвращает строку в памяти, выделенной COM.</summary>
            void GetDisplayName(uint format, out IntPtr name);
        }
    }
}
