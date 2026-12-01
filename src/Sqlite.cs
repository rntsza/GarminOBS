using System;
using System.Runtime.InteropServices;
using System.Text;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

sealed class Sqlite : IDisposable
{
    const int Ok = 0, Row = 100, Done = 101;
    IntPtr handle;

    public Sqlite(string path, bool readOnly = false)
    {
        var result = Native.sqlite3_open_v2(Utf8(path), out handle, readOnly ? 1 : 6, IntPtr.Zero);
        try
        {
            Check(result);
            Check(Native.sqlite3_busy_timeout(handle, 4000));
            Execute("PRAGMA foreign_keys = ON");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void CopyTo(string path)
    {
        using (var destination = new Sqlite(path))
        {
            var schema = Utf8("main");
            var backup = Native.sqlite3_backup_init(destination.handle, schema, handle, schema);
            if (backup == IntPtr.Zero)
                destination.Check(Native.sqlite3_errcode(destination.handle));

            int result;
            int finishResult;
            try
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                do
                {
                    result = Native.sqlite3_backup_step(backup, -1);
                    if (result != 5 && result != 6)
                        break;
                    System.Threading.Thread.Sleep(50);
                } while (timer.ElapsedMilliseconds < 4000);
            }
            finally
            {
                finishResult = Native.sqlite3_backup_finish(backup);
            }

            if (result != Done)
                destination.Check(result);
            destination.Check(finishResult);
            destination.Execute("PRAGMA journal_mode = DELETE");
        }
    }

    public void Execute(string sql, params object[] parameters)
    {
        using (var statement = Prepare(sql, parameters))
            while (statement.Next()) { }
    }

    public Statement Prepare(string sql, params object[] parameters)
    {
        IntPtr statement;
        Check(Native.sqlite3_prepare_v2(handle, Utf8(sql), -1, out statement, IntPtr.Zero));
        var prepared = new Statement(this, statement);
        try
        {
            for (int index = 0; index < parameters.Length; index++)
                prepared.Bind(index + 1, parameters[index]);
            return prepared;
        }
        catch
        {
            prepared.Dispose();
            throw;
        }
    }

    void Check(int result)
    {
        if (result == Ok)
            return;
        var message = handle == IntPtr.Zero ? InterfaceText.Current.DatabaseUnavailable : Decode(Native.sqlite3_errmsg(handle), -1);
        throw new InvalidOperationException("SQLite (" + result + "): " + message);
    }

    static byte[] Utf8(string value)
    {
        return Encoding.UTF8.GetBytes(value + "\0");
    }

    static string Decode(IntPtr value, int length)
    {
        if (value == IntPtr.Zero)
            return null;
        if (length < 0)
        {
            length = 0;
            while (Marshal.ReadByte(value, length) != 0)
                length++;
        }
        var bytes = new byte[length];
        Marshal.Copy(value, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }

    public void Dispose()
    {
        if (handle == IntPtr.Zero)
            return;
        Native.sqlite3_close_v2(handle);
        handle = IntPtr.Zero;
    }

    public sealed class Statement : IDisposable
    {
        readonly Sqlite db;
        IntPtr handle;

        internal Statement(Sqlite db, IntPtr handle)
        {
            this.db = db;
            this.handle = handle;
        }

        internal void Bind(int index, object value)
        {
            if (value == null)
                db.Check(Native.sqlite3_bind_null(handle, index));
            else if (value is string)
            {
                var bytes = Utf8((string)value);
                db.Check(Native.sqlite3_bind_text(handle, index, bytes, bytes.Length - 1, new IntPtr(-1)));
            }
            else
                db.Check(Native.sqlite3_bind_int64(handle, index, Convert.ToInt64(value)));
        }

        public bool Next()
        {
            var result = Native.sqlite3_step(handle);
            if (result == Row)
                return true;
            if (result != Done)
                db.Check(result);
            return false;
        }

        public long Number(int index) { return Native.sqlite3_column_int64(handle, index); }
        public double Decimal(int index) { return Native.sqlite3_column_double(handle, index); }
        public bool IsNull(int index) { return Native.sqlite3_column_type(handle, index) == 5; }
        public string Text(int index)
        {
            var value = Native.sqlite3_column_text(handle, index);
            return Decode(value, Native.sqlite3_column_bytes(handle, index));
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero)
                return;
            Native.sqlite3_finalize(handle);
            handle = IntPtr.Zero;
        }
    }

    static class Native
    {
        const string Dll = "winsqlite3.dll";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_errcode(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_backup_init(IntPtr destination, byte[] dstName, IntPtr source, byte[] srcName);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_backup_step(IntPtr backup, int pageCount);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_backup_finish(IntPtr backup);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_close_v2(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_busy_timeout(IntPtr db, int milliseconds);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int bytes, out IntPtr statement, IntPtr tail);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_null(IntPtr statement, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_text(IntPtr statement, int index, byte[] value, int length, IntPtr destructor);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_int64(IntPtr statement, int index, long value);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_step(IntPtr statement);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern long sqlite3_column_int64(IntPtr statement, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern double sqlite3_column_double(IntPtr statement, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_column_text(IntPtr statement, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_column_bytes(IntPtr statement, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_column_type(IntPtr statement, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_finalize(IntPtr statement);
    }
}



