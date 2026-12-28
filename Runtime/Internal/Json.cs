using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ColadaSdk.Internal
{
    internal static class Json
    {
        internal static string Write(object value)
        {
            var output = new StringBuilder();
            Write(output, value);
            return output.ToString();
        }

        private static void Write(StringBuilder output, object value)
        {
            switch (value)
            {
                case null:
                    output.Append("null");
                    break;
                case bool flag:
                    output.Append(flag ? "true" : "false");
                    break;
                case double number:
                    output.Append(number.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case string text:
                    WriteString(output, text);
                    break;
                case IEnumerable<KeyValuePair<string, object>> map:
                    output.Append('{');
                    var first = true;
                    foreach (var pair in map)
                    {
                        if (!first) output.Append(',');
                        first = false;
                        WriteString(output, pair.Key);
                        output.Append(':');
                        Write(output, pair.Value);
                    }
                    output.Append('}');
                    break;
                default:
                    throw new ArgumentException("Can't write " + value.GetType());
            }
        }

        private static void WriteString(StringBuilder output, string text)
        {
            output.Append('"');
            foreach (var c in text)
            {
                if (c == '"' || c == '\\') output.Append('\\').Append(c);
                else if (c < ' ' || c > '~') output.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else output.Append(c);
            }
            output.Append('"');
        }

        internal static object Read(string json)
        {
            try { return new Reader(json).ReadAll(); }
            catch (FormatException) { return null; }
        }

        private struct Reader
        {
            private readonly string json;
            private int at;

            internal Reader(string json)
            {
                this.json = json ?? "";
                at = 0;
            }

            internal object ReadAll()
            {
                var value = ReadValue();
                if (Peek() != '\0') throw new FormatException();
                return value;
            }

            private object ReadValue()
            {
                switch (Peek())
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': return ReadWord("true", true);
                    case 'f': return ReadWord("false", false);
                    case 'n': return ReadWord("null", null);
                    default: return ReadNumber();
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                var result = new Dictionary<string, object>();
                at++;
                if (Skip('}')) return result;
                do
                {
                    if (Peek() != '"') throw new FormatException();
                    var key = ReadString();
                    if (!Skip(':')) throw new FormatException();
                    result[key] = ReadValue();
                } while (Skip(','));
                if (!Skip('}')) throw new FormatException();
                return result;
            }

            private List<object> ReadArray()
            {
                var result = new List<object>();
                at++;
                if (Skip(']')) return result;
                do result.Add(ReadValue()); while (Skip(','));
                if (!Skip(']')) throw new FormatException();
                return result;
            }

            private string ReadString()
            {
                var result = new StringBuilder();
                at++;
                while (true)
                {
                    var c = Next();
                    if (c == '"') return result.ToString();
                    if (c != '\\')
                    {
                        result.Append(c);
                        continue;
                    }
                    c = Next();
                    switch (c)
                    {
                        case 'n': result.Append('\n'); break;
                        case 't': result.Append('\t'); break;
                        case 'r': result.Append('\r'); break;
                        case 'b': result.Append('\b'); break;
                        case 'f': result.Append('\f'); break;
                        case 'u':
                            if (at + 4 > json.Length ||
                                !ushort.TryParse(json.Substring(at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                                throw new FormatException();
                            result.Append((char)code);
                            at += 4;
                            break;
                        default: result.Append(c); break;
                    }
                }
            }

            private object ReadNumber()
            {
                var start = at;
                while (at < json.Length && "+-.eE0123456789".IndexOf(json[at]) >= 0) at++;
                if (!double.TryParse(json.Substring(start, at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    throw new FormatException();
                return number;
            }

            private object ReadWord(string word, object value)
            {
                if (string.CompareOrdinal(json, at, word, 0, word.Length) != 0) throw new FormatException();
                at += word.Length;
                return value;
            }

            private char Next()
            {
                if (at >= json.Length) throw new FormatException();
                return json[at++];
            }

            private char Peek()
            {
                while (at < json.Length && char.IsWhiteSpace(json[at])) at++;
                return at < json.Length ? json[at] : '\0';
            }

            private bool Skip(char expected)
            {
                if (Peek() != expected) return false;
                at++;
                return true;
            }
        }

        internal static string GetString(this IReadOnlyDictionary<string, object> map, string key) =>
            map.TryGetValue(key, out var value) ? value as string : null;

        internal static bool GetBool(this IReadOnlyDictionary<string, object> map, string key) =>
            map.TryGetValue(key, out var value) && value is bool flag && flag;

        internal static Dictionary<string, object> GetObject(this IReadOnlyDictionary<string, object> map, string key) =>
            map.TryGetValue(key, out var value) ? value as Dictionary<string, object> : null;

        internal static Dictionary<string, string> GetStrings(this IReadOnlyDictionary<string, object> map, string key)
        {
            var result = new Dictionary<string, string>();
            var values = map.GetObject(key);
            if (values == null) return result;
            foreach (var pair in values)
                if (pair.Value is string text) result[pair.Key] = text;
            return result;
        }
    }
}
