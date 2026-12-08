using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace time_schedule
{
    /// <summary>Локальная диагностика отказов импорта, доступная и без --timing в Release.</summary>
    internal static class BatchImportDiagnostics
    {
        /// <summary>Путь журнала текущего процесса, вне общей папки и без записи содержимого книги.</summary>
        private static string LogPath
        {
            get
            {
                using (var process = Process.GetCurrentProcess())
                    return Path.Combine(Path.GetTempPath(), "TimeSchedule-ExcelImport-" + process.Id + ".log");
            }
        }

        /// <summary>Сохраняет техническую причину и, для неясной публикации, номера для последующей сверки.</summary>
        internal static void Write(string message, Exception error)
        {
            Trace.WriteLine(message + ": " + error);
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("O") + " " + message +
                Environment.NewLine + error + Environment.NewLine, new UTF8Encoding(true)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is System.Security.SecurityException || ex is ArgumentException)
            { Trace.WriteLine("TimeSchedule Excel import diagnostics: " + ex); }
        }
    }
}
