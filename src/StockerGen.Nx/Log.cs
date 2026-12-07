using System;
using System.IO;
using System.Text;
using NXOpen;

namespace StockerGen.Nx
{
    /// <summary>NX 정보 창(Listing Window)과 로그 파일에 동시에 쓴다.</summary>
    public sealed class Log : IDisposable
    {
        private readonly ListingWindow _lw;
        private StreamWriter _file;

        public int WarningCount { get; private set; }

        public Log(Session session)
        {
            _lw = session.ListingWindow;
            _lw.Open();
        }

        public void set_log_file(string path)
        {
            _file = new StreamWriter(path, false, new UTF8Encoding(true)) { AutoFlush = true };
        }

        public void write_info(string msg) => write_line(msg);

        public void write_warn(string msg)
        {
            WarningCount++;
            write_line("[경고] " + msg);
        }

        public void write_error(string msg) => write_line("[오류] " + msg);

        private void write_line(string msg)
        {
            string line = $"{DateTime.Now:HH:mm:ss} {msg}";
            _lw.WriteLine(line);
            _file?.WriteLine(line);
        }

        public void Dispose() => _file?.Dispose();
    }
}
