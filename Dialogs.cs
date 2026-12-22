using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace CampusWallet
{
    internal class WalletDialog : Form
    {
        protected WalletDialog(string title, int height)
        {
            Text = title + "  ·  Campus Wallet";
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(478,height);
            Font = Style.FontOf(15);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            BackColor = Color.White;
            DoubleBuffered = true;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            var heading = Style.TextOn(this,title,24,10,432,42,24,true);
            heading.ForeColor = Style.Purple;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            int available = Screen.FromControl(this).WorkingArea.Height;
            if (Height <= available) return;
            AutoScrollMinSize = ClientSize;
            AutoScroll = true;
            Height = available;
            Width += SystemInformation.VerticalScrollBarWidth;
        }

        protected void Caption(string text, int x, int y)
        {
            Style.TextOn(this,text,x,y,206,24,14,true);
        }

        protected TextBox Input(int x, int y, int width, int limit)
        {
            var input = new TextBox { MaxLength = limit, Width = width-22, Location = new Point(x+11,y+4),
                BorderStyle = BorderStyle.None, ForeColor = Style.Ink, BackColor = Style.Canvas };
            Controls.Add(input);
            input.GotFocus += delegate { Invalidate(); };
            input.LostFocus += delegate { Invalidate(); };
            return input;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            foreach (var input in Controls.OfType<TextBox>())
            {
                if (!input.Visible) continue;
                var rect = Rectangle.Inflate(input.Bounds,10,7);
                using (var shape = Style.Round(rect,8))
                using (var pen = new Pen(input.Focused ? Style.Purple : Style.Line))
                using (var fill = new SolidBrush(input.BackColor))
                {
                    e.Graphics.FillPath(fill,shape);
                    e.Graphics.DrawPath(pen,shape);
                }
            }
        }

        protected ComboBox Choice(int x, int y)
        {
            var field = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Style.Canvas, ForeColor = Style.Ink,
                Location = new Point(x,y), Width = 205, IntegralHeight = false, DropDownHeight = 164 };
            Controls.Add(field);
            return field;
        }

        protected static long ReadAmount(string text)
        {
            decimal rupees;
            if (!Decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out rupees)
                || rupees <= 0 || rupees > long.MaxValue / 100m || Decimal.Round(rupees,2) != rupees)
                throw new InvalidOperationException("Enter a positive rupee amount with up to two decimal places, like 75.50.");
            return (long)(rupees * 100m);
        }

        protected void FinishWith(string text, Action save)
        {
            int y = ClientSize.Height - 58;
            var cancel = Style.ButtonOn(this,"Cancel",197,y,100,38,Close);
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            AcceptButton = Style.ButtonOn(this,text,307,y,146,38, () => {
                save();
                DialogResult = DialogResult.OK;
            },true);
        }
    }

    internal sealed class RoommatesDialog : WalletDialog
    {
        private readonly Ledger ledger;
        private readonly ListBox names;
        private readonly TextBox name;
        private readonly Button rename;

        public RoommatesDialog(Ledger wallet) : base("Roommates",390)
        {
            ledger = wallet;
            Caption("Roommate name",24,64);
            name = Input(24,92,294,30);
            AcceptButton = Style.ButtonOn(this,"Add",329,88,124,34, () => Save(0),true);
            names = new ListBox { Bounds = new Rectangle(24,146,429,166), IntegralHeight = false,
                BackColor = Style.Canvas, BorderStyle = BorderStyle.None, ForeColor = Style.Ink };
            Controls.Add(names);
            Style.TextOn(this,"Select a name to rename it.",24,126,423,20,12,false,Style.Muted);
            names.SelectedIndexChanged += delegate {
                if (names.SelectedItem != null) name.Text = names.SelectedItem.ToString();
            };
            rename = Style.ButtonOn(this,"Rename selected",24,330,169,38, () => Save(((Person)names.SelectedItem).Id));
            names.SelectedIndexChanged += delegate { rename.Enabled = names.SelectedItem != null; };
            var done = Style.ButtonOn(this,"Done",329,330,124,38,Close,true);
            done.DialogResult = DialogResult.OK;
            CancelButton = done;
            Reload();
        }

        private void Save(int id)
        {
            ledger.SavePerson(name.Text,id);
            Reload();
            name.Focus();
        }

        private void Reload()
        {
            names.Items.Clear();
            names.Items.AddRange(ledger.People.Where(p => p.Id != Ledger.Me).ToArray());
            name.Clear();
            rename.Enabled = false;
        }
    }

    internal sealed class PaymentDialog : WalletDialog
    {
        public PaymentDialog(Ledger wallet, Payment due) : base("Record payment",270)
        {
            Style.TextOn(this,wallet.Name(due.From) + "  →  " + wallet.Name(due.To),24,56,428,33,17,true,Style.Teal);
            Style.TextOn(this,"Outstanding balance   " + Style.Cash(due.Amount),24,90,428,27,14,false,Style.Muted);
            Caption("Amount paid (₹)",24,127);
            var amount = Input(24,155,429,18);
            amount.Text = (due.Amount / 100m).ToString("0.00",CultureInfo.InvariantCulture);
            FinishWith("Record", () => wallet.Settle(due.From,due.To,ReadAmount(amount.Text)));
        }
    }

    internal sealed class ExpenseDialog : WalletDialog
    {
        private readonly Ledger ledger;
        private readonly Expense original;
        private readonly TextBox title, amount;
        private readonly DateTimePicker date;
        private readonly ComboBox category, mode, payer;
        private readonly CheckedListBox members;
        private readonly Label preview, description, transportLabel;
        private readonly bool requireSplit;
        public DateTime SavedDate { get { return date.Value.Date; } }
        public bool SavedTravel { get { return category.Text == "Travel"; } }

        public ExpenseDialog(Ledger wallet, bool trip, Expense entry, DateTime day)
            : base((entry == null ? "Add " : "Edit ") + (trip ? "trip" : "shared bill"),555)
        {
            ledger = wallet;
            original = entry;
            requireSplit = !trip;
            description = Style.TextOn(this,"Description",24,58,425,24,14,true);
            title = Input(24,84,429,80);
            Caption("Date",24,123);
            date = new DateTimePicker { Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd MMM yyyy", Location = new Point(24,149), Width = 205,
                MinDate = new DateTime(1900,1,1), MaxDate = DateTime.Today, Value = entry == null ? day : entry.Date };
            Controls.Add(date);
            Caption("Total amount (₹)",248,123);
            amount = Input(248,149,205,12);
            Caption("Category",24,187);
            category = Choice(24,213);
            category.Items.AddRange(Ledger.Categories);
            category.SelectedItem = entry != null ? entry.Category : trip ? "Travel" : "Groceries";
            category.Enabled = !trip;
            transportLabel = Style.TextOn(this,"Transport",248,187,205,24,14,true);
            mode = Choice(248,213);
            mode.Items.AddRange(Ledger.Modes);
            mode.SelectedItem = entry != null && entry.Travel ? entry.Mode : "Bus";
            category.SelectedIndexChanged += delegate { UpdateCategory(); };
            UpdateCategory();

            Caption("Paid by",24,253);
            payer = Choice(24,279);
            Style.ButtonOn(this,"+  Roommate",248,276,205,34,AddRoommate);
            Caption("Split equally between",24,321);
            members = new CheckedListBox { Bounds = new Rectangle(24,348,429,98),
                CheckOnClick = true, IntegralHeight = false, HorizontalScrollbar = true,
                BorderStyle = BorderStyle.None, ForeColor = Style.Ink, BackColor = Style.Canvas };
            Controls.Add(members);
            preview = Style.TextOn(this,"",24,450,429,40,14,true,Style.Teal);
            if (entry != null)
            {
                title.Text = entry.Title;
                amount.Text = (entry.Total / 100m).ToString("0.00",CultureInfo.InvariantCulture);
            }
            int[] included = entry != null ? entry.Shares.Keys.ToArray() :
                trip ? new[] { Ledger.Me } : ledger.People.Select(p => p.Id).ToArray();
            FillPeople(entry == null ? Ledger.Me : entry.PaidBy, included);
            members.ItemCheck += delegate(object sender, ItemCheckEventArgs args) {
                int delta = args.NewValue == CheckState.Checked ? 1 : -1;
                UpdatePreview(members.CheckedItems.Count + delta);
            };
            amount.TextChanged += delegate { UpdatePreview(members.CheckedItems.Count); };
            FinishWith(trip ? "Save trip" : "Save bill",Save);
        }

        private void UpdateCategory()
        {
            transportLabel.Visible = mode.Visible = SavedTravel;
            category.Width = SavedTravel ? 205 : 429;
            description.Text = SavedTravel ? "Route (from and to)" : "Description";
        }

        private int[] SelectedIds()
        {
            return members.CheckedItems.Cast<Person>().Select(p => p.Id).ToArray();
        }

        private void FillPeople(int paidBy, int[] included)
        {
            payer.Items.Clear();
            members.Items.Clear();
            foreach (var person in ledger.People)
            {
                payer.Items.Add(person);
                if (person.Id == paidBy) payer.SelectedItem = person;
                members.Items.Add(person,included.Contains(person.Id));
            }
            UpdatePreview(included.Length);
        }

        private void AddRoommate()
        {
            int previous = ledger.People.Max(p => p.Id);
            int paidBy = ((Person)payer.SelectedItem).Id;
            var selected = SelectedIds();
            using (var form = new RoommatesDialog(ledger)) form.ShowDialog(this);
            var added = ledger.People.Where(p => p.Id > previous).Select(p => p.Id);
            FillPeople(paidBy,selected.Concat(added).ToArray());
        }

        private void UpdatePreview(int count)
        {
            if (count == 0) { preview.Text = "Select at least one person."; return; }
            long paise;
            try { paise = ReadAmount(amount.Text); }
            catch (InvalidOperationException) { preview.Text = "Enter the full amount to see each share."; return; }
            if (paise > Ledger.MaxPaise || paise < count) { preview.Text = "Check the amount."; return; }
            long share = paise / count;
            long extra = paise % count;
            preview.Text = extra == 0 ? Style.Cash(share) + " per person" :
                extra + " × " + Style.Cash(share+1) + "    +    " + (count-extra) + " × " + Style.Cash(share);
        }

        private void Save()
        {
            int[] people = SelectedIds();
            int paidBy = ((Person)payer.SelectedItem).Id;
            if (requireSplit && people.Length == 1 && people[0] == paidBy)
                throw new InvalidOperationException("Select at least one more person for a shared bill.");
            ledger.SaveExpense(new Expense {
                Id = original == null ? 0 : original.Id, Title = title.Text, Total = ReadAmount(amount.Text),
                Date = SavedDate, PaidBy = paidBy, Category = category.Text, Mode = mode.Text
            },people);
        }
    }
}
