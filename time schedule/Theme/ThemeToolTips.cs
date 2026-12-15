using System;
using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Оформляет компоненты ToolTip и штатные подсказки списков, не меняя текст, задержки или выбор элементов.</summary>
    internal static class ThemeToolTips
    {
        /// <summary>Компоненты с установленным тематическим оформлением.</summary>
        private static readonly ConditionalWeakTable<ToolTip, object> components = new ConditionalWeakTable<ToolTip, object>();
        /// <summary>Состояние оформления встроенных подсказок, привязанное к исходному контролу.</summary>
        private static readonly ConditionalWeakTable<Control, NativeTip> nativeTips = new ConditionalWeakTable<Control, NativeTip>();
        /// <summary>Штатные сообщения получения HWND встроенных подсказок и задания их цветов.</summary>
        private const int TreeGetToolTips = 0x1119, ListGetToolTips = 0x104E, SetTipBackground = 0x0413, SetTipText = 0x0414;

        /// <summary>Находит не входящие в Controls компоненты, объявленные в Designer формы, после её создания.</summary>
        internal static void ApplyForm(Form form)
        {
            for (Type type = form.GetType(); type != null && type != typeof(Form); type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(ToolTip).IsAssignableFrom(field.FieldType) && !typeof(IContainer).IsAssignableFrom(field.FieldType)) continue;
                    try
                    {
                        object value = field.GetValue(form);
                        if (value is ToolTip tip) ApplyComponent(tip, form);
                        else if (value is IContainer container)
                            foreach (IComponent component in container.Components)
                                if (component is ToolTip containedTip) ApplyComponent(containedTip, form);
                    }
                    catch (Exception ex) when (ex is MemberAccessException || ex is InvalidOperationException || ex is ArgumentException || ex is System.Security.SecurityException)
                    { System.Diagnostics.Trace.WriteLine("TS-04 tooltip discovery fallback: " + ex); }
                }
            }
        }

        /// <summary>Устанавливает общую палитру; не перехватывает чужую владельческую отрисовку.</summary>
        /// <param name="tip">Штатный компонент подсказки.</param>
        /// <param name="source">Контрол или форма, которым принадлежит компонент.</param>
        internal static void ApplyComponent(ToolTip tip, Control source)
        {
            bool attached = components.TryGetValue(tip, out _);
            if (tip.OwnerDraw && !attached) return;
            ThemePalette palette = ThemeManager.PaletteFor(source);
            tip.BackColor = palette.Surface;
            tip.ForeColor = palette.Text;
            if (attached) return;
            components.Add(tip, new object());
            tip.Popup += TipPopup;
            tip.Disposed += TipDisposed;
            if (tip.IsBalloon || tip.ToolTipIcon != ToolTipIcon.None || !string.IsNullOrEmpty(tip.ToolTipTitle)) return;
            tip.Draw += DrawTip;
            tip.OwnerDraw = true;
        }

        /// <summary>Получает палитру реального источника подсказки непосредственно перед показом.</summary>
        /// <param name="sender">Компонент подсказки.</param>
        /// <param name="e">Связанный контрол, в том числе вложенный в UserControl.</param>
        private static void TipPopup(object sender, PopupEventArgs e)
        {
            var tip = (ToolTip)sender;
            ThemePalette palette = ThemeManager.PaletteFor(e.AssociatedControl);
            if (tip.BackColor != palette.Surface) tip.BackColor = palette.Surface;
            if (tip.ForeColor != palette.Text) tip.ForeColor = palette.Text;
        }

        /// <summary>Рисует простую подсказку в штатных границах, сохраняя определённый WinForms размер окна.</summary>
        private static void DrawTip(object sender, DrawToolTipEventArgs e)
        {
            ThemePalette palette = ThemeManager.PaletteFor(e.AssociatedControl);
            try
            {
                using (var brush = new SolidBrush(palette.Surface)) e.Graphics.FillRectangle(brush, e.Bounds);
                if (e.Bounds.Width > 1 && e.Bounds.Height > 1)
                    using (var pen = new Pen(palette.Grid)) e.Graphics.DrawRectangle(pen, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, e.Font, e.Bounds, palette.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            {
                System.Diagnostics.Trace.WriteLine("TS-04 tooltip draw fallback: " + ex);
                try { e.DrawBackground(); e.DrawBorder(); e.DrawText(); }
                catch (Exception fallback) when (fallback is ExternalException || fallback is ArgumentException || fallback is InvalidOperationException)
                { System.Diagnostics.Trace.WriteLine("TS-04 tooltip default drawing failed: " + fallback); }
            }
        }

        /// <summary>Снимает подписки вместе с исходным компонентом.</summary>
        private static void TipDisposed(object sender, EventArgs e)
        {
            ToolTip tip = (ToolTip)sender;
            tip.Draw -= DrawTip;
            tip.Popup -= TipPopup;
            tip.Disposed -= TipDisposed;
            components.Remove(tip);
        }

        /// <summary>Состояние развёрнутой справочной подсказки, принадлежащей штатному ToolTip.</summary>
        private sealed class HelpContent
        {
            /// <summary>Заголовок и текст с отдельными абзацами.</summary>
            internal string Title, Text;
        }

        /// <summary>Настроенные развёрнутые подсказки, не затрагивающие обычные подсказки приложения.</summary>
        private static readonly ConditionalWeakTable<ToolTip, HelpContent> help = new ConditionalWeakTable<ToolTip, HelpContent>();

        /// <summary>Показывает оформленную справку с заголовком и переносом строк на общем тематическом механизме.</summary>
        /// <param name="tip">Выделенный компонент справки.</param>
        /// <param name="owner">Контрол, которому принадлежит подсказка.</param>
        /// <param name="title">Название поля.</param>
        /// <param name="body">Пояснение с абзацами.</param>
        /// <param name="location">Положение относительно владельца.</param>
        internal static void ShowHelp(ToolTip tip, Control owner, string title, string body, Point location)
        {
            ApplyComponent(tip, owner);
            if (!help.TryGetValue(tip, out HelpContent content))
            {
                content = new HelpContent(); help.Add(tip, content);
                tip.Draw -= DrawTip; tip.Draw += DrawHelp;
                tip.Popup += SizeHelp; tip.Disposed += HelpDisposed;
            }
            content.Title = title; content.Text = body;
            tip.Show(title + "\r\n" + body, owner, location);
        }

        /// <summary>Одинаковые параметры для расчёта и отрисовки каждого абзаца.</summary>
        private const TextFormatFlags HelpTextFlags = TextFormatFlags.Left | TextFormatFlags.Top |
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        /// <summary>Разделяет справку на абзацы, сохраняя пустые строки как интервалы.</summary>
        private static string[] HelpParagraphs(string text) => (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        /// <summary>Измеряет тот же абзац и шрифт, которые используются при отрисовке; учитывает запас по высоте.</summary>
        /// <param name="graphics">Контекст соответствующего экрана.</param>
        /// <param name="text">Один абзац либо пустой разделитель.</param>
        /// <param name="font">Фактический шрифт заголовка или текста.</param>
        /// <param name="width">Доступная ширина в пикселях.</param>
        private static int HelpTextHeight(Graphics graphics, string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text)) return Math.Max(4, font.Height / 2);
            return Math.Max(font.Height, TextRenderer.MeasureText(graphics, text, font, new Size(width, 10000), HelpTextFlags).Height) + 2;
        }

        /// <summary>Рассчитывает размер справки по высоте заголовка и каждого абзаца в фактическом шрифте владельца.</summary>
        private static void SizeHelp(object sender, PopupEventArgs e)
        {
            if (!help.TryGetValue((ToolTip)sender, out HelpContent content)) return;
            Font font = e.AssociatedControl.Font;
            int width = Math.Max(240, Math.Min(420, Screen.FromControl(e.AssociatedControl).WorkingArea.Width - 48));
            try
            {
                using (var graphics = e.AssociatedControl.CreateGraphics())
                using (var titleFont = new Font(font, FontStyle.Bold))
                {
                    int innerWidth = width - 32;
                    int height = 34 + HelpTextHeight(graphics, "ⓘ  " + content.Title, titleFont, innerWidth);
                    foreach (string paragraph in HelpParagraphs(content.Text))
                        height += HelpTextHeight(graphics, paragraph, font, innerWidth);
                    e.ToolTipSize = new Size(width, height);
                }
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            { System.Diagnostics.Trace.TraceWarning("Размер справочной подсказки: " + ex); e.Cancel = true; }
        }

        /// <summary>Рисует заголовок, разделитель и многострочный текст в палитре владельца.</summary>
        private static void DrawHelp(object sender, DrawToolTipEventArgs e)
        {
            if (!help.TryGetValue((ToolTip)sender, out HelpContent content)) { DrawTip(sender, e); return; }
            var palette = ThemeManager.PaletteFor(e.AssociatedControl);
            try
            {
                using (var fill = new SolidBrush(palette.Surface)) e.Graphics.FillRectangle(fill, e.Bounds);
                Font font = e.AssociatedControl.Font;
                int width = Math.Max(1, e.Bounds.Width - 24);
                int x = e.Bounds.Left + 12, y = e.Bounds.Top + 8;
                using (var titleFont = new Font(font, FontStyle.Bold))
                {
                    string title = "ⓘ  " + content.Title;
                    int height = HelpTextHeight(e.Graphics, title, titleFont, width);
                    TextRenderer.DrawText(e.Graphics, title, titleFont, new Rectangle(x, y, width, height), palette.Text, HelpTextFlags);
                    y += height + 5;
                }
                using (var border = new Pen(palette.Grid))
                {
                    e.Graphics.DrawRectangle(border, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
                    e.Graphics.DrawLine(border, x, y, e.Bounds.Right - 12, y);
                }
                y += 7;
                foreach (string paragraph in HelpParagraphs(content.Text))
                {
                    int height = HelpTextHeight(e.Graphics, paragraph, font, width);
                    if (paragraph.Length > 0)
                        TextRenderer.DrawText(e.Graphics, paragraph, font, new Rectangle(x, y, width, height), palette.Text, HelpTextFlags);
                    y += height;
                }
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            { System.Diagnostics.Trace.TraceWarning("Справочная подсказка: " + ex); DrawTip(sender, e); }
        }

        /// <summary>Снимает дополнительные подписки при освобождении компонента.</summary>
        private static void HelpDisposed(object sender, EventArgs e)
        {
            var tip = (ToolTip)sender;
            tip.Draw -= DrawHelp; tip.Popup -= SizeHelp; tip.Disposed -= HelpDisposed;
            help.Remove(tip);
        }

        /// <summary>Оформляет встроенное окно подсказок TreeView/ListView, в том числе окно, созданное позже.</summary>
        internal static void ApplyControl(Control control)
        {
            if (!(control is TreeView) && !(control is ListView)) return;
            if (!nativeTips.TryGetValue(control, out NativeTip state))
            {
                state = new NativeTip(control);
                nativeTips.Add(control, state);
            }
            state.Refresh();
        }

        /// <summary>Наблюдает за встроенной подсказкой, не владея её HWND и не уничтожая его.</summary>
        private sealed class NativeTip
        {
            /// <summary>Исходный контрол, создающий подсказки.</summary>
            private readonly Control source;
            /// <summary>HWND и палитра, которым уже переданы цвета.</summary>
            private IntPtr themed;
            private ThemePalette applied;
            /// <summary>Подписывается на создание HWND и возможное ленивое создание подсказки.</summary>
            internal NativeTip(Control control)
            {
                source = control;
                source.HandleCreated += HandleCreated;
                source.HandleDestroyed += HandleDestroyed;
                source.MouseMove += MouseMove;
                source.Disposed += Disposed;
            }
            /// <summary>Восстанавливает оформление после пересоздания исходного HWND.</summary>
            private void HandleCreated(object sender, EventArgs e) { Refresh(); }
            /// <summary>Сбрасывает сведения об уже уничтоженной подсказке.</summary>
            private void HandleDestroyed(object sender, EventArgs e) { themed = IntPtr.Zero; applied = null; }
            /// <summary>Проверяет нативную подсказку после возможного ленивого создания.</summary>
            private void MouseMove(object sender, MouseEventArgs e) { Refresh(); }
            /// <summary>Передаёт цвета реально существующему окну подсказки один раз на HWND и палитру.</summary>
            internal void Refresh()
            {
                if (source.IsDisposed || source.Disposing || !source.IsHandleCreated || !ThemeBasicControls.IsPilot(source)) return;
                IntPtr hwnd = SendMessage(source.Handle, source is TreeView ? TreeGetToolTips : ListGetToolTips, IntPtr.Zero, IntPtr.Zero);
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) { themed = IntPtr.Zero; applied = null; return; }
                ThemePalette palette = ThemeManager.PaletteFor(source);
                if (themed == hwnd && ReferenceEquals(applied, palette)) return;
                try
                {
                    int result = SetWindowTheme(hwnd, string.Empty, string.Empty);
                    if (result < 0) throw new ExternalException("Не удалось применить цвета встроенной подсказки.", result);
                    SendMessage(hwnd, SetTipBackground, new IntPtr(ColorTranslator.ToWin32(palette.Surface)), IntPtr.Zero);
                    SendMessage(hwnd, SetTipText, new IntPtr(ColorTranslator.ToWin32(palette.Text)), IntPtr.Zero);
                }
                catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
                { System.Diagnostics.Trace.WriteLine("TS-04 native tooltip fallback: " + ex); }
                themed = hwnd;
                applied = palette;
            }
            /// <summary>Снимает наблюдение, не изменяя время жизни нативной подсказки.</summary>
            private void Disposed(object sender, EventArgs e)
            {
                source.HandleCreated -= HandleCreated;
                source.HandleDestroyed -= HandleDestroyed;
                source.MouseMove -= MouseMove;
                source.Disposed -= Disposed;
                nativeTips.Remove(source);
            }
        }
        /// <summary>Управляет системным стилем окна подсказки.</summary>
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);
        /// <summary>Передаёт штатную команду подсказке или исходному контролу.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        /// <summary>Проверяет существование нативного HWND.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindow(IntPtr hwnd);
    }
}
