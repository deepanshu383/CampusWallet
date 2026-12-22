using System;
using System.Linq;
using CampusWallet;
internal static class CloudSmoke
{
    private static void Require(bool value, string label)
    {
        if (!value) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }

    private static void Main()
    {
        var endpoint = CloudClient.Endpoint();
        if (!endpoint.IsLoopback) throw new InvalidOperationException("Use a disposable local test API.");
        var suffix = Guid.NewGuid().ToString("N").Substring(0,12);
        var password = "test_only_" + suffix;
        using (var first = new CloudClient("alpha_" + suffix))
        using (var second = new CloudClient("beta_" + suffix))
        using (var otherPC = new CloudClient("alpha_" + suffix))
        {
            first.SignIn(password,true);
            second.SignIn(password,true);
            using (var a = new Ledger(first))
            using (var b = new Ledger(second))
            using (var local = Ledger.Demo())
            {
                Require(a.Empty && b.Empty, "new accounts are empty");
                a.FinishGuide();
                a.ImportFrom(local);
                a.Refresh();
                Require(a.Expenses.Count == 2 && a.GuideSeen && local.Expenses.Count == 2, "import and refresh retain original");
                a.Settle(2,1,8000);
                a.Refresh();
                Require(a.Balances.Count == 1 && a.Payments.Count == 1, "payment persists");
                a.UndoPayment(a.Payments.Single().Id);
                a.SavePerson("किरण",0);
                a.SavePerson("किरण सिंह",4);
                var trip = new Expense { Title = "Hostel / कैंपस", Date = DateTime.Today, Category = "Travel", Mode = "Bus", PaidBy = 1, Total = 4001 };
                a.SaveExpense(trip,new[] { 1, 4 });
                a.Refresh();
                Require(a.Name(4) == "किरण सिंह" && a.Expenses.First().MyShare == 2001 && a.Payments.Count == 0, "Hindi text, odd paise and undo");
                otherPC.SignIn(password,false);
                using (var c = new Ledger(otherPC))
                {
                    Require(c.Expenses.Count == 3 && c.Expenses.First().Title == trip.Title, "sign in on a second device");
                    trip.Id = c.Expenses.First().Id;
                    trip.Total = 4500;
                    a.SaveExpense(trip,new[] { 1, 4 });
                    bool conflict = false;
                    try { c.DeleteExpense(trip.Id); }
                    catch (InvalidOperationException e) { conflict = e.Message.Contains("elsewhere"); }
                    Require(conflict && c.Expenses.Count == 3, "concurrent edit rejected and rolled back");
                    c.Refresh();
                    Require(c.Expenses.First().Total == 4500, "refresh fetches edited expense");
                    c.DeleteExpense(trip.Id);
                    a.Refresh();
                    Require(a.Expenses.Count == 2, "deletion persists");
                }
                b.Refresh();
                Require(b.Empty, "other account sees no activity");
                b.SavePerson("Maya",0);
                a.Refresh();
                Require(a.Name(2) == "Aman" && b.Name(2) == "Maya", "overlapping IDs stay isolated");
            }
        }
    }
}
