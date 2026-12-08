using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Проверка постоянных меток установки и хранилища, без зависимости от данных календаря.</summary>
    internal static class Maintenance
    {
        /// <summary>Защищённый ACL каталог рядом с EXE или Tasks.compact.</summary>
        internal const string StateDirectory = "TimeSchedule.Maintenance";
        /// <summary>Метка обслуживания установки.</summary>
        internal const string InstallationMarker = "installation.flag";
        /// <summary>Метка обслуживания хранилища.</summary>
        internal const string StorageMarker = "storage.flag";

        /// <summary>Флаг необратимого завершения текущего сеанса.</summary>
        private static int shutdown;
        /// <summary>Включает проверку в обычном приложении, а не в изолированных тестах модели.</summary>
        private static bool enabled;
        /// <summary>Состояние текущего сеанса.</summary>
        internal static bool ShutdownRequested => Volatile.Read(ref shutdown) != 0;

        /// <summary>Проверяет установленную метку, отличая отсутствие файла от отказа доступа.</summary>
        /// <param name="directory">Корневой каталог соответствующей области.</param>
        /// <param name="marker">Имя метки в защищённом каталоге.</param>
        private static bool MarkerExists(string directory, string marker)
        {
            directory = Path.GetFullPath(directory);
            string state = Path.Combine(directory, StateDirectory);
            try { File.GetAttributes(state); }
            catch (DirectoryNotFoundException) { CheckDirectoryAccess(directory); return false; }
            catch (FileNotFoundException) { CheckDirectoryAccess(directory); return false; }
            try { File.GetAttributes(Path.Combine(state, marker)); return true; }
            catch (FileNotFoundException) { File.GetAttributes(state); return false; }
        }

        /// <summary>Проверяет доступ к каталогу, в том числе к корню UNC-ресурса, не перечисляя всё содержимое.</summary>
        private static void CheckDirectoryAccess(string directory)
        {
            using (var items = Directory.EnumerateFileSystemEntries(directory).GetEnumerator())
                items.MoveNext();
        }

        /// <summary>Проверяет установку и, если задан, конкретный каталог задач.</summary>
        private static bool IsMarked(string folder)
        {
            return MarkerExists(AppDomain.CurrentDomain.BaseDirectory, InstallationMarker) ||
                (!string.IsNullOrWhiteSpace(folder) && MarkerExists(folder, StorageMarker));
        }

        /// <summary>Запрещает запуск до создания формы; отказ проверки также блокирует запуск.</summary>
        /// <param name="folder">Хранилище или null для проверки только установки.</param>
        internal static bool Start(string folder = null)
        {
            enabled = true;
            try
            {
                if (!IsMarked(folder)) return true;
                Notify("TimeSchedule закрыт: выполняется техническое обслуживание.");
            }
            catch (Exception ex) when (IsCheckError(ex))
            {
                Log(ex);
                Notify("Не удалось проверить режим обслуживания TimeSchedule. Повторите запуск после восстановления доступа.");
            }
            return false;
        }

        /// <summary>Проверяет новый выбор до изменения PROJECT.txt; не закрывает текущий сеанс из-за чужого хранилища.</summary>
        /// <param name="folder">Физический путь нового хранилища.</param>
        internal static void CheckSelection(string folder)
        {
            if (!enabled) return;
            CheckAdmission(null);
            if (MarkerExists(folder, StorageMarker))
                throw new IOException("Выбранное хранилище находится на обслуживании.");
        }

        /// <summary>Допускает новую операцию только после актуальной проверки. Уже допущенная публикация не прерывается.</summary>
        /// <param name="folder">Каталог операции; null — только установка.</param>
        internal static void CheckAdmission(string folder)
        {
            if (!enabled) return;
            if (ShutdownRequested) throw new IOException("TimeSchedule завершает работу для обслуживания.");
            try
            {
                if (!IsMarked(folder)) return;
                Interlocked.Exchange(ref shutdown, 1);
                throw new IOException("TimeSchedule завершает работу для обслуживания.");
            }
            catch (Exception ex) when (IsCheckError(ex))
            {
                Log(ex);
                throw;
            }
        }

        /// <summary>Контролирует состояние каждые семь секунд, не ожидая сеть в UI-потоке.</summary>
        /// <param name="main">Главная форма с обычным UI-циклом.</param>
        internal static void Monitor(Form main)
        {
            var timer = new System.Windows.Forms.Timer { Interval = 7000 };
            bool checking = false;
            timer.Tick += async (sender, args) =>
            {
                if (ShutdownRequested)
                {
                    CloseSession();
                    return;
                }
                if (checking) return;
                checking = true;
                try
                {
                    string folder = Dals.ProjectFolderPath;
                    Scope scope = await System.Threading.Tasks.Task.Run(() => Poll(folder));
                    if (scope == Scope.Installation || (scope == Scope.Storage &&
                        string.Equals(folder, Dals.ProjectFolderPath, StringComparison.OrdinalIgnoreCase)))
                        Interlocked.Exchange(ref shutdown, 1);
                    if (!main.IsDisposed && ShutdownRequested) CloseSession();
                }
                finally { checking = false; }
            };
            main.FormClosed += (sender, args) =>
            {
                timer.Dispose();
                if (ShutdownRequested)
                    Notify("TimeSchedule завершил работу в связи с техническим обслуживанием.");
            };
            timer.Start();
        }

        /// <summary>Закрывает собственные нативные модальные окна, затем штатно завершает WinForms.</summary>
        private static void CloseSession()
        {
            bool nativeDialog = false;
            EnumThreadWindows(GetCurrentThreadId(), (window, parameter) =>
            {
                var name = new StringBuilder(64);
                GetClassName(window, name, name.Capacity);
                if (name.ToString() == "#32770" && IsWindowVisible(window))
                {
                    nativeDialog = true;
                    if (!PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero))
                        Trace.WriteLine("TimeSchedule maintenance: native dialog close not posted.");
                }
                return true;
            }, IntPtr.Zero);
            if (!nativeDialog) Application.Exit();
        }

        /// <summary>Обходит только окна текущего UI-потока.</summary>
        private delegate bool WindowCallback(IntPtr window, IntPtr parameter);
        /// <summary>Перечисляет окна UI-потока, включая нативные диалоги.</summary>
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint threadId, WindowCallback callback, IntPtr parameter);
        /// <summary>Получает идентификатор текущего UI-потока.</summary>
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        /// <summary>Определяет класс системного окна.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
        /// <summary>Проверяет видимость нативного окна.</summary>
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        /// <summary>Отправляет асинхронное штатное закрытие.</summary>
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        /// <summary>Сообщает об ошибке до создания главной формы, не удерживая EXE.</summary>
        /// <param name="ex">Первичная диагностическая причина.</param>
        internal static void ReportStartupFailure(Exception ex)
        {
            Log(ex);
            Notify("Не удалось открыть TimeSchedule: " + ex.Message);
        }

        /// <summary>Обнаруженная область обслуживания; None не означает успешность проверки при сетевом отказе.</summary>
        private enum Scope { None, Installation, Storage }

        /// <summary>Проверяет обе области независимо; отказ одной проверки не скрывает метку другой.</summary>
        /// <param name="folder">Снимок активного хранилища на момент начала проверки.</param>
        private static Scope Poll(string folder)
        {
            try
            {
                if (MarkerExists(AppDomain.CurrentDomain.BaseDirectory, InstallationMarker))
                    return Scope.Installation;
            }
            catch (Exception ex) when (IsCheckError(ex)) { Log(ex); }
            try
            {
                if (!string.IsNullOrWhiteSpace(folder) && MarkerExists(folder, StorageMarker))
                    return Scope.Storage;
            }
            catch (Exception ex) when (IsCheckError(ex)) { Log(ex); }
            return Scope.None;
        }

        /// <summary>Ошибки проверки пути, доступа и сети.</summary>
        private static bool IsCheckError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is ArgumentException || ex is System.Security.SecurityException;

        /// <summary>Диагностика не удерживает общие файлы и не препятствует завершению.</summary>
        private static void Log(Exception ex)
        {
            Trace.WriteLine("TimeSchedule maintenance: " + ex);
            try
            {
                using (var process = Process.GetCurrentProcess())
                    File.AppendAllText(Path.Combine(Path.GetTempPath(), "TimeSchedule-maintenance-" +
                        process.Id + ".log"), DateTime.Now.ToString("O") + " " + ex + Environment.NewLine,
                        new UTF8Encoding(true));
            }
            catch (Exception logError) when (IsCheckError(logError)) { Trace.WriteLine(logError); }
        }

        /// <summary>Отдельный системный процесс показывает сообщение после выхода TimeSchedule.</summary>
        private static void Notify(string message)
        {
            try
            {
                string script = "Add-Type -AssemblyName System.Windows.Forms; " +
                    "[void][System.Windows.Forms.MessageBox]::Show('" + message.Replace("'", "''") +
                    "','TimeSchedule')";
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                    @"WindowsPowerShell\v1.0\powershell.exe");
                using (Process process = Process.Start(new ProcessStartInfo(path,
                    "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " +
                    Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() })) { }
            }
            catch (Exception ex) when (IsCheckError(ex) || ex is System.ComponentModel.Win32Exception ||
                ex is InvalidOperationException) { Log(ex); }
        }
    }
}
