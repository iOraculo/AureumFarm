using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Text;
using AureumFarm.Model;
using AureumFarm.Utils;

namespace AureumFarm.Tests
{
    internal static class AureumFarmSelfTests
    {
        private static int passed;
        private static int failed;

        private static int Main()
        {
            Run("TryParseZenyText_ParsesSuffixesAndFormats", TestTryParseZenyText);
            Run("FarmDigitOcr_RecognizesSyntheticZenyBitmap", TestOcrSyntheticBitmap);
            Run("FarmSessionTracker_TracksRatePauseTownAndAntiGlitch", TestSessionTracker);
            Run("FarmStore_RoundTripsConfigSessionsAndCsv", TestFarmStoreRoundTrip);
            Run("GameClient_NormalizesMapsDetectsTownsAndScansInt32", TestGameClientHelpers);
            Run("LocalizationManager_SwitchesPtBrAndEnUs", TestLocalization);

            Console.WriteLine();
            Console.WriteLine("Resultado: {0} passou(aram), {1} falhou(aram).", passed, failed);
            return failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                passed++;
                Console.WriteLine("[OK]   " + name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void AssertEqual<T>(T expected, T actual, string msg)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(string.Format("{0} (esperado: {1}, obtido: {2})", msg, expected, actual));
            }
        }

        private static void TestTryParseZenyText()
        {
            long val;
            AssertTrue(FarmDigitOcr.TryParseZenyText("1,250,000", out val), "Parse 1,250,000");
            AssertEqual(1250000L, val, "Valor 1,250,000");

            AssertTrue(FarmDigitOcr.TryParseZenyText("Zeny : 500k", out val), "Parse 500k");
            AssertEqual(500000L, val, "Valor 500k");

            AssertTrue(FarmDigitOcr.TryParseZenyText("2.5m", out val), "Parse 2.5m");
            AssertEqual(2500000L, val, "Valor 2.5m");

            AssertTrue(FarmDigitOcr.TryParseZenyText("1.2b", out val), "Parse 1.2b");
            AssertEqual(1200000000L, val, "Valor 1.2b");

            AssertTrue(!FarmDigitOcr.TryParseZenyText("abc", out val), "Rejeitar texto inválido");
        }

