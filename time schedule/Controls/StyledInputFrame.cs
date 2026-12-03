using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
#if DEBUG
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
#endif

namespace time_schedule
{
    /// <summary>
    /// Общая плоская рамка штатного элемента ввода. Сохраняет исходный экземпляр,
    /// данные и обработчики, поэтому не подменяет поведение WinForms-контрола.
    /// </summary>
    internal abstract class StyledInputFrame : UserControl
    {
        /// <summary>Исходное поле, сохраняющее управление вводом и фокусом.</summary>
        private readonly Control input;

        /// <summary>Использует внешнюю геометрию исходного поля без расширения рамки.</summary>
        private readonly bool preserveLayout;
        /// <summary>Высота исходного поля до применения визуального оформления.</summary>
        private int layoutHeight;

        /// <summary>Горизонтальный отступ содержимого в испытательном контракте.</summary>
        internal const int ContentInset = 6;

        /// <summary>Разрешает уточнение оформления без изменения ранее принятой оболочки.</summary>
        protected bool PreservesLayout { get { return preserveLayout; } }

        /// <summary>Создаёт общую оболочку вокруг существующего поля.</summary>
        /// <param name="control">Оформляемое поле ввода.</param>
        /// <param name="preserveLayout">Сохранять внешние границы и свойства компоновки.</param>
        protected StyledInputFrame(Control control, bool preserveLayout = false)
        {
            input = control ?? throw new ArgumentNullException(nameof(control));
            this.preserveLayout = preserveLayout;
            if (preserveLayout) AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            BackColor = ThemeManager.Palette.Window;
            ThemeManager.Changed += ThemeChanged;
            input.Enter += InputFocusChanged;
            input.Leave += InputFocusChanged;
            input.EnabledChanged += InputFocusChanged;
            input.Disposed += InputDisposed;
        }

        /// <summary>Подключает рамку к исходному родителю, сохраняя исходные координаты поля.</summary>
        internal bool Attach()
        {
            Control originalParent = input.Parent;
            if (originalParent == null || originalParent.IsDisposed) return false;
#if DEBUG
            if (this is StyledNumericInputFrame && input is NumericUpDown originalNumber)
                NumericFrameDiagnostics.Capture(originalNumber, this, null, NumericDiagnosticPhase.BeforeAttach);
#endif
            Rectangle originalBounds = input.Bounds;
            int originalIndex = originalParent.Controls.GetChildIndex(input);
            if (preserveLayout)
                AttachPreservingLayout(originalParent, originalBounds, originalIndex);
            else
                AttachLegacyLayout(originalParent, originalBounds, originalIndex);
            OnAttached();
            UpdateTrialBackground();
            UpdateTrialInputColors();
            UpdateInputBounds();
#if DEBUG
            if (this is StyledNumericInputFrame numericFrame && input is NumericUpDown attachedNumber)
            {
                NumericFrameDiagnostics.Capture(attachedNumber, this,
                    numericFrame.DiagnosticSpinner, NumericDiagnosticPhase.AfterLayout);
                if (IsHandleCreated)
                    BeginInvoke(new MethodInvoker(() =>
                    {
                        if (!IsDisposed && !attachedNumber.IsDisposed)
                            NumericFrameDiagnostics.Capture(attachedNumber, this,
                                numericFrame.DiagnosticSpinner, NumericDiagnosticPhase.AfterShown);
                    }));
            }
#endif
            Invalidate();
            return true;
        }

        /// <summary>Сохраняет ранее принятый вариант рамки на рабочих формах.</summary>
        /// <param name="originalParent">Исходный контейнер.</param>
        /// <param name="originalBounds">Границы поля до оформления.</param>
        /// <param name="originalIndex">Положение поля среди соседних контролов.</param>
        private void AttachLegacyLayout(Control originalParent, Rectangle originalBounds, int originalIndex)
        {
            AnchorStyles originalAnchor = input.Anchor;
            int originalTabIndex = input.TabIndex;
            originalParent.SuspendLayout();
            SuspendLayout();
            try
            {
                Font = originalParent.Font;
                Bounds = new Rectangle(originalBounds.Left - 2, originalBounds.Top - 2,
                    originalBounds.Width + 4, originalBounds.Height + 4);
                Anchor = originalAnchor;
                originalParent.Controls.Add(this);
                originalParent.Controls.SetChildIndex(this, originalIndex);
                Controls.Add(input);
                input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                input.Location = new Point(2, 2);
                input.Width = originalBounds.Width;
                input.TabIndex = originalTabIndex;
                TabIndex = originalTabIndex;
            }
            finally
            {
                ResumeLayout(true);
                originalParent.ResumeLayout(true);
            }
        }

