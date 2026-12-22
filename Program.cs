using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CampusWallet
{
    internal static class Program
    {
        internal static readonly string LocalPath = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "CampusWallet", "wallet.db");

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool firstInstance;
            using (var instance = new Mutex(true, @"Local\CampusWallet.StudentLedger", out firstInstance))
            {
                if (!firstInstance)
                {
                    MessageBox.Show("Campus Wallet is already open.", "Campus Wallet");
                    return;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--demo") >= 0)
                {
                    using (var demo = Ledger.Demo())
                    using (var window = new MainForm(demo,true)) Application.Run(window);
                    return;
                }
                CloudClient.RunRequest = SignInDialog.WaitForCloud;
                while (true)
                {
                    try
                    {
                        CloudClient selected;
                        using (var login = new SignInDialog())
                        {
                            if (login.ShowDialog() != DialogResult.OK) break;
                            selected = login.Client;
                        }
                        using (var client = selected)
                        {
                            if (client == null) Directory.CreateDirectory(Path.GetDirectoryName(LocalPath));
                            using (var wallet = client == null ? new Ledger(LocalPath) : new Ledger(client))
                            using (var window = new MainForm(wallet))
                            {
                                Application.Run(window);
                                if (!window.SwitchUser) break;
                            }
                        }
                    }
                    catch (Exception error)
                    {
                        MessageBox.Show(error.Message, "Campus Wallet", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }
    }
}
