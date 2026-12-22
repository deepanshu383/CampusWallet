using System;
using System.Drawing;
using System.Windows.Forms;

namespace CampusWallet
{
    internal sealed class GuideDialog : Form
    {
        private readonly string[] headings = { "Track a trip", "Split a shared bill", "Record a payment" };
        private readonly string[] instructions = {
            "Choose Add trip. Enter your route, date, fare and transport. For a personal trip, check only You and select Save trip.",
            "Add friends under Roommates. Choose Add bill, enter the full amount and select the payer. Check everyone sharing the cost and select Save bill.",
            "Open Settle up and select a balance. After someone pays, choose Record payment and enter the amount received."
        };
        private readonly string[] hinglish = {
            "Add trip par click karo. Route, date, kiraya aur transport bharo. Agar akele travel kiya hai, toh sirf You select karke Save trip dabao.",
            "Roommates mein friends ke naam jodo. Add bill mein poora amount bharo. Kisne pay kiya aur kin logon mein split karna hai, select karke save karo.",
            "Settle up mein balance select karo. Paise milne ya dene ke baad Record payment dabao aur jitna payment hua hai, utna amount save karo."
        };
        private readonly string[] examples = { "Bus  ·  Hostel to campus", "Groceries  ·  3 people", "Aman paid you" };
        private readonly string[] results = {
            "Your travel cost is ₹40.",
            "You paid ₹240. Your share is ₹80. Friends owe you ₹160.",
            "You received ₹80. Your remaining balance to collect is ₹80."
        };
        private readonly string[] amounts = { "₹40", "₹240", "₹80" };
        private int step;
        private bool useHinglish;
        private readonly Label progress, title, body, example, amount, result, footer;
        private readonly WalletButton language, back, next, sample;

        public GuideDialog(bool inDemo)
        {
            Text = "Campus Wallet  ·  How to use";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(536,449);
            BackColor = Color.White;
            Font = Style.FontOf(14);
            progress = Style.TextOn(this,"",25,20,330,33,14,true,Style.Purple);
            language = Style.ButtonOn(this,"Hinglish",395,16,116,38,() => { useHinglish = !useHinglish; UpdateStep(); });
            title = Style.TextOn(this,"",23,66,493,44,28,true);
            body = Style.TextOn(this,"",25,110,484,78,16,false,Style.Muted);
            body.TextAlign = ContentAlignment.TopLeft;
            var card = new Card(this,true);
            card.SetBounds(22,195,492,117);
            example = Style.TextOn(card,"",18,15,336,36,18,true,Color.White);
            amount = Style.TextOn(card,"",353,13,116,39,23,true,Color.White);
            amount.TextAlign = ContentAlignment.MiddleRight;
            result = Style.TextOn(card,"",19,54,447,46,15,false,Color.White);
            footer = Style.TextOn(this,"",25,315,486,54,14,false,Style.Muted);
            back = Style.ButtonOn(this,"Skip",23,381,96,44,() => {
                if (step == 0) DialogResult = DialogResult.Cancel;
                else { step--; UpdateStep(); }
            });
            sample = Style.ButtonOn(this,"Try demo",197,381,127,44,() => { DialogResult = DialogResult.Yes; });
            sample.Visible = !inDemo;
            sample.ForeColor = Style.Purple;
            next = Style.ButtonOn(this,"Next",332,381,180,44,() => {
                if (step == 2) DialogResult = DialogResult.OK;
                else { step++; UpdateStep(); }
            },true);
            AcceptButton = next;
            UpdateStep();
        }

        private void UpdateStep()
        {
            progress.Text = "Welcome to Campus Wallet   ·   Step "+(step+1)+" of 3";
            language.Text = useHinglish ? "English" : "Hinglish";
            title.Text = headings[step];
            body.Text = useHinglish ? hinglish[step] : instructions[step];
            example.Text = examples[step];
            amount.Text = amounts[step];
            result.Text = results[step];
            back.Text = step == 0 ? "Skip" : "Back";
            next.Text = step == 2 ? "Got it" : "Next";
            footer.Text = step == 2 ? "You can replay this guide anytime from How to use."
                : "Try demo uses sample entries. Exit demo returns to your wallet.";
        }
    }
}
