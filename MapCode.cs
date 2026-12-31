using System;
using System.Collections.Generic;
using System.Text;

// Turns a painted map into a short text and back, for saved maps and share codes.
// Nothing in this file uses Unity or the game, so it can be tested on its own.
namespace EddsMapPainter
{
    public static class MapCode
    {
        public const string Prefix = "EDDMAP1:";

        private const int HeaderBytes = 7; // Checksum (4), width, height and the high bits of both.

        public static string Write(PaintMap map)
        {
            List<byte> bytes = new List<byte>();
            uint check = Checksum(map);
            for (int shift = 0; shift < 32; shift += 8) bytes.Add((byte)(check >> shift));
            bytes.Add((byte)(map.Width - PaintMap.MinSide)); // Sides are 20 to 300, so take off the low end.
            bytes.Add((byte)(map.Height - PaintMap.MinSide));
            bytes.Add((byte)(((map.Width - PaintMap.MinSide) >> 8) | (((map.Height - PaintMap.MinSide) >> 8) << 4)));

            Encoder encoder = new Encoder(bytes);
            Model model = new Model(map.Width);
            for (int i = 0; i < map.Count; i++) model.Encode(encoder, map[i]);
            encoder.Finish();
            return Prefix + Convert.ToBase64String(bytes.ToArray());
        }

        // Returns null and explains the problem if the text is not a complete map code.
        public static PaintMap Read(string text, PaintSettings settings, out string problem)
        {
            problem = null;
            int start = text == null ? -1 : text.IndexOf(Prefix, StringComparison.Ordinal);
            if (start < 0)
            {
                problem = "There is no map code there.";
                return null;
            }

            const string damaged = "This map code is damaged or incomplete.";
            byte[] bytes = ReadBase64(text, start + Prefix.Length);
            if (bytes.Length < HeaderBytes)
            {
                problem = damaged;
                return null;
            }

            uint check = 0;
            for (int i = 0; i < 4; i++) check |= (uint)bytes[i] << (8 * i);
            int width = PaintMap.MinSide + bytes[4] + ((bytes[6] & 15) << 8);
            int height = PaintMap.MinSide + bytes[5] + ((bytes[6] >> 4) << 8);
            if (width > PaintMap.MaxSide || height > PaintMap.MaxSide)
            {
                problem = damaged;
                return null;
            }

            byte[] tiles = new byte[width * height];
            Decoder decoder = new Decoder(bytes, HeaderBytes);
            Model model = new Model(width);
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i] = model.Decode(decoder);
                if (!Spot.IsValid(tiles[i]) || decoder.PastEnd)
                {
                    problem = damaged;
                    return null;
                }
            }

