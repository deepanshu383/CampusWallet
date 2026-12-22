using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CampusWallet
{
    internal sealed class MainForm : Form
    {
        private enum Page { Dashboard, Travel, Bills, Settle }
        private readonly string[] titles = { "Dashboard", "Travel log", "Shared bills", "Settle up" };
        private readonly Ledger personal;
        private Ledger wallet;
        private Page page;
        private DateTime month = DateTime.Today;
        private readonly Panel sidebar = new Panel();
        private readonly Panel content = new Panel();
        private readonly List<WalletButton> navigation = new List<WalletButton>();
        private readonly WalletButton demo;
        private readonly Label storage;
        internal bool SwitchUser { get; private set; }
        private readonly bool demoOnly;
        private bool InDemo { get { return demoOnly || wallet != personal; } }

        public MainForm(Ledger ledger, bool preview = false)
        {
            personal = wallet = ledger;
            demoOnly = preview;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = Style.FontOf(14);
            BackColor = Style.Canvas;
            MinimumSize = new Size(968,600);
            var area = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(1170,area.Width-26),Math.Min(736,area.Height-55));
            DoubleBuffered = true;

            sidebar.BackColor = Color.White;
            sidebar.SetBounds(0,0,194,ClientSize.Height);
            sidebar.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(sidebar);
            sidebar.Paint += delegate(object sender, PaintEventArgs e) {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var purple = new SolidBrush(Style.Purple))
                using (var path = Style.Round(new Rectangle(19,26,43,43),14))
                    e.Graphics.FillPath(purple,path);
                Style.DrawIcon(e.Graphics,new Rectangle(19,26,43,43),"\uE8C7",Color.White,23);
                using (var line = new Pen(Style.Line))
                {
                    e.Graphics.DrawLine(line,193,0,193,sidebar.Height);
                    e.Graphics.DrawLine(line,20,292,172,292);
                }
            };
            Style.TextOn(sidebar,"Campus",69,19,115,25,20,true);
            Style.TextOn(sidebar,"Wallet",69,45,115,26,19,true,Style.Purple);
            string[] icons = { "\uE80F", "\uE806", "\uE8A5", "\uE8AB" };
            for (int i = 0; i < titles.Length; i++)
            {
                var destination = (Page)i;
                var item = SideButton(titles[i],89+48*i,icons[i], () => { page = destination; Render(); });
                navigation.Add(item);
            }
            SideButton("Roommates",303,"\uE716",ManagePeople);
            SideButton("How to use",350,"\uE897",ShowGuide);
            if (!demoOnly) SideButton("Account",397,"\uE77B",ShowAccount);
            demo = Style.ButtonOn(sidebar,"Try demo",16,sidebar.Height-97,160,42,SwitchDemo);
            demo.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            demo.Symbol = "\uE768";
            storage = Style.TextOn(sidebar,"",6,sidebar.Height-49,182,32,13,false,Style.Muted);
            storage.TextAlign = ContentAlignment.MiddleCenter;
            storage.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            content.SetBounds(219,0,ClientSize.Width-244,ClientSize.Height);
            content.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(content);
            Render();
        }

        private WalletButton SideButton(string label, int top, string symbol, Action action)
        {
            var item = Style.ButtonOn(sidebar,label,12,top,169,44,action);
            item.TextAlign = ContentAlignment.MiddleLeft;
            item.Symbol = symbol;
            item.ForeColor = Style.Muted;
            item.Outline = false;
            return item;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!demoOnly && !personal.GuideSeen) BeginInvoke(new Action(() => Style.TryAction(this,ShowGuide)));
        }

        private void ShowGuide()
        {
            using (var guide = new GuideDialog(InDemo))
            {
                var result = guide.ShowDialog(this);
                if (!InDemo) personal.FinishGuide();
                if (result == DialogResult.Yes && !InDemo) SwitchDemo();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && wallet != personal) wallet.Dispose();
            base.Dispose(disposing);
        }

        private void SwitchDemo()
        {
            if (demoOnly) { Close(); return; }
            if (InDemo)
            {
                wallet.Dispose();
                wallet = personal;
            }
            else wallet = Ledger.Demo();
            month = DateTime.Today;
            page = Page.Dashboard;
            Render();
        }

        private void ShowAccount()
        {
            if (InDemo)
                throw new InvalidOperationException("Exit demo to manage your account.");
            using (var settings = new AccountDialog(personal))
            {
                settings.ShowDialog(this);
                if (settings.SwitchUser)
                {
                    SwitchUser = true;
                    Close();
                    return;
                }
            }
            Render();
        }

        private void ManagePeople()
        {
            using (var form = new RoommatesDialog(wallet)) form.ShowDialog(this);
            Render();
        }

        private void Render()
        {
            content.SuspendLayout();
            try
            {
                while (content.Controls.Count > 0) content.Controls[0].Dispose();
                Text = "Campus Wallet" + (InDemo ? "  ·  Demo" : personal.Cloud != null ? "  ·  " + personal.Cloud.User : "  ·  Local");
                demo.Text = InDemo ? "Exit demo" : "Try demo";
                demo.Symbol = InDemo ? "\uE7E8" : "\uE768";
                demo.Fill = InDemo ? Style.Pale : Color.White;
                demo.ForeColor = Style.Purple;
                storage.Text = InDemo ? "Temporary demo data" : personal.Cloud != null ? "MongoDB  ·  " + personal.Cloud.User : "Saved on this PC";
                storage.ForeColor = !InDemo && personal.Cloud != null ? Style.Teal : Style.Muted;
                for (int i = 0; i < navigation.Count; i++)
                {
                    bool active = (int)page == i;
                    navigation[i].Fill = active ? Style.Pale : Color.White;
                    navigation[i].ForeColor = active ? Style.Purple : Style.Muted;
                    navigation[i].Invalidate();
                }
                Style.TextOn(content,titles[(int)page],0,14,224,43,28,true);
                string subtitle = InDemo ? "Demo wallet  ·  Sample data" : DateTime.Today.ToString("dddd, dd MMM yyyy",Style.India);
                Style.TextOn(content,subtitle,1,56,222,23,13,InDemo,InDemo ? Style.Purple : Style.Muted);
                if (page == Page.Settle) RenderPayments();
                else
                {
                    MonthPicker();
                    List<Expense> entries = wallet.ForMonth(month);
                    if (page == Page.Travel) entries = entries.Where(e => e.Travel).ToList();
                    if (page == Page.Bills) entries = entries.Where(e => e.Shared).ToList();
                    Summary(entries);
                    ExpenseList(entries);
                }
            }
            finally { content.ResumeLayout(true); }
        }

        private void MonthPicker()
        {
            bool home = page == Page.Dashboard;
            var strip = new Panel { Bounds = new Rectangle(content.Width-(home ? 473 : 354),26,222,42) };
            content.Controls.Add(strip);
            strip.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            var back = Style.ButtonOn(strip,"‹",0,0,36,42,() => { month = month.AddMonths(-1); Render(); });
            back.Font = Style.FontOf(20,true);
            back.AccessibleName = "Previous month";
            back.Enabled = month.Year > 1900 || month.Month > 1;
            var reset = Style.ButtonOn(strip,month.ToString("MMMM yyyy",Style.India),37,0,148,42,
                () => { month = DateTime.Today; Render(); });
            reset.AccessibleDescription = "Return to the current month";
            var next = Style.ButtonOn(strip,"›",186,0,36,42,() => { month = month.AddMonths(1); Render(); });
            next.Font = Style.FontOf(20,true);
            next.AccessibleName = "Next month";
            next.Enabled = month.Year < DateTime.Today.Year ||
                (month.Year == DateTime.Today.Year && month.Month < DateTime.Today.Month);
            if (home || page == Page.Travel)
            {
                var trip = Style.ButtonOn(content,"Add trip",content.Width-(home ? 239 : 118),26,118,42,
                    () => EditExpense(true,null),!home);
                trip.Symbol = "\uE710";
                trip.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            }
            if (home || page == Page.Bills)
            {
                var bill = Style.ButtonOn(content,"Add bill",content.Width-114,26,114,42,() => EditExpense(false,null),true);
                bill.Symbol = "\uE710";
                bill.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            }
        }

        private void Summary(List<Expense> entries)
        {
            long mine = entries.Sum(e => e.MyShare);
            long travel = entries.Where(e => e.Travel).Sum(e => e.MyShare);
            MetricCard primary, second, third;
            if (page == Page.Dashboard)
            {
                primary = new MetricCard(content,true,"Your spending",Style.Cash(mine),"Travel "+Style.Cash(travel)+
                    "   ·   Other "+Style.Cash(mine-travel),"\uE8C7",Style.Purple);
                long collect = wallet.Balances.Where(b => b.To == Ledger.Me).Sum(b => b.Amount);
                long owe = wallet.Balances.Where(b => b.From == Ledger.Me).Sum(b => b.Amount);
                second = new MetricCard(content,false,"To collect",Style.Cash(collect),"Across all months","\uE74B",Style.Teal);
                third = new MetricCard(content,false,"You owe",Style.Cash(owe),"Across all months","\uE74A",Style.Rust);
            }
            else
            {
                bool trips = page == Page.Travel;
                primary = new MetricCard(content,true,trips ? "Your travel cost" : "Your share",Style.Cash(mine),
                    trips ? "Includes your share of rides" : "Includes shared rides",trips ? "\uE806" : "\uE8A5",Style.Purple);
                second = new MetricCard(content,false,trips ? "Total fares" : "Group total",
                    Style.Cash(entries.Sum(e => e.Total)),"Before splitting","\uE716",Style.Teal);
                third = new MetricCard(content,false,trips ? "Trips" : "Bills",entries.Count.ToString(),
                    month.ToString("MMMM yyyy",Style.India),"\uE787",Style.Rust);
                var details = String.Join("     •     ", entries.GroupBy(e => trips ? e.Mode : e.Category)
                    .Select(g => g.Key+" "+Style.Cash(g.Sum(e => e.MyShare))));
                if (details != "")
                {
                    var line = Style.TextOn(content,"Your share     "+details,1,224,content.Width,42,13,true,Style.Muted);
                    line.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                }
            }
            Action place = delegate {
                int width = (content.Width-28)*3/10;
                int wide = content.Width - 2*(width+14);
                primary.SetBounds(0,94,wide,130);
                second.SetBounds(wide+14,94,width,130);
                third.SetBounds(content.Width-width,94,width,130);
            };
            place();
            EventHandler resize = delegate { place(); };
            content.SizeChanged += resize;
            primary.Disposed += delegate { content.SizeChanged -= resize; };
        }

        private Card ListCard(int top, int height, string title)
        {
            var box = new Card(content);
            box.SetBounds(0,top,content.Width,height);
            box.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Style.TextOn(box,title,18,12,235,36,18,true);
            return box;
        }

        private static Button RightButton(Card box, string text, int offset, int width, Action action, bool primary)
        {
            var button = Style.ButtonOn(box,text,box.Width-offset-width,12,width,36,action,primary);
            button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            return button;
        }

        private static void FinishTable(Card box, DataGridView table, string empty, int footer)
        {
            table.SetBounds(12,60,box.Width-24,box.Height-70-footer);
            table.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            if (table.Rows.Count == 0)
            {
                var label = Style.TextOn(box,empty,16,60,box.Width-32,box.Height-74-footer,15,false,Style.Muted);
                label.TextAlign = ContentAlignment.MiddleCenter;
                label.Anchor = table.Anchor;
                table.Visible = false;
            }
        }

        private void ExpenseList(List<Expense> entries)
        {
            bool home = page == Page.Dashboard;
            bool travel = page == Page.Travel;
            int top = home ? 239 : 270;
            var box = ListCard(top,content.Height-top-18,home ? "Monthly activity" : travel ? "Trips" : "Bills");
            DataGridView grid;
            if (home)
            {
                var chart = new SpendingChart(content,entries);
                box.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom;
                chart.Anchor = AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
                Action place = delegate {
                    int width = Math.Max(248,content.Width/3);
                    box.Width = content.Width-width-14;
                    chart.SetBounds(content.Width-width,top,width,content.Height-top-18);
                };
                place();
                EventHandler resize = delegate { place(); };
                content.SizeChanged += resize;
                box.Disposed += delegate { content.SizeChanged -= resize; };
                var count = Style.TextOn(box,entries.Count == 1 ? "1 entry" : entries.Count+" entries",
                    box.Width-114,16,92,28,13,true,Style.Muted);
                count.TextAlign = ContentAlignment.MiddleRight;
                count.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                grid = new ActivityList(box,entries,wallet);
            }
            else
            {
                grid = Style.Table(box,"Date",travel ? "Route" : "Description",
                    travel ? "Mode" : "Category","Paid by","Total","Your share");
                foreach (var entry in entries)
                {
                    int i = grid.Rows.Add(entry.Date.ToString("dd MMM",Style.India),entry.Title,
                        entry.Travel ? entry.Mode : entry.Category,wallet.Name(entry.PaidBy),
                        Style.Cash(entry.Total),Style.Cash(entry.MyShare));
                    var row = grid.Rows[i];
                    row.Tag = entry;
                    row.Cells[5].Style.ForeColor = Style.Purple;
                    row.Cells[5].ToolTipText = String.Join(Environment.NewLine,entry.Shares.Select(s =>
                        wallet.Name(s.Key)+"   "+Style.Cash(s.Value)));
                }
            }
            if (entries.Count == 0)
            {
                grid.Visible = false;
                var empty = new Panel { BackColor = Color.White, Size = new Size(390,142) };
                box.Controls.Add(empty);
                empty.Location = new Point((box.Width-empty.Width)/2,24+(box.Height-empty.Height)/2);
                empty.Anchor = AnchorStyles.None;
                string message = home ? "Start with your first expense" : travel ? "No trips this month" : "No shared bills this month";
                var title = Style.TextOn(empty,message,0,0,390,32,18,true);
                title.TextAlign = ContentAlignment.MiddleCenter;
                string detail = home ? "Log your commute or split a bill with roommates." :
                    travel ? "Save a personal fare or split a ride." : "Choose who paid and who shares the cost.";
                var note = Style.TextOn(empty,detail,0,35,390,28,14,false,Style.Muted);
                note.TextAlign = ContentAlignment.MiddleCenter;
                var start = Style.ButtonOn(empty,home ? "How to use" : travel ? "Add trip" : "Add bill",112,82,166,42,() => {
                    if (home) ShowGuide();
                    else EditExpense(travel,null);
                });
                start.Fill = Style.Pale;
                start.ForeColor = Style.Purple;
                start.Outline = false;
                start.Symbol = home ? "\uE897" : "\uE710";
                return;
            }
            FinishTable(box,grid,"",53);
            Footer(box,"Edit",92,() => {
                var entry = (Expense)grid.CurrentRow.Tag;
                EditExpense(entry.Travel,entry);
            });
            var remove = Footer(box,"Delete",184, () => {
                var entry = (Expense)grid.CurrentRow.Tag;
                if (Confirm("Delete “" + entry.Title + "”? Balances will update. Recorded payments will stay in history."))
                {
                    wallet.DeleteExpense(entry.Id);
                    Render();
                }
            });
            remove.ForeColor = Style.Rust;
            grid.CellDoubleClick += delegate(object sender,DataGridViewCellEventArgs args) {
                if (args.RowIndex < 0) return;
                var entry = (Expense)grid.Rows[args.RowIndex].Tag;
                Style.TryAction(this,() => EditExpense(entry.Travel,entry));
            };
            var split = Style.TextOn(box,"",18,box.Height-55,box.Width-225,43,13,false,Style.Muted);
            split.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Action showSplit = delegate {
                if (grid.CurrentRow == null || grid.IsDisposed) return;
                var e = (Expense)grid.CurrentRow.Tag;
                string amounts = String.Join("   ·   ",e.Shares.Select(s => wallet.Name(s.Key)+" "+Style.Cash(s.Value)));
                split.Text = home ? "Paid by "+wallet.Name(e.PaidBy)+"\n"+amounts : amounts;
            };
            grid.CurrentCellChanged += delegate { showSplit(); };
            showSplit();
        }

        private static Button Footer(Card box, string caption, int offset, Action action)
        {
            var button = Style.ButtonOn(box,caption,box.Width-offset-10,box.Height-51,82,34,action);
            button.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            return button;
        }

        private bool Confirm(string text)
        {
            return MessageBox.Show(this,text,"Campus Wallet",MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void EditExpense(bool trip, Expense entry)
        {
            if (!trip && wallet.People.Count == 1)
            {
                ManagePeople();
                if (wallet.People.Count == 1) return;
            }
            var day = new DateTime(month.Year,month.Month,Math.Min(DateTime.Today.Day,DateTime.DaysInMonth(month.Year,month.Month)));
            // A ride in Shared bills can be reclassified from that screen.
            using (var dialog = new ExpenseDialog(wallet,trip && page != Page.Bills,entry,day))
            {
                var result = dialog.ShowDialog(this);
                if (result == DialogResult.OK)
                {
                    month = dialog.SavedDate;
                }
            }
            Render();
        }

        private void RenderPayments()
        {
            var label = Style.TextOn(content,"Balances include all months",content.Width-250,30,246,28,14,false,Style.Muted);
            label.TextAlign = ContentAlignment.MiddleRight;
            label.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            int height = (content.Height-130)/2;
            var box = ListCard(95,height,"Outstanding balances");
            var grid = Style.Table(box,"Who owes","Who receives","Amount");
            foreach (var balance in wallet.Balances)
            {
                int index = grid.Rows.Add(wallet.Name(balance.From),wallet.Name(balance.To),Style.Cash(balance.Amount));
                grid.Rows[index].Tag = balance;
            }
            FinishTable(box,grid,"All settled. Shared expenses will appear here.",0);
            if (wallet.Balances.Count > 0)
                RightButton(box,"Record payment",16,163, () => {
                    var due = (Payment)grid.CurrentRow.Tag;
                    using (var dialog = new PaymentDialog(wallet,due))
                        if (dialog.ShowDialog(this) == DialogResult.OK) Render();
                }, true);

            var history = ListCard(110+height,height,"Payment history");
            var payments = Style.Table(history,"Date","From","To","Amount");
            foreach (var payment in wallet.Payments)
            {
                int index = payments.Rows.Add(payment.Date.ToString("dd MMM yyyy",Style.India),
                    wallet.Name(payment.From), wallet.Name(payment.To), Style.Cash(payment.Amount));
                payments.Rows[index].Tag = payment;
            }
            FinishTable(history,payments,"Recorded payments will appear here.",0);
            if (wallet.Payments.Count > 0)
                RightButton(history,"Undo payment",16,151, () => {
                    var payment = (Payment)payments.CurrentRow.Tag;
                    if (Confirm("Undo the " + Style.Cash(payment.Amount) + " payment from " +
                        wallet.Name(payment.From) + " to " + wallet.Name(payment.To) + "?"))
                    {
                        wallet.UndoPayment(payment.Id);
                        Render();
                    }
                }, false);

            // Both lists receive half of any extra vertical space.
            box.Anchor = history.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            EventHandler resize = delegate {
                int newHeight = (content.Height-130)/2;
                box.Height = history.Height = newHeight;
                history.Top = 110 + newHeight;
            };
            content.SizeChanged += resize;
            box.Disposed += delegate { content.SizeChanged -= resize; };
        }
    }
}
