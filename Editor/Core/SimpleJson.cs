using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VrcAssetCompresser.Core
{
    /// <summary>
    /// Dependency-free JSON parser and serializer compatible with Unity 2022.3 (.NET Standard 2.1 / C# 9.0).
    /// Supports JSON objects (Dictionary&lt;string, object&gt;), arrays (List&lt;object&gt;), strings, numbers (long/double), booleans, and null.
    /// </summary>
    public static class SimpleJson
    {
        public static object Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            var parser = new Parser(json);
            return parser.ParseValue();
        }

        public static string Serialize(object value, bool prettyPrint = true)
        {
            var sb = new StringBuilder(256);
            WriteValue(sb, value, prettyPrint, 0);
            return sb.ToString();
        }

        public static string GetString(Dictionary<string, object> dict, string key, string defaultValue = "")
        {
            if (dict == null || !dict.TryGetValue(key, out object val) || val == null)
            {
                return defaultValue;
            }

            return val is string s ? s : Convert.ToString(val, CultureInfo.InvariantCulture);
        }

        public static long GetLong(Dictionary<string, object> dict, string key, long defaultValue = 0)
        {
            if (dict == null || !dict.TryGetValue(key, out object val) || val == null)
            {
                return defaultValue;
            }

            if (val is long l)
            {
                return l;
            }

            if (val is int i)
            {
                return i;
            }

            if (val is double d)
            {
                return (long)d;
            }

            if (long.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
            {
                return parsed;
            }

            return defaultValue;
        }

        public static int GetInt(Dictionary<string, object> dict, string key, int defaultValue = 0)
        {
            return (int)GetLong(dict, key, defaultValue);
        }

        public static bool GetBool(Dictionary<string, object> dict, string key, bool defaultValue = false)
        {
            if (dict == null || !dict.TryGetValue(key, out object val) || val == null)
            {
                return defaultValue;
            }

            if (val is bool b)
            {
                return b;
            }

            if (bool.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out bool parsed))
            {
                return parsed;
            }

            return defaultValue;
        }

        public static List<string> GetStringList(Dictionary<string, object> dict, string key)
        {
            var result = new List<string>();
            if (dict == null || !dict.TryGetValue(key, out object val) || !(val is List<object> list))
            {
                return result;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                {
                    result.Add(Convert.ToString(list[i], CultureInfo.InvariantCulture));
                }
            }

            return result;
        }

        private static void WriteValue(StringBuilder sb, object value, bool pretty, int indent)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value is string s)
            {
                WriteString(sb, s);
                return;
            }

            if (value is bool b)
            {
                sb.Append(b ? "true" : "false");
                return;
            }

            if (value is int || value is long || value is short || value is byte || value is uint || value is ulong)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }

            if (value is float || value is double || value is decimal)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }

            if (value is IDictionary<string, object> dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> kv in dict)
                {
                    if (!first)
                    {
                        sb.Append(',');
                    }
                    first = false;

                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }

                    WriteString(sb, kv.Key);
                    sb.Append(pretty ? ": " : ":");
                    WriteValue(sb, kv.Value, pretty, indent + 1);
                }

                if (pretty && !first)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }

                sb.Append('}');
                return;
            }

            if (value is IEnumerable<object> list)
            {
                sb.Append('[');
                bool first = true;
                foreach (object item in list)
                {
                    if (!first)
                    {
                        sb.Append(',');
                    }
                    first = false;

                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }

                    WriteValue(sb, item, pretty, indent + 1);
                }

                if (pretty && !first)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }

                sb.Append(']');
                return;
            }

            if (value is IEnumerable<string> stringList)
            {
                sb.Append('[');
                bool first = true;
                foreach (string item in stringList)
                {
                    if (!first)
                    {
                        sb.Append(',');
                    }
                    first = false;

                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }

                    WriteString(sb, item);
                }

                if (pretty && !first)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }

                sb.Append(']');
                return;
            }

            WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        private static void AppendIndent(StringBuilder sb, int indent)
        {
            for (int i = 0; i < indent * 2; i++)
            {
                sb.Append(' ');
            }
        }

        private static void WriteString(StringBuilder sb, string str)
        {
            sb.Append('"');
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.AppendFormat(CultureInfo.InvariantCulture, "\\u{0:x4}", (int)c);
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _json;
            private int _pos;

            public Parser(string json)
            {
                _json = json;
                _pos = 0;
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (_pos >= _json.Length)
                {
                    return null;
                }

                char c = _json[_pos];
                if (c == '{')
                {
                    return ParseObject();
                }

                if (c == '[')
                {
                    return ParseArray();
                }

                if (c == '"')
                {
                    return ParseString();
                }

                if (c == 't' && MatchLiteral("true"))
                {
                    return true;
                }

                if (c == 'f' && MatchLiteral("false"))
                {
                    return false;
                }

                if (c == 'n' && MatchLiteral("null"))
                {
                    return null;
                }

                return ParseNumber();
            }

            private Dictionary<string, object> ParseObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                _pos++; // '{'
                SkipWhitespace();

                if (_pos < _json.Length && _json[_pos] == '}')
                {
                    _pos++;
                    return dict;
                }

                while (_pos < _json.Length)
                {
                    SkipWhitespace();
                    string key = ParseString();
                    SkipWhitespace();
                    if (_pos >= _json.Length || _json[_pos] != ':')
                    {
                        throw new FormatException("Expected ':' in JSON object at position " + _pos);
                    }
                    _pos++;

                    object value = ParseValue();
                    dict[key] = value;

                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (_pos < _json.Length && _json[_pos] == '}')
                    {
                        _pos++;
                        break;
                    }

                    throw new FormatException("Expected ',' or '}' in JSON object at position " + _pos);
                }

                return dict;
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _pos++; // '['
                SkipWhitespace();

                if (_pos < _json.Length && _json[_pos] == ']')
                {
                    _pos++;
                    return list;
                }

                while (_pos < _json.Length)
                {
                    object value = ParseValue();
                    list.Add(value);

                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (_pos < _json.Length && _json[_pos] == ']')
                    {
                        _pos++;
                        break;
                    }

                    throw new FormatException("Expected ',' or ']' in JSON array at position " + _pos);
                }

                return list;
            }

            private string ParseString()
            {
                if (_pos >= _json.Length || _json[_pos] != '"')
                {
                    throw new FormatException("Expected '\"' at position " + _pos);
                }

                _pos++; // opening quote
                var sb = new StringBuilder();
                while (_pos < _json.Length)
                {
                    char c = _json[_pos++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }

                    if (c == '\\')
                    {
                        if (_pos >= _json.Length)
                        {
                            throw new FormatException("Unexpected end of JSON string escape.");
                        }

                        char esc = _json[_pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_pos + 4 > _json.Length)
                                {
                                    throw new FormatException("Invalid unicode escape in JSON string.");
                                }
                                string hex = _json.Substring(_pos, 4);
                                _pos += 4;
                                sb.Append((char)Convert.ToInt32(hex, 16));
                                break;
                            default:
                                sb.Append(esc);
                                break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                throw new FormatException("Unterminated JSON string.");
            }

            private object ParseNumber()
            {
                int start = _pos;
                bool isFloat = false;
                while (_pos < _json.Length)
                {
                    char c = _json[_pos];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+')
                    {
                        _pos++;
                    }
                    else if (c == '.' || c == 'e' || c == 'E')
                    {
                        isFloat = true;
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }

                string raw = _json.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
                {
                    return longVal;
                }

                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleVal))
                {
                    return doubleVal;
                }

                throw new FormatException("Invalid JSON number: " + raw);
            }

            private bool MatchLiteral(string literal)
            {
                if (_pos + literal.Length > _json.Length)
                {
                    return false;
                }

                for (int i = 0; i < literal.Length; i++)
                {
                    if (_json[_pos + i] != literal[i])
                    {
                        return false;
                    }
                }

                _pos += literal.Length;
                return true;
            }

            private void SkipWhitespace()
            {
                while (_pos < _json.Length && char.IsWhiteSpace(_json[_pos]))
                {
                    _pos++;
                }
            }
        }
    }
}
