using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CampusWallet
{
    internal sealed class Person
    {
        public int Id;
        public string Name;
        public override string ToString() { return Name; }
    }

    internal sealed class Expense
    {
        public long Id;
        public DateTime Date;
        public string Title, Category, Mode;
        public int PaidBy;
        public long Total;
        public Dictionary<int, long> Shares = new Dictionary<int, long>();
        public bool Travel { get { return Category == "Travel"; } }
        public bool Shared { get { return Shares.Count > 1 || !Shares.ContainsKey(PaidBy); } }
        public long MyShare { get { return Shares.ContainsKey(Ledger.Me) ? Shares[Ledger.Me] : 0; } }
    }

    internal sealed class Payment
    {
        public long Id, Amount;
        public int From, To;
        public DateTime Date;
    }

    internal sealed class Ledger : IDisposable
    {
        public const int Me = 1;
        public const long MaxPaise = 999999999;
        public static readonly string[] Modes = { "Bus", "Metro", "Auto", "Cab", "Train", "Bike", "Other" };
        public static readonly string[] Categories = { "Groceries", "Mess", "Electricity", "Rent", "Internet", "Other", "Travel" };
        private const string DateFormat = "yyyy-MM-dd";
        private readonly Database db;
        internal CloudClient Cloud { get; private set; }
        internal bool Empty { get { return People.Count == 1 && Expenses.Count == 0 && Payments.Count == 0; } }
        private string dataVersion;
        public bool GuideSeen { get; private set; }
        public List<Person> People { get; private set; }
        public List<Expense> Expenses { get; private set; }
        public List<Payment> Payments { get; private set; }
        public List<Payment> Balances { get; private set; }

        public Ledger(string path)
        {
            db = new Database(path);
            try
            {
                Save(delegate {
                    db.Run("CREATE TABLE IF NOT EXISTS Preferences(Key TEXT PRIMARY KEY, Value TEXT NOT NULL)");
                    db.Run(@"CREATE TABLE IF NOT EXISTS People(
                        Id INTEGER PRIMARY KEY, Name TEXT UNIQUE COLLATE NOCASE NOT NULL)");
                    db.Run("INSERT OR IGNORE INTO People(Id, Name) VALUES(1, 'You')");
                    db.Run(@"CREATE TABLE IF NOT EXISTS Expenses(
                        Id INTEGER PRIMARY KEY, Day TEXT NOT NULL, Title TEXT NOT NULL,
                        Category TEXT NOT NULL, Mode TEXT NOT NULL,
                        PaidBy INTEGER NOT NULL REFERENCES People(Id), Total INTEGER NOT NULL CHECK(Total > 0))");
                    db.Run(@"CREATE TABLE IF NOT EXISTS Shares(
                        ExpenseId INTEGER REFERENCES Expenses(Id) ON DELETE CASCADE,
                        PersonId INTEGER REFERENCES People(Id), Amount INTEGER NOT NULL CHECK(Amount > 0),
                        PRIMARY KEY(ExpenseId, PersonId))");
                    db.Run(@"CREATE TABLE IF NOT EXISTS Payments(
                        Id INTEGER PRIMARY KEY, Day TEXT NOT NULL, Sender INTEGER NOT NULL REFERENCES People(Id),
                        Receiver INTEGER NOT NULL REFERENCES People(Id), Amount INTEGER NOT NULL CHECK(Amount > 0),
                        CHECK(Sender <> Receiver))");
                });
            }
            catch
            {
                db.Dispose();
                throw;
            }
        }

        public Ledger(CloudClient cloud) : this(":memory:")
        {
            Cloud = cloud;
            try { Refresh(); }
            catch { db.Dispose(); throw; }
        }

        internal void Refresh()
        {
            var snapshot = Cloud.Load();
            Restore(snapshot.wallet, false);
            Cloud.Loaded(snapshot);
        }

        private static CloudExpense ToCloud(Expense entry)
        {
            return new CloudExpense {
                id = entry.Id, day = entry.Date.ToString(DateFormat, CultureInfo.InvariantCulture),
                title = entry.Title.Trim(), category = entry.Category, mode = entry.Travel ? entry.Mode : "",
                paidBy = entry.PaidBy, total = entry.Total,
                shares = entry.Shares.Select(s => new CloudShare { personId = s.Key, amount = s.Value }).ToArray()
            };
        }

        internal void ImportFrom(Ledger local)
        {
            if (Cloud == null || local.Cloud != null || !Empty || local.Empty)
                throw new InvalidOperationException("Copy a non-empty local wallet into an empty cloud account.");
            var snapshot = new WalletData {
                guideSeen = GuideSeen || local.GuideSeen,
                people = local.People.Select(p => new CloudPerson { id = p.Id, name = p.Name }).ToArray(),
                expenses = local.Expenses.Select(ToCloud).ToArray(),
                payments = local.Payments.Select(p => new CloudPayment {
                    id = p.Id, day = p.Date.ToString(DateFormat, CultureInfo.InvariantCulture),
                    from = p.From, to = p.To, amount = p.Amount
                }).ToArray()
            };
            Restore(snapshot,true);
        }

        // Only the in-memory copy of a signed-in cloud account may be replaced.
        private void Restore(WalletData data, bool upload)
        {
            if (Cloud == null) throw new InvalidOperationException("Open a cloud account first.");
            Save(delegate {
                db.Run("DELETE FROM Payments");
                db.Run("DELETE FROM Shares");
                db.Run("DELETE FROM Expenses");
                db.Run("DELETE FROM People");
                db.Run("DELETE FROM Preferences");
                foreach (var p in data.people)
                    db.Run("INSERT INTO People(Id,Name) VALUES(?,?)", p.id, p.name);
                foreach (var e in data.expenses)
                {
                    db.Run("INSERT INTO Expenses(Id,Day,Title,Category,Mode,PaidBy,Total) VALUES(?,?,?,?,?,?,?)",
                        e.id, e.day, e.title, e.category, e.mode, e.paidBy, e.total);
                    foreach (var part in e.shares)
                        db.Run("INSERT INTO Shares(ExpenseId,PersonId,Amount) VALUES(?,?,?)",e.id,part.personId,part.amount);
                }
                foreach (var p in data.payments)
                    db.Run("INSERT INTO Payments(Id,Day,Sender,Receiver,Amount) VALUES(?,?,?,?,?)",
                        p.id,p.day,p.from,p.to,p.amount);
                if (data.guideSeen) db.Run("INSERT INTO Preferences(Key,Value) VALUES('GuideSeen','1')");
            }, upload ? new Change { type = "import", wallet = data } : null, true);
        }

        public string Name(int id) { return People.First(p => p.Id == id).Name; }

        private static DateTime ReadDay(string day)
        {
            return DateTime.ParseExact(day, DateFormat, CultureInfo.InvariantCulture);
        }

        // Read the new state inside the same transaction as the write. The UI
        // receives the snapshot only after the database has committed successfully.
        private void Save(Action write, Change change = null, bool restoring = false)
        {
            List<Person> people = null;
            List<Expense> expenses = null;
            List<Payment> payments = null;
            string version = null;
            bool guideSeen = false;
            db.Transaction(delegate {
                version = db.Run("PRAGMA data_version")[0][0];
                if (dataVersion != null && version != dataVersion)
                    throw new InvalidOperationException("Another window changed this wallet. Reopen Campus Wallet before saving.");
                if (Cloud != null && !restoring && change == null)
                    throw new InvalidOperationException("This operation is not available in cloud mode.");
                write();
                guideSeen = db.Run("SELECT Value FROM Preferences WHERE Key='GuideSeen' AND Value='1'").Count > 0;
                people = db.Run("SELECT Id,Name FROM People ORDER BY Id")
                    .Select(r => new Person { Id = int.Parse(r[0]), Name = r[1] }).ToList();
                expenses = db.Run("SELECT Id,Day,Title,Category,Mode,PaidBy,Total FROM Expenses ORDER BY Day DESC,Id DESC")
                    .Select(r => new Expense {
                        Id = long.Parse(r[0]), Date = ReadDay(r[1]), Title = r[2], Category = r[3],
                        Mode = r[4], PaidBy = int.Parse(r[5]), Total = long.Parse(r[6])
                    }).ToList();
                var index = expenses.ToDictionary(e => e.Id);
                foreach (var r in db.Run("SELECT ExpenseId,PersonId,Amount FROM Shares ORDER BY ExpenseId,PersonId"))
                    index[long.Parse(r[0])].Shares.Add(int.Parse(r[1]), long.Parse(r[2]));
                payments = db.Run("SELECT Id,Day,Sender,Receiver,Amount FROM Payments ORDER BY Day DESC,Id DESC")
                    .Select(r => new Payment {
                        Id = long.Parse(r[0]), Date = ReadDay(r[1]), From = int.Parse(r[2]),
                        To = int.Parse(r[3]), Amount = long.Parse(r[4])
                    }).ToList();
                // Reject stale or unconfirmed writes before publishing the new UI state.
                if (Cloud != null && change != null) Cloud.Save(change);
            });
            dataVersion = version;
            GuideSeen = guideSeen;
            People = people;
            Expenses = expenses;
            Payments = payments;
            Balances = Outstanding();
        }

        public void FinishGuide()
        {
            if (!GuideSeen)
                Save(() => db.Run("INSERT OR REPLACE INTO Preferences(Key,Value) VALUES('GuideSeen','1')"),
                     new Change { type = "guide" });
        }

        public List<Expense> ForMonth(DateTime month)
        {
            return Expenses.Where(e => e.Date.Year == month.Year && e.Date.Month == month.Month).ToList();
        }

        // Positive means the lower person ID owes the higher ID. Payments cancel that debt.
        private static void AddDebt(Dictionary<Tuple<int, int>, long> net, int from, int to, long amount)
        {
            if (from == to) return;
            var pair = Tuple.Create(Math.Min(from, to), Math.Max(from, to));
            long balance;
            net.TryGetValue(pair, out balance);
            net[pair] = balance + (from < to ? amount : -amount);
        }

        private List<Payment> Outstanding()
        {
            var net = new Dictionary<Tuple<int, int>, long>();
            foreach (var e in Expenses)
                foreach (var share in e.Shares)
                    AddDebt(net, share.Key, e.PaidBy, share.Value);
            foreach (var p in Payments)
                AddDebt(net, p.From, p.To, -p.Amount);

            var result = new List<Payment>();
            foreach (var pair in net.Where(x => x.Value != 0))
            {
                int first = pair.Key.Item1, second = pair.Key.Item2;
                result.Add(new Payment {
                    From = pair.Value > 0 ? first : second, To = pair.Value > 0 ? second : first,
                    Amount = Math.Abs(pair.Value)
                });
            }
            return result.OrderByDescending(b => b.From == Me || b.To == Me).ThenByDescending(b => b.Amount).ToList();
        }

        public void SavePerson(string name, int id)
        {
            name = name.Trim();
            if (id == Me || name.Length == 0 || name.Length > 30)
                throw new InvalidOperationException("Enter a roommate name of 1 to 30 characters.");
            if (People.Any(p => p.Id != id && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("That name is in use. Add an initial to distinguish roommates.");
            var change = new Change { type = id == 0 ? "addPerson" : "renamePerson" };
            Save(delegate {
                if (id == 0) db.Run("INSERT INTO People(Name) VALUES(?)", name);
                else db.Run("UPDATE People SET Name=? WHERE Id=?", name, id);
                change.person = new CloudPerson { id = id == 0 ? checked((int)db.LastId) : id, name = name };
            }, change);
        }

        public static Dictionary<int, long> Split(long total, IEnumerable<int> members)
        {
            var ids = members.Distinct().OrderBy(id => id).ToList();
            if (ids.Count == 0) throw new InvalidOperationException("Select who shares this expense.");
            if (total < ids.Count || total > MaxPaise)
                throw new InvalidOperationException("Enter a positive amount up to ₹99,99,999.99 with at least one paisa per person.");
            // Assign leftover paise in a stable order. The shares always add up to the bill.
            var shares = new Dictionary<int, long>();
            for (int i = 0; i < ids.Count; i++)
                shares[ids[i]] = total / ids.Count + (i < total % ids.Count ? 1 : 0);
            return shares;
        }

        public void SaveExpense(Expense entry, IEnumerable<int> members)
        {
            var shares = Split(entry.Total, members);
            if (String.IsNullOrWhiteSpace(entry.Title) || entry.Title.Trim().Length > 80)
                throw new InvalidOperationException(entry.Travel ? "Enter the route." : "Enter a bill description.");
            if (entry.Date.Date > DateTime.Today || !Categories.Contains(entry.Category) ||
                (entry.Travel && !Modes.Contains(entry.Mode)))
                throw new InvalidOperationException("Check the date, category and transport.");
            if (shares.Count == 1 && shares.ContainsKey(entry.PaidBy) && (!entry.Travel || entry.PaidBy != Me))
                throw new InvalidOperationException("Include another person in the split.");
            var change = new Change { type = entry.Id == 0 ? "addExpense" : "editExpense" };
            Save(delegate {
                long id = entry.Id;
                string day = entry.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
                string mode = entry.Travel ? entry.Mode : "";
                if (id == 0)
                {
                    db.Run("INSERT INTO Expenses(Day,Title,Category,Mode,PaidBy,Total) VALUES(?,?,?,?,?,?)",
                        day, entry.Title.Trim(), entry.Category, mode, entry.PaidBy, entry.Total);
                    id = db.LastId;
                }
                else
                {
                    db.Run("UPDATE Expenses SET Day=?,Title=?,Category=?,Mode=?,PaidBy=?,Total=? WHERE Id=?",
                        day, entry.Title.Trim(), entry.Category, mode, entry.PaidBy, entry.Total, id);
                    db.Run("DELETE FROM Shares WHERE ExpenseId=?", id);
                }
                foreach (var share in shares)
                    db.Run("INSERT INTO Shares(ExpenseId,PersonId,Amount) VALUES(?,?,?)", id, share.Key, share.Value);
                change.expense = ToCloud(new Expense {
                    Id = id, Date = entry.Date, Title = entry.Title, Category = entry.Category,
                    Mode = mode, PaidBy = entry.PaidBy, Total = entry.Total, Shares = shares
                });
            },change);
        }

        public void Settle(int from, int to, long amount)
        {
            var balance = Balances.FirstOrDefault(b => b.From == from && b.To == to);
            if (balance == null || amount <= 0 || amount > balance.Amount)
                throw new InvalidOperationException("Enter an amount within the outstanding balance.");
            var payment = new CloudPayment { day = DateTime.Today.ToString(DateFormat, CultureInfo.InvariantCulture),
                from = from, to = to, amount = amount };
            Save(delegate {
                db.Run("INSERT INTO Payments(Day,Sender,Receiver,Amount) VALUES(?,?,?,?)",payment.day,from,to,amount);
                payment.id = db.LastId;
            }, new Change { type = "addPayment", payment = payment });
        }

        public void DeleteExpense(long id)
        {
            Save(() => db.Run("DELETE FROM Expenses WHERE Id=?", id), new Change { type = "deleteExpense", id = id });
        }

        public void UndoPayment(long id)
        {
            Save(() => db.Run("DELETE FROM Payments WHERE Id=?", id), new Change { type = "undoPayment", id = id });
        }

        public static Ledger Demo()
        {
            var test = new Ledger(":memory:");
            test.SavePerson("Aman", 0);
            test.SavePerson("Riya", 0);
            test.SaveExpense(new Expense { Date = DateTime.Today, Title = "Hostel to campus",
                Category = "Travel", Mode = "Bus", Total = 4000, PaidBy = Me }, new[] { Me });
            test.SaveExpense(new Expense { Date = DateTime.Today, Title = "Weekly groceries",
                Category = "Groceries", Total = 24000, PaidBy = Me }, new[] { Me, 2, 3 });
            return test;
        }

        public void Dispose() { db.Dispose(); }
    }
}