        /// <summary>Заменяет поле в компоновке его рамкой, сохраняя исходный экземпляр внутри.</summary>
        /// <param name="parent">Исходный контейнер.</param>
        /// <param name="bounds">Исходная внешняя геометрия.</param>
        /// <param name="index">Исходный индекс в коллекции родителя.</param>
        private void AttachPreservingLayout(Control parent, Rectangle bounds, int index)
        {
            var table = parent as TableLayoutPanel;
            var flow = parent as FlowLayoutPanel;
            var cell = table == null ? default(TableLayoutPanelCellPosition) : table.GetCellPosition(input);
            int rowSpan = table == null ? 1 : table.GetRowSpan(input);
            int columnSpan = table == null ? 1 : table.GetColumnSpan(input);
            bool flowBreak = flow != null && flow.GetFlowBreak(input);
            parent.SuspendLayout();
            SuspendLayout();
            try
            {
                layoutHeight = bounds.Height;
                Font = input.Font;
                Margin = input.Margin;
                Bounds = bounds;
                TabIndex = input.TabIndex;
                Anchor = input.Anchor;
                Dock = input.Dock;
                input.Dock = DockStyle.None;
                Controls.Add(input);
                input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                parent.Controls.Add(this);
                parent.Controls.SetChildIndex(this, index);
                if (table != null)
                {
                    table.SetCellPosition(this, cell);
                    table.SetRowSpan(this, rowSpan);
                    table.SetColumnSpan(this, columnSpan);
                }
                if (flow != null) flow.SetFlowBreak(this, flowBreak);
            }
            finally
            {
                ResumeLayout(false);
                parent.ResumeLayout(true);
            }
#if DEBUG
            Debug.WriteLine("TS-04 layout: " + input.Name + " / " + parent.Name +
                ": z=" + index + " -> " + parent.Controls.GetChildIndex(this) +
                ", bounds=" + bounds + " -> " + Bounds + ", dock=" + Dock + ", anchor=" + Anchor);
#endif
        }

        /// <summary>Позволяет специализированной оболочке завершить подключение к полю.</summary>
        protected virtual void OnAttached() { }

        /// <summary>Внутренние отступы исходного поля от визуальной рамки.</summary>
        protected virtual Padding InputInsets
        {
            get { return preserveLayout ? new Padding(ContentInset, 2, ContentInset, 2) : new Padding(2); }
        }

        /// <summary>Сохраняет размер поля при изменении размеров содержащей его панели.</summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateInputBounds();
        }

        /// <summary>Учитывает высоту нативного поля при растяжении однострочной ячейки через Dock.</summary>
        private int FrameHeight
        {
            get
            {
                if (!preserveLayout || input == null || input is TextBoxBase text && text.Multiline)
                    return ClientSize.Height;
                return Math.Min(ClientSize.Height, Math.Max(layoutHeight, input.PreferredSize.Height + InputInsets.Vertical));
            }
        }

        /// <summary>Центрирует однострочное поле внутри рамки, а многострочному предоставляет всю область.</summary>
        private void UpdateInputBounds()
        {
            if (input == null || input.IsDisposed || input.Parent != this) return;
            Padding insets = InputInsets;
            input.Width = Math.Max(1, ClientSize.Width - insets.Left - insets.Right);
            int height = FrameHeight;
            if (input is TextBoxBase text && (text.Multiline || preserveLayout && !text.AutoSize))
                input.Height = Math.Max(1, height - insets.Vertical);
            input.Top = preserveLayout && input is TextBoxBase multiline && multiline.Multiline
                ? insets.Top : Math.Max(insets.Top, (height - input.Height) / 2);
            input.Left = insets.Left;
        }

