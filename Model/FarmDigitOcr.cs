using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace AureumFarm.Model
{
    public sealed class FarmOcrOptions
    {
        public int Threshold { get; set; }
        public bool AutoThreshold { get; set; }
        public bool InvertColors { get; set; }
        public int ScaleFactor { get; set; }

        public FarmOcrOptions()
        {
            this.Threshold = 180;
            this.AutoThreshold = true;
            this.InvertColors = false;
            this.ScaleFactor = 3;
        }
    }

    public sealed class FarmOcrResult : IDisposable
    {
        public bool Success { get; set; }
        public long ParsedZeny { get; set; }
        public string RawDigits { get; set; }
        public double AverageConfidence { get; set; }
        public int EffectiveThreshold { get; set; }
        public bool EffectiveInverted { get; set; }
        public Bitmap PreviewBitmap { get; set; }

        public void Dispose()
        {
            if (this.PreviewBitmap != null)
            {
                this.PreviewBitmap.Dispose();
                this.PreviewBitmap = null;
            }
        }
    }

    public static class FarmDigitOcr
    {
        private const int TemplateWidth = 12;
        private const int TemplateHeight = 16;
        private const int TemplateLen = TemplateWidth * TemplateHeight;

        private sealed class GlyphTemplate
        {
            public char Digit;
            public float[] Vector;
            public float AspectRatio;
            public int HoleCount;
        }

        private sealed class GlyphBlob
        {
            public int MinX;
            public int MinY;
            public int MaxX;
            public int MaxY;
            public int Area;

            public int Width { get { return this.MaxX - this.MinX + 1; } }
            public int Height { get { return this.MaxY - this.MinY + 1; } }
        }

        private static readonly object TemplateLock = new object();
        private static List<GlyphTemplate> cachedTemplates;

        public static bool TryParseZenyText(string raw, out long value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string text = raw.Trim();
            int colonIdx = text.LastIndexOf(':');
            if (colonIdx >= 0 && colonIdx + 1 < text.Length)
            {
                text = text.Substring(colonIdx + 1).Trim();
            }

            double multiplier = 1.0;
            string lower = text.ToLowerInvariant().Replace("z", "").Trim();
            if (lower.EndsWith("k", StringComparison.Ordinal))
            {
                multiplier = 1000.0;
                lower = lower.Substring(0, lower.Length - 1).Trim();
            }
            else if (lower.EndsWith("m", StringComparison.Ordinal))
            {
                multiplier = 1000000.0;
                lower = lower.Substring(0, lower.Length - 1).Trim();
            }
            else if (lower.EndsWith("b", StringComparison.Ordinal))
            {
                multiplier = 1000000000.0;
                lower = lower.Substring(0, lower.Length - 1).Trim();
            }

            if (multiplier > 1.0)
            {
                string norm = lower.Replace(" ", "").Replace(',', '.');
                int firstDot = norm.IndexOf('.');
                int lastDot = norm.LastIndexOf('.');
                if (firstDot != lastDot)
                {
                    norm = norm.Replace(".", "");
                }
                double scaled;
                if (double.TryParse(norm, NumberStyles.Float, CultureInfo.InvariantCulture, out scaled) && scaled >= 0)
                {
                    double total = Math.Round(scaled * multiplier);
                    if (total <= long.MaxValue)
                    {
                        value = (long)total;
                        return true;
                    }
                }
                return false;
            }

            StringBuilder digits = new StringBuilder(16);
            for (int i = 0; i < lower.Length; i++)
            {
                char ch = lower[i];
                if (ch >= '0' && ch <= '9')
                {
                    digits.Append(ch);
                }
            }

            if (digits.Length == 0 || digits.Length > 12)
            {
                return false;
            }

            return long.TryParse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        public static int ComputeOtsuThreshold(byte[] luminance)
        {
            if (luminance == null || luminance.Length == 0)
            {
                return 128;
            }

            int[] hist = new int[256];
            for (int i = 0; i < luminance.Length; i++)
            {
                hist[luminance[i]]++;
            }

            int total = luminance.Length;
            double sum = 0.0;
            for (int t = 0; t < 256; t++)
            {
                sum += t * (double)hist[t];
            }

            double sumB = 0.0;
            int wB = 0;
            double maxVar = -1.0;
            int tFirst = 128;
            int tLast = 128;

            for (int t = 0; t < 256; t++)
            {
                wB += hist[t];
                if (wB == 0) continue;
                int wF = total - wB;
                if (wF == 0) break;

                sumB += t * (double)hist[t];
                double mB = sumB / wB;
                double mF = (sum - sumB) / wF;
                double varBetween = (double)wB * (double)wF * (mB - mF) * (mB - mF);
                if (varBetween > maxVar + 1e-6)
                {
                    maxVar = varBetween;
                    tFirst = t;
                    tLast = t;
                }
                else if (Math.Abs(varBetween - maxVar) <= 1e-6)
                {
                    tLast = t;
                }
            }

            return (tFirst + tLast) / 2;
        }

        public static FarmOcrResult RecognizeZeny(Bitmap sourceCrop, FarmOcrOptions options = null)
        {
            FarmOcrResult result = new FarmOcrResult();
            if (sourceCrop == null || sourceCrop.Width < 3 || sourceCrop.Height < 5)
            {
                return result;
            }

            FarmOcrOptions opt = options ?? new FarmOcrOptions();
            int width = sourceCrop.Width;
            int height = sourceCrop.Height;
            byte[] lum = ExtractLuminance(sourceCrop, out width, out height);

            byte minLum = 255;
            byte maxLum = 0;
            long borderSum = 0;
            int borderCount = 0;

            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    byte v = lum[row + x];
                    if (v < minLum) minLum = v;
                    if (v > maxLum) maxLum = v;
                    if (y == 0 || y == height - 1 || x == 0 || x == width - 1)
                    {
                        borderSum += v;
                        borderCount++;
                    }
                }
            }

            if ((maxLum - minLum) < 20)
            {
                result.PreviewBitmap = BuildPreviewBitmap(lum, null, width, height, 128, false, opt.ScaleFactor, null);
                return result;
            }

            int thr = opt.AutoThreshold ? ComputeOtsuThreshold(lum) : Math.Max(10, Math.Min(245, opt.Threshold));
            bool lightOnDark;
            if (opt.AutoThreshold)
            {
                double borderAvg = borderCount > 0 ? (double)borderSum / borderCount : 255.0;
                lightOnDark = borderAvg < thr;
            }
            else
            {
                lightOnDark = opt.InvertColors;
            }

            result.EffectiveThreshold = thr;
            result.EffectiveInverted = lightOnDark;

            bool[] ink = new bool[width * height];
            for (int i = 0; i < lum.Length; i++)
            {
                ink[i] = lightOnDark ? (lum[i] > thr) : (lum[i] < thr);
            }

            List<GlyphBlob> rawBlobs = ExtractBlobs(ink, width, height);
            List<GlyphBlob> candidateBlobs = FilterNoiseAndColonPrefix(rawBlobs, width, height);

            List<GlyphBlob> digitBlobs = new List<GlyphBlob>();
            if (candidateBlobs.Count > 0)
            {
                float medH = ComputeMedianHeight(candidateBlobs);
                float medW = ComputeMedianWidth(candidateBlobs, medH);

                for (int i = 0; i < candidateBlobs.Count; i++)
                {
                    GlyphBlob b = candidateBlobs[i];
                    if (b.Height < Math.Max(5, (int)Math.Round(medH * 0.55F)))
                    {
                        continue;
                    }
                    SplitWideBlobRecursive(ink, width, b, medH, medW, 0, digitBlobs);
                }
            }

            digitBlobs.Sort(delegate(GlyphBlob a, GlyphBlob b)
            {
                return a.MinX.CompareTo(b.MinX);
            });

            List<GlyphTemplate> templates = GetOrBuildTemplates();
            StringBuilder digitsSb = new StringBuilder(digitBlobs.Count);
            List<GlyphBlob> acceptedBlobs = new List<GlyphBlob>();
            double confSum = 0.0;

            for (int i = 0; i < digitBlobs.Count; i++)
            {
                GlyphBlob b = digitBlobs[i];
                if (b.Width < 1 || b.Height < 5) continue;

                double score;
                char ch = MatchGlyph(ink, width, b, templates, out score);
                if (score >= 0.45)
                {
                    digitsSb.Append(ch);
                    acceptedBlobs.Add(b);
                    confSum += score;
                }
            }

            result.RawDigits = digitsSb.ToString();
            long parsed;
            if (digitsSb.Length >= 1 && digitsSb.Length <= 12 &&
                long.TryParse(result.RawDigits, NumberStyles.None, CultureInfo.InvariantCulture, out parsed))
            {
                result.Success = true;
                result.ParsedZeny = parsed;
                result.AverageConfidence = confSum / acceptedBlobs.Count;
            }

            result.PreviewBitmap = BuildPreviewBitmap(lum, ink, width, height, thr, lightOnDark, opt.ScaleFactor, acceptedBlobs);
            return result;
        }

        private static byte[] ExtractLuminance(Bitmap src, out int width, out int height)
        {
            width = src.Width;
            height = src.Height;
            byte[] lum = new byte[width * height];

            using (Bitmap argb = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(argb))
                {
                    g.DrawImage(src, 0, 0, width, height);
                }

                BitmapData data = argb.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int stride = data.Stride;
                    byte[] raw = new byte[stride * height];
                    Marshal.Copy(data.Scan0, raw, 0, raw.Length);

                    for (int y = 0; y < height; y++)
                    {
                        int rowOffset = y * stride;
                        int outRow = y * width;
                        for (int x = 0; x < width; x++)
                        {
                            int px = rowOffset + (x * 4);
                            int b = raw[px];
                            int g = raw[px + 1];
                            int r = raw[px + 2];
                            lum[outRow + x] = (byte)((r * 299 + g * 587 + b * 114) / 1000);
                        }
                    }
                }
                finally
                {
                    argb.UnlockBits(data);
                }
            }

            return lum;
        }

        private static List<GlyphBlob> ExtractBlobs(bool[] ink, int width, int height)
        {
            bool[] visited = new bool[width * height];
            List<GlyphBlob> blobs = new List<GlyphBlob>();
            int[] qx = new int[Math.Max(256, width * height)];
            int[] qy = new int[Math.Max(256, width * height)];

            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    int idx = row + x;
                    if (!ink[idx] || visited[idx]) continue;

                    int head = 0;
                    int tail = 0;
                    qx[tail] = x;
                    qy[tail] = y;
                    tail++;
                    visited[idx] = true;

                    int minX = x;
                    int maxX = x;
                    int minY = y;
                    int maxY = y;
                    int area = 0;

                    while (head < tail)
                    {
                        int cx = qx[head];
                        int cy = qy[head];
                        head++;
                        area++;

                        if (cx < minX) minX = cx;
                        if (cx > maxX) maxX = cx;
                        if (cy < minY) minY = cy;
                        if (cy > maxY) maxY = cy;

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = cy + dy;
                            if (ny < 0 || ny >= height) continue;
                            int nRow = ny * width;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                int nx = cx + dx;
                                if (nx < 0 || nx >= width) continue;
                                int nIdx = nRow + nx;
                                if (ink[nIdx] && !visited[nIdx])
                                {
                                    visited[nIdx] = true;
                                    qx[tail] = nx;
                                    qy[tail] = ny;
                                    tail++;
                                }
                            }
                        }
                    }

                    int bw = maxX - minX + 1;
                    int bh = maxY - minY + 1;
                    if (area < 2) continue;
                    if (bw > width * 0.85 && bh <= 2) continue;

                    blobs.Add(new GlyphBlob
                    {
                        MinX = minX,
                        MinY = minY,
                        MaxX = maxX,
                        MaxY = maxY,
                        Area = area
                    });
                }
            }

            blobs.Sort(delegate(GlyphBlob a, GlyphBlob b)
            {
                return a.MinX.CompareTo(b.MinX);
            });
            return blobs;
        }

        private static List<GlyphBlob> FilterNoiseAndColonPrefix(List<GlyphBlob> blobs, int imgWidth, int imgHeight)
        {
            if (blobs.Count == 0) return blobs;

            float medH = ComputeMedianHeight(blobs);
            int colonEndX = -1;
            int maxDot = Math.Max(3, (int)Math.Ceiling(medH * 0.42F));

            for (int i = 0; i < blobs.Count; i++)
            {
                GlyphBlob a = blobs[i];
                if (a.Width > maxDot || a.Height > maxDot) continue;

                double aCx = (a.MinX + a.MaxX) * 0.5;
                for (int j = i + 1; j < blobs.Count; j++)
                {
                    GlyphBlob b = blobs[j];
                    if (b.MinX - a.MaxX > 3) break;
                    if (b.Width > maxDot || b.Height > maxDot) continue;

                    double bCx = (b.MinX + b.MaxX) * 0.5;
                    int vDist = Math.Abs(a.MinY - b.MinY);
                    if (Math.Abs(aCx - bCx) <= 2.2 && vDist >= 3 && vDist <= Math.Max(12, (int)(medH * 1.1)))
                    {
                        int rightX = Math.Max(a.MaxX, b.MaxX);
                        if (rightX < imgWidth * 0.72)
                        {
                            colonEndX = Math.Max(colonEndX, rightX);
                        }
                    }
                }
            }

            if (colonEndX >= 0)
            {
                List<GlyphBlob> afterColon = new List<GlyphBlob>();
                for (int i = 0; i < blobs.Count; i++)
                {
                    if (blobs[i].MinX > colonEndX)
                    {
                        afterColon.Add(blobs[i]);
                    }
                }
                if (afterColon.Count >= 1)
                {
                    return afterColon;
                }
            }

            return blobs;
        }

        private static float ComputeMedianHeight(List<GlyphBlob> blobs)
        {
            List<int> heights = new List<int>();
            for (int i = 0; i < blobs.Count; i++)
            {
                if (blobs[i].Height >= 5)
                {
                    heights.Add(blobs[i].Height);
                }
            }
            if (heights.Count == 0)
            {
                int maxH = 8;
                for (int i = 0; i < blobs.Count; i++) if (blobs[i].Height > maxH) maxH = blobs[i].Height;
                return maxH;
            }
            heights.Sort();
            return heights[heights.Count / 2];
        }

        private static float ComputeMedianWidth(List<GlyphBlob> blobs, float medH)
        {
            List<int> widths = new List<int>();
            for (int i = 0; i < blobs.Count; i++)
            {
                if (blobs[i].Height >= Math.Max(5, (int)Math.Round(medH * 0.55F)) && blobs[i].Width <= medH * 1.1F)
                {
                    widths.Add(blobs[i].Width);
                }
            }
            if (widths.Count == 0)
            {
                return Math.Max(4F, medH * 0.60F);
            }
            widths.Sort();
            return widths[widths.Count / 2];
        }

        private static void SplitWideBlobRecursive(
            bool[] ink,
            int imgWidth,
            GlyphBlob blob,
            float medH,
            float medW,
            int depth,
            List<GlyphBlob> output)
        {
            float splitThreshold = Math.Max(medH * 0.96F, medW * 1.48F);
            if (depth >= 4 || blob.Width < 7 || blob.Width <= splitThreshold)
            {
                output.Add(blob);
                return;
            }

            int[] colCounts = new int[blob.Width];
            for (int dx = 0; dx < blob.Width; dx++)
            {
                int x = blob.MinX + dx;
                int cnt = 0;
                for (int y = blob.MinY; y <= blob.MaxY; y++)
                {
                    if (ink[(y * imgWidth) + x]) cnt++;
                }
                colCounts[dx] = cnt;
            }

            int startDx = Math.Max(2, (int)Math.Floor(blob.Width * 0.25));
            int endDx = Math.Min(blob.Width - 3, (int)Math.Ceiling(blob.Width * 0.75));
            if (endDx < startDx)
            {
                output.Add(blob);
                return;
            }

            int bestDx = startDx;
            int minInk = int.MaxValue;
            double mid = (blob.Width - 1) * 0.5;
            for (int dx = startDx; dx <= endDx; dx++)
            {
                int v = colCounts[dx];
                if (v < minInk || (v == minInk && Math.Abs(dx - mid) < Math.Abs(bestDx - mid)))
                {
                    minInk = v;
                    bestDx = dx;
                }
            }

            int splitX = blob.MinX + bestDx;
            GlyphBlob left = TightenBox(ink, imgWidth, blob.MinX, blob.MinY, splitX, blob.MaxY);
            GlyphBlob right = TightenBox(ink, imgWidth, splitX + 1, blob.MinY, blob.MaxX, blob.MaxY);

            if (left != null) SplitWideBlobRecursive(ink, imgWidth, left, medH, medW, depth + 1, output);
            if (right != null) SplitWideBlobRecursive(ink, imgWidth, right, medH, medW, depth + 1, output);
        }

        private static GlyphBlob TightenBox(bool[] ink, int imgWidth, int x0, int y0, int x1, int y1)
        {
            if (x1 < x0 || y1 < y0) return null;
            int minX = x1, maxX = x0, minY = y1, maxY = y0;
            int area = 0;
            for (int y = y0; y <= y1; y++)
            {
                int row = y * imgWidth;
                for (int x = x0; x <= x1; x++)
                {
                    if (ink[row + x])
                    {
                        area++;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (area < 3) return null;
            return new GlyphBlob { MinX = minX, MinY = minY, MaxX = maxX, MaxY = maxY, Area = area };
        }

        private static char MatchGlyph(bool[] ink, int imgWidth, GlyphBlob blob, List<GlyphTemplate> templates, out double bestScore)
        {
            float[] vec = NormalizeGlyphVector(ink, imgWidth, blob);
            float aspect = (float)blob.Width / Math.Max(1, blob.Height);
            double holeCenterY;
            int holes = CountEnclosedHoles(ink, imgWidth, blob, out holeCenterY);

            bestScore = -1.0;
            char bestDigit = '0';

            for (int i = 0; i < templates.Count; i++)
            {
                GlyphTemplate tpl = templates[i];
                double sim = CosineSimilarity(vec, tpl.Vector);

                // Gentle topological tie-breakers for small bitmap digits
                if (aspect <= 0.45F && tpl.Digit == '1')
                {
                    sim += 0.08;
                }
                else if (aspect > 0.56F && tpl.Digit == '1')
                {
                    sim -= 0.08;
                }

                if (holes == tpl.HoleCount)
                {
                    sim += 0.03;
                }
                if (holes == 1 && (tpl.Digit == '6' || tpl.Digit == '9'))
                {
                    if (holeCenterY < 0.48 && tpl.Digit == '9') sim += 0.04;
                    else if (holeCenterY > 0.52 && tpl.Digit == '6') sim += 0.04;
                }

                if (sim > bestScore)
                {
                    bestScore = sim;
                    bestDigit = tpl.Digit;
                }
            }

            if (bestScore > 1.0) bestScore = 1.0;
            if (bestScore < 0.0) bestScore = 0.0;
            return bestDigit;
        }

        private static float[] NormalizeGlyphVector(bool[] ink, int imgWidth, GlyphBlob blob)
        {
            float[] raw = new float[TemplateLen];
            int bw = blob.Width;
            int bh = blob.Height;

            for (int ty = 0; ty < TemplateHeight; ty++)
            {
                float sy = bh == 1 ? 0F : ((ty + 0.5F) * bh / TemplateHeight) - 0.5F;
                int y0 = Math.Max(0, Math.Min(bh - 1, (int)Math.Floor(sy)));
                int y1 = Math.Max(0, Math.Min(bh - 1, y0 + 1));
                float fy = sy - y0;
                if (fy < 0F) fy = 0F;

                for (int tx = 0; tx < TemplateWidth; tx++)
                {
                    float sx = bw == 1 ? 0F : ((tx + 0.5F) * bw / TemplateWidth) - 0.5F;
                    int x0 = Math.Max(0, Math.Min(bw - 1, (int)Math.Floor(sx)));
                    int x1 = Math.Max(0, Math.Min(bw - 1, x0 + 1));
                    float fx = sx - x0;
                    if (fx < 0F) fx = 0F;

                    float v00 = ink[(blob.MinY + y0) * imgWidth + (blob.MinX + x0)] ? 1F : 0F;
                    float v10 = ink[(blob.MinY + y0) * imgWidth + (blob.MinX + x1)] ? 1F : 0F;
                    float v01 = ink[(blob.MinY + y1) * imgWidth + (blob.MinX + x0)] ? 1F : 0F;
                    float v11 = ink[(blob.MinY + y1) * imgWidth + (blob.MinX + x1)] ? 1F : 0F;

                    float top = v00 + (v10 - v00) * fx;
                    float bot = v01 + (v11 - v01) * fx;
                    raw[(ty * TemplateWidth) + tx] = top + (bot - top) * fy;
                }
            }

            float[] blurred = new float[TemplateLen];
            for (int ty = 0; ty < TemplateHeight; ty++)
            {
                for (int tx = 0; tx < TemplateWidth; tx++)
                {
                    float center = raw[ty * TemplateWidth + tx];
                    float neighbors = 0F;
                    int cnt = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ny = ty + dy;
                        if (ny < 0 || ny >= TemplateHeight) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            int nx = tx + dx;
                            if (nx < 0 || nx >= TemplateWidth) continue;
                            neighbors += raw[ny * TemplateWidth + nx];
                            cnt++;
                        }
                    }
                    blurred[ty * TemplateWidth + tx] = (center * 0.65F) + ((cnt > 0 ? neighbors / cnt : center) * 0.35F);
                }
            }

            double sum = 0.0;
            for (int i = 0; i < TemplateLen; i++) sum += blurred[i];
            double mean = sum / TemplateLen;

            double sq = 0.0;
            for (int i = 0; i < TemplateLen; i++)
            {
                blurred[i] = (float)(blurred[i] - mean);
                sq += blurred[i] * blurred[i];
            }

            double norm = Math.Sqrt(sq);
            if (norm > 1e-6)
            {
                for (int i = 0; i < TemplateLen; i++) blurred[i] = (float)(blurred[i] / norm);
            }

            return blurred;
        }

        private static double CosineSimilarity(float[] a, float[] b)
        {
            double dot = 0.0;
            for (int i = 0; i < TemplateLen; i++)
            {
                dot += a[i] * b[i];
            }
            return dot;
        }

        private static int CountEnclosedHoles(bool[] ink, int imgWidth, GlyphBlob blob, out double firstHoleRelY)
        {
            firstHoleRelY = 0.5;
            int bw = blob.Width + 2;
            int bh = blob.Height + 2;
            bool[] grid = new bool[bw * bh];
            bool[] visited = new bool[bw * bh];

            for (int y = 0; y < blob.Height; y++)
            {
                int srcRow = (blob.MinY + y) * imgWidth;
                int dstRow = (y + 1) * bw;
                for (int x = 0; x < blob.Width; x++)
                {
                    grid[dstRow + (x + 1)] = ink[srcRow + (blob.MinX + x)];
                }
            }

            int[] qx = new int[bw * bh];
            int[] qy = new int[bw * bh];
            int head = 0, tail = 0;

            // Flood-fill outer background starting at (0, 0)
            visited[0] = true;
            qx[tail] = 0;
            qy[tail] = 0;
            tail++;

            while (head < tail)
            {
                int cx = qx[head];
                int cy = qy[head];
                head++;

                int[] dxs = { -1, 1, 0, 0 };
                int[] dys = { 0, 0, -1, 1 };
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + dxs[k];
                    int ny = cy + dys[k];
                    if (nx < 0 || nx >= bw || ny < 0 || ny >= bh) continue;
                    int nIdx = ny * bw + nx;
                    if (!grid[nIdx] && !visited[nIdx])
                    {
                        visited[nIdx] = true;
                        qx[tail] = nx;
                        qy[tail] = ny;
                        tail++;
                    }
                }
            }

            int holes = 0;
            for (int y = 1; y < bh - 1; y++)
            {
                for (int x = 1; x < bw - 1; x++)
                {
                    int idx = y * bw + x;
                    if (grid[idx] || visited[idx]) continue;

                    head = 0;
                    tail = 0;
                    visited[idx] = true;
                    qx[tail] = x;
                    qy[tail] = y;
                    tail++;

                    int area = 0;
                    double sumY = 0;
                    while (head < tail)
                    {
                        int cx = qx[head];
                        int cy = qy[head];
                        head++;
                        area++;
                        sumY += (cy - 1);

                        int[] dxs = { -1, 1, 0, 0 };
                        int[] dys = { 0, 0, -1, 1 };
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = cx + dxs[k];
                            int ny = cy + dys[k];
                            if (nx < 0 || nx >= bw || ny < 0 || ny >= bh) continue;
                            int nIdx = ny * bw + nx;
                            if (!grid[nIdx] && !visited[nIdx])
                            {
                                visited[nIdx] = true;
                                qx[tail] = nx;
                                qy[tail] = ny;
                                tail++;
                            }
                        }
                    }

                    if (area >= 2)
                    {
                        if (holes == 0)
                        {
                            firstHoleRelY = (sumY / area) / Math.Max(1, blob.Height - 1);
                        }
                        holes++;
                    }
                }
            }

            return holes;
        }

        private static List<GlyphTemplate> GetOrBuildTemplates()
        {
            if (cachedTemplates != null) return cachedTemplates;
            lock (TemplateLock)
            {
                if (cachedTemplates != null) return cachedTemplates;

                List<GlyphTemplate> list = new List<GlyphTemplate>();
                string[] families = { "Tahoma", "Arial", "Segoe UI", "Microsoft Sans Serif", "Verdana" };
                float[] sizes = { 9F, 11F, 13F };
                FontStyle[] styles = { FontStyle.Regular, FontStyle.Bold };
                TextRenderingHint[] hints = { TextRenderingHint.SingleBitPerPixelGridFit, TextRenderingHint.AntiAliasGridFit };

                for (int f = 0; f < families.Length; f++)
                {
                    for (int s = 0; s < sizes.Length; s++)
                    {
                        for (int st = 0; st < styles.Length; st++)
                        {
                            using (Font font = new Font(families[f], sizes[s], styles[st], GraphicsUnit.Point))
                            {
                                for (int h = 0; h < hints.Length; h++)
                                {
                                    for (char ch = '0'; ch <= '9'; ch++)
                                    {
                                        GlyphTemplate tpl = RenderDigitTemplate(ch, font, hints[h]);
                                        if (tpl != null) list.Add(tpl);
                                    }
                                }
                            }
                        }
                    }
                }

                cachedTemplates = list;
                return cachedTemplates;
            }
        }

        private static GlyphTemplate RenderDigitTemplate(char digit, Font font, TextRenderingHint hint)
        {
            const int canvasSize = 36;
            using (Bitmap bmp = new Bitmap(canvasSize, canvasSize, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.TextRenderingHint = hint;
                    using (Brush br = new SolidBrush(Color.Black))
                    {
                        g.DrawString(digit.ToString(), font, br, new PointF(4F, 4F));
                    }
                }

                int w, h;
                byte[] lum = ExtractLuminance(bmp, out w, out h);
                bool[] ink = new bool[w * h];
                for (int i = 0; i < lum.Length; i++) ink[i] = lum[i] < 160;

                GlyphBlob tight = TightenBox(ink, w, 0, 0, w - 1, h - 1);
                if (tight == null) return null;

                double holeY;
                int holes = CountEnclosedHoles(ink, w, tight, out holeY);
                return new GlyphTemplate
                {
                    Digit = digit,
                    Vector = NormalizeGlyphVector(ink, w, tight),
                    AspectRatio = (float)tight.Width / Math.Max(1, tight.Height),
                    HoleCount = holes
                };
            }
        }

        private static Bitmap BuildPreviewBitmap(
            byte[] lum,
            bool[] ink,
            int srcW,
            int srcH,
            int thr,
            bool lightOnDark,
            int scaleFactor,
            List<GlyphBlob> acceptedBlobs)
        {
            int scale = Math.Max(2, Math.Min(5, scaleFactor));
            using (Bitmap mono = new Bitmap(srcW, srcH, PixelFormat.Format32bppArgb))
            {
                BitmapData data = mono.LockBits(new Rectangle(0, 0, srcW, srcH), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    byte[] pixels = new byte[data.Stride * srcH];
                    for (int y = 0; y < srcH; y++)
                    {
                        int row = y * data.Stride;
                        int lumRow = y * srcW;
                        for (int x = 0; x < srcW; x++)
                        {
                            bool isInk = ink != null
                                ? ink[lumRow + x]
                                : (lightOnDark ? lum[lumRow + x] > thr : lum[lumRow + x] < thr);
                            byte c = isInk ? (byte)20 : (byte)245;
                            int px = row + (x * 4);
                            pixels[px] = c;
                            pixels[px + 1] = c;
                            pixels[px + 2] = c;
                            pixels[px + 3] = 255;
                        }
                    }
                    Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                }
                finally
                {
                    mono.UnlockBits(data);
                }

                Bitmap zoomed = new Bitmap(srcW * scale, srcH * scale, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(zoomed))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(mono, 0, 0, zoomed.Width, zoomed.Height);

                    if (acceptedBlobs != null)
                    {
                        using (Pen boxPen = new Pen(Color.FromArgb(46, 204, 113), 1F))
                        {
                            for (int i = 0; i < acceptedBlobs.Count; i++)
                            {
                                GlyphBlob b = acceptedBlobs[i];
                                g.DrawRectangle(
                                    boxPen,
                                    b.MinX * scale,
                                    b.MinY * scale,
                                    Math.Max(1, b.Width * scale - 1),
                                    Math.Max(1, b.Height * scale - 1));
                            }
                        }
                    }
                }
                return zoomed;
            }
        }
    }
}

