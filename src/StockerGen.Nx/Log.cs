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

        public void AttachFile(string path)
        {
            _file = new StreamWriter(path, false, new UTF8Encoding(true)) { AutoFlush = true };
        }

        public void Info(string msg) => Write(msg);

        public void Warn(string msg)
        {
            WarningCount++;
            Write("[경고] " + msg);
        }

        public void Error(string msg) => Write("[오류] " + msg);

        private void Write(string msg)
        {
            string line = $"{DateTime.Now:HH:mm:ss} {msg}";
            _lw.WriteLine(line);
            _file?.WriteLine(line);
        }

        public void Dispose() => _file?.Dispose();
    }
}
