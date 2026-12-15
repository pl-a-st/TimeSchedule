using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using Syroot.Windows.IO;


namespace time_schedule
{

    public class Dals
    {
        public static string ProjectFolderPath { get; private set; }
        /// <summary>Личный выбор проекта для данной установки Windows-пользователя.</summary>
        internal static string ProjectSelectionFile => PersonalPreferenceFiles.ProjectSelectionPath(AppDomain.CurrentDomain.BaseDirectory);
        /// <summary>Прежний общий файл читается только как исходный выбор при отсутствии личного.</summary>
        internal static string LegacyProjectSelectionFile => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Constants.PROJECT_FILE_NAME);
        /// <summary>Первоначальный выбор требует публикации только после успешной загрузки календаря.</summary>
        internal static bool ProjectSelectionNeedsRemember { get; private set; }
        /// <summary>Исходное имя выбранного каталога для совместимости имён локальных настроек.</summary>
        public static string ProjectSelectionPath { get; private set; }

        /// <summary>Нормализует относительные пути конфигурации относительно действительной установки.</summary>
        public static void SetProjectFolderPath(string projectFolder)
        {
            string selection = string.IsNullOrWhiteSpace(projectFolder) ? "Проект" : projectFolder;
            string resolved = ResolveProjectFolder(selection);
            ProjectSelectionPath = selection;
            ProjectFolderPath = resolved;
        }

        /// <summary>Разрешает прежний относительный путь проекта относительно расположения EXE.</summary>
        internal static string ResolveProjectFolder(string folder, string installation = null)
        {
            if (string.IsNullOrWhiteSpace(folder)) folder = "Проект";
            return Path.GetFullPath(Path.IsPathRooted(folder) ? folder :
                Path.Combine(installation ?? AppDomain.CurrentDomain.BaseDirectory, folder));
        }

