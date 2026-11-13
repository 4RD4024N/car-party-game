using System;
using System.Collections.Generic;
using System.Text;

namespace CarParty.Localization
{
    /// <summary>
    /// One language's text: a flat JSON object, key to text (<c>Resources/Loc/&lt;code&gt;.json</c>).
    /// Keys starting with <c>@</c> are the table's own settings (<c>@font</c>, say), not text.
    /// Only strings are allowed as values: anything else is an error with its line number.
    /// </summary>
    public sealed class LocTable
    {
        readonly Dictionary<string, string> texts;
        readonly Dictionary<string, string> meta;

        LocTable(Dictionary<string, string> texts, Dictionary<string, string> meta)
        {
            this.texts = texts;
            this.meta = meta;
        }

        public int Count => texts.Count;
        public IEnumerable<string> Keys => texts.Keys;

        public bool TryGet(string key, out string text) => texts.TryGetValue(key, out text);

        public string Meta(string key) => meta.TryGetValue(key, out var value) ? value : null;

        public static LocTable Empty() => new(new Dictionary<string, string>(), new Dictionary<string, string>());

        /// <summary>Reads a table; <paramref name="source"/> names it in the errors.</summary>
        public static LocTable Parse(string json, string source = "table")
        {
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            var meta = new Dictionary<string, string>(StringComparer.Ordinal);
            var reader = new Reader(json ?? string.Empty, source);
            reader.SkipSpace();
            reader.Expect('{');
            reader.SkipSpace();
            if (!reader.TryTake('}'))
            {
                while (true)
                {
                    reader.SkipSpace();
                    string key = reader.ReadString();
                    reader.SkipSpace();
                    reader.Expect(':');
                    reader.SkipSpace();
                    string value = reader.ReadString();
                    var into = key.StartsWith("@", StringComparison.Ordinal) ? meta : texts;
                    if (into.ContainsKey(key)) throw reader.Error($"\"{key}\" twice");
                    into[key] = value;
                    reader.SkipSpace();
                    if (reader.TryTake(',')) continue;
                    reader.Expect('}');
                    break;
                }
            }
            reader.SkipSpace();
            if (!reader.AtEnd) throw reader.Error("text after the closing brace");
            return new LocTable(texts, meta);
        }

        struct Reader
        {
            readonly string s;
            readonly string source;
            int i;

            public Reader(string s, string source)
            {
                this.s = s;
                this.source = source;
                i = 0;
                if (s.Length > 0 && s[0] == '﻿') i = 1; // a byte order mark
            }

            public bool AtEnd => i >= s.Length;

            public void SkipSpace()
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            public bool TryTake(char c)
            {
                if (i < s.Length && s[i] == c)
                {
                    i++;
                    return true;
                }
                return false;
            }

            public void Expect(char c)
            {
                if (!TryTake(c)) throw Error($"'{c}' expected");
            }

            public string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (i >= s.Length) throw Error("unterminated string");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (i >= s.Length) throw Error("unterminated escape");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw Error("short \\u escape");
                            sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                            i += 4;
                            break;
                        default: throw Error($"unknown escape \\{e}");
                    }
                }
            }

            public FormatException Error(string what)
            {
                int line = 1;
                for (int k = 0; k < i && k < s.Length; k++)
                    if (s[k] == '\n') line++;
                return new FormatException($"[Loc] {source}, line {line}: {what}");
            }
        }
    }
}
