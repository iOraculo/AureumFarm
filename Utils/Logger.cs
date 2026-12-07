using System;
using System.IO;
using System.Text;

namespace AureumFarm.Utils
{
    public static class Logger
    {
        private static readonly object SyncRoot = new object();
        private static readonly string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AureumFarm", "aureumfarm.log");

        public static void Info(string source, string message)
        {
            Write("INFO", source, message, null);
        }

        public static void Warn(string source, string message, Exception ex = null)
        {
            Write("WARN", source, message, ex);
        }

        public static void Error(string source, string message, Exception ex = null)
        {
            Write("ERROR", source, message, ex);
        }

        private static void Write(string level, string source, string message, Exception ex)
        {
            try
            {
                lock (SyncRoot)
                {
                    string dir = Path.GetDirectoryName(LogPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    StringBuilder sb = new StringBuilder();
                    sb.AppendFormat("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] [{2}] {3}", DateTime.Now, level, source ?? "App", message ?? string.Empty);
                    if (ex != null)
                    {
                        sb.Append(" | ").Append(ex.GetType().Name).Append(": ").Append(ex.Message);
                    }
                    sb.AppendLine();

                    File.AppendAllText(LogPath, sb.ToString(), new UTF8Encoding(false));
                }
            }
            catch
            {
                // Logging must never crash the application.
            }
        }
    }
}
