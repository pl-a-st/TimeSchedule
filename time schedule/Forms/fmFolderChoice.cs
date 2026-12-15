using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using ThreadTask = System.Threading.Tasks.Task;

namespace time_schedule
{
    /// <summary>Тематический модальный диалог выбора существующего каталога с навигацией по файловой системе.</summary>
    public partial class fmFolderChoice : UnifiedWindowForm
    {
        /// <summary>Определяет изменение истории только после успешного открытия каталога.</summary>
        private enum NavigationMode { New, Back, Forward, Refresh }

        /// <summary>Элементы панели быстрого доступа, не зависящие от отображаемого имени.</summary>
        private sealed class FolderPlace
        {
            /// <summary>Имя места в списке.</summary>
            private readonly string name;
            /// <summary>Полный путь к месту.</summary>
            internal string Path { get; }
            /// <summary>Связывает понятное имя места с его файловым адресом.</summary>
            internal FolderPlace(string name, string path) { this.name = name; Path = path; }
            /// <summary>Возвращает подпись для штатного ListBox.</summary>
            public override string ToString() { return name; }
        }

        /// <summary>Общая таблица, создаваемая после установки режима выбора.</summary>
        private FolderChoiceTable folderTable;
        /// <summary>Персональные избранные и последние подтверждённые папки.</summary>
        private string[] favorites = Array.Empty<string>(), recent = Array.Empty<string>();
        /// <summary>Исключает сохранение при первоначальном восстановлении отметки скрытых объектов.</summary>
        private bool preferencesLoaded;
        /// <summary>Меню перехода к каждому сегменту текущего абсолютного адреса.</summary>
        private ContextMenuStrip pathSegments;
        /// <summary>Меню действий для сохранённого расположения, включая недоступное.</summary>
        private ContextMenuStrip placeActions;
        /// <summary>Формат имени допускает выбор существующего результата, который будет проверен перед экспортом.</summary>
        internal bool AllowExistingFile { get; set; }
        /// <summary>Подтверждённый итоговый путь нового файла, без фактической записи.</summary>
        internal string SelectedFilePath { get; private set; }
        /// <summary>Выбор существующего файла без ввода имени.</summary>
        private bool OpenFileMode => FilePattern != null && FileNameFor == null;
        /// <summary>Отображение файлов с вводом имени результата.</summary>
        private bool SaveFileMode => FilePattern != null && FileNameFor != null;

        /// <summary>Маски отображаемых файлов через точку с запятой; null оставляет выбор папки.</summary>
        internal string FilePattern { get; set; }
        /// <summary>Начальное имя при выборе адреса новой копии.</summary>
        internal string InitialName { get; set; }
        /// <summary>Проверяет название и получает имя файла; null отключает ввод имени.</summary>
        internal Func<string, string> FileNameFor { get; set; }
        /// <summary>Подтверждённое имя новой записи.</summary>
        internal string SelectedName { get; private set; }

        /// <summary>История ранее открытых каталогов.</summary>
        private readonly Stack<string> backHistory = new Stack<string>();
        /// <summary>История каталогов, доступных при движении вперёд.</summary>
        private readonly Stack<string> forwardHistory = new Stack<string>();
        /// <summary>Последний успешно прочитанный каталог.</summary>
        private string currentFolder;
        /// <summary>Не допускает одновременных операций навигации и выбора.</summary>
        private bool busy;
        /// <summary>Начальный абсолютный или относительный путь; пустой означает папку пользователя.</summary>
        public string InitialDirectory { get; set; }
        /// <summary>Путь, подтверждённый пользователем; пустой до успешного выбора.</summary>
        public string SelectedPath { get; private set; } = string.Empty;