            PaintMap map = new PaintMap(width, height, settings, tiles);
            if (Checksum(map) != check || !HasDeepEdge(map))
            {
                problem = damaged;
                return null;
            }
            return map;
        }

        // The game expects deep sea all around the map, and the painter always leaves it there.
        private static bool HasDeepEdge(PaintMap map)
        {
            for (int i = 0; i < map.Count; i++)
            {
                if (map.EdgeDistance(i % map.Width, i / map.Width) == 0 && Spot.GroundOf(map[i]) != Ground.DeepSea) return false;
            }
            return true;
        }

        // Skips line breaks and spaces that chat programs may have added. Words behind the code may
        // end up in here too. They do no harm, because reading stops when the map is complete.
        private static byte[] ReadBase64(string text, int position)
        {
            const int longestCode = 400000;
            StringBuilder clean = new StringBuilder();
            for (; position < text.Length && clean.Length < longestCode; position++)
            {
                char c = text[position];
                if (char.IsWhiteSpace(c)) continue;
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '+' || c == '/';
                if (!ok) break;
                clean.Append(c);
            }
            if (clean.Length % 4 == 1) clean.Length--;
            while (clean.Length % 4 != 0) clean.Append('=');
            return Convert.FromBase64String(clean.ToString());
        }

        // FNV-1a over the size and every tile.
        private static uint Checksum(PaintMap map)
        {
            uint hash = 2166136261;
            hash = (hash ^ (uint)map.Width) * 16777619;
            hash = (hash ^ (uint)map.Height) * 16777619;
            for (int i = 0; i < map.Count; i++) hash = (hash ^ map[i]) * 16777619;
            return hash;
        }

        // Guesses each tile from its neighbours that are already known: the one to the left and the
        // three below. Good guesses cost almost no space. The ground is guessed first, then what
        // stands on it. Everything is whole numbers, so all computers read a code the same way.
        private sealed class Model
        {
            private const int Bits = 3; // Enough for the 5 kinds of ground and for the 8 features.

            private readonly Chance[] ground = NewChances(1 << (4 * Bits));
            private readonly Chance[] features = NewChances(1 << (3 * Bits));
            private readonly int width;
            private readonly byte[] below; // The row below, with deep sea past both ends.
            private readonly byte[] current;
            private int column;

            public Model(int width)
            {
                this.width = width;
                below = new byte[width + 2];
                current = new byte[width + 2];
            }

            private static Chance[] NewChances(int contexts)
            {
                Chance[] chances = new Chance[contexts << Bits];
                for (int i = 0; i < chances.Length; i++) chances[i].Zero = Chance.Half;
                return chances;
            }

            private static int GroundOf(byte spot) { return (int)Spot.GroundOf(spot); }
            private static int FeatureOf(byte spot) { return (int)Spot.FeatureOf(spot); }

            private int GroundContext
            {
                get
                {
                    int context = GroundOf(current[column]);
                    context = context << Bits | GroundOf(below[column + 1]);
                    context = context << Bits | GroundOf(below[column + 2]);
                    context = context << Bits | GroundOf(below[column]);
                    return context << Bits;
                }
            }

            private int FeatureContext(int groundHere)
            {
                int context = FeatureOf(current[column]);
                context = context << Bits | FeatureOf(below[column + 1]);
                context = context << Bits | groundHere;
                return context << Bits;
            }

            private void Remember(byte spot)
            {
                current[column + 1] = spot;
                if (++column < width) return;
                column = 0;
                Array.Copy(current, below, current.Length);
            }

            public void Encode(Encoder encoder, byte spot)
            {
                Encode(encoder, ground, GroundContext, GroundOf(spot));
                Encode(encoder, features, FeatureContext(GroundOf(spot)), FeatureOf(spot));
                Remember(spot);
            }

            public byte Decode(Decoder decoder)
            {
                int groundHere = Decode(decoder, ground, GroundContext);
                int feature = Decode(decoder, features, FeatureContext(groundHere));
                byte spot = (byte)(groundHere | (feature << 3));
                Remember(spot);
                return spot;
            }

            private static void Encode(Encoder encoder, Chance[] chances, int context, int value)
            {
                int node = 1;
                for (int bit = Bits - 1; bit >= 0; bit--)
                {
                    int one = (value >> bit) & 1;
                    encoder.Encode(ref chances[context + node], one);
                    node = node << 1 | one;
                }
            }

            private static int Decode(Decoder decoder, Chance[] chances, int context)
            {
                int node = 1;
                for (int bit = 0; bit < Bits; bit++) node = node << 1 | decoder.Decode(ref chances[context + node]);
                return node - (1 << Bits);
            }
        }

        // How likely the next bit is a zero, learned from the bits seen so far.
        private struct Chance
        {
            public const int Bits = 16;
            public const int Half = 1 << (Bits - 1);
            private const int Least = 32; // Never quite certain, or the coder could not go on.
            private const int MaxSeen = 30;

            public int Zero;
            private int seen;

            public void Learn(int bit)
            {
                int goal = bit == 0 ? (1 << Bits) - Least : Least;
                Zero += (goal - Zero) * 2 / (2 * seen + 3); // Learns fast at first, then more slowly.
                if (seen < MaxSeen) seen++;
            }
        }

        // The rest is a binary range coder, the same kind LZMA uses.
        private const uint Top = 1u << 24;

        private sealed class Encoder
        {
            private readonly List<byte> output;
            private ulong low;
            private uint range = 0xFFFFFFFF;
            private byte cache;
            private int cacheSize = 1;

            public Encoder(List<byte> output) { this.output = output; }

            public void Encode(ref Chance chance, int bit)
            {
                uint bound = (range >> Chance.Bits) * (uint)chance.Zero;
                if (bit == 0)
                {
                    range = bound;
                }
                else
                {
                    low += bound;
                    range -= bound;
                }
                chance.Learn(bit);
                while (range < Top)
                {
                    range <<= 8;
                    ShiftLow();
                }
            }

            public void Finish()
            {
                for (int i = 0; i < 5; i++) ShiftLow();
            }

            private void ShiftLow()
            {
                if (low < 0xFF000000UL || low > 0xFFFFFFFFUL)
                {
                    byte carry = (byte)(low >> 32);
                    byte value = cache;
                    do
                    {
                        output.Add((byte)(value + carry));
                        value = 0xFF;
                    }
                    while (--cacheSize != 0);
                    cache = (byte)(low >> 24);
                }
                cacheSize++;
                low = (low & 0x00FFFFFFUL) << 8;
            }
        }

        private sealed class Decoder
        {
            private readonly byte[] input;
            private int position;
            private uint range = 0xFFFFFFFF;
            private uint code;

            // True once more bytes were needed than the text contains.
            public bool PastEnd { get { return position > input.Length; } }

            public Decoder(byte[] input, int start)
            {
                this.input = input;
                position = start;
                for (int i = 0; i < 5; i++) code = code << 8 | Next();
            }

            private byte Next()
            {
                byte value = position < input.Length ? input[position] : (byte)0;
                position++;
                return value;
            }

            public int Decode(ref Chance chance)
            {
                uint bound = (range >> Chance.Bits) * (uint)chance.Zero;
                int bit;
                if (code < bound)
                {
                    range = bound;
                    bit = 0;
                }
                else
                {
                    code -= bound;
                    range -= bound;
                    bit = 1;
                }
                chance.Learn(bit);
                while (range < Top)
                {
                    range <<= 8;
                    code = code << 8 | Next();
                }
                return bit;
            }
        }
    }
}
