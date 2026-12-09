using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Цвета стандартного WinForms-меню из единой палитры.</summary>
    internal sealed class MainThemeColorTable : ProfessionalColorTable
    {
        /// <summary>Активная палитра меню.</summary>
        private ThemePalette palette;
        /// <summary>Создаёт палитру меню.</summary>
        internal MainThemeColorTable(ThemePalette colors) { palette = colors; UseSystemColors = false; }
        /// <summary>Обновляет цвета без замены рендерера и пунктов меню.</summary>
        internal void SetPalette(ThemePalette colors) { palette = colors; }
        /// <summary>Фон выпадающего меню.</summary>
        public override Color ToolStripDropDownBackground => palette.Surface;
        /// <summary>Фон верхней панели меню.</summary>
        public override Color MenuStripGradientBegin => palette.Window;
        /// <summary>Фон верхней панели меню.</summary>
        public override Color MenuStripGradientEnd => palette.Window;
        /// <summary>Фон выделенного пункта.</summary>
        public override Color MenuItemSelected => palette.ButtonHover;
        /// <summary>Фон активного пункта.</summary>
        public override Color MenuItemSelectedGradientBegin => palette.ButtonHover;
        /// <summary>Фон активного пункта.</summary>
        public override Color MenuItemSelectedGradientEnd => palette.ButtonHover;
        /// <summary>Фон открытого пункта.</summary>
        public override Color MenuItemPressedGradientBegin => palette.ButtonPressed;
        /// <summary>Фон открытого пункта.</summary>
        public override Color MenuItemPressedGradientMiddle => palette.ButtonPressed;
        /// <summary>Фон открытого пункта.</summary>
        public override Color MenuItemPressedGradientEnd => palette.ButtonPressed;
        /// <summary>Цвет рамок меню.</summary>
        public override Color MenuBorder => palette.Grid;
        /// <summary>Граница выделенного пункта.</summary>
        public override Color MenuItemBorder => palette.Grid;
        /// <summary>Граница полос меню и подменю.</summary>
        public override Color ToolStripBorder => palette.Grid;
        /// <summary>Тёмная линия разделителя меню.</summary>
        public override Color SeparatorDark => palette.Grid;
        /// <summary>Светлая линия разделителя меню.</summary>
        public override Color SeparatorLight => palette.Surface;
        /// <summary>Начало области отметок и иконок.</summary>
        public override Color ImageMarginGradientBegin => palette.Surface;
        /// <summary>Середина области отметок и иконок.</summary>
        public override Color ImageMarginGradientMiddle => palette.Surface;
        /// <summary>Конец области отметок и иконок.</summary>
        public override Color ImageMarginGradientEnd => palette.Surface;
        /// <summary>Фон выбранного пункта с отметкой.</summary>
        public override Color CheckBackground => palette.ButtonHover;
        /// <summary>Фон отметки при наведении.</summary>
        public override Color CheckSelectedBackground => palette.ButtonPressed;
        /// <summary>Фон отметки при нажатии.</summary>
        public override Color CheckPressedBackground => palette.ButtonPressed;
    }

    /// <summary>Единый рендерер стрелок и текста обычных и контекстных меню.</summary>
    internal sealed class MainThemeMenuRenderer : ToolStripProfessionalRenderer
    {
        /// <summary>Палитра стрелок раскрытия и отключённых пунктов.</summary>
        private ThemePalette palette;
        /// <summary>Разрешает оформление строк только главного меню, не затрагивая контекстные меню задач.</summary>
        private readonly bool drawMainMenuSelection;

        /// <summary>Создаёт оформление меню с правильными цветами всех областей.</summary>
        internal MainThemeMenuRenderer(ThemePalette colors, bool drawMainSelection = false)
            : base(new MainThemeColorTable(colors))
        {
            palette = colors;
            drawMainMenuSelection = drawMainSelection;
        }

        /// <summary>Переключает цветовые токены существующего рендерера.</summary>
        internal void SetPalette(ThemePalette colors)
        {
            palette = colors;
            ((MainThemeColorTable)ColorTable).SetPalette(colors);
        }

        /// <summary>Оформляет выбранные пункты меню без системной градиентной рамки.</summary>
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!drawMainMenuSelection || !(e.Item is ToolStripMenuItem) ||
                e.Item.Width <= 1 || e.Item.Height <= 1)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }
            bool submenu = e.Item.Owner is ToolStripDropDown;
            Color background = e.Item.Selected && e.Item.Enabled
                ? palette.ButtonHover : submenu ? palette.Surface : palette.Window;
            Rectangle bounds = new Rectangle(Point.Empty, e.Item.Size);
            using (SolidBrush brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, bounds);
            if (e.Item.Selected && e.Item.Enabled)
            {
                Rectangle border = Rectangle.Inflate(bounds, -1, -1);
                using (Pen pen = new Pen(palette.Grid))
                    e.Graphics.DrawRectangle(pen, border);
            }
        }

        /// <summary>Рисует стрелки подменю читаемыми в обеих темах.</summary>
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Enabled ? palette.Text : palette.MutedText;
            base.OnRenderArrow(e);
        }

        /// <summary>Использует цвета темы также для выключенных пунктов.</summary>
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? palette.Text : palette.MutedText;
            base.OnRenderItemText(e);
        }
    }
}
