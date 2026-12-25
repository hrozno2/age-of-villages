using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// A small JSON reader for campaign.json, so the campaign needs no engine type to load. Objects keep their keys
    /// in file order (a list of pairs, never a hash map), numbers are integers only (the campaign has no fractions).
    /// </summary>
    public sealed class JsonNode
    {
        public enum Kind : byte { Null, Bool, Int, String, Array, Object }

        public Kind Type;
        public bool Bool;
        public int Int;
        public string Text;
        public readonly List<JsonNode> Items = new List<JsonNode>();
        public readonly List<string> Keys = new List<string>();

        /// <summary>The value under this key of an object, or null.</summary>
        public JsonNode this[string key]
        {
            get
            {
                for (int i = 0; i < Keys.Count; i++) if (Keys[i] == key) return Items[i];
                return null;
            }
        }

        public int IntOr(string key, int fallback) { var n = this[key]; return n != null && n.Type == Kind.Int ? n.Int : fallback; }
        public string StringOr(string key, string fallback) { var n = this[key]; return n != null && n.Type == Kind.String ? n.Text : fallback; }
        public bool BoolOr(string key, bool fallback) { var n = this[key]; return n != null && n.Type == Kind.Bool ? n.Bool : fallback; }

        public string[] Strings(string key)
        {
            var n = this[key];
            if (n == null || n.Type != Kind.Array) return new string[0];
            var r = new string[n.Items.Count];
            for (int i = 0; i < r.Length; i++) r[i] = n.Items[i].Text ?? "";
            return r;
        }

        public static JsonNode Parse(string text)
        {
            int i = 0;
            var n = Value(text, ref i);
            Skip(text, ref i);
            if (i != text.Length) throw new FormatException("campaign json: trailing text at " + i);
            return n;
        }

        static void Skip(string t, ref int i)
        {
            while (i < t.Length && char.IsWhiteSpace(t[i])) i++;
        }

        static JsonNode Value(string t, ref int i)
        {
            Skip(t, ref i);
            if (i >= t.Length) throw new FormatException("campaign json: unexpected end");
            char c = t[i];
            if (c == '{')
            {
                var o = new JsonNode { Type = Kind.Object };
                i++;
                Skip(t, ref i);
                if (i < t.Length && t[i] == '}') { i++; return o; }
                while (true)
                {
                    Skip(t, ref i);
                    string key = Str(t, ref i);
                    Skip(t, ref i);
                    Expect(t, ref i, ':');
                    o.Keys.Add(key);
                    o.Items.Add(Value(t, ref i));
                    Skip(t, ref i);
                    if (i < t.Length && t[i] == ',') { i++; continue; }
                    Expect(t, ref i, '}');
                    return o;
                }
            }
            if (c == '[')
            {
                var a = new JsonNode { Type = Kind.Array };
                i++;
                Skip(t, ref i);
                if (i < t.Length && t[i] == ']') { i++; return a; }
                while (true)
                {
                    a.Items.Add(Value(t, ref i));
                    Skip(t, ref i);
                    if (i < t.Length && t[i] == ',') { i++; continue; }
                    Expect(t, ref i, ']');
                    return a;
                }
            }
            if (c == '"') return new JsonNode { Type = Kind.String, Text = Str(t, ref i) };
            if (Word(t, ref i, "true")) return new JsonNode { Type = Kind.Bool, Bool = true };
            if (Word(t, ref i, "false")) return new JsonNode { Type = Kind.Bool, Bool = false };
            if (Word(t, ref i, "null")) return new JsonNode { Type = Kind.Null };
            int start = i;
            if (t[i] == '-') i++;
            while (i < t.Length && t[i] >= '0' && t[i] <= '9') i++;
            if (i == start) throw new FormatException("campaign json: unexpected '" + c + "' at " + i);
            if (i < t.Length && (t[i] == '.' || t[i] == 'e' || t[i] == 'E')) throw new FormatException("campaign json: integers only, at " + start);
            return new JsonNode { Type = Kind.Int, Int = int.Parse(t.Substring(start, i - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) };
        }

        static bool Word(string t, ref int i, string w)
        {
            if (string.CompareOrdinal(t, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        static void Expect(string t, ref int i, char c)
        {
            if (i >= t.Length || t[i] != c) throw new FormatException("campaign json: expected '" + c + "' at " + i);
            i++;
        }

        static string Str(string t, ref int i)
        {
            Expect(t, ref i, '"');
            var sb = new StringBuilder();
            while (i < t.Length && t[i] != '"')
            {
                char c = t[i++];
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= t.Length) break;
                char e = t[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        sb.Append((char)int.Parse(t.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            Expect(t, ref i, '"');
            return sb.ToString();
        }
    }
}
