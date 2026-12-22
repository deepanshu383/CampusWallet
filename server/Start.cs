using System;
using System.Diagnostics;
using System.IO;
using System.Text;

// Owner's PC only. Other users need just CampusWallet.exe and the hosted API URL.
internal static class Start
{
    private static string ReadPassword()
    {
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Escape) return "";
            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Length > 0) { value.Length--; Console.Write("\b \b"); }
            }
            else if (!Char.IsControl(key.KeyChar))
            {
                value.Append(key.KeyChar);
                Console.Write("*");
            }
        }
        Console.WriteLine();
        return value.ToString();
    }

    private static int Main()
    {
        Console.WriteLine("Campus Wallet  |  MongoDB Atlas");
        Console.WriteLine("For the owner of the server PC only. Keep this window open.");
        var uri = Environment.GetEnvironmentVariable("MONGODB_URI");
        if (String.IsNullOrWhiteSpace(uri))
        {
            Console.Write("Enter your Atlas SRV connection string (hidden): ");
            uri = ReadPassword();
            if (uri.Length == 0) return 1;
        }
        var backend = new ProcessStartInfo("node.exe", "server.mjs") {
            UseShellExecute = false, WorkingDirectory = Path.GetFullPath("server"), RedirectStandardOutput = true
        };
        backend.EnvironmentVariables["MONGODB_URI"] = uri;
        backend.EnvironmentVariables["MONGODB_DB"] = "campuswallet";
        backend.EnvironmentVariables["HOST"] = "127.0.0.1";
        backend.EnvironmentVariables["PORT"] = "5088";
        using (var server = Process.Start(backend))
        {
            try
            {
                string line = server.StandardOutput.ReadLine();
                if (line == null || !line.StartsWith("Campus Wallet is connected to MongoDB."))
                    return 1;
                Console.WriteLine(line);
                var desktop = new ProcessStartInfo(Path.GetFullPath(@"bin\Release\CampusWallet.exe")) { UseShellExecute = false };
                desktop.EnvironmentVariables.Remove("MONGODB_URI");
                desktop.EnvironmentVariables["CAMPUSWALLET_API_URL"] = "http://127.0.0.1:5088";
                using (var app = Process.Start(desktop)) app.WaitForExit();
            }
            finally
            {
                if (!server.HasExited) server.Kill();
                server.WaitForExit();
            }
        }
        return 0;
    }
}
