using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Shenglu
{
    internal static class AppIconHelper
    {
        public static Icon Get()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (s == null) return null;
                    return new Icon(s);
                }
            }
            catch
            {
                return null;
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                Theme.Dpi = g.DpiX / 96f;
            }
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show("程序遇到问题：" + e.Exception.Message, "声录", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            MainForm form = new MainForm();
#if AUTOTEST
            string autoDir = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--autotest") autoDir = args[i + 1];
            }
            if (autoDir != null) form.EnableAutoTest(autoDir);
#endif
            Application.Run(form);
        }
    }
}