        /// <summary>Рисует матовую рамку с радиусом четыре пикселя из общей палитры.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette colors = ThemeManager.Palette;
            e.Graphics.Clear(Parent == null ? colors.Window : Parent.BackColor);
            Rectangle bounds = new Rectangle(0, 0, Width - 1, FrameHeight - 1);
            if (bounds.Width < 2 || bounds.Height < 2) return;
            Color outline = ThemeVisuals.InputBorderColor(input.Enabled, input.ContainsFocus);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath shape = ThemeVisuals.InputPath(bounds))
            using (SolidBrush fill = new SolidBrush(input.BackColor))
            using (Pen pen = new Pen(outline))
            {
                e.Graphics.FillPath(fill, shape);
                e.Graphics.DrawPath(pen, shape);
            }
        }

        /// <summary>Синхронизирует фон под скруглениями с фактическим контейнером.</summary>
        private void UpdateTrialBackground()
        {
            if (!preserveLayout || Parent == null || IsDisposed || Disposing) return;
            if (BackColor != Parent.BackColor) BackColor = Parent.BackColor;
        }

        /// <summary>Поддерживает фон декораторов при изменении цвета родителя.</summary>
        /// <param name="e">Данные события изменения цвета.</param>
        protected override void OnParentBackColorChanged(EventArgs e)
        {
            base.OnParentBackColorChanged(e);
            UpdateTrialBackground();
        }

        /// <summary>Согласует поверхность числового поля и списка с состоянием доступности в новом режиме.</summary>
        private void UpdateTrialInputColors()
        {
            if (!preserveLayout || input.IsDisposed || input is TextBoxBase) return;
            ThemePalette palette = ThemeManager.Palette;
            Color background = input.Enabled ? palette.Surface : palette.ButtonDisabled;
            Color foreground = input.Enabled ? palette.Text : ThemeVisuals.DisabledText;
            if (input.BackColor != background) input.BackColor = background;
            if (input.ForeColor != foreground) input.ForeColor = foreground;
        }

        /// <summary>Обновляет границу при фокусе, блокировке и смене темы.</summary>
        private void InputFocusChanged(object sender, EventArgs e)
        {
            UpdateTrialInputColors();
            Invalidate();
        }

        /// <summary>Не удерживает оболочку после уничтожения исходного поля.</summary>
        private void InputDisposed(object sender, EventArgs e) { if (!IsDisposed) Dispose(); }

        /// <summary>Обновляет рамку без изменения значения или режима ввода.</summary>
        private void ThemeChanged(object sender, EventArgs e)
        {
            UpdateTrialBackground();
            UpdateTrialInputColors();
            Invalidate();
#if DEBUG
            if (this is StyledNumericInputFrame numericFrame &&
                input is NumericUpDown number && IsHandleCreated && !IsDisposed)
                BeginInvoke(new MethodInvoker(() =>
                {
                    if (!IsDisposed && !number.IsDisposed)
                        NumericFrameDiagnostics.Capture(number, this,
                            numericFrame.DiagnosticSpinner, NumericDiagnosticPhase.ThemeChanged);
                }));
#endif
        }

        /// <summary>Освобождает подписки и графические ресурсы оболочки.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ThemeManager.Changed -= ThemeChanged;
                input.Enter -= InputFocusChanged;
                input.Leave -= InputFocusChanged;
                input.EnabledChanged -= InputFocusChanged;
                input.Disposed -= InputDisposed;
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Общая рамка обычного TextBox без замены его экземпляра.</summary>
    internal sealed class StyledPlainInputFrame : StyledInputFrame
    {
        /// <summary>Сохраняемая строка ввода.</summary>
        private readonly TextBoxBase text;
        /// <summary>Разрешает тематические полосы прокрутки в испытательной оболочке.</summary>
        private readonly bool themeScroll;

        /// <summary>Оформляет существующее текстовое поле любого поддерживаемого типа.</summary>
        /// <param name="control">Оригинальный текстовый контрол.</param>
        /// <param name="preserveLayout">Использовать новый контракт компоновки и прокрутки.</param>
        internal StyledPlainInputFrame(TextBoxBase control, bool preserveLayout = false) : base(control, preserveLayout)
        {
            text = control;
            themeScroll = preserveLayout;
        }

        /// <summary>Сохраняет полную высоту многострочной области и отступ до полосы прокрутки.</summary>
        protected override Padding InputInsets
        {
            get
            {
                if (!PreservesLayout || text == null) return base.InputInsets;
                if (text is StyledCalendarDateTextBox) return new Padding(2);
                return text.Multiline ? new Padding(ContentInset, 1, 2, 1) : base.InputInsets;
            }
        }

        /// <summary>Убирает двойную системную рамку и оформляет имеющиеся нативные полосы прокрутки.</summary>
        protected override void OnAttached()
        {
            text.BorderStyle = BorderStyle.None;
            if (themeScroll && text.Multiline) new StyledTextScrollOverlay(text);
        }
    }

    /// <summary>
    /// Единая визуальная оболочка штатного NumericUpDown. Сохраняет исходный контрол
    /// владельцем значения и событий, а рамку, внутренний отступ и стрелки держит вместе.
    /// </summary>
    internal sealed class StyledNumericInputFrame : StyledInputFrame
    {
        /// <summary>Исходное числовое поле со штатной логикой WinForms.</summary>
        private readonly NumericUpDown number;
        /// <summary>Декоративные стрелки, принадлежащие той же визуальной оболочке.</summary>
        private StyledNumericSpinner spinner;

        /// <summary>Оформляет существующее числовое поле без изменения его типа и событий.</summary>
        /// <param name="control">Оригинальное числовое поле.</param>
        /// <param name="preserveLayout">Сохранять внешние границы при компоновке.</param>
        internal StyledNumericInputFrame(NumericUpDown control, bool preserveLayout = false)
            : base(control, preserveLayout) { number = control; }

        /// <summary>Оставляет небольшой отступ текста от скруглённой левой границы.</summary>
        protected override Padding InputInsets
        {
            get { return PreservesLayout ? new Padding(ContentInset, 2, 4, 2) : new Padding(6, 2, 2, 2); }
        }

        /// <summary>Подключает рамку и стрелки как единый визуальный компонент.</summary>
        protected override void OnAttached()
        {
            number.BorderStyle = BorderStyle.None;
            spinner = new StyledNumericSpinner(number);
#if DEBUG
            NumericFrameDiagnostics.Capture(number, this, spinner, NumericDiagnosticPhase.OnAttached);
#endif
        }

#if DEBUG
        /// <summary>Доступ к декоративным стрелкам только для Debug-диагностики геометрии.</summary>
        internal Control DiagnosticSpinner { get { return spinner; } }
#endif

        /// <summary>Освобождает декоративные стрелки вместе с визуальной оболочкой.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && spinner != null)
            {
                spinner.Dispose();
                spinner = null;
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Занимает одну позицию компоновки, включая список и его существующие декораторы.</summary>
    internal sealed class StyledLayoutComboFrame : StyledInputFrame
    {
        /// <summary>Исходный список, не заменяемый оформлением.</summary>
        private readonly ComboBox combo;

        /// <summary>Создаёт контейнер для штатного поля и его поверхностей.</summary>
        internal StyledLayoutComboFrame(ComboBox control) : base(control, true) { combo = control; }

        /// <summary>Сохраняет полную ширину исходной поверхности списка.</summary>
        protected override Padding InputInsets { get { return Padding.Empty; } }

        /// <summary>Оставляет отрисовку единственной рамки существующим поверхностям списка.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? ThemeManager.Palette.Window : Parent.BackColor);
        }

        /// <summary>Использует общий декоратор для свободного ввода.</summary>
        protected override void OnAttached()
        {
            if (combo.DropDownStyle != ComboBoxStyle.DropDownList)
                ThemeControlStyler.EnsureInPlaceFrame(combo);
            combo.HandleCreated += UpdateEditInset;
            combo.FontChanged += UpdateEditInset;
            combo.DropDownStyleChanged += UpdateEditInset;
            UpdateEditInset(combo, EventArgs.Empty);
        }

        /// <summary>Восстанавливает отступ при пересоздании нативной строки и смене шрифта.</summary>
        private void UpdateEditInset(object sender, EventArgs e)
        {
            StyledComboPopupScrollBar.ApplyEditInset(combo, ContentInset);
        }

        /// <summary>Снимает подписки строки ввода вместе с испытательной оболочкой.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                combo.HandleCreated -= UpdateEditInset;
                combo.FontChanged -= UpdateEditInset;
                combo.DropDownStyleChanged -= UpdateEditInset;
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Рамка существующего DateTimePicker с сохранением Value, календаря и событий.</summary>
    internal sealed class StyledDatePickerFrame : StyledInputFrame
    {
        /// <summary>Оформляет существующее поле даты без его замены.</summary>
        internal StyledDatePickerFrame(DateTimePicker picker) : base(picker) { }
    }

    /// <summary>Рамка существующего ComboBox с собственной матовой стрелкой раскрытия.</summary>
    internal sealed class StyledComboBoxFrame : StyledInputFrame
    {
        /// <summary>Оригинальный список с неизменными данными, событиями и клавиатурой.</summary>
        private readonly ComboBox combo;
        /// <summary>Кнопка, заменяющая только рисунок стандартной стрелки.</summary>
        private readonly DropDownGlyph glyph;

        /// <summary>Оформляет существующий список без изменения DropDownStyle.</summary>
        internal StyledComboBoxFrame(ComboBox control) : base(control)
        {
            combo = control;
            glyph = new DropDownGlyph { TabStop = false, Cursor = Cursors.Hand };
            glyph.Click += GlyphClick;
            combo.EnabledChanged += ComboEnabledChanged;
            glyph.Enabled = combo.Enabled;
            Controls.Add(glyph);
        }

        /// <summary>Закрепляет рисунок стрелки поверх штатной области раскрытия.</summary>
        protected override void OnAttached()
        {
            base.OnAttached();
            UpdateGlyphBounds();
            glyph.BringToFront();
        }

        /// <summary>Сохраняет правильное положение стрелки при изменении ширины поля.</summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateGlyphBounds();
        }

        /// <summary>Размещает стрелку строго внутри исходного ComboBox.</summary>
        private void UpdateGlyphBounds()
        {
            if (combo == null || glyph == null) return;
            int width = Math.Min(18, Math.Max(0, combo.Width));
            glyph.SetBounds(combo.Right - width, combo.Top, width, combo.Height);
        }

        /// <summary>Раскрывает штатный список без изменения порядка выбора или режима ввода.</summary>
        private void GlyphClick(object sender, EventArgs e)
        {
            if (!combo.Enabled) return;
            combo.Focus();
            combo.DroppedDown = !combo.DroppedDown;
        }

        /// <summary>Согласует состояние стрелки с доступностью исходного списка.</summary>
        private void ComboEnabledChanged(object sender, EventArgs e)
        {
            glyph.Enabled = combo.Enabled;
            glyph.Invalidate();
        }

        /// <summary>Освобождает обработчики вместе с общей оболочкой.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                combo.EnabledChanged -= ComboEnabledChanged;
                glyph.Click -= GlyphClick;
            }
            base.Dispose(disposing);
        }

        /// <summary>Матовая пиктограмма раскрытия, общая для редактируемых и обычных ComboBox.</summary>
        private sealed class DropDownGlyph : Control
        {
            /// <summary>Создаёт двойную буферизацию для гладкой отрисовки.</summary>
            internal DropDownGlyph()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                ThemeManager.Changed += ThemeChanged;
            }

            /// <summary>Рисует небольшую стрелку с матовой подложкой выбранной темы.</summary>
            protected override void OnPaint(PaintEventArgs e)
            {
                ThemePalette palette = ThemeManager.Palette;
                e.Graphics.Clear(Enabled ? palette.Button : palette.ButtonDisabled);
                ThemeVisuals.DrawDropDownArrow(e.Graphics, ClientRectangle, Enabled);
            }

            /// <summary>Обновляет пиктограмму при смене темы.</summary>
            private void ThemeChanged(object sender, EventArgs e) { Invalidate(); }

            /// <summary>Не удерживает графическую кнопку подпиской после закрытия формы.</summary>
            protected override void Dispose(bool disposing)
            {
                if (disposing) ThemeManager.Changed -= ThemeChanged;
                base.Dispose(disposing);
            }
        }
    }

