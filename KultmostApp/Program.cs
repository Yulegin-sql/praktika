using System;
using System.Configuration;
using System.Windows.Forms;

namespace KultmostApp
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var connection = ConfigurationManager.ConnectionStrings["Kultmost"];
            if (connection == null)
            {
                MessageBox.Show("Добавьте строку подключения Kultmost в App.config.", "Культурный мост");
                return;
            }
            Application.Run(new MainForm(new Database(connection.ConnectionString)));
        }
    }
}