        /// <summary>Создаёт доступный в Designer диалог с общей темой TimeSchedule.</summary>
        public fmFolderChoice()
        {
            InitializeComponent();
            AcceptButton = btnSelect;
            CancelButton = btnCancel;
            pathSegments = new ContextMenuStrip();
            btnPathSegments.ContextMenuStrip = pathSegments;
            placeActions = new ContextMenuStrip();
            lstPlaces.MouseDown += ShowPlaceActions;
            Disposed += (s, e) => { pathSegments.Dispose(); placeActions.Dispose(); };
        }

        /// <summary>Заполняет быстрый доступ и открывает начальную папку после показа окна.</summary>
        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (IsDisposed || Disposing) return;
            ConfigureFileMode();
            CreateFolderTable();
            LoadPreferences();
            FillPlaces();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string initial = string.IsNullOrWhiteSpace(InitialDirectory) ? recent.FirstOrDefault() ?? home : InitialDirectory;
            if (string.IsNullOrWhiteSpace(initial)) initial = Environment.CurrentDirectory;
            if (!await NavigateAsync(initial, NavigationMode.New, true) && !IsDisposed && !Disposing &&
                !string.IsNullOrWhiteSpace(home) && !SamePath(initial, home))
                await NavigateAsync(home, NavigationMode.New, true);
        }

        /// <summary>Расширяет штатную компоновку только для запроса файла или нового имени.</summary>
        private void ConfigureFileMode()
        {
            if (OpenFileMode)
            {
                lblSelected.Text = "Выбранный файл";
                btnSelect.Text = "Открыть";
            }
            if (FileNameFor != null)
            {
                lstPlaces.Height -= 34;
                folderHost.Height -= 34;
                btnCurrentFolder.Top -= 34;
                lblStatus.Top -= 34;
                lblName.Visible = txtName.Visible = true;
                txtName.MaxLength = SaveFileMode ? 255 : 120;
                if (SaveFileMode) lblName.Text = "Имя файла";
                txtName.KeyPress += (sender, args) => { if (!char.IsControl(args.KeyChar) && Array.IndexOf(Path.GetInvalidFileNameChars(), args.KeyChar) >= 0) args.Handled = true; };
                txtName.Text = InitialName ?? "";
                btnSelect.Text = "Сохранить";
            }
        }

