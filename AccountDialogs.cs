using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CampusWallet
{
    internal sealed class SignInDialog : WalletDialog
    {
        private readonly TextBox user, password, confirm;
        private readonly Label confirmLabel, hint;
        private readonly WalletButton primary, switchMode;
        private bool register;
        internal CloudClient Client { get; private set; }

        internal SignInDialog() : base("Campus Wallet",534)
        {
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            var status = Style.TextOn(this,"",24,55,430,32,13,true,Style.Teal);
            try
            {
                var address = CloudClient.Endpoint();
                status.Text = "Cloud server   ·   " + address.Authority;
            }
            catch { status.Text = "Check cloud-api.txt before signing in."; status.ForeColor = Style.Rust; }

            Caption("Username",24,94);
            user = Input(24,123,430,32);
            Caption("Password",24,163);
            password = Input(24,192,430,128);
            password.UseSystemPasswordChar = true;
            confirmLabel = Style.TextOn(this,"Confirm password",24,232,430,24,14,true);
            confirm = Input(24,261,430,128);
            confirm.UseSystemPasswordChar = true;
            hint = Style.TextOn(this,"",24,231,430,59,14,false,Style.Muted);
            primary = Style.ButtonOn(this,"Sign in",24,313,430,43,SignIn,true);
            switchMode = Style.ButtonOn(this,"Create an account",24,363,430,39,() => {
                register = !register;
                SetMode();
            });
            switchMode.Outline = false;
            switchMode.ForeColor = Style.Purple;
            var local = Style.ButtonOn(this,"Use local wallet",24,425,430,42,() => { DialogResult = DialogResult.OK; });
            local.Fill = Style.Canvas;
            Style.TextOn(this,"Local expenses stay on this Windows profile. Copy them to an empty cloud wallet later from Account.",
                24,471,430,52,13,false,Style.Muted);
            AcceptButton = primary;
            SetMode();
        }

        private void SetMode()
        {
            confirm.Visible = confirmLabel.Visible = register;
            confirm.Clear();
            hint.SetBounds(24,register ? 290 : 228,430,register ? 22 : 64);
            hint.Text = register ? "Use 12–128 characters for your password." :
                "Sign in to open your own trips, bills and payments. New here? Create an account with a unique username.";
            hint.Font = Style.FontOf(register ? 12 : 14);
            primary.Text = register ? "Create account" : "Sign in";
            switchMode.Text = register ? "Already registered? Sign in" : "Create an account";
            user.Focus();
            Invalidate();
        }

        private void SignIn()
        {
            if (register && password.Text != confirm.Text)
                throw new InvalidOperationException("Passwords do not match.");
            var client = new CloudClient(user.Text);
            try
            {
                client.SignIn(password.Text,register);
                Client = client;
                DialogResult = DialogResult.OK;
            }
            catch { client.Dispose(); throw; }
            finally { password.Clear(); confirm.Clear(); }
        }

        internal static Reply WaitForCloud(string text, Func<Reply> work)
        {
            Reply response = null;
            Exception failure = null;
            bool done = false;
            using (var dialog = new Form {
                Text = "Campus Wallet", ClientSize = new Size(330,95), ControlBox = false,
                ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, BackColor = Color.White, UseWaitCursor = true
            })
            {
                Style.TextOn(dialog,text,20,10,290,42,16,true,Style.Purple);
                dialog.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, Bounds = new Rectangle(20,58,290,10) });
                dialog.FormClosing += (s,e) => { if (!done) e.Cancel = true; };
                dialog.Shown += async delegate {
                    try { response = await Task.Run(work); }
                    catch (Exception e) { failure = e; }
                    finally { done = true; dialog.Close(); }
                };
                var parent = Form.ActiveForm;
                if (parent == null)
                {
                    dialog.StartPosition = FormStartPosition.CenterScreen;
                    dialog.ShowDialog();
                }
                else dialog.ShowDialog(parent);
            }
            if (failure != null) throw failure;
            return response;
        }
    }

    internal sealed class AccountDialog : WalletDialog
    {
        internal bool SwitchUser { get; private set; }
        private readonly Ledger ledger;

        internal AccountDialog(Ledger active) : base("Account",345)
        {
            ledger = active;
            bool online = active.Cloud != null;
            Style.TextOn(this,online ? "Signed in as  " + active.Cloud.User : "Local wallet",24,54,430,33,17,true,Style.Teal);
            if (online)
            {
                Style.TextOn(this,"Changes save to MongoDB while connected. Refresh to see changes from another PC.",
                    24,92,430,54,14,false,Style.Muted);
                Style.ButtonOn(this,"Refresh cloud wallet",24,153,430,39,() => {
                    active.Refresh();
                    DialogResult = DialogResult.OK;
                },true);
                var copy = Style.ButtonOn(this,"Copy local wallet to cloud",24,202,430,39,CopyLocal);
                copy.Enabled = active.Empty && File.Exists(Program.LocalPath);
                Style.TextOn(this,copy.Enabled ? "The local copy will stay on this PC." :
                    "Copy requires an empty cloud wallet and an existing local file.",24,242,430,33,12,false,Style.Muted);
            }
            else
            {
                Style.TextOn(this,"This wallet is stored on this Windows profile. Sign in to a cloud account and use Account to copy your local expenses there.",
                    24,94,430,88,15,false,Style.Muted);
                Style.TextOn(this,"Local mode is available offline.",24,193,430,43,14,true,Style.Purple);
            }
            var exit = Style.ButtonOn(this,online ? "Sign out" : "Switch to cloud",24,285,184,40,() => {
                SwitchUser = true;
                DialogResult = DialogResult.OK;
            });
            exit.ForeColor = Style.Purple;
            CancelButton = Style.ButtonOn(this,"Done",328,285,126,40,Close);
        }

        private void CopyLocal()
        {
            if (!File.Exists(Program.LocalPath)) throw new InvalidOperationException("No local wallet found.");
            using (var local = new Ledger(Program.LocalPath))
            {
                string question = String.Format("Copy {0} expenses, {1} payments and {2} roommates to {3}?\n\nThis keeps your local wallet. Future changes stay separate.",
                    local.Expenses.Count,local.Payments.Count,local.People.Count-1,ledger.Cloud.User);
                if (MessageBox.Show(this,question,"Copy to MongoDB",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                ledger.ImportFrom(local);
                DialogResult = DialogResult.OK;
            }
        }
    }
}
