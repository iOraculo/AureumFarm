using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using AureumFarm.Utils;

namespace AureumFarm.Model
{
    public sealed class ServerProfile
    {
        public string name { get; set; }
        public string description { get; set; }
        public string hpAddress { get; set; }
        public string nameAddress { get; set; }
        public string mapAddress { get; set; }
        public string zenyAddress { get; set; }
        public string zenyOffset { get; set; }

        public int ParseHpAddress() { return ParseUnsignedHex(this.hpAddress); }
        public int ParseNameAddress() { return ParseUnsignedHex(this.nameAddress); }
        public int ParseMapAddress() { return ParseUnsignedHex(this.mapAddress); }
        public int ParseZenyAddress() { return ParseUnsignedHex(this.zenyAddress); }
        public int ParseZenyOffset() { return ParseSignedHex(this.zenyOffset); }

        public static int ParseUnsignedHex(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            string s = raw.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            int val;
            return int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val) ? val : 0;
        }

        public static int ParseSignedHex(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            string s = raw.Trim();
            bool neg = false;
            if (s.StartsWith("-", StringComparison.Ordinal))
            {
                neg = true;
                s = s.Substring(1).TrimStart();
            }
            else if (s.StartsWith("+", StringComparison.Ordinal))
            {
                s = s.Substring(1).TrimStart();
            }

            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            int mag;
            if (!int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out mag)) return 0;
            return neg ? -mag : mag;
        }
    }

    public sealed class ProcessEntry
    {
        public int ProcessId { get; set; }
        public string ProcessName { get; set; }
        public string WindowTitle { get; set; }
        public bool IsKnownServer { get; set; }

        public string DisplayLabel
        {
            get
            {
                string tag = this.IsKnownServer ? "★ " : string.Empty;
                return string.Format(CultureInfo.InvariantCulture, "{0}{1}.exe - {2}", tag, this.ProcessName, this.ProcessId);
            }
        }

        public override string ToString()
        {
            return this.DisplayLabel;
        }
    }

    public sealed class GameClient : IDisposable
    {
        public const int DEFAULT_ZENY_OFFSET = -0x3AFC;

        private static readonly HashSet<string> TownMaps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "prontera", "morocc", "geffen", "payon", "alberta", "izlude", "aldebaran",
            "xmas", "comodo", "yuno", "amatsu", "gonryun", "umbala", "niflheim",
            "louyang", "ayothaya", "einbroch", "einbech", "lighthalzen", "hugel",
            "rachel", "veins", "moscovia", "mid_camp", "manuk", "splendide", "brasilis",
            "dicastes01", "mora", "dewata", "malangdo", "malaya", "eclage", "lasagna",
            "moc_para01", "paramk", "jawaii", "iz_int", "new_1-1",
            "prt_in", "prontera_in", "prt_church", "prt_castle", "alberta_in", "alb2trea",
            "aldeba_in", "ama_in01", "ama_in02", "ayo_in01", "ayo_in02", "cmd_in01",
            "cmd_in02", "ein_in01", "gef_tower", "geffen_in", "gon_in", "hu_in01",
            "izlude_in", "lhz_in01", "lhz_in02", "lhz_in03", "lou_in01", "lou_in02",
            "morocc_in", "mosk_in", "nif_in", "payon_in01", "payon_in02", "payon_in03",
            "ra_in01", "ra_temple", "um_in", "ve_in", "ve_in02", "xmas_in",
            "yuno_in01", "yuno_in02", "yuno_in03", "yuno_in04", "yuno_in05",
            "bra_in01", "dic_in01", "dew_in01", "mal_in01", "mal_in02", "ma_in01",
            "ecl_in01", "lasagna_in"
        };

        private static readonly string[] KnownMapPrefixes = new string[]
        {
            "prt_", "moc_", "gef_", "pay_", "alde_", "alb_", "iz_", "lhz_",
            "ra_", "ve_", "ein_", "hu_", "yuno_", "cmd_", "xmas_", "ama_",
            "gon_", "lou_", "ayo_", "um_", "nif_", "mosk_", "bra_", "dic_",
            "man_", "spl_", "gl_", "mjo_", "mag_", "c_tower", "tur_", "abyss_",
            "odin_", "thor_", "abbey", "ice_", "juperos_", "tha_", "kh_",
            "orcsdun", "anthell", "beach_", "in_sphinx", "guild_", "pvp_",
            "aldeg_", "gefg_", "payg_", "prtg_", "arug_", "schg_", "sec_",
            "nameless_", "nyd_", "que_", "job_", "new_", "bat_", "quiz_",
            "turbo_", "mal_", "ecl_", "dew_", "ma_", "lasagna", "paramk"
        };

        private Process process;
        private ProcessMemoryReader pmr;
        private int currentHpAddress;
        private int currentNameAddress;
        private int currentMapAddress;
        private int currentZenyAddress;
        private bool mapAutoDetected;
        private readonly Stopwatch mapClock = Stopwatch.StartNew();
        private long lastMapReadMs = -10000;
        private long lastMapScanMs = -10000;
        private string cachedMapName = string.Empty;
        private readonly List<KeyValuePair<int, string>> detectedMapCandidates = new List<KeyValuePair<int, string>>();
        private readonly object mapLock = new object();
        private volatile bool disposed;

        public string ProcessName { get; private set; }
        public int ProcessId { get; private set; }
        public int CurrentHpAddress { get { return this.currentHpAddress; } }
        public int CurrentZenyAddress { get { return this.currentZenyAddress; } }

        public bool HasMemorySupport
        {
            get { return !this.disposed && this.pmr != null && this.pmr.IsOpen; }
        }

        public static List<ServerProfile> LoadSupportedServers()
        {
            List<ServerProfile> fallback = new List<ServerProfile>
            {
                new ServerProfile
                {
                    name = "AureumRO",
                    description = "AureumRO — O goldtimes que você sempre sonhou",
                    hpAddress = "0x015FF908",
                    nameAddress = "0x01602568",
                    zenyOffset = "-0x3AFC"
                }
            };

            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "supported_servers.json");
                if (!File.Exists(path)) return fallback;
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return fallback;
                JavaScriptSerializer js = new JavaScriptSerializer();
                List<ServerProfile> loaded = js.Deserialize<List<ServerProfile>>(json);
                return (loaded != null && loaded.Count > 0) ? loaded : fallback;
            }
            catch (Exception ex)
            {
                Logger.Warn("GameClient", "Failed to load supported_servers.json", ex);
                return fallback;
            }
        }

        public static List<ProcessEntry> EnumerateCandidateProcesses(List<ServerProfile> servers)
        {
            List<ProcessEntry> known = new List<ProcessEntry>();
            List<ProcessEntry> others = new List<ProcessEntry>();

            HashSet<string> knownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (servers != null)
            {
                for (int i = 0; i < servers.Count; i++)
                {
                    if (servers[i] != null && !string.IsNullOrWhiteSpace(servers[i].name))
                    {
                        knownNames.Add(servers[i].name.Trim());
                    }
                }
            }

            Process[] all = Process.GetProcesses();
            for (int i = 0; i < all.Length; i++)
            {
                Process p = all[i];
                try
                {
                    bool isKnown = knownNames.Contains(p.ProcessName);
                    bool looksLikeRo = isKnown
                        || p.ProcessName.IndexOf("ragexe", StringComparison.OrdinalIgnoreCase) >= 0
                        || p.ProcessName.IndexOf("aureum", StringComparison.OrdinalIgnoreCase) >= 0
                        || p.ProcessName.IndexOf("ragnarok", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (isKnown || looksLikeRo)
                    {
                        known.Add(new ProcessEntry
                        {
                            ProcessId = p.Id,
                            ProcessName = p.ProcessName,
                            WindowTitle = p.MainWindowTitle ?? string.Empty,
                            IsKnownServer = true
                        });
                    }
                    else if (p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(p.MainWindowTitle))
                    {
                        others.Add(new ProcessEntry
                        {
                            ProcessId = p.Id,
                            ProcessName = p.ProcessName,
                            WindowTitle = p.MainWindowTitle,
                            IsKnownServer = false
                        });
                    }
                }
                catch
                {
                }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            known.Sort((a, b) => string.Compare(a.DisplayLabel, b.DisplayLabel, StringComparison.OrdinalIgnoreCase));
            others.Sort((a, b) => string.Compare(a.DisplayLabel, b.DisplayLabel, StringComparison.OrdinalIgnoreCase));
            known.AddRange(others);
            return known;
        }

        public static GameClient Attach(int processId, List<ServerProfile> servers)
        {
            try
            {
                Process proc = Process.GetProcessById(processId);
                return new GameClient(proc, servers);
            }
            catch (Exception ex)
            {
                Logger.Warn("GameClient", "Failed to attach to PID " + processId, ex);
                return null;
            }
        }

        private GameClient(Process proc, List<ServerProfile> servers)
        {
            this.process = proc;
            this.ProcessId = proc.Id;
            this.ProcessName = proc.ProcessName;
            this.pmr = new ProcessMemoryReader { ReadProcess = proc };
            this.pmr.OpenProcess();

            ServerProfile matched = null;
            if (servers != null)
            {
                for (int i = 0; i < servers.Count; i++)
                {
                    ServerProfile sp = servers[i];
                    if (sp != null && string.Equals(sp.name, proc.ProcessName, StringComparison.OrdinalIgnoreCase))
                    {
                        matched = sp;
                        break;
                    }
                }
            }

            if (matched != null)
            {
                this.currentHpAddress = matched.ParseHpAddress();
                this.currentNameAddress = matched.ParseNameAddress();
                this.currentMapAddress = matched.ParseMapAddress();

                int explicitZeny = matched.ParseZenyAddress();
                if (explicitZeny > 0)
                {
                    this.currentZenyAddress = explicitZeny;
                }
                else if (this.currentHpAddress > 0)
                {
                    int zOff = matched.ParseZenyOffset();
                    if (zOff == 0) zOff = DEFAULT_ZENY_OFFSET;
                    long candidate = (long)this.currentHpAddress + zOff;
                    this.currentZenyAddress = (candidate > 0 && candidate <= int.MaxValue) ? (int)candidate : 0;
                }
            }
        }

        public void SetZenyAddress(int address)
        {
            this.currentZenyAddress = address;
        }

        public bool IsProcessAlive()
        {
            if (this.disposed || this.process == null) return false;
            try
            {
                return !this.process.HasExited;
            }
            catch
            {
                return false;
            }
        }

        public IntPtr GetMainWindowHandle()
        {
            if (!IsProcessAlive()) return IntPtr.Zero;
            try
            {
                return this.process.MainWindowHandle;
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        public string ReadCharacterName()
        {
            return ReadMemoryAsString(this.currentNameAddress);
        }

        public bool TryReadInt32At(int address, out int value)
        {
            value = 0;
            if (this.disposed || this.pmr == null || !this.pmr.IsOpen || address == 0) return false;

            byte[] buffer = new byte[4];
            int bytesRead;
            if (!this.pmr.ReadProcessMemory((IntPtr)address, buffer, 4, out bytesRead) || bytesRead < 4)
            {
                return false;
            }

            value = BitConverter.ToInt32(buffer, 0);
            return true;
        }

        public bool TryReadZeny(out long zeny)
        {
            zeny = 0;
            int addr = this.currentZenyAddress;
            int raw;
            if (this.disposed || this.pmr == null || !this.pmr.IsOpen || addr == 0) return false;
            if (!TryReadInt32At(addr, out raw) || raw < 0) return false;

            zeny = raw;
            return true;
        }

        public static List<int> ScanBufferForInt32Offsets(byte[] buffer, int validLength, int targetValue)
        {
            List<int> offsets = new List<int>();
            if (buffer == null || validLength < 4) return offsets;

            int limit = Math.Min(validLength, buffer.Length) - 3;
            for (int i = 0; i < limit; i += 4)
            {
                if (BitConverter.ToInt32(buffer, i) == targetValue)
                {
                    offsets.Add(i);
                }
            }
            return offsets;
        }

        public List<int> ScanMemoryForZenyCandidates(int targetZeny)
        {
            List<int> results = new List<int>();
            if (targetZeny < 0 || this.disposed || this.pmr == null || !this.pmr.IsOpen) return results;

            long hpAddr = this.currentHpAddress;
            List<ProcessMemoryReader.MemoryRegion> regions = this.pmr.EnumerateWritableRegions(0x00400000L, 0x7FFE0000L);
            if (regions.Count == 0 && hpAddr > 0)
            {
                long fallbackMin = Math.Max(0x00400000L, hpAddr - 0x80000L);
                long fallbackMax = hpAddr + 0x80000L;
                regions.Add(new ProcessMemoryReader.MemoryRegion
                {
                    BaseAddress = (IntPtr)fallbackMin,
                    RegionSize = (int)(fallbackMax - fallbackMin)
                });
            }

            regions.Sort(delegate(ProcessMemoryReader.MemoryRegion a, ProcessMemoryReader.MemoryRegion b)
            {
                long aAddr = a.BaseAddress.ToInt64();
                long bAddr = b.BaseAddress.ToInt64();
                if (hpAddr > 0) return Math.Abs(aAddr - hpAddr).CompareTo(Math.Abs(bAddr - hpAddr));
                return aAddr.CompareTo(bAddr);
            });

            const int chunkSize = 65536;
            const int maxCandidates = 2048;
            const long maxBytes = 96L * 1024L * 1024L;
            const long maxDurationMs = 1200L;

            byte[] buffer = new byte[chunkSize];
            HashSet<int> seen = new HashSet<int>();
            long bytesTotal = 0;
            Stopwatch sw = Stopwatch.StartNew();

            for (int r = 0; r < regions.Count && results.Count < maxCandidates; r++)
            {
                if (bytesTotal >= maxBytes || sw.ElapsedMilliseconds >= maxDurationMs) break;

                long regStart = regions[r].BaseAddress.ToInt64();
                long regEnd = regStart + regions[r].RegionSize;
                long cursor = regStart;

                while (cursor < regEnd && results.Count < maxCandidates)
                {
                    if (bytesTotal >= maxBytes || sw.ElapsedMilliseconds >= maxDurationMs) break;

                    int toRead = (int)Math.Min(chunkSize, regEnd - cursor);
                    int bytesRead;
                    if (this.pmr.ReadProcessMemory((IntPtr)cursor, buffer, toRead, out bytesRead) && bytesRead >= 4)
                    {
                        bytesTotal += bytesRead;
                        List<int> matches = ScanBufferForInt32Offsets(buffer, bytesRead, targetZeny);
                        for (int i = 0; i < matches.Count && results.Count < maxCandidates; i++)
                        {
                            long absAddr = cursor + matches[i];
                            if (absAddr > int.MaxValue) continue;
                            int addr32 = (int)absAddr;
                            if (seen.Add(addr32)) results.Add(addr32);
                        }
                    }

                    cursor += toRead;
                }
            }

            results.Sort(delegate(int a, int b)
            {
                bool aStatic = a > 0 && a < 0x03000000;
                bool bStatic = b > 0 && b < 0x03000000;
                if (aStatic != bStatic) return aStatic ? -1 : 1;
                if (hpAddr > 0) return Math.Abs((long)a - hpAddr).CompareTo(Math.Abs((long)b - hpAddr));
                return ((uint)a).CompareTo((uint)b);
            });

            return results;
        }

        public List<int> FilterZenyCandidates(List<int> candidates, int newTargetZeny)
        {
            List<int> filtered = new List<int>();
            if (candidates == null || newTargetZeny < 0 || this.disposed || this.pmr == null || !this.pmr.IsOpen)
            {
                return filtered;
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                int val;
                if (TryReadInt32At(candidates[i], out val) && val == newTargetZeny)
                {
                    filtered.Add(candidates[i]);
                }
            }

            return filtered;
        }

        public static string NormalizeMapName(string rawMap)
        {
            if (string.IsNullOrWhiteSpace(rawMap)) return string.Empty;
            string normalized = rawMap.Trim().ToLowerInvariant();
            if (normalized.EndsWith(".rsw", StringComparison.Ordinal) || normalized.EndsWith(".gat", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(0, normalized.Length - 4);
            }
            return normalized;
        }

        public static bool IsTownMap(string mapName)
        {
            string normalized = NormalizeMapName(mapName);
            return !string.IsNullOrEmpty(normalized) && TownMaps.Contains(normalized);
        }

        public static bool IsLikelyRagnarokMapName(string rawMap)
        {
            string normalized = NormalizeMapName(rawMap);
            if (normalized.Length < 3 || normalized.Length > 24) return false;

            for (int i = 0; i < normalized.Length; i++)
            {
                char ch = normalized[i];
                bool valid = (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-';
                if (!valid) return false;
            }

            if (TownMaps.Contains(normalized)) return true;

            for (int i = 0; i < KnownMapPrefixes.Length; i++)
            {
                if (normalized.StartsWith(KnownMapPrefixes[i], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public string ReadCurrentMap()
        {
            if (!HasMemorySupport) return string.Empty;

            long now = this.mapClock.ElapsedMilliseconds;
            if (now - this.lastMapReadMs < 500) return this.cachedMapName;

            lock (this.mapLock)
            {
                now = this.mapClock.ElapsedMilliseconds;
                if (now - this.lastMapReadMs < 500) return this.cachedMapName;

                if (this.currentMapAddress != 0)
                {
                    string raw = ReadMemoryAsString(this.currentMapAddress);
                    if (this.mapAutoDetected && !IsRawMapFileString(raw))
                    {
                        this.currentMapAddress = 0;
                        this.mapAutoDetected = false;
                        this.detectedMapCandidates.Clear();
                    }
                    else
                    {
                        this.cachedMapName = NormalizeMapName(raw);
                        this.lastMapReadMs = now;
                        return this.cachedMapName;
                    }
                }

                if (this.detectedMapCandidates.Count == 0 && (now - this.lastMapScanMs) >= 3000)
                {
                    this.lastMapScanMs = now;
                    TryAutoDetectMapCandidates();
                }

                if (this.detectedMapCandidates.Count > 0)
                {
                    bool anyAlive = false;
                    for (int i = 0; i < this.detectedMapCandidates.Count; i++)
                    {
                        int addr = this.detectedMapCandidates[i].Key;
                        string initialMap = this.detectedMapCandidates[i].Value;
                        string raw = ReadMemoryAsString(addr);
                        if (!IsRawMapFileString(raw)) continue;

                        anyAlive = true;
                        string liveMap = NormalizeMapName(raw);
                        if (!string.Equals(liveMap, initialMap, StringComparison.OrdinalIgnoreCase))
                        {
                            this.currentMapAddress = addr;
                            this.mapAutoDetected = true;
                            this.detectedMapCandidates.Clear();
                            this.cachedMapName = liveMap;
                            this.lastMapReadMs = now;
                            return this.cachedMapName;
                        }
                    }

                    if (!anyAlive) this.detectedMapCandidates.Clear();
                }

                this.cachedMapName = string.Empty;
                this.lastMapReadMs = now;
                return this.cachedMapName;
            }
        }

        private static bool IsRawMapFileString(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.Length < 7 || raw.Length > 28) return false;
            string trimmed = raw.Trim();
            bool hasExt = trimmed.EndsWith(".rsw", StringComparison.OrdinalIgnoreCase)
                || trimmed.EndsWith(".gat", StringComparison.OrdinalIgnoreCase);
            return hasExt && IsLikelyRagnarokMapName(trimmed);
        }

        private void TryAutoDetectMapCandidates()
        {
            if (this.pmr == null || !this.pmr.IsOpen || this.currentHpAddress <= 0) return;

            long hpAddr = this.currentHpAddress;
            List<ProcessMemoryReader.MemoryRegion> regions = this.pmr.EnumerateWritableRegions(0x00400000L, 0x7FFE0000L);
            regions.Sort((a, b) => Math.Abs(a.BaseAddress.ToInt64() - hpAddr).CompareTo(Math.Abs(b.BaseAddress.ToInt64() - hpAddr)));

            const int chunkSize = 65536;
            const int overlap = 32;
            byte[] buffer = new byte[chunkSize];
            HashSet<int> seen = new HashSet<int>();
            List<KeyValuePair<int, string>> found = new List<KeyValuePair<int, string>>();
            long bytesTotal = 0;
            Stopwatch sw = Stopwatch.StartNew();

            for (int r = 0; r < regions.Count && found.Count < 48; r++)
            {
                if (bytesTotal >= 32L * 1024L * 1024L || sw.ElapsedMilliseconds >= 120L) break;

                long regStart = regions[r].BaseAddress.ToInt64();
                long regEnd = regStart + regions[r].RegionSize;
                long cursor = regStart;

                while (cursor < regEnd && found.Count < 48)
                {
                    if (bytesTotal >= 32L * 1024L * 1024L || sw.ElapsedMilliseconds >= 120L) break;
                    int toRead = (int)Math.Min(chunkSize, regEnd - cursor);
                    int bytesRead;
                    if (this.pmr.ReadProcessMemory((IntPtr)cursor, buffer, toRead, out bytesRead) && bytesRead >= 8)
                    {
                        bytesTotal += bytesRead;
                        for (int i = 3; i <= bytesRead - 5; i++)
                        {
                            if (buffer[i] != (byte)'.') continue;
                            bool isRsw = (buffer[i + 1] == 'r' || buffer[i + 1] == 'R')
                                && (buffer[i + 2] == 's' || buffer[i + 2] == 'S')
                                && (buffer[i + 3] == 'w' || buffer[i + 3] == 'W')
                                && buffer[i + 4] == 0;
                            if (!isRsw) continue;

                            int start = i;
                            int minStart = Math.Max(0, i - 24);
                            while (start > minStart)
                            {
                                byte prev = buffer[start - 1];
                                bool ok = (prev >= 'a' && prev <= 'z') || (prev >= 'A' && prev <= 'Z')
                                    || (prev >= '0' && prev <= '9') || prev == '_' || prev == '-';
                                if (!ok) break;
                                start--;
                            }

                            int len = i - start;
                            if (len < 3 || len > 24) continue;
                            long absAddr = cursor + start;
                            if (absAddr > int.MaxValue) continue;
                            int addr32 = (int)absAddr;
                            if (!seen.Add(addr32)) continue;

                            string raw = ReadMemoryAsString(addr32);
                            if (IsRawMapFileString(raw))
                            {
                                found.Add(new KeyValuePair<int, string>(addr32, NormalizeMapName(raw)));
                            }
                        }
                    }

                    if (toRead < chunkSize) break;
                    cursor += chunkSize - overlap;
                }
            }

            if (found.Count > 0)
            {
                this.detectedMapCandidates.Clear();
                this.detectedMapCandidates.AddRange(found);
            }
        }

        private string ReadMemoryAsString(int address)
        {
            if (this.pmr == null || !this.pmr.IsOpen || address == 0) return string.Empty;
            byte[] bytes = new byte[40];
            int bytesRead;
            if (!this.pmr.ReadProcessMemory((IntPtr)address, bytes, bytes.Length, out bytesRead)) return string.Empty;

            int length = 0;
            while (length < bytesRead && bytes[length] != 0) length++;
            return length > 0 ? Encoding.Default.GetString(bytes, 0, length) : string.Empty;
        }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            if (this.pmr != null)
            {
                this.pmr.Dispose();
                this.pmr = null;
            }
            if (this.process != null)
            {
                this.process.Dispose();
                this.process = null;
            }
        }
    }
}
