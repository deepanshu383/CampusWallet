using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace CampusWallet
{
    // Windows includes SQLite. These calls use UTF-16 so routes and names can be in Hindi too.
    internal sealed class Database : IDisposable
    {
        private const string Library = "winsqlite3.dll";
        private const CallingConvention Native = CallingConvention.Cdecl;
        private const int Row = 100, Done = 101;
        private IntPtr handle;

        [DllImport(Library, CallingConvention = Native, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int sqlite3_open16(string path, out IntPtr db);
        [DllImport(Library, CallingConvention = Native)]
        private static extern int sqlite3_close(IntPtr db);
        [DllImport(Library, CallingConvention = Native)]
        private static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Library, CallingConvention = Native, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int length, out IntPtr stmt, IntPtr tail);
        [DllImport(Library, CallingConvention = Native, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int sqlite3_bind_text16(IntPtr stmt, int index, string value, int length, IntPtr destructor);
        [DllImport(Library, CallingConvention = Native)]
        private static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Library, CallingConvention = Native)]
        private static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(Library, CallingConvention = Native)]
        private static extern IntPtr sqlite3_column_text16(IntPtr stmt, int index);
        [DllImport(Library, CallingConvention = Native)]
        private static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Library, CallingConvention = Native)]
        private static extern long sqlite3_last_insert_rowid(IntPtr db);

        public long LastId { get { return sqlite3_last_insert_rowid(handle); } }

        public Database(string path)
        {
            try
            {
                Check(sqlite3_open16(path, out handle));
                Run("PRAGMA foreign_keys = ON");
                Run("PRAGMA busy_timeout = 3000");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void Check(int code)
        {
            if (code == 0) return;
            string message = handle == IntPtr.Zero ? "Could not open the wallet file."
                : Marshal.PtrToStringUni(sqlite3_errmsg16(handle));
            throw new InvalidOperationException(message);
        }

        // Each call executes one statement. Values are always bound separately from SQL.
        public List<string[]> Run(string sql, params object[] values)
        {
            IntPtr statement;
            Check(sqlite3_prepare16_v2(handle, sql, -1, out statement, IntPtr.Zero));
            try
            {
                for (int i = 0; i < values.Length; i++)
                {
                    string value = Convert.ToString(values[i], CultureInfo.InvariantCulture);
                    Check(sqlite3_bind_text16(statement, i + 1, value, -1, new IntPtr(-1)));
                }
                var rows = new List<string[]>();
                int result;
                while ((result = sqlite3_step(statement)) == Row)
                {
                    var row = new string[sqlite3_column_count(statement)];
                    for (int i = 0; i < row.Length; i++)
                        row[i] = Marshal.PtrToStringUni(sqlite3_column_text16(statement, i));
                    rows.Add(row);
                }
                if (result != Done) Check(result);
                return rows;
            }
            finally { sqlite3_finalize(statement); }
        }

        public void Transaction(Action write)
        {
            Run("BEGIN IMMEDIATE");
            try
            {
                write();
                Run("COMMIT");
            }
            catch
            {
                Run("ROLLBACK");
                throw;
            }
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero) return;
            sqlite3_close(handle);
            handle = IntPtr.Zero;
        }
    }
}
