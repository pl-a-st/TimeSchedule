using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Базовая форма с собственным заголовком и штатной обработкой границ окна Windows.</summary>
    public class StyledWindowForm : Form
    {
        /// <summary>Заголовок, создаваемый только в запущенном приложении после формирования содержимого.</summary>
        private StyledTitleBar titleBar;
        /// <summary>Контейнер исходных элементов, сохраняемый при перестройке компоновки.</summary>
        private Panel clientContent;
        /// <summary>Контейнеры формы, отслеживаемые для оформления полей, добавляемых после открытия.</summary>
        private readonly HashSet<Control> observedThemeContainers = new HashSet<Control>();
        /// <summary>Не допускает повторного подключения декораторов при вложенных событиях ControlAdded.</summary>
        private bool applyingAddedControlTheme;
        /// <summary>Защита от повторного изменения компоновки при пересчёте рамки.</summary>
        private bool updatingFrame;
        /// <summary>Визуальный выбор последней активированной самостоятельной формы TimeSchedule.</summary>
        internal bool IsWindowActive { get; private set; } = true;
        /// <summary>Первоначальная компоновка и оформление завершены.</summary>
        private bool appearanceReady;

        /// <summary>Положительная активация самостоятельной формы изменяет визуальный выбор приложения.</summary>
        /// <param name="e">Данные штатного события активации формы.</param>
        protected override void OnActivated(EventArgs e)
        {
            ThemeApplication.SelectWindow(this);
            base.OnActivated(e);
        }

        /// <summary>Освобождает визуальный выбор закрытой формы, не меняя штатного закрытия.</summary>
        /// <param name="e">Данные закрытия верхнеуровневой формы.</param>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            ThemeApplication.WindowClosed(this);
        }

        /// <summary>Применяет состояние однократно при изменении выбранной формы приложения.</summary>
        /// <param name="active">Форма выбрана внутри TimeSchedule.</param>
        internal void SetWindowActivation(bool active)
        {
            if (IsWindowActive == active) return;
            ThemePalette previous = ThemeManager.PaletteFor(this);
            IsWindowActive = active;
            if (!ThemeApplication.IsStarted || !appearanceReady || IsDisposed || Disposing) return;
#if DEBUG
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            RefreshWindowAppearance(previous);
#if DEBUG
            System.Diagnostics.Trace.WriteLine("TS-08 activation: " + Name + "; active=" + active +
                "; colorsMs=" + ((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 /
                    System.Diagnostics.Stopwatch.Frequency).ToString("F2"));
#endif
        }

        /// <summary>Обновляет только цвета существующих поверхностей, без повторного подключения адаптеров.</summary>
        /// <param name="previous">Токены предыдущего состояния окна.</param>
        private void RefreshWindowAppearance(ThemePalette previous)
        {
            ThemePalette current = ThemeManager.PaletteFor(this);
            ApplyFrameColor();
            ForeColor = current.Text;
            if (clientContent != null && !clientContent.IsDisposed) clientContent.BackColor = current.Window;
            titleBar.ApplyTheme();
#if DEBUG
            long controlsStart = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            ThemeControlStyler.RefreshWindowColors(this, previous, current);
#if DEBUG
            long specializedStart = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            OnWindowPaletteChanged(previous, current);
            Invalidate();
#if DEBUG
            long end = System.Diagnostics.Stopwatch.GetTimestamp();
            double tickMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            System.Diagnostics.Trace.WriteLine("TS-08 activation phases: " + Name +
                "; controlsMs=" + ((specializedStart - controlsStart) * tickMs).ToString("F2") +
                "; specializedMs=" + ((end - specializedStart) * tickMs).ToString("F2"));
#endif
        }

        /// <summary>Даёт специализированным поверхностям возможность обновить только свои цвета.</summary>
        /// <param name="previous">Палитра до изменения активности.</param>
        /// <param name="current">Новая палитра данного окна.</param>
        internal virtual void OnWindowPaletteChanged(ThemePalette previous, ThemePalette current) { }

        /// <summary>Согласует фон рамки без изменения Padding, Bounds или настроек DWM.</summary>
        private void ApplyFrameColor()
        {
            ThemePalette palette = ThemeManager.PaletteFor(this);
            Color background = !allowResize && ThemeWindowFrame.ShouldDraw(this) ? palette.Grid : palette.Window;
            if (BackColor == background) return;
            bool previous = updatingFrame;
            updatingFrame = true;
            try { BackColor = background; }
            finally { updatingFrame = previous; }
        }

        /// <summary>Признак доступности изменения размеров для текущего типа окна.</summary>
        private bool allowResize = true;
        /// <summary>Ширина свободной области захвата рамки при масштабе 100%.</summary>
        private const int ResizeBorder = 8;
        private const int WmNcHitTest = 0x0084;
        private const int WmNcCalcSize = 0x0083;
        private const int WmNcPaint = 0x0085;
        private const int WmNcActivate = 0x0086;
        private const int WmGetMinMaxInfo = 0x0024;
        private const int HtClient = 1;
        private const int HtCaption = 2;
        private const int HtLeft = 10;
        private const int HtRight = 11;
        private const int HtTop = 12;
        private const int HtTopLeft = 13;
        private const int HtTopRight = 14;
        private const int HtBottom = 15;
        private const int HtBottomLeft = 16;
        private const int HtBottomRight = 17;
        private const int WsCaption = 0x00C00000;
        private const int WsThickFrame = 0x00040000;
        private const int WsMinimizeBox = 0x00020000;
        private const int WsMaximizeBox = 0x00010000;
        private const int WsSysMenu = 0x00080000;
        private const int MonitorDefaultToNearest = 2;

        /// <summary>Оставляет стандартную форму WinForms до завершения прикладной инициализации.</summary>
        protected StyledWindowForm() { }

        /// <summary>Подключает рабочий заголовок один раз, сохраняя исходный размер клиентской области.</summary>
        private void EnsureWindowChrome()
        {
            if (!ThemeApplication.IsStarted || titleBar != null || IsDisposed || Disposing) return;
            Size contentSize = ClientSize;
            allowResize = FormBorderStyle != FormBorderStyle.FixedDialog &&
                FormBorderStyle != FormBorderStyle.FixedSingle &&
                FormBorderStyle != FormBorderStyle.Fixed3D &&
                FormBorderStyle != FormBorderStyle.FixedToolWindow;
            SuspendLayout();
            try
            {
                titleBar = new StyledTitleBar(this);
                Controls.Add(titleBar);
                titleBar.BringToFront();
                ThemeManager.Changed += WindowThemeChanged;
                Disposed += WindowDisposed;
                bool frameAlreadyRemoved = FormBorderStyle == FormBorderStyle.None;
                FormBorderStyle = FormBorderStyle.None;
                if (frameAlreadyRemoved && IsHandleCreated) UpdateStyles();
                if (WindowState == FormWindowState.Normal)
                    Size = contentSize;
                else
                    ClientSize = contentSize;
                ApplyWindowFrame();
            }
            finally { ResumeLayout(false); }
        }

        /// <summary>Нужно ли размещать содержимое под заголовком автоматически после InitializeComponent.</summary>
        protected virtual bool AutoPlaceClientContent { get { return true; } }

        /// <summary>Фактическая или ожидаемая высота заголовка при расчёте размеров до показа окна.</summary>
        protected int WindowChromeHeight
        {
            get { return titleBar != null ? titleBar.Height : ThemeApplication.IsStarted ? StyledTitleBar.DefaultHeight : 0; }
        }

        /// <summary>Показывать переключатель темы в заголовке (по умолчанию только у главной формы).</summary>
        protected virtual bool ShowThemeSwitch { get { return false; } }

        /// <summary>Оформлять ли стандартные элементы автоматически при открытии окна.</summary>
        protected virtual bool AutoThemeStandardControls { get { return true; } }

        /// <summary>Коллекция рабочих контролов независимо от размещения общего заголовка.</summary>
        protected Control.ControlCollection WindowContentControls
        {
            get { return clientContent != null ? clientContent.Controls : Controls; }
        }

        /// <summary>Формирует рабочую рамку и начальную позицию до первого показа окна.</summary>
        /// <param name="value">Запрашиваемая видимость окна.</param>
        protected override void SetVisibleCore(bool value)
        {
            if (value && titleBar == null && ThemeApplication.IsStarted && !IsDisposed && !Disposing)
            {
                if (AutoPlaceClientContent)
                    PlaceClientContentBelowTitleBar();
                else
                    EnsureWindowChrome();

                if (WindowState == FormWindowState.Normal)
                {
                    if (StartPosition == FormStartPosition.CenterParent) CenterToParent();
                    else if (StartPosition == FormStartPosition.CenterScreen) CenterToScreen();
                }
            }
            base.SetVisibleCore(value);
        }

        /// <summary>Подключает оформление после формирования содержимого до прикладных обработчиков Load.</summary>
        /// <param name="e">Данные события загрузки формы.</param>
        protected override void OnLoad(EventArgs e)
        {
            if (ThemeApplication.IsStarted)
            {
                if (AutoPlaceClientContent && clientContent == null)
                    PlaceClientContentBelowTitleBar();
                else
                    EnsureWindowChrome();
                titleBar.ConfigureThemeSwitch(ShowThemeSwitch);
                titleBar.ConfigureWindowButtons(MinimizeBox, MaximizeBox && allowResize);
                if (AutoThemeStandardControls)
                    ThemeControlStyler.Apply(this, null);
            }
            base.OnLoad(e);
        }

        /// <summary>Подключает декораторы, требующие видимости полей, после завершения первоначальной компоновки.</summary>
        /// <param name="e">Данные события первого показа формы.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (titleBar == null || IsDisposed || Disposing) return;
            ThemePalette previous = ThemeManager.PaletteFor(this);
            ThemeApplication.SynchronizeShownWindow(this);
            RefreshStandardControlTheme();
            if (AutoThemeStandardControls)
                ObserveThemeContainers(this);
            appearanceReady = true;
            if (!IsWindowActive) RefreshWindowAppearance(ThemeManager.Palette);
            else if (!ReferenceEquals(previous, ThemeManager.PaletteFor(this))) RefreshWindowAppearance(previous);
#if DEBUG
            if (clientContent != null)
                System.Diagnostics.Debug.WriteLine("TS-04 window shown: " + Name +
                    "; actualClient=" + ClientSize + "; content=" + clientContent.Bounds);
#endif
        }

        /// <summary>
        /// Подписывает контейнеры формы на появление вложенных полей без вмешательства в Designer.
        /// </summary>
        /// <param name="root">Контейнер с уже существующими или будущими элементами.</param>
        private void ObserveThemeContainers(Control root)
        {
            if (root == null || root.IsDisposed || root is StyledTitleBar ||
                root is StyledInputFrame || root is DataGridView || ThemeControlStyler.IsGridOwned(root)) return;
            bool container = root is Form || root is Panel || root is GroupBox ||
                root is TabControl || root is TabPage || root is UserControl ||
                root.Controls.Count > 0;
            if (container && observedThemeContainers.Add(root))
            {
                root.ControlAdded += ThemeContainerControlAdded;
                root.ControlRemoved += ThemeContainerControlRemoved;
            }
            foreach (Control child in root.Controls)
                ObserveThemeContainers(child);
        }

        /// <summary>Снимает наблюдение с контейнера, удалённого из формы или перенесённого в другое окно.</summary>
        /// <param name="root">Удаляемый контейнер вместе с его дочерними элементами.</param>
        private void UnobserveThemeContainers(Control root)
        {
            if (root == null) return;
            if (observedThemeContainers.Remove(root))
            {
                root.ControlAdded -= ThemeContainerControlAdded;
                root.ControlRemoved -= ThemeContainerControlRemoved;
            }
            foreach (Control child in root.Controls)
                UnobserveThemeContainers(child);
        }

        /// <summary>Применяет единую тему и штатные адаптеры только к новому поддереву контролов.</summary>
        private void ThemeContainerControlAdded(object sender, ControlEventArgs e)
        {
            Control added = e.Control;
            if (added == null || added.IsDisposed || applyingAddedControlTheme ||
                IsDisposed || Disposing || !AutoThemeStandardControls ||
                added is StyledInputFrame || added is StyledFieldAdornment ||
                added is StyledDatePickerSkin || added is StyledComboBoxSkin ||
                added is StyledListScrollBar || added is StyledListBoxOutline ||
                added is StyledNumericSpinner || added is StyledTreeViewOverlay ||
                added is StyledPanelScrollBar || added is StyledPanelScrollCorner ||
                added is StyledTextScrollOverlay || added is StyledTitleBar ||
                ThemeControlStyler.IsGridOwned(added)) return;
            if (IsHandleCreated)
            {
                BeginInvoke(new MethodInvoker(() => ApplyUnifiedAddedControlTheme(added)));
                return;
            }
            ApplyAddedControlTheme(added);
        }

        /// <summary>Сообщает о сбое общего оформления, не оставляя открытым частично оформленное окно.</summary>
        /// <param name="added">Добавленный контрол оформляемого окна.</param>
        private void ApplyUnifiedAddedControlTheme(Control added)
        {
            try { ApplyAddedControlTheme(added); }
            catch (Exception ex) when (!(ex is OutOfMemoryException) &&
                !(ex is System.Threading.ThreadAbortException) && !(ex is AccessViolationException))
            {
                System.Diagnostics.Trace.WriteLine("TS-04 input layout: " + ex);
                if (IsDisposed || Disposing) return;
                MessageBox.Show(this, "Не удалось оформить добавленный элемент. Окно будет закрыто.\n\n" + ex.Message,
                    "Оформление окна", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        /// <summary>Оформляет добавленный контрол после завершения настройки его родителя и компоновки.</summary>
        /// <param name="added">Поддерево, которое должно по-прежнему принадлежать текущей форме.</param>
        private void ApplyAddedControlTheme(Control added)
        {
            if (added.IsDisposed || IsDisposed || Disposing || applyingAddedControlTheme ||
                !ReferenceEquals(added.FindForm(), this) || ThemeControlStyler.IsGridOwned(added)) return;
            applyingAddedControlTheme = true;
            try
            {
                ObserveThemeContainers(added);
                ThemeControlStyler.Apply(added, null);
                ThemeControlStyler.EnsureInputFrames(added);
                ThemeControlStyler.EnsureInputSkins(added);
                ThemeControlStyler.EnsureListScrollBars(added);
                ThemeControlStyler.EnsureTreeViewOverlays(added);
            }
            finally { applyingAddedControlTheme = false; }
        }

        /// <summary>Освобождает подписки на вложенный контейнер при его удалении из формы.</summary>
        private void ThemeContainerControlRemoved(object sender, ControlEventArgs e)
        {
            UnobserveThemeContainers(e.Control);
        }

        /// <summary>
        /// Применяет утверждённую тему к стандартным и добавленным после открытия полям.
        /// Повторные вызовы не создают вторые декораторы или подписки.
        /// </summary>
        protected void RefreshStandardControlTheme()
        {
            if (titleBar == null || !AutoThemeStandardControls || IsDisposed || Disposing) return;
            ThemeControlStyler.Apply(this, null);
            if (!IsHandleCreated) return;
            ThemeControlStyler.EnsureInputFrames(this);
            ThemeControlStyler.EnsureInputSkins(this);
            ThemeControlStyler.EnsureListScrollBars(this);
            ThemeControlStyler.EnsureTreeViewOverlays(this);
        }

        /// <summary>Обновляет рамку и стандартные контролы уже открытого окна без их пересоздания.</summary>
        private void WindowThemeChanged(object sender, EventArgs e)
        {
            if (titleBar == null || IsDisposed || Disposing) return;
            ApplyWindowFrame();
            if (IsHandleCreated)
                RefreshStandardControlTheme();
        }

        /// <summary>Освобождает подписку на общую тему окна.</summary>
        private void WindowDisposed(object sender, EventArgs e)
        {
            ThemeManager.Changed -= WindowThemeChanged;
            foreach (Control container in observedThemeContainers)
            {
                container.ControlAdded -= ThemeContainerControlAdded;
                container.ControlRemoved -= ThemeContainerControlRemoved;
            }
            observedThemeContainers.Clear();
            Disposed -= WindowDisposed;
        }

        /// <summary>Обновляет внешнюю геометрию окна и сохраняет место для рамки.</summary>
        private void ApplyWindowFrame()
        {
            if (updatingFrame || titleBar == null || IsDisposed || Disposing) return;
            updatingFrame = true;
            try
            {
                int inset = ThemeWindowFrame.ShouldDraw(this) ? (allowResize ? ResizeBorderWidth() : 1) : 0;
                if (Padding.Left != inset || Padding.Top != inset ||
                    Padding.Right != inset || Padding.Bottom != inset)
                    Padding = new Padding(inset);
                ApplyFrameColor();
                ThemeWindowFrame.Apply(this);
                if (clientContent != null && !clientContent.IsDisposed)
                    clientContent.Bounds = new Rectangle(inset, titleBar.Bottom,
                        Math.Max(0, ClientSize.Width - inset * 2),
                        Math.Max(0, ClientSize.Height - titleBar.Bottom - inset));
            }
            finally { updatingFrame = false; }
        }

        /// <summary>Сохраняет видимую кромку светлой формы при повторном применении цветов дочерней формой.</summary>
        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            ApplyWindowFrame();
        }

        /// <summary>Применяет системное скругление после создания дескриптора окна.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWindowFrame();
        }

        /// <summary>Обновляет скругление при изменении размеров и состояния окна.</summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyWindowFrame();
        }

        /// <summary>Рисует внешнюю линию только после подключения рабочей рамки.</summary>
        /// <param name="e">Контекст штатной отрисовки формы.</param>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (titleBar != null) ThemeWindowFrame.Draw(this, e.Graphics);
        }

        /// <summary>Однократно помещает сформированное содержимое ниже рабочего заголовка.</summary>
        protected void PlaceClientContentBelowTitleBar()
        {
            if (!ThemeApplication.IsStarted || clientContent != null || IsDisposed || Disposing) return;
            bool preserveGeometry = WindowState == FormWindowState.Normal;
            Size originalClientSize = ClientSize;
            Padding originalPadding = Padding;
            Dictionary<Control, Rectangle> originalBounds = preserveGeometry ? CaptureClientControlBounds() : null;
            SuspendLayout();
            try
            {
                EnsureWindowChrome();
                if (!preserveGeometry) originalClientSize = ClientSize;
                var content = new Panel
                {
                    BackColor = ThemeManager.PaletteFor(this).Window,
                    Bounds = new Rectangle(0, titleBar.Height, originalClientSize.Width, originalClientSize.Height),
                    Padding = preserveGeometry ? originalPadding : Padding.Empty,
                    Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
                };
                content.SuspendLayout();
                try
                {
                    var existing = new Control[Controls.Count - 1];
                    int index = 0;
                    foreach (Control control in Controls)
                        if (!ReferenceEquals(control, titleBar)) existing[index++] = control;
                    foreach (Control control in existing)
                    {
                        Controls.Remove(control);
                        content.Controls.Add(control);
                        if (originalBounds != null && control.Dock == DockStyle.None &&
                            originalBounds.TryGetValue(control, out Rectangle bounds))
                            control.Bounds = bounds;
                    }
                    SetInitialWindowSize(originalClientSize, preserveGeometry);
                    Controls.Add(content);
                    clientContent = content;
                    content.Bounds = preserveGeometry
                        ? new Rectangle(Padding.Left, Padding.Top + titleBar.Height,
                            originalClientSize.Width, originalClientSize.Height)
                        : new Rectangle(Padding.Left, titleBar.Bottom,
                            Math.Max(0, ClientSize.Width - Padding.Horizontal),
                            Math.Max(0, ClientSize.Height - titleBar.Bottom - Padding.Bottom));
                    content.SendToBack();
                    titleBar.BringToFront();
                }
                finally
                {
                    content.ResumeLayout(true);
                }
                ThemeManager.Changed += ContentThemeChanged;
                content.Disposed += (sender, e) => ThemeManager.Changed -= ContentThemeChanged;
            }
            finally
            {
                ResumeLayout(true);
            }
            if (preserveGeometry && clientContent != null)
            {
                ApplyWindowFrame();
#if DEBUG
                System.Diagnostics.Debug.WriteLine("TS-04 window geometry: " + Name +
                    "; preThemeClient=" + originalClientSize + "; window=" + Size +
                    "; actualClient=" + ClientSize + "; content=" + clientContent.Bounds);
                foreach (KeyValuePair<Control, Rectangle> entry in originalBounds)
                    System.Diagnostics.Debug.WriteLine("TS-04 window geometry: " + entry.Key.Name +
                        "; before=" + entry.Value + "; after=" + entry.Key.Bounds);
#endif
            }
        }

        /// <summary>Сохраняет геометрию корневых элементов до отключения нативной рамки окна.</summary>
        /// <returns>Исходные границы контролов в координатах клиентской области.</returns>
        private Dictionary<Control, Rectangle> CaptureClientControlBounds()
        {
            var result = new Dictionary<Control, Rectangle>();
            foreach (Control control in Controls)
                if (!ReferenceEquals(control, titleBar)) result.Add(control, control.Bounds);
            return result;
        }

        /// <summary>Устанавливает начальный размер окна с сохранением рабочей области новых форм.</summary>
        /// <param name="contentSize">Клиентская область исходной формы до добавления заголовка.</param>
        /// <param name="preserveGeometry">Сохранять размер рабочей области с учётом собственной рамки.</param>
        /// <remarks>WM_NCCALCSIZE делает всю внешнюю область окна клиентской, поэтому Size не добавляет штатную рамку повторно.
        /// Для развёрнутого окна используется клиентская область, определяемая состоянием окна.</remarks>
        private void SetInitialWindowSize(Size contentSize, bool preserveGeometry)
        {
            if (preserveGeometry)
                Size = new Size(contentSize.Width + Padding.Horizontal,
                    contentSize.Height + titleBar.Height + Padding.Vertical);
            else
                ClientSize = new Size(contentSize.Width, contentSize.Height + titleBar.Height);
        }

        /// <summary>Обновляет только фон размещения элементов при переключении темы.</summary>
        private void ContentThemeChanged(object sender, EventArgs e)
        {
            if (clientContent != null && !clientContent.IsDisposed)
                clientContent.BackColor = ThemeManager.PaletteFor(this).Window;
        }

        /// <summary>Сохраняет системные стили Snap и resize только после подключения рабочего заголовка.</summary>
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                if (titleBar == null) return parameters;
                parameters.Style |= WsSysMenu;
                if (allowResize) parameters.Style |= WsThickFrame;
                else parameters.Style &= ~WsThickFrame;
                if (MinimizeBox) parameters.Style |= WsMinimizeBox;
                else parameters.Style &= ~WsMinimizeBox;
                if (MaximizeBox && allowResize) parameters.Style |= WsMaximizeBox;
                else parameters.Style &= ~WsMaximizeBox;
                parameters.Style &= ~WsCaption;
                return parameters;
            }
        }

        /// <summary>Передаёт перемещение и resize системе Windows после подключения рабочего заголовка.</summary>
        /// <param name="m">Сообщение окна, передаваемое штатной обработке до подключения оформления.</param>
        protected override void WndProc(ref Message m)
        {
            if (titleBar == null)
            {
                base.WndProc(ref m);
                return;
            }
            if (m.Msg == WmNcCalcSize || m.Msg == WmNcPaint)
            {
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == WmNcActivate)
            {
                m.Result = (IntPtr)1;
                return;
            }
            if (m.Msg == WmGetMinMaxInfo)
            {
                base.WndProc(ref m);
                UpdateMaximizedBounds(m.LParam);
                return;
            }
            if (m.Msg == WmNcHitTest)
            {
                base.WndProc(ref m);
                Point point = PointToClient(ScreenPoint(m.LParam));
                int hit = GetResizeHitTest(point);
                if (hit != HtClient) { m.Result = (IntPtr)hit; return; }
                if (m.Result != (IntPtr)HtClient && m.Result != IntPtr.Zero) return;
                if (titleBar.IsDragArea(titleBar.PointToClient(PointToScreen(point)))) m.Result = (IntPtr)HtCaption;
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>Единая ширина доступной мыши полосы и системного hit-test в текущем DPI.</summary>
        private int ResizeBorderWidth() => Math.Max(ResizeBorder, (int)Math.Round(ResizeBorder * DeviceDpi / 96.0));

        /// <summary>Определяет системную зону изменения размера только в обычном растягиваемом окне.</summary>
        /// <param name="point">Положение указателя в клиентской области формы.</param>
        private int GetResizeHitTest(Point point)
        {
            if (!allowResize || WindowState != FormWindowState.Normal || !ClientRectangle.Contains(point)) return HtClient;
            int border = ResizeBorderWidth();
            int corner = border * 2;
            bool left = point.X < border, right = point.X >= ClientSize.Width - border;
            bool top = point.Y < border, bottom = point.Y >= ClientSize.Height - border;
            if ((left && point.Y < corner) || (top && point.X < corner)) return HtTopLeft;
            if ((right && point.Y < corner) || (top && point.X >= ClientSize.Width - corner)) return HtTopRight;
            if ((left && point.Y >= ClientSize.Height - corner) || (bottom && point.X < corner)) return HtBottomLeft;
            if ((right && point.Y >= ClientSize.Height - corner) || (bottom && point.X >= ClientSize.Width - corner)) return HtBottomRight;
            if (left) return HtLeft;
            if (right) return HtRight;
            if (top) return HtTop;
            if (bottom) return HtBottom;
            return HtClient;
        }

        /// <summary>Преобразует координаты сообщения Windows с поддержкой отрицательных координат мониторов.</summary>
        private static Point ScreenPoint(IntPtr value)
        {
            long coordinates = value.ToInt64();
            return new Point(unchecked((short)(coordinates & 0xffff)), unchecked((short)((coordinates >> 16) & 0xffff)));
        }

        /// <summary>Устанавливает рабочую область текущего монитора для корректного развёртывания над панелью задач.</summary>
        private void UpdateMaximizedBounds(IntPtr data)
        {
            IntPtr monitor = MonitorFromWindow(Handle, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero) return;
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(monitor, ref info)) return;
            MinMaxInfo minMax = (MinMaxInfo)Marshal.PtrToStructure(data, typeof(MinMaxInfo));
            Rectangle screen = info.Monitor.ToRectangle();
            Rectangle work = info.Work.ToRectangle();
            minMax.MaxPosition = new NativePoint(work.Left - screen.Left, work.Top - screen.Top);
            minMax.MaxSize = new NativePoint(work.Width, work.Height);
            Marshal.StructureToPtr(minMax, data, false);
        }

        /// <summary>Точка системной геометрии окна.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X, Y;
            public NativePoint(int x, int y) { X = x; Y = y; }
        }

        /// <summary>Прямоугольник системной геометрии окна.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
            public Rectangle ToRectangle() { return Rectangle.FromLTRB(Left, Top, Right, Bottom); }
        }

        /// <summary>Размеры и ограничения системного окна.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize;
        }

        /// <summary>Монитор и доступная рабочая область.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor, Work;
            public int Flags;
        }

        /// <summary>Выбирает монитор, на котором находится окно.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);

        /// <summary>Получает геометрию экрана и его рабочей области.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    }
}
