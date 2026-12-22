using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Norix.Engine.Core
{
    public sealed class NorixAccountEmbeddedState
    {
        public string AccountIdHex { get; set; } = string.Empty;
        public long UpdatedUnix { get; set; }
        public string ThemeId { get; set; } = "norix-classic-v50";
        public string CustomName { get; set; } = "Klasik Tema (v5.0 Görünümü)";
        public bool UseCustomColors { get; set; } = true;
        public string HexBgVoid { get; set; } = "#060A14";
        public string HexBgSidebar { get; set; } = "#0A101E";
        public string HexSurface { get; set; } = "#10182B";
        public string HexAccent { get; set; } = "#00E0F8";
        public string HexAccentSecondary { get; set; } = "#8454F0";
        public string HexBorder { get; set; } = "#2E4466";
        public string BackdropStyle { get; set; } = "Derin Uzay";
        public string BorderTexture { get; set; } = "Mat Titanyum";
        public float GlowStrength { get; set; } = 0.88f;
        public int CornerRadius { get; set; } = 11;
        public int PanelOpacity { get; set; } = 94;
        public int ParticleDensity { get; set; } = 30;
        public int LightAngle { get; set; } = 135;
        public int BackdropDim { get; set; } = 12;
        public int BorderThickness { get; set; } = 1;
        public int SidebarDepth { get; set; } = 78;
        public bool FrostHighlightEffect { get; set; }
        public string WindowBackdrop { get; set; } = "Klasik Koyu";
        public string FontFamilyName { get; set; } = "Segoe UI";
        public string FontWeightName { get; set; } = "Normal";
        public string FontStyleName { get; set; } = "Normal";
        public string FontStretchName { get; set; } = "Normal";
        public string CardDensity { get; set; } = "Dengeli";
        public float UiScale { get; set; } = 1.0f;
        public bool SoundEnabled { get; set; } = true;
        public string SoundProfile { get; set; } = "Kristal";
        public int WifiPort { get; set; } = 4646;
        public bool UsbAutoSync { get; set; } = true;
        public string AiUserName { get; set; } = string.Empty;
        public string WishlistCsv { get; set; } = string.Empty;
    }

    /// <summary>
    /// 359 haneli (büyük/küçük harf, rakam, geometrik şekil ve büyük/küçük Roma rakamı karışık)
    /// çevrimdışı Norix Hesap Kodu üreticisi ve çözücüsü.
    /// - Her hesap benzersiz 8 baytlık AccountId taşır.
    /// - 359 karakter = 2.154 bit (269 ham bayt) içine CRC32 korumalı ve ZLib sıkıştırmalı hesap durumu gömülür.
    /// - Oyun/uygulama kurulu veya silinmiş durumları kesinlikle koda dahil edilmez (tamamen bağımsızdır).
    /// </summary>
    public static class NorixAccountCodeEngine
    {
        public const int CodeLength = 359;
        private const int RawByteCount = 269;
        private const int HeaderSize = 17; // 2 magic + 1 ver + 8 accountId + 4 crc32 + 2 payloadLen
        private const int MaxPayloadBytes = RawByteCount - HeaderSize; // 252 bytes

        // 64 benzersiz BMP karakter: 14 büyük harf + 14 küçük harf + 10 rakam + 12 şekil + 14 Roma rakamı
        public const string Alphabet = "ABCDEFGHJKMNPQabcdefghjkmnpq0123456789◆◇▲▼●○★☆✦◈⬡■ⅠⅡⅢⅣⅤⅥⅦⅧⅨⅩⅰⅱⅲⅳ";
        private static readonly Dictionary<char, int> ReverseMap = BuildReverseMap();

        private static Dictionary<char, int> BuildReverseMap()
        {
            var map = new Dictionary<char, int>(Alphabet.Length);
            for (int i = 0; i < Alphabet.Length; i++) map[Alphabet[i]] = i;
            return map;
        }

        public static string CreateNewAccountIdHex()
        {
            byte[] id = RandomNumberGenerator.GetBytes(8);
            return Convert.ToHexString(id);
        }

        public static string Encode(NorixAccountEmbeddedState state)
        {
            if (state == null) state = new NorixAccountEmbeddedState();
            byte[] acctId = ParseAccountIdBytes(state.AccountIdHex);
            state.AccountIdHex = Convert.ToHexString(acctId);
            if (state.UpdatedUnix <= 0) state.UpdatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            byte[] payload = CompressState(state);
            if (payload.Length > MaxPayloadBytes)
            {
                // Çok uzun özel isim varsa kırpıp sığdır
                state.CustomName = state.CustomName.Length > 28 ? state.CustomName[..28] : state.CustomName;
                state.AiUserName = state.AiUserName.Length > 16 ? state.AiUserName[..16] : state.AiUserName;
                payload = CompressState(state);
                if (payload.Length > MaxPayloadBytes && !string.IsNullOrEmpty(state.WishlistCsv))
                {
                    state.WishlistCsv = state.WishlistCsv.Length > 96 ? state.WishlistCsv[..96] : string.Empty;
                    payload = CompressState(state);
                }
                if (payload.Length > MaxPayloadBytes)
                    Array.Resize(ref payload, MaxPayloadBytes);
            }

            byte[] raw = new byte[RawByteCount];
            raw[0] = 0x4E; // 'N'
            raw[1] = 0x58; // 'X'
            raw[2] = 0x01; // Version 1
            Buffer.BlockCopy(acctId, 0, raw, 3, 8);

            uint crc = ComputeCrc32(payload);
            BitConverter.GetBytes(crc).CopyTo(raw, 11);
            BitConverter.GetBytes((ushort)payload.Length).CopyTo(raw, 15);
            Buffer.BlockCopy(payload, 0, raw, HeaderSize, payload.Length);

            // Kalan baytları hesap kimliğine bağlı deterministik karıştırma ile doldur
            byte[] padMask = DeriveStreamMask(acctId, RawByteCount);
            for (int i = HeaderSize + payload.Length; i < RawByteCount; i++)
                raw[i] = padMask[i];

            // 11..268 arası tüm gövdeyi AccountId'ye bağlı maske ile homojenleştir (her 64 sembol türünden dengeli dağılım!)
            byte[] bodyMask = DeriveStreamMask(acctId, RawByteCount, salt: 0xA5);
            for (int i = 11; i < RawByteCount; i++)
                raw[i] ^= bodyMask[i];

            // Üst 3 bayt + AccountId için sabit hafif maske (0..10) ki kodun başlangıcı da karışık sembollü olsun
            byte[] headMask = { 0x6D, 0xB3, 0x39, 0x91, 0xC4, 0x2E, 0x77, 0xD2, 0x4B, 0xE8, 0x1F };
            for (int i = 0; i < 11; i++)
                raw[i] ^= headMask[i];

            return EncodeBytesTo359Chars(raw);
        }

        public static bool TryDecode(string codeInput, out NorixAccountEmbeddedState state, out string error)
        {
            state = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(codeInput))
            {
                error = "Hesap kodu boş olamaz.";
                return false;
            }

            string clean = Regex.Replace(codeInput, @"\s+", string.Empty);
            if (clean.Length != CodeLength)
            {
                error = "Girilen hesap kodu eksik veya hatalı. Lütfen kodun tamamını kopyalayıp yapıştır.";
                return false;
            }

            if (!TryDecode359CharsToBytes(clean, out byte[] raw))
            {
                error = "Kodda tanınmayan karakter veya bozuk bütünlük tespit edildi.";
                return false;
            }

            byte[] headMask = { 0x6D, 0xB3, 0x39, 0x91, 0xC4, 0x2E, 0x77, 0xD2, 0x4B, 0xE8, 0x1F };
            for (int i = 0; i < 11; i++) raw[i] ^= headMask[i];

            if (raw[0] != 0x4E || raw[1] != 0x58 || raw[2] != 0x01)
            {
                error = "Geçersiz Norix Hesap Kodu imzası.";
                return false;
            }

            byte[] acctId = new byte[8];
            Buffer.BlockCopy(raw, 3, acctId, 0, 8);

            byte[] bodyMask = DeriveStreamMask(acctId, RawByteCount, salt: 0xA5);
            for (int i = 11; i < RawByteCount; i++) raw[i] ^= bodyMask[i];

            uint expectedCrc = BitConverter.ToUInt32(raw, 11);
            ushort len = BitConverter.ToUInt16(raw, 15);
            if (len == 0 || len > MaxPayloadBytes)
            {
                error = "Hesap kodu veri boyutu geçersiz.";
                return false;
            }

            byte[] payload = new byte[len];
            Buffer.BlockCopy(raw, HeaderSize, payload, 0, len);
            if (ComputeCrc32(payload) != expectedCrc)
            {
                error = "Hesap kodu doğrulama toplamı (CRC32) uyuşmadı. Kod eksik veya hatalı kopyalanmış olabilir.";
                return false;
            }

            try
            {
                state = DecompressState(payload);
                state.AccountIdHex = Convert.ToHexString(acctId);
                return true;
            }
            catch (Exception ex)
            {
                error = "Hesap kodu çözümlenemedi: " + ex.Message;
                return false;
            }
        }

        private static string EncodeBytesTo359Chars(byte[] raw)
        {
            var sb = new StringBuilder(CodeLength);
            int bitBuf = 0;
            int bitCount = 0;

            for (int i = 0; i < raw.Length; i++)
            {
                bitBuf = (bitBuf << 8) | raw[i];
                bitCount += 8;
                while (bitCount >= 6)
                {
                    bitCount -= 6;
                    int idx = (bitBuf >> bitCount) & 0x3F;
                    sb.Append(Alphabet[idx]);
                }
            }

            // raw.Length = 269 => 2152 bits = 358 * 6 + 4 bits left!
            // 4 remaining bits + 2 parity check bits => 359th character!
            if (bitCount > 0)
            {
                int rem = bitBuf & ((1 << bitCount) - 1);
                int parity = (raw[0] ^ raw[11] ^ raw[268]) & 0x03;
                int lastIdx = ((rem << (6 - bitCount)) | parity) & 0x3F;
                sb.Append(Alphabet[lastIdx]);
            }

            return sb.ToString();
        }

        private static bool TryDecode359CharsToBytes(string code, out byte[] raw)
        {
            raw = new byte[RawByteCount];
            int outPos = 0;
            int bitBuf = 0;
            int bitCount = 0;
            int lastCharVal = 0;

            for (int i = 0; i < code.Length; i++)
            {
                if (!ReverseMap.TryGetValue(code[i], out int val)) return false;
                lastCharVal = val;
                bitBuf = (bitBuf << 6) | val;
                bitCount += 6;
                while (bitCount >= 8 && outPos < RawByteCount)
                {
                    bitCount -= 8;
                    raw[outPos++] = (byte)((bitBuf >> bitCount) & 0xFF);
                }
            }

            if (outPos != RawByteCount) return false;
            int expectedParity = (raw[0] ^ raw[11] ^ raw[268]) & 0x03;
            return (lastCharVal & 0x03) == expectedParity;
        }

        private static byte[] CompressState(NorixAccountEmbeddedState s)
        {
            // Ultra-kompakt '|' ayrılmış seri format (252 bayta rahatça sığar!)
            string compact = string.Join("|", new[]
            {
                s.UpdatedUnix.ToString(),
                San(s.ThemeId), San(s.CustomName), s.UseCustomColors ? "1" : "0",
                San(s.HexBgVoid), San(s.HexBgSidebar), San(s.HexSurface), San(s.HexAccent), San(s.HexAccentSecondary), San(s.HexBorder),
                San(s.BackdropStyle), San(s.BorderTexture),
                ((int)Math.Round(s.GlowStrength * 100)).ToString(),
                s.CornerRadius.ToString(), s.PanelOpacity.ToString(), s.ParticleDensity.ToString(),
                s.LightAngle.ToString(), s.BackdropDim.ToString(), s.BorderThickness.ToString(), s.SidebarDepth.ToString(),
                s.FrostHighlightEffect ? "1" : "0", San(s.WindowBackdrop), San(s.FontFamilyName), San(s.CardDensity),
                ((int)Math.Round(s.UiScale * 100)).ToString(),
                s.SoundEnabled ? "1" : "0", San(s.SoundProfile),
                s.WifiPort.ToString(), s.UsbAutoSync ? "1" : "0", San(s.AiUserName), San(s.WishlistCsv), San(s.FontWeightName), San(s.FontStyleName), San(s.FontStretchName)
            });

            byte[] utf8 = Encoding.UTF8.GetBytes(compact);
            using var ms = new MemoryStream();
            using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                ds.Write(utf8, 0, utf8.Length);
            return ms.ToArray();
        }

        private static NorixAccountEmbeddedState DecompressState(byte[] compressed)
        {
            using var src = new MemoryStream(compressed);
            using var ds = new DeflateStream(src, CompressionMode.Decompress);
            using var dst = new MemoryStream();
            ds.CopyTo(dst);
            string text = Encoding.UTF8.GetString(dst.ToArray());
            var p = text.Split('|');
            if (p.Length < 29) throw new InvalidDataException("Eksik hesap alanları.");

            int i = 0;
            return new NorixAccountEmbeddedState
            {
                UpdatedUnix = long.TryParse(p[i++], out var u) ? u : 0,
                ThemeId = p[i++],
                CustomName = p[i++],
                UseCustomColors = p[i++] == "1",
                HexBgVoid = p[i++],
                HexBgSidebar = p[i++],
                HexSurface = p[i++],
                HexAccent = p[i++],
                HexAccentSecondary = p[i++],
                HexBorder = p[i++],
                BackdropStyle = p[i++],
                BorderTexture = p[i++],
                GlowStrength = (int.TryParse(p[i++], out var g) ? g : 88) / 100f,
                CornerRadius = int.TryParse(p[i++], out var r) ? r : 11,
                PanelOpacity = int.TryParse(p[i++], out var op) ? op : 94,
                ParticleDensity = int.TryParse(p[i++], out var pd) ? pd : 30,
                LightAngle = int.TryParse(p[i++], out var la) ? la : 135,
                BackdropDim = int.TryParse(p[i++], out var bd) ? bd : 12,
                BorderThickness = int.TryParse(p[i++], out var bt) ? bt : 1,
                SidebarDepth = int.TryParse(p[i++], out var sd) ? sd : 78,
                FrostHighlightEffect = p[i++] == "1",
                WindowBackdrop = p[i++],
                FontFamilyName = p[i++],
                CardDensity = p[i++],
                UiScale = (int.TryParse(p[i++], out var sc) ? sc : 100) / 100f,
                SoundEnabled = p[i++] == "1",
                SoundProfile = p[i++],
                WifiPort = int.TryParse(p[i++], out var wp) ? wp : 4646,
                UsbAutoSync = p[i++] == "1",
                AiUserName = p.Length > i ? p[i++] : string.Empty,
                WishlistCsv = p.Length > i ? p[i++] : string.Empty,
                FontWeightName = p.Length > i && !string.IsNullOrWhiteSpace(p[i]) ? p[i++] : "Normal",
                FontStyleName = p.Length > i && !string.IsNullOrWhiteSpace(p[i]) ? p[i++] : "Normal",
                FontStretchName = p.Length > i && !string.IsNullOrWhiteSpace(p[i]) ? p[i] : "Normal"
            };
        }

        private static string San(string s) => (s ?? string.Empty).Replace("|", " ");

        private static byte[] ParseAccountIdBytes(string hex)
        {
            if (!string.IsNullOrWhiteSpace(hex) && hex.Length == 16)
            {
                try { return Convert.FromHexString(hex); } catch { }
            }
            return RandomNumberGenerator.GetBytes(8);
        }

        private static byte[] DeriveStreamMask(byte[] seed, int length, byte salt = 0x5A)
        {
            byte[] result = new byte[length];
            int pos = 0;
            uint counter = 0;
            while (pos < length)
            {
                byte[] input = new byte[seed.Length + 5];
                Buffer.BlockCopy(seed, 0, input, 0, seed.Length);
                input[seed.Length] = salt;
                BitConverter.GetBytes(counter++).CopyTo(input, seed.Length + 1);
                byte[] hash = SHA256.HashData(input);
                int copy = Math.Min(hash.Length, length - pos);
                Buffer.BlockCopy(hash, 0, result, pos, copy);
                pos += copy;
            }
            return result;
        }

        private static uint ComputeCrc32(byte[] data)
        {
            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int b = 0; b < 8; b++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
            }
            return ~crc;
        }
    }
}
