using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AureumFarm.Model
{
    public sealed class FarmCaptureConfig
    {
        public string SourceMode { get; set; }
        public string ZenyAddressHex { get; set; }
        public int CropX { get; set; }
        public int CropY { get; set; }
        public int CropW { get; set; }
        public int CropH { get; set; }
        public int Threshold { get; set; }
        public bool AutoThreshold { get; set; }
        public bool InvertColors { get; set; }
        public bool RelativeToClientWindow { get; set; }
        public int PollIntervalSeconds { get; set; }
        public bool PauseInTown { get; set; }
        public int HudX { get; set; }
        public int HudY { get; set; }
        public bool DarkMode { get; set; }
        public string Language { get; set; }

        public FarmCaptureConfig()
        {
            this.SourceMode = "memory";
            this.ZenyAddressHex = string.Empty;
            this.CropX = 138;
            this.CropY = 174;
            this.CropW = 80;
            this.CropH = 18;
            this.Threshold = 180;
            this.AutoThreshold = true;
            this.InvertColors = false;
            this.RelativeToClientWindow = true;
            this.PollIntervalSeconds = 2;
            this.PauseInTown = false;
            this.HudX = -1;
            this.HudY = -1;
            this.DarkMode = true;
            this.Language = "pt-BR";
        }

        public static bool TryParseHexAddress(string raw, out int address)
        {
            address = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string cleaned = raw.Trim();
            if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(2);
            }

            int parsed;
            if (int.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsed) && parsed > 0)
            {
                address = parsed;
                return true;
            }
            return false;
        }

        public void Apply1080pPreset()
        {
            this.CropX = 138;
            this.CropY = 174;
            this.CropW = 52;
            this.CropH = 18;
            this.Threshold = 180;
            this.AutoThreshold = false;
            this.InvertColors = false;
        }
    }

    public sealed class FarmSessionRecord
    {
        public string Id { get; set; }
        public string TimestampIso { get; set; }
        public string CharacterName { get; set; }
        public string MapName { get; set; }
        public long ElapsedSeconds { get; set; }
        public long ZenyGained { get; set; }
        public long ExtraLootZeny { get; set; }
        public double TotalZenyPerHour { get; set; }
        public long EndZeny { get; set; }
    }

    public sealed class FarmSessionTracker
    {
        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }
        public bool AutoPausedInTown { get; private set; }
        public long? StartZeny { get; private set; }
        public long CurrentZeny { get; private set; }
        public long ExtraLootZeny { get; private set; }
        public double LastReadConfidence { get; private set; }

        private long accumulatedMs;
        private DateTime? activeStartUtc;
        private long? pendingGlitchCandidate;
        private int pendingGlitchCount;

        public bool IsEffectivelyPaused
        {
            get { return this.IsPaused || this.AutoPausedInTown; }
        }

        public long ZenyGained
        {
            get { return this.StartZeny.HasValue ? (this.CurrentZeny - this.StartZeny.Value) : 0L; }
        }

        public long TotalProfit
        {
            get { return this.ZenyGained + this.ExtraLootZeny; }
        }

        public void Start(DateTime utcNow)
        {
            if (!this.IsRunning)
            {
                this.IsRunning = true;
                if (!this.IsEffectivelyPaused)
                {
                    this.activeStartUtc = utcNow;
                }
            }
        }

        public void Stop(DateTime utcNow)
        {
            if (this.IsRunning)
            {
                FlushActiveTime(utcNow);
                this.IsRunning = false;
            }
        }

        public void TogglePause(DateTime utcNow)
        {
            if (this.IsPaused)
            {
                this.IsPaused = false;
                if (this.IsRunning && !this.AutoPausedInTown && !this.activeStartUtc.HasValue)
                {
                    this.activeStartUtc = utcNow;
                }
            }
            else
            {
                FlushActiveTime(utcNow);
                this.IsPaused = true;
            }
        }

        public void SetTownAutoPause(bool pauseByTown, DateTime utcNow)
        {
            if (this.AutoPausedInTown == pauseByTown) return;

            if (pauseByTown)
            {
                FlushActiveTime(utcNow);
                this.AutoPausedInTown = true;
            }
            else
            {
                this.AutoPausedInTown = false;
                if (this.IsRunning && !this.IsPaused && !this.activeStartUtc.HasValue)
                {
                    this.activeStartUtc = utcNow;
                }
            }
        }

        public void Reset(DateTime utcNow, bool keepCurrentBaseline = true)
        {
            this.accumulatedMs = 0L;
            this.ExtraLootZeny = 0L;
            this.pendingGlitchCandidate = null;
            this.pendingGlitchCount = 0;
            this.StartZeny = (keepCurrentBaseline && this.CurrentZeny > 0) ? (long?)this.CurrentZeny : null;
            this.activeStartUtc = (this.IsRunning && !this.IsEffectivelyPaused) ? (DateTime?)utcNow : null;
        }

        public void AddExtraLoot(long amount)
        {
            if (amount == 0) return;
            this.ExtraLootZeny += amount;
        }

        public void SetManualCurrentZeny(long zeny, DateTime utcNow)
        {
            if (zeny < 0) return;
            this.CurrentZeny = zeny;
            this.pendingGlitchCandidate = null;
            this.pendingGlitchCount = 0;
            if (!this.StartZeny.HasValue)
            {
                this.StartZeny = zeny;
            }
            if (this.IsRunning && !this.IsEffectivelyPaused && !this.activeStartUtc.HasValue)
            {
                this.activeStartUtc = utcNow;
            }
        }

        public bool FeedReading(long zeny, double confidence, DateTime utcNow, out bool rejectedAsGlitch, bool bypassGlitchFilter = false)
        {
            rejectedAsGlitch = false;
            if (zeny < 0) return false;

            if (!this.StartZeny.HasValue)
            {
                this.CurrentZeny = zeny;
                this.StartZeny = zeny;
                this.LastReadConfidence = confidence;
                this.pendingGlitchCandidate = null;
                this.pendingGlitchCount = 0;
                if (this.IsRunning && !this.IsEffectivelyPaused && !this.activeStartUtc.HasValue)
                {
                    this.activeStartUtc = utcNow;
                }
                return true;
            }

            if (!bypassGlitchFilter && this.CurrentZeny > 0)
            {
                long delta = Math.Abs(zeny - this.CurrentZeny);
                long maxReasonableJump = Math.Max(5000000L, this.CurrentZeny * 2L);
                int curDigits = this.CurrentZeny.ToString(CultureInfo.InvariantCulture).Length;
                int newDigits = zeny.ToString(CultureInfo.InvariantCulture).Length;
                bool suspiciousJump = delta > maxReasonableJump || (Math.Abs(newDigits - curDigits) >= 2 && confidence < 0.88);

                if (suspiciousJump)
                {
                    if (this.pendingGlitchCandidate.HasValue && this.pendingGlitchCandidate.Value == zeny)
                    {
                        this.pendingGlitchCount++;
                    }
                    else
                    {
                        this.pendingGlitchCandidate = zeny;
                        this.pendingGlitchCount = 1;
                    }

                    if (this.pendingGlitchCount < 2)
                    {
                        rejectedAsGlitch = true;
                        return false;
                    }
                }
            }

            this.pendingGlitchCandidate = null;
            this.pendingGlitchCount = 0;
            this.CurrentZeny = zeny;
            this.LastReadConfidence = confidence;
            return true;
        }

        public TimeSpan GetElapsed(DateTime utcNow)
        {
            long totalMs = this.accumulatedMs;
            if (this.IsRunning && !this.IsEffectivelyPaused && this.activeStartUtc.HasValue)
            {
                long extra = (long)(utcNow - this.activeStartUtc.Value).TotalMilliseconds;
                if (extra > 0) totalMs += extra;
            }
            if (totalMs < 0) totalMs = 0;
            return TimeSpan.FromMilliseconds(totalMs);
        }

        public double GetZenyPerHour(DateTime utcNow)
        {
            double hours = GetElapsed(utcNow).TotalHours;
            return hours > (1.0 / 3600.0) ? (this.ZenyGained / hours) : 0.0;
        }

        public double GetTotalProfitPerHour(DateTime utcNow)
        {
            double hours = GetElapsed(utcNow).TotalHours;
            return hours > (1.0 / 3600.0) ? (this.TotalProfit / hours) : 0.0;
        }

        public FarmSessionRecord BuildSessionRecord(string charName, string mapName, DateTime utcNow)
        {
            TimeSpan elapsed = GetElapsed(utcNow);
            return new FarmSessionRecord
            {
                Id = Guid.NewGuid().ToString("N"),
                TimestampIso = utcNow.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                CharacterName = string.IsNullOrWhiteSpace(charName) ? "-" : charName.Trim(),
                MapName = string.IsNullOrWhiteSpace(mapName) ? "-" : mapName.Trim(),
                ElapsedSeconds = (long)Math.Round(elapsed.TotalSeconds),
                ZenyGained = this.ZenyGained,
                ExtraLootZeny = this.ExtraLootZeny,
                TotalZenyPerHour = Math.Round(GetTotalProfitPerHour(utcNow), 0),
                EndZeny = this.CurrentZeny
            };
        }

        private void FlushActiveTime(DateTime utcNow)
        {
            if (this.activeStartUtc.HasValue)
            {
                long delta = (long)(utcNow - this.activeStartUtc.Value).TotalMilliseconds;
                if (delta > 0) this.accumulatedMs += delta;
                this.activeStartUtc = null;
            }
        }

        public static string FormatZeny(long amount)
        {
            string sign = amount < 0 ? "-" : "";
            long abs = Math.Abs(amount);
            return sign + abs.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"));
        }

        public static string FormatShortPerHour(double zenyPerHour)
        {
            string sign = zenyPerHour < 0 ? "-" : "";
            double abs = Math.Abs(zenyPerHour);
            if (abs >= 1000000.0)
            {
                return sign + (abs / 1000000.0).ToString("0.00", CultureInfo.InvariantCulture) + "M/h";
            }
            if (abs >= 1000.0)
            {
                return sign + (abs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "k/h";
            }
            return sign + Math.Floor(abs).ToString("0", CultureInfo.InvariantCulture) + "/h";
        }

        public static string FormatDuration(TimeSpan elapsed)
        {
            int totalSeconds = Math.Max(0, (int)Math.Floor(elapsed.TotalSeconds));
            int hours = totalSeconds / 3600;
            int mins = (totalSeconds % 3600) / 60;
            int secs = totalSeconds % 60;
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", hours, mins, secs);
        }
    }

    public static class FarmStore
    {
        private static readonly object StoreLock = new object();
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static string dataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AureumFarm");

        public static string DataDirectory
        {
            get { return dataDirectory; }
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    dataDirectory = value;
                }
            }
        }

        private static string ConfigFilePath { get { return Path.Combine(dataDirectory, "farm_config.json"); } }
        private static string SessionsFilePath { get { return Path.Combine(dataDirectory, "farm_sessions.json"); } }

        public static FarmCaptureConfig LoadConfig()
        {
            lock (StoreLock)
            {
                try
                {
                    if (!File.Exists(ConfigFilePath)) return new FarmCaptureConfig();
                    string json = File.ReadAllText(ConfigFilePath, Utf8NoBom);
                    if (string.IsNullOrWhiteSpace(json)) return new FarmCaptureConfig();
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    FarmCaptureConfig cfg = js.Deserialize<FarmCaptureConfig>(json);
                    return cfg ?? new FarmCaptureConfig();
                }
                catch
                {
                    return new FarmCaptureConfig();
                }
            }
        }

        public static void SaveConfig(FarmCaptureConfig cfg)
        {
            if (cfg == null) return;
            lock (StoreLock)
            {
                SaveAtomic(ConfigFilePath, cfg);
            }
        }

        public static List<FarmSessionRecord> LoadSessions()
        {
            lock (StoreLock)
            {
                try
                {
                    if (!File.Exists(SessionsFilePath)) return new List<FarmSessionRecord>();
                    string json = File.ReadAllText(SessionsFilePath, Utf8NoBom);
                    if (string.IsNullOrWhiteSpace(json)) return new List<FarmSessionRecord>();
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    List<FarmSessionRecord> items = js.Deserialize<List<FarmSessionRecord>>(json);
                    return items ?? new List<FarmSessionRecord>();
                }
                catch
                {
                    return new List<FarmSessionRecord>();
                }
            }
        }

        public static void SaveSessions(List<FarmSessionRecord> sessions)
        {
            lock (StoreLock)
            {
                SaveAtomic(SessionsFilePath, sessions ?? new List<FarmSessionRecord>());
            }
        }

        public static void AddSession(FarmSessionRecord record)
        {
            if (record == null) return;
            lock (StoreLock)
            {
                List<FarmSessionRecord> list = LoadSessions();
                list.Insert(0, record);
                if (list.Count > 250)
                {
                    list.RemoveRange(250, list.Count - 250);
                }
                SaveAtomic(SessionsFilePath, list);
            }
        }

        public static bool DeleteSession(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            lock (StoreLock)
            {
                List<FarmSessionRecord> list = LoadSessions();
                int removed = list.RemoveAll(r => r != null && string.Equals(r.Id, id, StringComparison.Ordinal));
                if (removed > 0)
                {
                    SaveAtomic(SessionsFilePath, list);
                    return true;
                }
                return false;
            }
        }

        public static void ClearSessions()
        {
            lock (StoreLock)
            {
                SaveAtomic(SessionsFilePath, new List<FarmSessionRecord>());
            }
        }

        public static void ExportSessionsCsv(string outputPath, List<FarmSessionRecord> sessions)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Data;Personagem;Mapa;Duracao_s;Zeny_Ganho;Loot_Extra;Total_Lucro;Zeny_Hora;Zeny_Final");
            if (sessions != null)
            {
                for (int i = 0; i < sessions.Count; i++)
                {
                    FarmSessionRecord r = sessions[i];
                    if (r == null) continue;
                    long total = r.ZenyGained + r.ExtraLootZeny;
                    sb.AppendFormat(
                        CultureInfo.InvariantCulture,
                        "{0};{1};{2};{3};{4};{5};{6};{7:0};{8}\r\n",
                        EscapeCsv(r.TimestampIso),
                        EscapeCsv(r.CharacterName),
                        EscapeCsv(r.MapName),
                        r.ElapsedSeconds,
                        r.ZenyGained,
                        r.ExtraLootZeny,
                        total,
                        r.TotalZenyPerHour,
                        r.EndZeny);
                }
            }
            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(true));
        }

        private static string EscapeCsv(string val)
        {
            if (string.IsNullOrEmpty(val)) return "";
            return val.Replace(";", ",").Replace("\r", "").Replace("\n", " ");
        }

        private static void SaveAtomic(string path, object data)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
            string json = js.Serialize(data);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json, Utf8NoBom);
            File.Copy(tmp, path, true);
            try { File.Delete(tmp); } catch { }
        }
    }
}