#if DEBUG
    /// <summary>Этапы наблюдения за геометрией числового поля без изменения его поведения.</summary>
    internal enum NumericDiagnosticPhase
    {
        BeforeAttach,
        OnAttached,
        AfterLayout,
        AfterShown,
        ThemeChanged
    }

    /// <summary>
    /// Диагностика NumericUpDown в Debug: WinForms-контролы, HWND, порядок наложения,
    /// границы нативного редактора и его текстовые отступы. В Release не компилируется.
    /// </summary>
    internal static class NumericFrameDiagnostics
    {
        /// <summary>Идентификатор запроса отступов стандартного поля Edit.</summary>
        private const int EmGetMargins = 0x00D4;
        /// <summary>Команда получения предыдущего окна в порядке наложения.</summary>
        private const uint GwHwndPrev = 3;
        /// <summary>Файл отдельного процесса в пользовательском каталоге Temp.</summary>
        private static readonly string LogPath = Path.Combine(Path.GetTempPath(),
            "TimeSchedule_TS04_Numeric_" + DateTime.Now.ToString("yyyyMMdd-HHmmss") +
            "_" + Process.GetCurrentProcess().Id + ".log");

        /// <summary>Описывает координаты Win32-окна на экране.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            /// <summary>Левая граница.</summary>
            internal int Left;
            /// <summary>Верхняя граница.</summary>
            internal int Top;
            /// <summary>Правая граница.</summary>
            internal int Right;
            /// <summary>Нижняя граница.</summary>
            internal int Bottom;
        }

        /// <summary>Обходит дочерние Win32-окна.</summary>
        private delegate bool EnumWindowsProc(IntPtr handle, IntPtr data);

        /// <summary>Получает Win32-класс окна.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr handle, StringBuilder name, int count);
        /// <summary>Получает экранные координаты Win32-окна.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr handle, out NativeRect bounds);
        /// <summary>Получает непосредственного родителя Win32-окна.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr handle);
        /// <summary>Получает соседа Win32-окна в порядке наложения.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr handle, uint command);
        /// <summary>Обходит все вложенные Win32-окна оболочки.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr data);
        /// <summary>Читает внутренние отступы нативного Edit без их изменения.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

        /// <summary>Сохраняет один снимок состояния поля и его декораторов.</summary>
        /// <param name="number">Штатный NumericUpDown.</param>
        /// <param name="frame">Создаваемая или уже подключённая оболочка.</param>
        /// <param name="spinner">Декоративные кнопки, если уже созданы.</param>
        /// <param name="phase">Момент измерения.</param>
        internal static void Capture(NumericUpDown number, Control frame, Control spinner, NumericDiagnosticPhase phase)
        {
            try { CaptureCore(number, frame, spinner, phase); }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                Debug.WriteLine("TS-04 Numeric diagnostic failure: " + exception);
            }
        }

        /// <summary>Собирает координаты и записывает их в журнал одного процесса.</summary>
        /// <param name="number">Существующее поле ввода чисел.</param>
        /// <param name="frame">Его визуальная оболочка.</param>
        /// <param name="spinner">Декоративный элемент, если доступен.</param>
        /// <param name="phase">Этап измерения геометрии.</param>
        private static void CaptureCore(NumericUpDown number, Control frame, Control spinner, NumericDiagnosticPhase phase)
        {
            if (number == null || number.IsDisposed || frame == null || frame.IsDisposed) return;
            var result = new StringBuilder();
            result.AppendLine("--- " + DateTime.Now.ToString("O") + " " +
                phase + " " + number.Name + " ---");
            result.AppendLine("Text=" + number.Text +
                " Border=" + number.BorderStyle + " Align=" + number.TextAlign +
                " Font=" + number.Font.Name + "/" + number.Font.SizeInPoints +
                " RightToLeft=" + number.RightToLeft);
            if (!number.IsHandleCreated) return;
            using (Graphics graphics = number.CreateGraphics())
                result.AppendLine("DPI=" + graphics.DpiX + "x" + graphics.DpiY);
            Control originReference = frame.Parent == null ? (Control)number : frame;
            WriteControl(result, number, originReference, "NumericUpDown");
            if (frame.Parent != null)
                WriteControl(result, frame, originReference, "VisualFrame");
            if (spinner != null && !spinner.IsDisposed)
                WriteControl(result, spinner, originReference, "StyledSpinner");
            foreach (Control child in number.Controls)
                WriteControl(result, child, originReference, "NumericChild");
            WriteOverlaps(result, frame.Parent == null ? (Control)number : frame);
            if (frame.IsHandleCreated)
            {
                result.AppendLine("HWND of visual frame and its descendants:");
                Point origin = frame.PointToScreen(Point.Empty);
                WriteNativeWindow(result, frame.Handle, origin);
                EnumChildWindows(frame.Handle, (handle, unused) =>
                {
                    WriteNativeWindow(result, handle, origin);
                    return true;
                }, IntPtr.Zero);
            }
            else if (number.IsHandleCreated)
            {
                result.AppendLine("HWND of NumericUpDown and its descendants before reparenting:");
                Point origin = number.PointToScreen(Point.Empty);
                WriteNativeWindow(result, number.Handle, origin);
                EnumChildWindows(number.Handle, (handle, unused) =>
                {
                    WriteNativeWindow(result, handle, origin);
                    return true;
                }, IntPtr.Zero);
            }
            result.AppendLine();
            File.AppendAllText(LogPath, result.ToString(), new UTF8Encoding(true));
            Debug.WriteLine("TS-04 Numeric diagnostic: " + LogPath);
        }

        /// <summary>Записывает управляемый контрол в координатах визуальной оболочки.</summary>
        /// <param name="result">Журнал измерения.</param>
        /// <param name="control">Измеряемый контрол.</param>
        /// <param name="frame">Начало общей системы координат.</param>
        /// <param name="role">Роль контрола в числовом поле.</param>
        private static void WriteControl(StringBuilder result, Control control, Control frame, string role)
        {
            Point screen = control.PointToScreen(Point.Empty);
            Point origin = frame.PointToScreen(Point.Empty);
            int z = control.Parent == null ? -1 : control.Parent.Controls.GetChildIndex(control);
            result.Append(role).Append(" type=").Append(control.GetType().FullName)
                .Append(" name=").Append(control.Name)
                .Append(" parent=").Append(control.Parent == null ? "(none)" : control.Parent.GetType().Name)
                .Append(" z=").Append(z)
                .Append(" frameXY=").Append(screen.X - origin.X).Append(',').Append(screen.Y - origin.Y)
                .Append(" bounds=").Append(control.Bounds)
                .Append(" client=").Append(control.ClientRectangle)
                .Append(" visible=").Append(control.Visible)
                .Append(" enabled=").Append(control.Enabled)
                .Append(" region=").Append(control.Region == null ? "default" : "custom")
                .Append(" hwnd=").Append(control.IsHandleCreated ? control.Handle.ToString() : "none")
                .AppendLine();
            if (control is TextBoxBase edit)
            {
                result.Append("  Edit border=").Append(edit.BorderStyle)
                    .Append(" padding=").Append(edit.Padding)
                    .Append(" clippedClient=").Append(control.RectangleToScreen(control.ClientRectangle));
                if (edit.IsHandleCreated)
                {
                    int margins = unchecked((int)SendMessage(edit.Handle, EmGetMargins,
                        IntPtr.Zero, IntPtr.Zero).ToInt64());
                    result.Append(" EM_GETMARGINS(left,right)=")
                        .Append(margins & 0xFFFF).Append(',').Append((margins >> 16) & 0xFFFF);
                }
                result.AppendLine();
            }
        }

        /// <summary>Перечисляет соседние контролы, действительно пересекающие область поля.</summary>
        /// <param name="result">Журнал измерения.</param>
        /// <param name="visual">Исходное поле или его оболочка.</param>
        private static void WriteOverlaps(StringBuilder result, Control visual)
        {
            if (visual.Parent == null) return;
            result.AppendLine("Overlapping siblings of " + visual.GetType().Name + ":");
            foreach (Control sibling in visual.Parent.Controls)
            {
                if (ReferenceEquals(sibling, visual) || !sibling.Visible ||
                    !sibling.Bounds.IntersectsWith(visual.Bounds)) continue;
                result.Append("  ").Append(sibling.GetType().Name)
                    .Append(" name=").Append(sibling.Name)
                    .Append(" bounds=").Append(sibling.Bounds)
                    .Append(" z=").Append(visual.Parent.Controls.GetChildIndex(sibling))
                    .AppendLine();
            }
        }

        /// <summary>Записывает системный класс, границы и порядок HWND.</summary>
        /// <param name="result">Журнал измерения.</param>
        /// <param name="handle">Нативное окно.</param>
        /// <param name="origin">Начало общей системы координат на экране.</param>
        private static void WriteNativeWindow(StringBuilder result, IntPtr handle, Point origin)
        {
            var name = new StringBuilder(256);
            GetClassName(handle, name, name.Capacity);
            if (!GetWindowRect(handle, out NativeRect bounds)) return;
            result.Append("  hwnd=").Append(handle)
                .Append(" class=").Append(name)
                .Append(" parent=").Append(GetParent(handle))
                .Append(" prevZ=").Append(GetWindow(handle, GwHwndPrev))
                .Append(" frameRect=").Append(new Rectangle(bounds.Left - origin.X,
                    bounds.Top - origin.Y, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top))
                .AppendLine();
        }
    }
#endif
}