        /// <summary>Восстанавливает личный выбор; впервые использует прежний PROJECT.txt, не изменяя его.</summary>
        /// <returns>False при отмене выбора вместо недоступной ранее выбранной папки.</returns>
        internal static bool LoadProjectFolder()
        {
            string[] personal = PersonalPreferenceFiles.Read(ProjectSelectionFile);
            string[] legacy = personal == null ? PersonalPreferenceFiles.Read(LegacyProjectSelectionFile) : null;
            string folder = (personal ?? legacy)?.FirstOrDefault();
            if (personal == null && string.IsNullOrWhiteSpace(folder))
            {
                folder = "Проект";
                string initial = ResolveProjectFolder(folder);
                Maintenance.CheckAdmission(null);
                Directory.CreateDirectory(initial);
            }
            else if (!ExistingProjectFolder(folder))
            {
                if (ThemedMessageBox.Show("Ранее выбранная папка проекта недоступна:\n" + folder +
                    "\n\nВыбрать другой каталог? Исходный выбор будет сохранён при отмене.",
                    "Выбор проекта", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return false;
                folder = ChooseDirectory("Выберите папку проекта", null);
                if (folder == null) return false;
            }
            SetProjectFolderPath(folder);
            ProjectSelectionNeedsRemember = personal == null || !string.Equals(personal.FirstOrDefault(), folder, StringComparison.Ordinal);
            return true;
        }

        /// <summary>Проверяет существование сохранённого пути, не создавая пропавший каталог вместо рабочего проекта.</summary>
        private static bool ExistingProjectFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return false;
            try { return Directory.Exists(ResolveProjectFolder(folder)); }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            { Trace.WriteLine("TimeSchedule saved project unavailable: " + ex); return false; }
        }

        /// <summary>Выбирает каталог для переключения; отмена не меняет ни активный проект, ни сохранённый путь.</summary>
        /// <param name="operation">Именованный проект, непосредственный выбор каталога или создание.</param>
        /// <returns>Выбранная строка пути или null при отмене.</returns>
        internal static string ChooseProjectFolder(Statuses.WorkWithProject operation)
        {
            string folder;
            if (operation == Statuses.WorkWithProject.LoadProject)
            {
                using (var dialog = new fmMainPathChoise())
                {
                    dialog.ShowDialog(Form.ActiveForm);
                    if (dialog.ChoiceIsMade != ChoiceIsMade.yes) return null;
                    folder = dialog.SetTBxAddress().Text;
                }
            }
            else
            {
                bool create = operation == Statuses.WorkWithProject.NewProject;
                folder = ChooseDirectory(create ? "Выберите папку для создания проекта" : "Выберите папку проекта", ProjectFolderPath);
                if (folder == null) return null;
                if (create)
                {
                    folder = Path.Combine(folder, "Проект");
                    Maintenance.CheckAdmission(null);
                    Directory.CreateDirectory(folder);
                }
            }
            if (!ExistingProjectFolder(folder))
                throw new DirectoryNotFoundException("Папка выбранного проекта не найдена или недоступна: " + folder);
            string resolved = ResolveProjectFolder(folder);
            Maintenance.CheckSelection(resolved);
            if (operation != Statuses.WorkWithProject.NewProject && !TaskStore.HasTaskData(Path.Combine(resolved, Constants.TASKS_BIN)) &&
                !FolderChoicePreferences.SamePath(resolved, ProjectFolderPath) &&
                ThemedMessageBox.Show("В выбранной папке не обнаружено данных задач. Открыть её как пустой проект?",
                    "Выбор проекта", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return null;
            return folder;
        }

        /// <summary>Использует общий файловый диалог вместо системного проводника и сохраняет владельца модальности.</summary>
        private static string ChooseDirectory(string title, string initial)
        {
            using (var dialog = new fmFolderChoice { Text = title, InitialDirectory = initial })
            {
                Form owner = Form.ActiveForm;
                var result = owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
                return result == DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        /// <summary>Запоминает действующий выбор после успешного открытия; общий PROJECT.txt не изменяется.</summary>
        internal static void RememberProjectSelection()
        {
            PersonalPreferenceFiles.Write(ProjectSelectionFile, new[] { ProjectSelectionPath });
            ProjectSelectionNeedsRemember = false;
        }

        public static void WriteStringToFile(string fileName, string stringForWrite)
        {
            try
            {
                StreamWriter streamWriter = new StreamWriter(fileName, true);
                streamWriter.WriteLine(stringForWrite);
                streamWriter.Close();
            }
            catch
            {

            }
        }
        public static void WriteListtFileAppend(string fileName, List<string> listForWrite)
        {
            try
            {
                StreamWriter streamWriter = new StreamWriter(fileName, false);
                foreach (string stringForWrite in listForWrite)
                {
                    streamWriter.WriteLine(stringForWrite);
                }
                streamWriter.Close();
            }
            catch
            {
                ThemedMessageBox.Show("Не удалось произвести запись в файл: " + fileName);
            }
        }
        public static void WriteObjectToFile(string fileName, List<string> listForWrite)
        {
            fileName = TakeMainPathFile(fileName);
            WriteListtFileAppend(fileName, listForWrite);
        }
        /// <summary>Записывает прочие файлы; обход согласованного Tasks.bin запрещён.</summary>
        public static MethodResultStatus WriteObjectToMainPathFile<Type>(string fileName, Type serObject)
        {
            if (fileName == Constants.TASKS_BIN || fileName == Constants.PERSONS_BIN)
                throw new InvalidOperationException("Для Tasks.bin и Persons.bin обязателен TaskStore.");
            try
            {
                Maintenance.CheckAdmission(ProjectFolderPath);
                string target = TakeMainPathFile(fileName);
                if (fileName == Constants.HOLYDAYS_BIN || fileName == Constants.PROJECTS_LIST)
                    return TaskStore.WriteProjectSettings(TakeMainPathFile(Constants.TASKS_BIN),
                        () => binWriteObjectToFile(serObject, target));
                return binWriteObjectToFile(serObject, target);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Trace.WriteLine("TimeSchedule auxiliary save rejected: " + ex);
                ThemedMessageBox.Show("Не удалось сохранить изменения: " + ex.Message);
                return MethodResultStatus.Fault;
            }
        }
        /// <summary>
        /// Создаёт резервную копию; для задач читает только опубликованное состояние через TaskStore,
        /// для вспомогательных файлов сохраняет прежний механизм сериализации.
        /// </summary>
        public static void WriteObjectToBackUpPathFile<Type>(string DirectoryName, Type serObject)
        {
            if (DirectoryName == Constants.TASKS_BIN)
            {
                TaskStore.CreateBackup(TakeMainPathFile(Constants.TASKS_BIN));
                return;
            }
            try { Maintenance.CheckAdmission(ProjectFolderPath); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Trace.WriteLine("TimeSchedule backup rejected: " + ex);
                return;
            }
            string fileNameToSave = TakeBackUpPathFile(DirectoryName);
            binWriteObjectToFile(serObject, fileNameToSave);
            while (new DirectoryInfo(TakeBackUpPathDirectory(DirectoryName)).GetFileSystemInfos().Length > Constants.MAX_BACKUP_FILESES)
            {
                FileSystemInfo fileToDelete = new DirectoryInfo(TakeBackUpPathDirectory(DirectoryName)).GetFileSystemInfos().OrderBy(fi => fi.CreationTime).First();
                fileToDelete?.Delete();
            }
        }
        public static void WriteObjectToUserPathFile<Type>(string fileName, Type serObject)
        {
            fileName = TakeUserPath(fileName);
            binWriteObjectToFile(serObject, fileName);
        }
        /// <summary>Формирует адрес файла активного проекта без создания отсутствующей рабочей директории.</summary>
        public static string TakeMainPathFile(string fileName)
        {
            if (string.IsNullOrEmpty(ProjectFolderPath)) SetProjectFolderPath("Проект");
            return Path.Combine(ProjectFolderPath, fileName);
        }
        public static string TakeBackUpPathFile(string fileNameToBuckUp)
        {
            if (ProjectFolderPath == null || ProjectFolderPath == string.Empty)
                ProjectFolderPath = "Проект";
            if (!Directory.Exists(ProjectFolderPath + "\\BackUp\\" + fileNameToBuckUp))
            {
                Directory.CreateDirectory(ProjectFolderPath + "\\BackUp\\" + fileNameToBuckUp);
            }
            fileNameToBuckUp = ProjectFolderPath + "\\BackUp\\" + fileNameToBuckUp + "\\" + DateTime.Now.ToString("G").Replace(':', '_') + ' ' + Environment.UserName;
            return fileNameToBuckUp;
        }
        public static string TakeBackUpPathDirectory(string fileName)
        {
            string directory;
            if (ProjectFolderPath == null || ProjectFolderPath == string.Empty)
                ProjectFolderPath = "Проект";
            if (!Directory.Exists(ProjectFolderPath + "\\BackUp\\" + fileName))
            {
                Directory.CreateDirectory(ProjectFolderPath + "\\BackUp\\" + fileName);
            }
            directory = ProjectFolderPath + "\\BackUp\\" + fileName;
            return directory;
        }
        public static string TakeUserPath(string fileName)
        {
            string path = Environment.GetFolderPath(Environment.SpecialFolder.Personal) + "\\Time schedule\\";
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
            return path + fileName;
        }
        /// <summary>Записывает вспомогательные бинарные файлы, но не Tasks.bin.</summary>
        public static MethodResultStatus binWriteObjectToFile<Type>(Type serObject, string fileName)
        {
            if (string.Equals(Path.GetFileName(fileName), Constants.TASKS_BIN, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(fileName), Constants.PERSONS_BIN, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Прямая запись Tasks.bin/Persons.bin запрещена; используйте TaskStore.");
            try
            {
                BinaryFormatter bf = new BinaryFormatter();
                using (FileStream stream = new FileStream(fileName, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                {
                    bf.Serialize(stream, serObject);
                }
                return MethodResultStatus.Ok;
            }
            catch
            {
            }
            //MessageBox.Show("Не удалось произвести запись в файл: " + fileName);
            return MethodResultStatus.Fault;
        }
        public static List<string> ReadListFromFile(string fileName)
        {
            List<string> listFromFile = new List<string>();
            if (File.Exists(fileName))
            {
                StreamReader streamReader = new StreamReader(fileName);
                while (!streamReader.EndOfStream)
                {
                    string stringToWrite = streamReader.ReadLine();
                    if (stringToWrite != "")
                        listFromFile.Add(stringToWrite);
                }
                streamReader.Close();
            }
            else
            {
                MessageAboutProblem(fileName);
            }
            return listFromFile;
        }
        public static Type binReadMainPathFileToObject<Type>(Type serObject, string fileName)
        {
            return binReadFileToObject(serObject, Dals.TakeMainPathFile(fileName));
        }
        public static Type binReadUserPathFileToObject<Type>(Type serObject, string fileName)
        {
            return binReadFileToObject(serObject, Dals.TakeUserPath(fileName));
        }
        /// <summary>Читает прочие файлы и согласованный Tasks.bin без возврата устаревших данных при ошибке.</summary>
        public static Type binReadFileToObject<Type>(Type serObject, string fullPathFileName)
        {
            if (string.Equals(Path.GetFileName(fullPathFileName), Constants.TASKS_BIN, StringComparison.OrdinalIgnoreCase))
                return (Type)(object)TaskStore.Read(fullPathFileName);
            BinaryFormatter bf = new BinaryFormatter();
            //serObject = default(Type);
            for (int i = 0; i < Constants.COUNT_OF_TRIES; i++)
            {
                try
                {
                    using (FileStream stream = new FileStream(fullPathFileName, FileMode.Open))
                    {
                        serObject = (Type)bf.Deserialize(stream);
                    }
                    return serObject;
                }
                catch
                {
                    System.Threading.Thread.Sleep(100);
                }
            }
            MessageAboutProblem(fullPathFileName);
            return serObject;
        }
        /// <summary>Читает Tasks.bin под общим файловым протоколом, сохраняя статус результата.</summary>
        public static (Type, Result) GetObjectFromFile<Type>(Type serObject, string fullPathFileName)
        {
            if (string.Equals(Path.GetFileName(fullPathFileName), Constants.TASKS_BIN, StringComparison.OrdinalIgnoreCase))
            {
                try { return ((Type)(object)TaskStore.Read(fullPathFileName), Result.Sucess); }
                catch (IOException) { return (serObject, Result.Error); }
                catch (System.Runtime.Serialization.SerializationException) { return (serObject, Result.Error); }
            }
            BinaryFormatter bf = new BinaryFormatter();
            for (int i = 0; i < Constants.COUNT_OF_TRIES; i++)
            {
                try
                {
                    using (FileStream stream = new FileStream(fullPathFileName, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        serObject = (Type)bf.Deserialize(stream);
                    }
                    return (serObject, Result.Sucess);
                }
                catch (Exception ex)
                {
                    System.Threading.Thread.Sleep(100);
                }
            }
            return (serObject, Result.Error);
        }
        private static void MessageAboutProblem(string fileName)
        {
            if (fileName.Contains(Constants.PERSONS) ||
                fileName.Contains(Constants.PERSONS_BIN))
            {
                ThemedMessageBox.Show("В текущем проекте не создано ни одного исполнителя!", "");
                return;
            }
            if (fileName.Contains(Constants.TASKS) ||
                fileName.Contains(Constants.TASKS_BIN))
            {
                ThemedMessageBox.Show("Не удалось зачитать задачи!", "");
                return;
            }
            if (fileName.Contains(Constants.HOLYDAYS) ||
                fileName.Contains(Constants.HOLYDAYS_BIN))
            {
                ThemedMessageBox.Show("В текущем проекте не занесены праздничные дни!", "");
                return;
            }
            ThemedMessageBox.Show("Не удалось зачитать файл " + fileName, "");
        }

        public static List<string> ReadListFromFile(string fileName, string textForError)
        {
            List<string> listFromFile = new List<string>();
            if (File.Exists(fileName))
            {
                StreamReader streamReader = new StreamReader(fileName);
                while (!streamReader.EndOfStream)
                {
                    string stringToWrite = streamReader.ReadLine();
                    if (stringToWrite != "")
                        listFromFile.Add(stringToWrite);
                }
                streamReader.Close();
            }
            else
            {
                ThemedMessageBox.Show(textForError);
            }
            return listFromFile;
        }
        public static List<string> ReadListFromMainPathFile(string fileName)
        {
            if (ProjectFolderPath != null && ProjectFolderPath != string.Empty)
                fileName = ProjectFolderPath + "\\" + fileName;
            return ReadListFromFile(fileName);
        }
        /// <summary>Выгружает задачи в копию шаблона средствами Open XML, не запуская Excel.</summary>
        /// <param name="pathFileToSave">Целевой путь книги.</param>
        /// <param name="listTasks">Отмеченные задачи.</param>
        public static void ExelWriteListTasks(string pathFileToSave, ListTasks listTasks) =>
            ExelWriteListTasks(pathFileToSave, listTasks, false);

        /// <summary>Выгружает задачи с явным разрешением замены существующего результата.</summary>
        /// <param name="pathFileToSave">Целевой путь книги.</param>
        /// <param name="listTasks">Отмеченные задачи.</param>
        /// <param name="overwrite">Явное подтверждение замены результата.</param>
        internal static void ExelWriteListTasks(string pathFileToSave, ListTasks listTasks, bool overwrite) =>
            ExelWriteListTasks(pathFileToSave, listTasks, overwrite, null);
        /// <summary>Публикует ранее проверенный план сопоставления в штатную книгу XLSM.</summary>
        internal static void ExelWriteListTasks(string pathFileToSave, ListTasks listTasks, bool overwrite, ExcelExportPlan plan) =>
            ExcelTaskExport.Write(pathFileToSave, Path.Combine(ProjectFolderPath, "шаблон.xlsm"), listTasks, overwrite, plan);

        /// <summary>Обновляет список из целого снимка; прежний список сохраняется при ошибке чтения.</summary>
        public static void ReloadListTaskToSave()
        {
            string fullFileName = Dals.TakeMainPathFile(Constants.TASKS_BIN);
            if (TaskStore.HasTaskData(fullFileName))
                Program.ListTasksAllPersonToSave = TaskStore.Read(fullFileName);
            else
            {
                var legacy = new ListTasks();
                legacy.SetTasksFromList(Dals.ReadListFromMainPathFile(Constants.TASKS));
                Program.ListTasksAllPersonToSave = legacy;
            }
        }
    }
}
