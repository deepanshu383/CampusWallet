using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace CampusWallet
{
    // Only these plain values cross the API. All monetary values are integer paise.
    public sealed class CloudPerson { public int id; public string name; }
    public sealed class CloudShare { public int personId; public long amount; }
    public sealed class CloudExpense
    {
        public long id, total;
        public string day, title, category, mode;
        public int paidBy;
        public CloudShare[] shares;
    }
    public sealed class CloudPayment
    {
        public long id, amount;
        public int from, to;
        public string day;
    }
    public sealed class WalletData
    {
        public bool guideSeen;
        public CloudPerson[] people;
        public CloudExpense[] expenses;
        public CloudPayment[] payments;
    }
    public sealed class Credentials { public string username, password; }
    public sealed class Change
    {
        public string type;
        public long version, id;
        public CloudPerson person;
        public CloudExpense expense;
        public CloudPayment payment;
        public WalletData wallet;
    }
    public sealed class Reply
    {
        public string token;
        public long? version;
        public WalletData wallet;
        public bool ok;
    }

    internal sealed class CloudClient : IDisposable
    {
        internal static Func<string,Func<Reply>,Reply> RunRequest = (title,work) => work();
        private readonly HttpClient http;
        internal string User { get; private set; }
        internal long Version { get; set; }
        private bool signedIn;
        private bool needsRefresh;
        internal string Host { get { return http.BaseAddress.Authority; } }

        internal static Uri Endpoint()
        {
            string value = Environment.GetEnvironmentVariable("CAMPUSWALLET_API_URL");
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cloud-api.txt");
            if (String.IsNullOrWhiteSpace(value) && File.Exists(file)) value = File.ReadAllText(file).Trim();
            if (String.IsNullOrWhiteSpace(value)) value = "http://127.0.0.1:5088";
            Uri url;
            if (!Uri.TryCreate(value, UriKind.Absolute, out url) || url.UserInfo != "" ||
                url.Query != "" || url.Fragment != "" || url.AbsolutePath != "/" ||
                (url.Scheme != "https" && !(url.Scheme == "http" &&
                  (url.Host == "127.0.0.1" || url.Host == "localhost" || url.Host == "[::1]"))))
                throw new InvalidOperationException("Use the HTTPS address of your Campus Wallet API in cloud-api.txt.");
            return url;
        }

        internal CloudClient(string username)
        {
            var endpoint = Endpoint();
            User = username.Trim().ToLowerInvariant();
            if (!Regex.IsMatch(User, @"\A[a-z0-9_]{3,32}\z"))
                throw new InvalidOperationException("Use 3–32 letters (A–Z), digits or underscores for the username.");
            http = new HttpClient(new HttpClientHandler {
                AllowAutoRedirect = false, UseCookies = false, UseProxy = !endpoint.IsLoopback,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            }) { BaseAddress = endpoint, Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = 48 * 1024 * 1024 };
        }

        internal void SignIn(string password, bool register)
        {
            if (String.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 128)
                throw new InvalidOperationException("Use a password with 12–128 characters.");
            var body = new Credentials { username = User, password = password };
            var response = Request(register ? "Creating account…" : "Signing in…", register ? "register" : "login", body);
            if (!Regex.IsMatch(response.token ?? "", @"\A[a-f0-9]{64}\z"))
                throw new InvalidOperationException("The server did not provide a valid session.");
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",response.token);
            signedIn = true;
        }

        internal Reply Load()
        {
            var result = Request("Opening cloud wallet…","wallet",null);
            if (!result.version.HasValue || result.version < 0 || result.wallet == null ||
                result.wallet.people == null || result.wallet.expenses == null || result.wallet.payments == null ||
                !result.wallet.people.Any(p => p.id == Ledger.Me && p.name == "You"))
                throw new InvalidOperationException("The cloud wallet could not be read. No changes were made.");
            return result;
        }

        internal void Loaded(Reply snapshot)
        {
            Version = snapshot.version.Value;
            needsRefresh = false;
        }

        internal void Save(Change change)
        {
            if (needsRefresh) throw new InvalidOperationException("Open Account and refresh the wallet before saving again.");
            change.version = Version;
            try
            {
                var result = Request(change.type == "import" ? "Copying your wallet…" : "Saving to MongoDB…","change",change);
                if (result.version != Version + 1)
                    throw new InvalidOperationException("Save was not confirmed. Refresh your wallet before trying again.");
                Version++;
            }
            catch { needsRefresh = true; throw; }
        }

        private Reply Request(string title, string path, object body)
        {
            return RunRequest(title, () => Send(path,body));
        }

        private Reply Send(string path, object body)
        {
            try
            {
                using (var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, "v1/" + path))
                {
                    if (body != null)
                    {
                        using (var bytes = new MemoryStream())
                        {
                            Serializer(body.GetType()).WriteObject(bytes,body);
                            request.Content = new ByteArrayContent(bytes.ToArray());
                            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                        }
                    }
                    using (var result = http.SendAsync(request).GetAwaiter().GetResult())
                    {
                        if (!result.IsSuccessStatusCode)
                        {
                            switch ((int)result.StatusCode)
                            {
                                case 400: throw new InvalidOperationException("Check the fields and try again. For a wallet change, refresh from Account first.");
                                case 401: throw new InvalidOperationException(path == "login" ? "Incorrect username or password." : "Session expired. Sign out and sign in again.");
                                case 403: throw new InvalidOperationException("New registrations are closed on this server.");
                                case 409: throw new InvalidOperationException(path == "register" ? "Username already taken. Sign in or choose another name." :
                                    "The wallet changed elsewhere. Open Account and refresh before trying again.");
                                case 413: throw new InvalidOperationException("This wallet is too large. Refresh from Account. Your local file is unchanged.");
                                case 429: throw new InvalidOperationException("Too many attempts. Please wait a few minutes before trying again.");
                                default: throw new IOException();
                            }
                        }
                        using (var stream = new MemoryStream(result.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()))
                        {
                            var reply = Serializer(typeof(Reply)).ReadObject(stream) as Reply;
                            if (reply == null) throw new IOException();
                            return reply;
                        }
                    }
                }
            }
            catch (InvalidOperationException) { throw; }
            catch (Exception original)
            {
                throw new InvalidOperationException(path == "change" ?
                    "Save could not be confirmed. Check your connection, then open Account and refresh before trying again." :
                    "Cannot reach the wallet API at " + Host + ". Check the connection or run StartCloud.cmd on the owner PC.",original);
            }
        }

        private static DataContractJsonSerializer Serializer(Type type)
        {
            return new DataContractJsonSerializer(type,new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 4000000 });
        }

        public void Dispose()
        {
            if (signedIn)
            {
                signedIn = false;
                try
                {
                    using (var timeout = new System.Threading.CancellationTokenSource(2500))
                    using (var response = http.PostAsync("v1/logout",null,timeout.Token).GetAwaiter().GetResult()) { }
                }
                catch { /* No persistent client token. Unreachable sessions expire on the server. */ }
            }
            http.Dispose();
        }
    }
}
