// Bellwrought.Capture — minimal streaming JSON writer (JsonUtility cannot emit nested arrays of objects with nulls or
// dictionaries). Invariant culture, numbers rounded to 4 decimals for deterministic diffs (P30), UTF-8 without BOM.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Bellwrought.Capture
{
    public sealed class JsonWriter
    {
        private readonly StringBuilder _sb;
        private bool[] _first = new bool[32];
        private int _depth;

        public JsonWriter(int capacity = 4096)
        {
            _sb = new StringBuilder(capacity);
            _first[0] = true;
        }

        public int Length => _sb.Length;

        public void Clear()
        {
            _sb.Length = 0;
            _depth = 0;
            _first[0] = true;
        }

        private void Push()
        {
            _depth++;
            if (_depth >= _first.Length) Array.Resize(ref _first, _first.Length * 2);
            _first[_depth] = true;
        }

        private void Pop()
        {
            if (_depth > 0) _depth--;
        }

        private void Comma()
        {
            if (_first[_depth]) _first[_depth] = false;
            else _sb.Append(',');
        }

        public void BeginObject() { Comma(); _sb.Append('{'); Push(); }
        public void BeginObject(string name) { Name(name); _sb.Append('{'); Push(); }
        public void EndObject() { Pop(); _sb.Append('}'); }
        public void BeginArray() { Comma(); _sb.Append('['); Push(); }
        public void BeginArray(string name) { Name(name); _sb.Append('['); Push(); }
        public void EndArray() { Pop(); _sb.Append(']'); }

        public void Name(string name)
        {
            Comma();
            WriteString(name);
            _sb.Append(':');
        }

        public void Value(string s) { Comma(); if (s == null) _sb.Append("null"); else WriteString(s); }
        public void Value(bool b) { Comma(); _sb.Append(b ? "true" : "false"); }
        public void Value(int v) { Comma(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); }
        public void Value(long v) { Comma(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); }
        public void Value(uint v) { Comma(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); }
        public void Value(ulong v) { Comma(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); }
        public void Value(double v) { Comma(); AppendNumber(v); }
        public void Value(float v) { Comma(); AppendNumber(v); }
        public void Null() { Comma(); _sb.Append("null"); }

        public void Property(string name, string value) { Name(name); if (value == null) _sb.Append("null"); else WriteString(value); }
        public void Property(string name, bool value) { Name(name); _sb.Append(value ? "true" : "false"); }
        public void Property(string name, int value) { Name(name); _sb.Append(value.ToString(CultureInfo.InvariantCulture)); }
        public void Property(string name, long value) { Name(name); _sb.Append(value.ToString(CultureInfo.InvariantCulture)); }
        public void Property(string name, uint value) { Name(name); _sb.Append(value.ToString(CultureInfo.InvariantCulture)); }
        public void Property(string name, ulong value) { Name(name); _sb.Append(value.ToString(CultureInfo.InvariantCulture)); }
        public void Property(string name, double value) { Name(name); AppendNumber(value); }
        public void Property(string name, float value) { Name(name); AppendNumber(value); }
        public void PropertyNull(string name) { Name(name); _sb.Append("null"); }

        public void Vector(string name, Vector3 v)
        {
            Name(name);
            _sb.Append('[');
            AppendNumber(v.x); _sb.Append(',');
            AppendNumber(v.y); _sb.Append(',');
            AppendNumber(v.z);
            _sb.Append(']');
        }

        public void IntArray(string name, int a, int b)
        {
            Name(name);
            _sb.Append('[').Append(a.ToString(CultureInfo.InvariantCulture)).Append(',').Append(b.ToString(CultureInfo.InvariantCulture)).Append(']');
        }

        public void StringArray(string name, string[] values)
        {
            BeginArray(name);
            if (values != null) for (int i = 0; i < values.Length; i++) Value(values[i]);
            EndArray();
        }

        private void AppendNumber(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) { _sb.Append("null"); return; }
            double r = Math.Round(v, 4);
            if (r == 0.0) r = 0.0; // normalise -0
            _sb.Append(r.ToString("0.####", CultureInfo.InvariantCulture));
        }

        private void WriteString(string s)
        {
            _sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }

        /// <summary>Appends pre-built JSON (e.g. accumulated frame objects) as the next array element / property value.</summary>
        public void Raw(string json)
        {
            Comma();
            _sb.Append(json);
        }

        public void RawProperty(string name, string json)
        {
            Name(name);
            _sb.Append(json);
        }

        public override string ToString()
        {
            return _sb.ToString();
        }

        public void WriteTo(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, _sb.ToString(), new UTF8Encoding(false));
        }

        public static void WriteText(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }
}