        /// <summary>Добавляет пользовательские папки, текущий проект и логические диски без чтения их содержимого.</summary>
        private void FillPlaces()
        {
            lstPlaces.BeginUpdate();
            try
            {
                lstPlaces.Items.Clear();
                AddPlace("Рабочий стол", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                AddPlace("Документы", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
                AddPlace("Папка пользователя", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                AddPlace("Текущий проект", Dals.ProjectFolderPath);
                foreach (string path in favorites) AddPlace("★ " + path, path);
                foreach (string path in recent) AddPlace("Недавняя · " + path, path);
                foreach (string drive in Directory.GetLogicalDrives()) AddPlace(drive, drive);
            }
            catch (Exception ex) when (IsFolderError(ex))
            {
                ReportFolderError("Не удалось получить список расположений", ex);
            }
            finally { lstPlaces.EndUpdate(); }
        }

        /// <summary>Добавляет доступное имя быстрого перехода без проверки существования на сетевом диске.</summary>
        private void AddPlace(string name, string path)
        {
            if (!string.IsNullOrWhiteSpace(path)) lstPlaces.Items.Add(new FolderPlace(name, path));
        }

        /// <summary>
        /// Читает подкаталоги и, в режиме открытия, подходящие файлы в фоновом потоке; историю и отображение меняет
        /// после успешного завершения. Закрытая форма не получает результатов.
        /// </summary>
        /// <param name="path">Запрошенный каталог.</param>
        /// <param name="mode">Операция навигации.</param>
        /// <param name="allowRelative">Разрешение исходного относительного пути проекта.</param>
        /// <param name="selectPath">Путь папки, которую следует выделить после загрузки.</param>
        /// <returns>Успешно ли открыт каталог.</returns>
        private async System.Threading.Tasks.Task<bool> NavigateAsync(string path, NavigationMode mode,
            bool allowRelative = false, string selectPath = null)
        {
            if (busy || IsDisposed || Disposing) return false;
            string pattern = FilePattern;
            SetBusy(true, "Открытие папки…");
            try
            {
                var result = await ThreadTask.Run(() =>
                {
                    string fullPath = NormalizePath(path, allowRelative);
                    return Tuple.Create(fullPath, IsDriveReady(fullPath) ? FolderChoiceEntry.Read(fullPath, pattern) : null);
                });
                if (IsDisposed || Disposing) return false;
                if (result.Item2 == null)
                {
                    lblStatus.Text = "Диск недоступен";
                    ReportUnavailableDrive(result.Item1);
                    return false;
                }
                bool sameFolder = SamePath(currentFolder, result.Item1);
                UpdateHistory(result.Item1, mode);
                currentFolder = result.Item1;
                txtAddress.Text = currentFolder;
                folderTable.ShowEntries(result.Item2, selectPath, sameFolder);
                UpdateFolderCount();
                return true;
            }
            catch (Exception ex) when (IsFolderError(ex))
            {
                if (!IsDisposed && !Disposing)
                {
                    ReportFolderError("Не удалось открыть папку", ex);
                    lblStatus.Text = "Папка не открыта";
                }
                else Trace.WriteLine("TimeSchedule folder navigation: " + ex);
                return false;
            }
            finally
            {
                if (!IsDisposed && !Disposing) SetBusy(false, null);
            }
        }

        /// <summary>Проверяет адрес и исключает неоднозначные пути наподобие C: или \folder.</summary>
        /// <param name="path">Введённый либо исходный файловый адрес.</param>
        /// <param name="allowRelative">Разрешает относительный путь существующего проекта.</param>
        /// <returns>Нормализованный абсолютный путь.</returns>
        private static string NormalizePath(string path, bool allowRelative)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Укажите путь к папке.");
            path = path.Trim().Trim('"');
            if (!allowRelative &&
                !(path.StartsWith(@"\\", StringComparison.Ordinal) ||
                  path.Length >= 3 && path[1] == ':' && (path[2] == '\\' || path[2] == '/')))
                throw new ArgumentException("Укажите полный путь (например, C:\\Папка или \\\\сервер\\ресурс).");
            return new DirectoryInfo(Path.GetFullPath(path)).FullName;
        }

        /// <summary>Проверяет готовность диска с буквенным корнем; сетевые UNC-пути проверяются при чтении каталога.</summary>
        /// <param name="fullPath">Нормализованный абсолютный путь.</param>
        /// <returns>Можно ли продолжить обращение к файловой системе.</returns>
        private static bool IsDriveReady(string fullPath)
        {
            string root = Path.GetPathRoot(fullPath);
            return string.IsNullOrEmpty(root) || root.Length < 2 || root[1] != ':' ||
                new DriveInfo(root).IsReady;
        }

        /// <summary>Сообщает о штатной недоступности устройства, не создавая исключение.</summary>
        /// <param name="fullPath">Путь к запрошенному каталогу.</param>
        private void ReportUnavailableDrive(string fullPath)
        {
            string root = Path.GetPathRoot(fullPath);
            Trace.WriteLine("TimeSchedule folder dialog: drive not ready or unavailable: " + root);
            ThemedMessageBox.Show(this, "Диск " + root + " недоступен или не готов. " +
                "Проверьте подключение и повторите попытку.",
                "Выбор папки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Сравнивает пути Windows без учёта регистра и завершающего разделителя.</summary>
        private static bool SamePath(string left, string right)
        {
            return string.Equals(left?.TrimEnd('\\', '/'), right?.TrimEnd('\\', '/'),
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Обновляет историю только при переходе в другой каталог.</summary>
        private void UpdateHistory(string destination, NavigationMode mode)
        {
            if (currentFolder == null || SamePath(currentFolder, destination) || mode == NavigationMode.Refresh) return;
            if (mode == NavigationMode.Back)
            {
                backHistory.Pop();
                forwardHistory.Push(currentFolder);
            }
            else if (mode == NavigationMode.Forward)
            {
                forwardHistory.Pop();
                backHistory.Push(currentFolder);
            }
            else
            {
                backHistory.Push(currentFolder);
                forwardHistory.Clear();
            }
        }

        /// <summary>Создаёт схему общей таблицы с настройками отдельно для выбора папок и файлов.</summary>
        private void CreateFolderTable()
        {
            folderTable = new FolderChoiceTable(FilePattern != null) { Dock = DockStyle.Fill };
            folderTable.ExternalFilter = entry => chkHidden.Checked || !entry.IsHidden;
            folderTable.CurrentChanged += (sender, args) => UpdateSelectedPath();
            folderTable.FiltersApplied += (sender, args) => { if (!busy) UpdateFolderCount(); };
            folderTable.EntryActivated += ActivateEntry;
            folderTable.EntryClicked += entry =>
            {
                if (SaveFileMode && entry.IsFile) txtName.Text = entry.Name;
            };
            folderTable.ParentRequested += () => btnUp.PerformClick();
            folderHost.Controls.Add(folderTable);
            FormClosing += (sender, args) => folderTable.PrepareToClose();
        }

        /// <summary>Восстанавливает пользовательские расположения и видимость без сетевого чтения.</summary>
        private void LoadPreferences()
        {
            try
            {
                favorites = FolderChoicePreferences.Favorites();
                recent = FolderChoicePreferences.Recent();
                chkHidden.Checked = FolderChoicePreferences.ShowHidden();
            }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            { ReportFolderError("Не удалось восстановить персональные настройки выбора папки", ex); }
            finally { preferencesLoaded = true; }
        }

        /// <summary>Выделенный файловый объект, если пользователь действительно выбрал видимую строку.</summary>
        private FolderChoiceEntry SelectedEntry => folderTable?.Selection;

        /// <summary>Сводка файлов и папок только среди показанных объектов.</summary>
        private void UpdateFolderCount()
        {
            if (folderTable == null) return;
            var visible = folderTable.VisibleItems.ToArray();
            lblStatus.Text = "Папок: " + visible.Count(r => !r.IsFile) +
                (FilePattern == null ? "" : "   Файлов: " + visible.Count(r => r.IsFile));
        }

        /// <summary>Возвращает допустимый путь в активном режиме выбора.</summary>
        private string CandidatePath
        {
            get
            {
                var entry = SelectedEntry;
                if (OpenFileMode) return entry != null && entry.IsFile ? entry.Path : null;
                return entry?.IsFile == true ? currentFolder : entry?.Path ?? currentFolder;
            }
        }

        /// <summary>Согласует поле подтверждения с текущим выделением.</summary>
        private void UpdateSelectedPath()
        {
            txtSelected.Text = CandidatePath ?? string.Empty;
            btnSelect.Enabled = !busy && CandidatePath != null && SamePath(txtAddress.Text, currentFolder) &&
                (FileNameFor == null || !string.IsNullOrWhiteSpace(txtName.Text));
            bool active = !busy && currentFolder != null && SamePath(txtAddress.Text, currentFolder);
            btnPathSegments.Enabled = btnCopyPath.Enabled = btnFavorite.Enabled = active;
            btnCurrentFolder.Enabled = active && !OpenFileMode;
            btnFavorite.Text = favorites.Any(p => SamePath(p, FavoriteCandidate)) ? "★ Из избранного" : "★ В избранное";
        }

        /// <summary>Обновляет доступность команд, оставляя отмену доступной при чтении сети.</summary>
        private void SetBusy(bool value, string status)
        {
            busy = value;
            txtAddress.Enabled = btnGo.Enabled = lstPlaces.Enabled = folderHost.Enabled = txtName.Enabled = chkHidden.Enabled = !value;
            btnBack.Enabled = !value && backHistory.Count > 0;
            btnForward.Enabled = !value && forwardHistory.Count > 0;
            btnUp.Enabled = !value && currentFolder != null && !SamePath(currentFolder, Path.GetPathRoot(currentFolder));
            btnRefresh.Enabled = btnNewFolder.Enabled = !value && currentFolder != null;
            UpdateSelectedPath();
            if (status != null) lblStatus.Text = status;
        }

        /// <summary>Переходит к предыдущему открытому каталогу.</summary>
        private async void btnBack_Click(object sender, EventArgs e)
        {
            if (!busy && backHistory.Count > 0) await NavigateAsync(backHistory.Peek(), NavigationMode.Back);
        }

        /// <summary>Повторяет переход вперёд по истории.</summary>
        private async void btnForward_Click(object sender, EventArgs e)
        {
            if (!busy && forwardHistory.Count > 0) await NavigateAsync(forwardHistory.Peek(), NavigationMode.Forward);
        }

        /// <summary>Открывает родительский каталог в пределах диска или общего сетевого ресурса.</summary>
        private async void btnUp_Click(object sender, EventArgs e)
        {
            if (busy || currentFolder == null || SamePath(currentFolder, Path.GetPathRoot(currentFolder))) return;
            string parent = Path.GetDirectoryName(currentFolder.TrimEnd('\\', '/'));
            if (!string.IsNullOrEmpty(parent)) await NavigateAsync(parent, NavigationMode.New, selectPath: currentFolder);
        }

        /// <summary>Перечитывает текущую папку без добавления записи истории.</summary>
        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            if (currentFolder != null) await NavigateAsync(currentFolder, NavigationMode.Refresh, selectPath: SelectedEntry?.Path ?? currentFolder);
        }

        /// <summary>Открывает вручную введённый адрес.</summary>
        private async void btnGo_Click(object sender, EventArgs e)
        {
            await NavigateAsync(txtAddress.Text, NavigationMode.New);
        }

        /// <summary>Поддерживает привычные клавиши навигации и не передаёт Enter адресной строки штатному AcceptButton.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.L))
            {
                if (!busy)
                {
                    txtAddress.Focus();
                    txtAddress.SelectAll();
                }
                return true;
            }
            if (keyData == (Keys.Alt | Keys.Left)) { btnBack.PerformClick(); return true; }
            if (keyData == (Keys.Alt | Keys.Right)) { btnForward.PerformClick(); return true; }
            if (keyData == (Keys.Alt | Keys.Up)) { btnUp.PerformClick(); return true; }
            if (keyData == Keys.F5) { btnRefresh.PerformClick(); return true; }
            if (keyData == Keys.Enter && txtAddress.Focused)
            {
                btnGo.PerformClick();
                return true;
            }
            if (folderTable?.HasGridFocus == true)
            {
                if (keyData == Keys.Enter && SelectedEntry != null)
                { ActivateEntry(SelectedEntry); return true; }
                if (keyData == Keys.Back) { btnUp.PerformClick(); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Не позволяет подтвердить прежний каталог после ввода нового адреса.</summary>
        private void txtAddress_TextChanged(object sender, EventArgs e)
        {
            UpdateSelectedPath();
            if (!busy && !SamePath(txtAddress.Text, currentFolder))
                lblStatus.Text = "Нажмите Enter или «Перейти», чтобы открыть адрес.";
        }

        /// <summary>Открывает выбранное место быстрого доступа.</summary>
        private async void lstPlaces_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (busy || !(lstPlaces.SelectedItem is FolderPlace place)) return;
            lstPlaces.ClearSelected();
            await NavigateAsync(place.Path, NavigationMode.New, true);
        }

        /// <summary>Обновляет доступность подтверждения при вводе имени новой записи.</summary>
        private void txtName_TextChanged(object sender, EventArgs e) => UpdateSelectedPath();

        /// <summary>Открывает видимую папку либо подтверждает файл двойным щелчком или Enter.</summary>
        private async void ActivateEntry(FolderChoiceEntry entry)
        {
            if (busy || entry == null) return;
            if (entry.IsFile)
            {
                if (SaveFileMode) txtName.Text = entry.Name;
                btnSelect.PerformClick();
            }
            else await NavigateAsync(entry.Path, NavigationMode.New);
        }

        /// <summary>Объект действия копирования; если строка не выбрана, используется текущая папка.</summary>
        private string ActionPath => SelectedEntry?.Path ?? currentFolder;
        /// <summary>Избранное содержит папки, поэтому для выделенного файла используется его родитель.</summary>
        private string FavoriteCandidate => SelectedEntry?.IsFile == true ? currentFolder : ActionPath;

        /// <summary>Снимает выделение строки, не меняя открытый каталог и фильтры.</summary>
        private void btnCurrentFolder_Click(object sender, EventArgs e)
        {
            if (!busy) folderTable?.ClearChoice();
        }

        /// <summary>Копирует точный абсолютный путь, а не отображаемое имя или адрес иной строки.</summary>
        private void btnCopyPath_Click(object sender, EventArgs e)
        {
            if (busy || string.IsNullOrEmpty(ActionPath)) return;
            CopyPath(ActionPath);
        }

        /// <summary>Копирование доступно и для сохранённого недоступного адреса.</summary>
        private void CopyPath(string path)
        {
            try { Clipboard.SetText(path); }
            catch (Exception ex) when (ex is ExternalException || ex is System.Threading.ThreadStateException)
            { ReportFolderError("Не удалось скопировать путь", ex); }
        }

        /// <summary>Показывает действия избранного без открытия папки правой кнопкой мыши.</summary>
        private void ShowPlaceActions(object sender, MouseEventArgs e)
        {
            if (busy || e.Button != MouseButtons.Right) return;
            int index = lstPlaces.IndexFromPoint(e.Location);
            if (index < 0 || !(lstPlaces.Items[index] is FolderPlace place)) return;
            foreach (ToolStripItem old in placeActions.Items.Cast<ToolStripItem>().ToArray()) old.Dispose();
            placeActions.Items.Clear();
            var copy = new ToolStripMenuItem("Копировать путь");
            copy.Click += (s, args) => CopyPath(place.Path);
            placeActions.Items.Add(copy);
            if (favorites.Any(p => SamePath(p, place.Path)))
            {
                var remove = new ToolStripMenuItem("Убрать из избранного");
                remove.Click += (s, args) => RemoveFavorite(place.Path);
                placeActions.Items.Add(remove);
            }
            ThemeContainerControls.ShowContextMenu(placeActions, lstPlaces, e.Location);
        }

        /// <summary>Удаляет закладку, не обращаясь к файлам выбранной папки.</summary>
        private void RemoveFavorite(string path)
        {
            try
            {
                favorites = FolderChoicePreferences.RemoveFavorite(path);
                FillPlaces();
                UpdateSelectedPath();
            }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            { ReportFolderError("Не удалось удалить папку из избранного", ex); }
        }

        /// <summary>Переключает выбранную папку в избранном, не затрагивая её файлы.</summary>
        private void btnFavorite_Click(object sender, EventArgs e)
        {
            if (busy || string.IsNullOrEmpty(FavoriteCandidate)) return;
            try
            {
                favorites = FolderChoicePreferences.ToggleFavorite(FavoriteCandidate);
                FillPlaces();
                UpdateSelectedPath();
            }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            { ReportFolderError("Не удалось изменить избранное", ex); }
        }

        /// <summary>Отображает скрытые строки уже прочитанного снимка и независимо сохраняет режим.</summary>
        private void chkHidden_CheckedChanged(object sender, EventArgs e)
        {
            folderTable?.ApplyFilters();
            if (!preferencesLoaded) return;
            try { FolderChoicePreferences.RememberHidden(chkHidden.Checked); }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            { ReportFolderError("Не удалось сохранить режим скрытых объектов", ex); }
        }

        /// <summary>Предлагает точные сегменты абсолютного пути, включая корень сети или диска.</summary>
        private void btnPathSegments_Click(object sender, EventArgs e)
        {
            if (busy || currentFolder == null) return;
            foreach (ToolStripItem old in pathSegments.Items.Cast<ToolStripItem>().ToArray()) old.Dispose();
            pathSegments.Items.Clear();
            string root = Path.GetPathRoot(currentFolder), path = root;
            AddPathSegment(root, path);
            foreach (string segment in currentFolder.Substring(root.Length).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                path = Path.Combine(path, segment);
                AddPathSegment(segment, path);
            }
            ThemeContainerControls.ShowContextMenu(pathSegments, btnPathSegments, new Point(0, btnPathSegments.Height));
        }

        /// <summary>Переходит к точному пути сегмента только при выборе пункта меню.</summary>
        private void AddPathSegment(string title, string path)
        {
            var item = new ToolStripMenuItem(title) { ToolTipText = path };
            item.Click += async (sender, args) => await NavigateAsync(path, NavigationMode.New);
            pathSegments.Items.Add(item);
        }

        /// <summary>Запрашивает название, создаёт папку только по явному подтверждению и выделяет её в списке.</summary>
        private async void btnNewFolder_Click(object sender, EventArgs e)
        {
            if (busy || currentFolder == null) return;
            string name;
            using (var prompt = new fmInpootText())
            {
                prompt.Text = "Новая папка";
                prompt.GetLabel().Text = "Введите имя папки";
                prompt.GetBtnYes().Text = "Создать";
                prompt.ShowDialog(this);
                if (prompt.ChoiceIsMade != ChoiceIsMade.yes) return;
                name = prompt.GetTextBox().Text.Trim();
            }
            if (name.Length == 0 || name == "." || name == ".." || name.EndsWith(".", StringComparison.Ordinal) ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                ThemedMessageBox.Show(this, "Укажите допустимое имя папки без разделителей пути.");
                return;
            }
            string created = null;
            SetBusy(true, "Создание папки…");
            try
            {
                string path = Path.Combine(currentFolder, name);
                created = await ThreadTask.Run(() =>
                {
                    if (Directory.Exists(path)) throw new IOException("Папка с таким именем уже существует.");
                    return Directory.CreateDirectory(path).FullName;
                });
            }
            catch (Exception ex) when (IsFolderError(ex))
            {
                if (!IsDisposed && !Disposing)
                {
                    lblStatus.Text = "Папка не создана";
                    ReportFolderError("Не удалось создать папку", ex);
                }
                else Trace.WriteLine("TimeSchedule folder creation: " + ex);
            }
            finally
            {
                if (!IsDisposed && !Disposing) SetBusy(false, null);
            }
            if (created != null && !IsDisposed && !Disposing)
                await NavigateAsync(currentFolder, NavigationMode.Refresh, selectPath: created);
        }

        /// <summary>Подтверждает существующий каталог или файл; при сохранении проверяет имя и отсутствие коллизии.</summary>
        private async void btnSelect_Click(object sender, EventArgs e)
        {
            string path = CandidatePath;
            if (busy || path == null || !SamePath(txtAddress.Text, currentFolder)) return;
            SetBusy(true, OpenFileMode ? "Проверка файла…" : "Проверка папки…");
            try
            {
                string name = FileNameFor == null ? null : txtName.Text.Trim();
                string newFile = FileNameFor == null ? null : Path.Combine(path, FileNameFor(name));
                bool openFile = OpenFileMode, allowExisting = AllowExistingFile;
                bool ready = await ThreadTask.Run(() => VerifySelection(path, newFile, openFile, allowExisting));
                if (IsDisposed || Disposing) return;
                if (!ready)
                {
                    lblStatus.Text = "Диск недоступен";
                    ReportUnavailableDrive(path);
                    return;
                }
                ConfirmSelection(path, name, newFile);
            }
            catch (Exception ex) when (IsFolderError(ex))
            {
                if (!IsDisposed && !Disposing)
                {
                    lblStatus.Text = "Выбор не подтверждён";
                    ReportFolderError(OpenFileMode ? "Не удалось выбрать файл" : "Не удалось подтвердить адрес", ex);
                }
                else Trace.WriteLine("TimeSchedule folder selection: " + ex);
            }
            finally
            {
                if (!IsDisposed && !Disposing) SetBusy(false, null);
            }
        }

        /// <summary>Проверяет объект на рабочем потоке без обращения к контролам или записи файла результата.</summary>
        /// <param name="path">Проверяемая папка либо открываемый файл.</param>
        /// <param name="newFile">Целевой файл при вводе нового имени.</param>
        /// <param name="openFile">Открытие существующего файла.</param>
        /// <param name="allowExisting">Допустим существующий файл результата, проверяемый вызывающей операцией.</param>
        private static bool VerifySelection(string path, string newFile, bool openFile, bool allowExisting)
        {
            if (!IsDriveReady(path)) return false;
            if (openFile)
            {
                using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { }
                return true;
            }
            if (newFile != null && Directory.Exists(newFile)) throw new IOException("Папка с таким именем уже существует.");
            if (newFile != null && !allowExisting && File.Exists(newFile)) throw new IOException("Файл с таким именем уже существует.");
            using (IEnumerator<string> entries = Directory.EnumerateFileSystemEntries(path).GetEnumerator())
                entries.MoveNext();
            return true;
        }

        /// <summary>Публикует только выбранные пути после успешной проверки.</summary>
        private void ConfirmSelection(string path, string name, string newFile)
        {
            SelectedPath = path;
            SelectedName = name;
            SelectedFilePath = newFile ?? (OpenFileMode ? path : null);
            RememberConfirmedFolder(OpenFileMode ? Path.GetDirectoryName(path) : path);
            DialogResult = DialogResult.OK;
        }

        /// <summary>Проверяет имя файла без пути и применяет обязательное расширение выбранного формата.</summary>
        /// <param name="name">Имя, введённое пользователем.</param>
        /// <param name="extension">Расширение с ведущей точкой.</param>
        internal static string NameWithExtension(string name, string extension)
        {
            if (string.IsNullOrWhiteSpace(name) || name == "." || name == ".." ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".", StringComparison.Ordinal))
                throw new InvalidDataException("Укажите допустимое имя файла без пути.");
            string result = Path.ChangeExtension(name, extension);
            if (string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(result)))
                throw new InvalidDataException("Укажите имя файла перед расширением.");
            if (result.Length > 255) throw new InvalidDataException("Имя файла не должно превышать 255 символов с расширением.");
            if (IsReservedFileName(result)) throw new InvalidDataException("Это имя зарезервировано системой Windows.");
            return result;
        }

        /// <summary>Исключает имена устройств Windows, в том числе с дополнительными расширениями.</summary>
        private static bool IsReservedFileName(string name)
        {
            string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" || stem == "CONIN$" || stem == "CONOUT$") return true;
            return stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) &&
                "123456789¹²³".IndexOf(stem[3]) >= 0;
        }

        /// <summary>Запоминает успешный выбор, не отменяя его при отказе записи персональных настроек.</summary>
        private void RememberConfirmedFolder(string path)
        {
            try { FolderChoicePreferences.Remember(path); }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            { ReportFolderError("Выбранная папка не запомнена", ex); }
        }

        /// <summary>Оставляет ошибки файловой системы штатными, не перехватывая критические исключения процесса.</summary>
        private static bool IsFolderError(Exception ex)
        {
            return ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is NotSupportedException || ex is SecurityException;
        }

        /// <summary>Записывает диагностические детали и сообщает пользователю причину отказа в общей теме.</summary>
        private void ReportFolderError(string message, Exception ex)
        {
            Trace.WriteLine("TimeSchedule folder dialog: " + ex);
            ThemedMessageBox.Show(this, message + ".\n\n" + ex.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
