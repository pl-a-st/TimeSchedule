using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using time_schedule;

namespace time_schedule.Forms
{
    public partial class fmThemeAcceptance : UnifiedWindowForm
    {
        public fmThemeAcceptance()
        {
            InitializeComponent();
        }

        private void fmThemeAcceptance_Load(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {
            this.listBox1.Items.Add("Тест");
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (listBox1.Items.Count != 0)
            {
                listBox1.Items.RemoveAt(listBox1.Items.Count - 1);
            }
        }
    }
}
