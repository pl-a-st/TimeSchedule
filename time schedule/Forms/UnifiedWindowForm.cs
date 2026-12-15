using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Базовая форма новых окон с автоматическим применением единого пула контролов TimeSchedule.</summary>
    public class UnifiedWindowForm : StyledWindowForm
    {
        /// <summary>Создаёт пустую форму, доступную для наследования и редактирования в Windows Forms Designer.</summary>
        public UnifiedWindowForm() { }

        /// <summary>Увеличивает ширину окна, сохраняя центрирование в пределах рабочей области.</summary>
        /// <param name="owner">Родительское окно таблицы.</param>
        /// <param name="desiredWidth">Необходимая общая ширина с учётом окружающих элементов.</param>
        internal static void ExpandForTable(Form owner, int desiredWidth)
        {
            Rectangle area = Screen.FromControl(owner).WorkingArea;
            int width = System.Math.Min(area.Width, desiredWidth);
            if (width <= owner.Width) return;
            Form parent = owner.Owner;
            Rectangle anchor = owner.StartPosition == FormStartPosition.CenterParent && parent != null &&
                !parent.IsDisposed && parent.WindowState != FormWindowState.Minimized ? parent.Bounds : owner.Bounds;
            int centerX = anchor.Left + anchor.Width / 2;
            owner.Width = width;
            owner.Left = System.Math.Max(area.Left, System.Math.Min(centerX - owner.Width / 2, area.Right - owner.Width));
        }

    }
}
