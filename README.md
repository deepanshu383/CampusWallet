# Campus Wallet

A Windows desktop app for tracking college travel and splitting household bills. It shows your own monthly spending, how much you owe and what each roommate should pay you back.

**C# and .NET Framework 4.8** · **Windows Forms** · **SQLite** · **Node.js** · **MongoDB Atlas**

## Try the demo in two minutes

1. On Windows 10 or 11 with .NET Framework 4.8, choose **Code → Download ZIP** on GitHub. Extract the full folder.
2. Double-click **Demo.cmd**. It builds the C# project and opens a temporary wallet with sample entries. The demo works offline without an account or Node.js.
3. The dashboard shows **₹120** of personal spending. This includes a ₹40 bus ride and one third of a ₹240 grocery bill. Aman and Riya each owe you ₹80.
4. Open **Settle up**, select Aman and record ₹80. Return to the dashboard. The amount left to collect is now **₹80**.
5. Under **Add trip**, enter a ₹150 cab ride shared by all three people. Your share is ₹50. The trip appears in both Travel log and Shared bills.

Close the demo to discard your changes. Reopen it to start with the original example.

## Run the app

| Goal | Start here | Data location |
| --- | --- | --- |
| Explore sample entries | Demo.cmd | Memory only |
| Track your own spending offline | Run.cmd → Use local wallet | Your Windows profile |
| Set up the cloud API on a development PC | StartCloud.cmd | Your MongoDB database |
| Connect to a hosted API | Configure cloud-api.txt and open Run.cmd | The server’s MongoDB database |

The cloud feature needs a running API. See [cloud setup](CLOUD_SETUP.md) for prerequisites, user registration and optional import. A database credential is never required to try the demo.

## Features

- Log a commute with its date, route, transport mode and fare.
- Add roommates, choose the payer and select the people who share an expense.
- Keep amounts in whole paise. For ₹100 shared by three people, the split is ₹33.34, ₹33.33 and ₹33.33.
- Record full or partial payments and undo mistakes. Outstanding balances carry across months.
- Use the English or Hinglish walkthrough under **How to use**.
- Sign in to a separate cloud wallet, refresh changes from another PC and copy a local wallet into an empty cloud account.

## Project structure

| Component | Purpose |
| --- | --- |
| Program.cs and MainForm.cs | Startup, dashboard, navigation and account switching |
| Ledger.cs and Database.cs | SQLite transactions, splitting and settlement calculations |
| AccountDialogs.cs and CloudClient.cs | Sign-in, import and authenticated API requests |
| server/api.mjs | Registration, session expiry and login throttling |
| server/wallet.mjs | Record validation, account isolation and versioned updates |
| server/test and tests | API integration tests and a desktop smoke test |

## Development

Open CampusWallet.sln in Visual Studio with the .NET desktop tools and the .NET Framework 4.8 targeting pack. In VS Code, open the project folder and use **Ctrl+Shift+B**. The Windows launchers compile from source. Close any running instance before rebuilding.

For API tests, run a disposable local MongoDB on port 27017. In the server folder run `npm ci` followed by `npm test`. See [the testing notes](CLOUD_SETUP.md#tests) for the C# smoke test.