        private static void TestOcrSyntheticBitmap()
        {
            using (Bitmap bmp = new Bitmap(140, 28, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (Font font = new Font("Tahoma", 11F, FontStyle.Regular, GraphicsUnit.Point))
                using (Brush brush = new SolidBrush(Color.Black))
                {
                    g.Clear(Color.White);
                    g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
                    g.DrawString("123456", font, brush, new PointF(8F, 4F));
                }

                using (FarmOcrResult res = FarmDigitOcr.RecognizeZeny(bmp, new FarmOcrOptions { AutoThreshold = true }))
                {
                    AssertTrue(res.Success, "OCR deve reconhecer bitmap sintético");
                    AssertEqual(123456L, res.ParsedZeny, "OCR deve ler 123456");
                    AssertTrue(res.PreviewBitmap != null, "OCR deve gerar prévia 3x");
                }
            }
        }

        private static void TestSessionTracker()
        {
            FarmSessionTracker tracker = new FarmSessionTracker();
            DateTime t0 = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

            tracker.Start(t0);
            bool glitch;
            AssertTrue(tracker.FeedReading(1000000L, 1.0, t0, out glitch), "Baseline inicial");
            AssertTrue(!glitch, "Baseline não é glitch");

            // Glitch spike should be rejected on 1st occurrence
            AssertTrue(!tracker.FeedReading(99000000L, 0.70, t0.AddSeconds(10), out glitch, false), "Pico suspeito retido");
            AssertTrue(glitch, "Flag rejectedAsGlitch=true");

            // Valid gain after 30 minutes: +500,000 z + 250,000 loot = 750,000 -> 1,500,000 z/h
            DateTime t30 = t0.AddMinutes(30);
            AssertTrue(tracker.FeedReading(1500000L, 1.0, t30, out glitch, true), "Leitura válida memória");
            tracker.AddExtraLoot(250000L);

            AssertEqual(500000L, tracker.ZenyGained, "Zeny ganho");
            AssertEqual(750000L, tracker.TotalProfit, "Lucro total com loot");
            AssertEqual(1500000.0, Math.Round(tracker.GetTotalProfitPerHour(t30), 0), "Taxa Zeny/hora");

            // Town auto-pause freezes elapsed time
            tracker.SetTownAutoPause(true, t30);
            AssertEqual(1800, (int)Math.Round(tracker.GetElapsed(t30.AddMinutes(15)).TotalSeconds), "Tempo pausado na cidade");
            tracker.SetTownAutoPause(false, t30.AddMinutes(15));
            AssertEqual(1860, (int)Math.Round(tracker.GetElapsed(t30.AddMinutes(16)).TotalSeconds), "Tempo retomado após sair da cidade");
        }

        private static void TestFarmStoreRoundTrip()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "AureumFarmTests_" + Guid.NewGuid().ToString("N"));
            string prevDir = FarmStore.DataDirectory;
            try
            {
                FarmStore.DataDirectory = tempDir;

                FarmCaptureConfig cfg = new FarmCaptureConfig
                {
                    SourceMode = "memory",
                    ZenyAddressHex = "0x015FBE0C",
                    PollIntervalSeconds = 3,
                    PauseInTown = true,
                    DarkMode = false,
                    Language = "en-US"
                };
                FarmStore.SaveConfig(cfg);
                FarmCaptureConfig loaded = FarmStore.LoadConfig();
                AssertEqual("0x015FBE0C", loaded.ZenyAddressHex, "Hex salvo");
                AssertEqual(3, loaded.PollIntervalSeconds, "Intervalo salvo");
                AssertEqual(true, loaded.PauseInTown, "PauseInTown salvo");
                AssertEqual(false, loaded.DarkMode, "DarkMode salvo");
                AssertEqual("en-US", loaded.Language, "Idioma salvo");

                FarmSessionRecord rec = new FarmSessionRecord
                {
                    Id = "sess-1",
                    TimestampIso = "2026-12-07 10:00",
                    CharacterName = "Oraculo",
                    MapName = "gefenia04",
                    ElapsedSeconds = 3600,
                    ZenyGained = 1200000,
                    ExtraLootZeny = 300000,
                    TotalZenyPerHour = 1500000,
                    EndZeny = 5000000
                };
                FarmStore.AddSession(rec);
                List<FarmSessionRecord> sessions = FarmStore.LoadSessions();
                AssertEqual(1, sessions.Count, "1 sessão salva");
                AssertEqual("gefenia04", sessions[0].MapName, "Mapa salvo");

                string csvPath = Path.Combine(tempDir, "export.csv");
                FarmStore.ExportSessionsCsv(csvPath, sessions);
                string csvText = File.ReadAllText(csvPath, Encoding.UTF8);
                AssertTrue(csvText.Contains("Oraculo;gefenia04;3600;1200000;300000;1500000;1500000;5000000"), "Linha CSV correta");

                AssertTrue(FarmStore.DeleteSession("sess-1"), "Exclusão de sessão");
                AssertEqual(0, FarmStore.LoadSessions().Count, "Lista vazia após exclusão");
            }
            finally
            {
                FarmStore.DataDirectory = prevDir;
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static void TestGameClientHelpers()
        {
            AssertEqual("prontera", GameClient.NormalizeMapName("Prontera.rsw"), "Normalize .rsw");
            AssertEqual("prt_fild08", GameClient.NormalizeMapName("prt_fild08.gat"), "Normalize .gat");
            AssertTrue(GameClient.IsTownMap("prontera.rsw"), "Prontera é cidade");
            AssertTrue(!GameClient.IsTownMap("gefenia04.rsw"), "Gefenia não é cidade");

            int hex;
            AssertTrue(FarmCaptureConfig.TryParseHexAddress("0x015FBE0C", out hex), "Parse hex válido");
            AssertEqual(0x015FBE0C, hex, "Valor hex 0x015FBE0C");
            AssertEqual(-0x3AFC, ServerProfile.ParseSignedHex("-0x3AFC"), "Parse offset assinado");

            byte[] buf = new byte[16];
            Buffer.BlockCopy(BitConverter.GetBytes(1234567), 0, buf, 8, 4);
            List<int> found = GameClient.ScanBufferForInt32Offsets(buf, buf.Length, 1234567);
            AssertEqual(1, found.Count, "Scan Int32 encontrou 1 offset");
            AssertEqual(8, found[0], "Offset 8");
        }

        private static void TestLocalization()
        {
            LocalizationManager.SetLanguage(LocalizationManager.LANG_PT_BR);
            AssertEqual("Iniciar", LocalizationManager.T("aureum_farm.start"), "PT-BR Iniciar");

            LocalizationManager.SetLanguage(LocalizationManager.LANG_EN_US);
            AssertEqual("Start", LocalizationManager.T("aureum_farm.start"), "EN-US Start");

            LocalizationManager.SetLanguage(LocalizationManager.LANG_PT_BR);
        }
    }
}
