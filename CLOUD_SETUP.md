# Cloud setup

Use **Demo.cmd** for a classroom demonstration. Cloud mode has a separate server and requires an internet connection.

## Run with your own Atlas cluster

1. Install Node.js 22 or newer with npm on a Windows PC with .NET Framework 4.8.
2. In Atlas, create a database user with read/write access restricted to the **campuswallet** database. Add only the API server’s outbound IP to the project IP access list.
3. Use **Connect → Drivers → Node.js** in Atlas. Fill in the database username and URL-encoded password in the SRV connection string in a private place. See the [Atlas connection guide](https://www.mongodb.com/docs/atlas/driver-connection/).
4. Extract the project and double-click **StartCloud.cmd**. The script installs the locked dependencies on first use. Enter the complete SRV connection string in the masked console prompt, or set MONGODB_URI in the server environment beforehand. Keep credentials out of source files and screenshots.
5. Create a Campus Wallet account with a username of 3–32 letters, digits or underscores and a password of 12–128 characters. Keep the app password separate from the Atlas password. Password recovery is not implemented.
6. Save a trip, sign out and sign in to confirm it persists. The private test API listens on 127.0.0.1 port 5088 while the owner app runs.

## Copy an existing local wallet

Close the app before backing up the wallet.db file under %LOCALAPPDATA%\\CampusWallet. In your own empty cloud account, open **Account → Copy local wallet to cloud**. Review the account name and record counts and confirm. The app leaves the local wallet in place. Future cloud and local changes are independent. A Windows profile shares one local file. Use separate Windows profiles on shared PCs.

## Shared hosting

Deploy the **server** folder using its Dockerfile or Node.js 22 or newer. Use `npm ci --omit=dev --ignore-scripts` and `npm start` for a Node host. Terminate HTTPS at the host. Use a private secret setting for MONGODB_URI. Supply only the public API address to the desktop client.

| Environment variable | Purpose |
| --- | --- |
| MONGODB_URI | Secret Atlas SRV connection string, provided to the API process |
| MONGODB_DB | Database name, defaults to campuswallet |
| HOST | Bind to 0.0.0.0 inside a hosted container. Local default is 127.0.0.1 |
| PORT | Use the host's assigned port. Local default is 5088 |
| ALLOW_SIGNUP | Set to false to close registration after onboarding |

Allow the server’s outbound IP in Atlas. Verify **GET /health** returns a successful response. Add the public HTTPS origin to **cloud-api.txt** alongside Run.cmd before building or alongside CampusWallet.exe afterwards. The environment variable CAMPUSWALLET_API_URL overrides the file. Share only CampusWallet.exe and cloud-api.txt with users of a hosted service.

## How storage works

The API stores a wallet per account. Session tokens identify the owner. Passwords are salted and hashed with scrypt. Session tokens expire after 12 hours and the database stores their hashes. Demo data lives only in memory. Database administrators can read expense records.

Each confirmed edit includes the current wallet version. If a save is interrupted or another PC edits the same wallet, use **Account → Refresh cloud wallet** before retrying. A successful login or refresh fetches the full wallet. The desktop client sends only the changed record for regular edits. There is no offline cloud queue.

This project targets student-scale wallets, with a maximum of 1,000 people per wallet and an 8 MiB request limit. Monitor document size and active connections as usage grows. Configure backups and request limits at the HTTPS gateway before wider use.

## Tests

Use a disposable local MongoDB instance. In the server folder, run `npm ci` and `npm test`. A custom loopback port can be supplied in TEST_MONGODB_URI. The test suite creates and removes a database with a random test name.

To test the desktop client, start the API with MONGODB_URI set to a disposable loopback MongoDB instance. Set CAMPUSWALLET_API_URL to the local API origin. In a Visual Studio Developer Command Prompt opened at the project root, run the following commands.

```bat
csc /target:exe /main:CloudSmoke /out:CloudSmoke.exe /codepage:65001 /reference:System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll,System.Net.Http.dll,System.Runtime.Serialization.dll,System.Xml.dll *.cs tests\CloudSmoke.cs
CloudSmoke.exe
```

The smoke test creates sample accounts on the test API. Never point it at a live user database.
