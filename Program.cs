using System;
using System.Windows.Forms;
using AureumFarm.Forms;
using AureumFarm.Utils;

namespace AureumFarm
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                Logger.Error("Program", "Unhandled UI exception", e.Exception);
            };

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                Logger.Error("Program", "Unhandled domain exception", ex);
            };

            Application.Run(new MainWindowForm());
        }
    }
}
