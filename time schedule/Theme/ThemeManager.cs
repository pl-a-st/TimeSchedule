using System;
using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Поддерживаемые визуальные темы TimeSchedule.</summary>
    internal enum ThemeKind { Light, Dark }

    /// <summary>Цветовые токены для единого оформления приложения.</summary>
    internal sealed class ThemePalette
    {
        /// <summary>Фон окна.</summary>
        internal Color Window { get; private set; }
        /// <summary>Фон вспомогательной панели.</summary>
        internal Color Surface { get; private set; }
        /// <summary>Цвет основного текста.</summary>
        internal Color Text { get; private set; }
        /// <summary>Цвет вторичного текста.</summary>
        internal Color MutedText { get; private set; }
        /// <summary>Матовая поверхность обычной кнопки.</summary>
        internal Color Button { get; private set; }
        /// <summary>Матовая поверхность при наведении.</summary>
        internal Color ButtonHover { get; private set; }
        /// <summary>Матовая поверхность при нажатии.</summary>
        internal Color ButtonPressed { get; private set; }
        /// <summary>Поверхность отключённой кнопки.</summary>
        internal Color ButtonDisabled { get; private set; }
        /// <summary>Цвет акцентной кнопки.</summary>
        internal Color Accent { get; private set; }
        /// <summary>Цвет подсветки клавиатурного фокуса.</summary>
        internal Color Focus { get; private set; }
        /// <summary>Цвет внутренней рамки фокуса кнопок.</summary>
        internal Color ButtonFocus { get; private set; }
        /// <summary>Цвет линий сетки (проверяется на календаре отдельно).</summary>
        internal Color Grid { get; private set; }

        /// <summary>Создаёт отдельную палитру неактивного окна, не меняя цвета задач.</summary>
        /// <param name="kind">Выбранная пользователем тема.</param>
        internal static ThemePalette InactiveFor(ThemeKind kind)
        {
            if (kind == ThemeKind.Dark)
                return new ThemePalette
                {
                    Window = Color.FromArgb(61, 68, 78),
                    Surface = Color.FromArgb(69, 77, 87),
                    Text = Color.FromArgb(208, 213, 221),
                    MutedText = Color.FromArgb(174, 182, 194),
                    Button = Color.FromArgb(84, 93, 104),
                    ButtonHover = Color.FromArgb(100, 111, 125),
                    ButtonPressed = Color.FromArgb(74, 84, 97),
                    ButtonDisabled = Color.FromArgb(66, 72, 81),
                    Accent = Color.FromArgb(70, 104, 141),
                    Focus = Color.FromArgb(145, 177, 210),
                    ButtonFocus = Color.FromArgb(133, 149, 169),
                    Grid = Color.FromArgb(112, 124, 140)
                };
            return new ThemePalette
            {
                Window = Color.FromArgb(237, 242, 247),
                Surface = Color.FromArgb(245, 248, 251),
                Text = Color.FromArgb(55, 76, 101),
                MutedText = Color.FromArgb(82, 103, 128),
                Button = Color.FromArgb(224, 231, 239),
                ButtonHover = Color.FromArgb(211, 224, 238),
                ButtonPressed = Color.FromArgb(201, 216, 232),
                ButtonDisabled = Color.FromArgb(232, 236, 241),
                Accent = Color.FromArgb(199, 222, 243),
                Focus = Color.FromArgb(113, 157, 202),
                ButtonFocus = Color.FromArgb(117, 143, 171),
                Grid = Color.FromArgb(174, 190, 208)
            };
        }

        /// <summary>Переносит только известный токен оформления между состояниями окна.</summary>
        /// <param name="color">Текущий цвет уже оформленной поверхности.</param>
        /// <param name="target">Палитра нового состояния.</param>
        /// <remarks>Не предназначено для цветов задач, образцов RGB или иных бизнес-цветов.</remarks>
        internal Color Translate(Color color, ThemePalette target)
        {
            int value = color.ToArgb();
            if (value == Window.ToArgb()) return target.Window;
            if (value == Surface.ToArgb()) return target.Surface;
            if (value == Text.ToArgb()) return target.Text;
            if (value == MutedText.ToArgb()) return target.MutedText;
            if (value == Button.ToArgb()) return target.Button;
            if (value == ButtonHover.ToArgb()) return target.ButtonHover;
            if (value == ButtonPressed.ToArgb()) return target.ButtonPressed;
            if (value == ButtonDisabled.ToArgb()) return target.ButtonDisabled;
            if (value == Accent.ToArgb()) return target.Accent;
            if (value == Focus.ToArgb()) return target.Focus;
            if (value == ButtonFocus.ToArgb()) return target.ButtonFocus;
            if (value == Grid.ToArgb()) return target.Grid;
            if (value == ThemeVisuals.DisabledTextFor(this).ToArgb()) return ThemeVisuals.DisabledTextFor(target);
            return color;
        }

        private ThemePalette() { }

        /// <summary>Получает палитру без изменения бизнес-цветов задач.</summary>
        internal static ThemePalette For(ThemeKind kind)
        {
            if (kind == ThemeKind.Dark)
                return new ThemePalette
                {
                    Window = Color.FromArgb(30, 40, 55),
                    Surface = Color.FromArgb(36, 49, 67),
                    Text = Color.FromArgb(244, 248, 255),
                    MutedText = Color.FromArgb(190, 206, 226),
                    Button = Color.FromArgb(53, 72, 97),
                    ButtonHover = Color.FromArgb(65, 90, 121),
                    ButtonPressed = Color.FromArgb(42, 61, 88),
                    ButtonDisabled = Color.FromArgb(49, 56, 68),
                    Accent = Color.FromArgb(38, 102, 178),
                    Focus = Color.FromArgb(116, 182, 248),
                    ButtonFocus = Color.FromArgb(126, 145, 171),
                    Grid = Color.FromArgb(88, 107, 132)
                };
            return new ThemePalette
            {
                Window = Color.FromArgb(252, 253, 255),
                Surface = Color.FromArgb(244, 249, 255),
                Text = Color.FromArgb(25, 39, 60),
                MutedText = Color.FromArgb(71, 99, 133),
                Button = Color.FromArgb(208, 221, 238),
                ButtonHover = Color.FromArgb(197, 214, 234),
                ButtonPressed = Color.FromArgb(186, 206, 230),
                ButtonDisabled = Color.FromArgb(235, 240, 247),
                Accent = Color.FromArgb(178, 218, 252),
                Focus = Color.FromArgb(88, 158, 231),
                ButtonFocus = Color.FromArgb(96, 122, 155),
                Grid = Color.FromArgb(159, 183, 213)
            };
        }
    }

    /// <summary>Управляет выбранной темой в текущем процессе; подключение форм выполняется поэтапно.</summary>
    internal static class ThemeManager
    {
        /// <summary>Неизменяемая светлая палитра, переиспользуемая при рисовании элементов.</summary>
        private static readonly ThemePalette lightPalette = ThemePalette.For(ThemeKind.Light);
        /// <summary>Неизменяемая тёмная палитра, переиспользуемая при рисовании элементов.</summary>
        private static readonly ThemePalette darkPalette = ThemePalette.For(ThemeKind.Dark);
        /// <summary>Переиспользуемые палитры неактивных окон.</summary>
        private static readonly ThemePalette inactiveLightPalette = ThemePalette.InactiveFor(ThemeKind.Light);
        private static readonly ThemePalette inactiveDarkPalette = ThemePalette.InactiveFor(ThemeKind.Dark);

        /// <summary>Получает палитру окна; отсутствие владельца или Designer сохраняют основную палитру.</summary>
        /// <param name="control">Контрол или форма, для которых рисуется поверхность.</param>
        internal static ThemePalette PaletteFor(Control control)
        {
            if (ThemeApplication.IsStarted && control != null &&
                (control as StyledWindowForm ?? control.FindForm() as StyledWindowForm ?? ThemeApplication.ResolveControlForm(control)) is StyledWindowForm form &&
                !form.IsWindowActive)
                return Current == ThemeKind.Dark ? inactiveDarkPalette : inactiveLightPalette;
            return Palette;
        }

        /// <summary>Текущая тема приложения.</summary>
        internal static ThemeKind Current { get; private set; } = ThemeKind.Light;
        /// <summary>Текущие цвета оформления без создания нового объекта при каждом Paint.</summary>
        internal static ThemePalette Palette { get { return Current == ThemeKind.Dark ? darkPalette : lightPalette; } }
        /// <summary>Уведомление о смене темы для подключённых контролов.</summary>
        internal static event EventHandler Changed;

        /// <summary>Устанавливает тему и уведомляет подписчиков однократно.</summary>
        internal static void SetTheme(ThemeKind kind)
        {
            if (Current == kind) return;
            Current = kind;
            EventHandler changed = Changed;
            if (changed != null) changed(null, EventArgs.Empty);
        }
    }
}
