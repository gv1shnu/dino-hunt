using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace DinoHunt.Logging
{
    /// <summary>
    /// Writes every public field of a settings object as "name=value;" text on one line, and reads it back. The
    /// match log opens with it, so a match can be played again even after the defaults have been retuned, and a
    /// newly added setting is never forgotten. Numbers are written in full: the last digit changes a match.
    /// </summary>
    public static class SettingsText
    {
        public static string Write(object settings, string prefix = "")
        {
            var text = new StringBuilder(2048);
            Append(text, settings, prefix);
            return text.ToString();
        }

        private static void Append(StringBuilder text, object from, string prefix)
        {
            foreach (FieldInfo f in from.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = f.GetValue(from);
                string name = prefix + f.Name;
                if (v is Array list)
                {
                    text.Append(name).Append(".count=").Append(list.Length).Append(';');
                    for (int i = 0; i < list.Length; i++) Append(text, list.GetValue(i), name + "." + i + ".");
                }
                else if (IsPlain(f.FieldType)) text.Append(name).Append('=').Append(ToText(v)).Append(';');
                else if (v != null) Append(text, v, name + ".");
            }
        }

        /// <summary>Set every field named in the text. Fields it does not name keep their value.</summary>
        public static void Read(string text, object into, string prefix = "")
        {
            var values = new Dictionary<string, string>();
            foreach (string part in text.Split(';'))
            {
                int at = part.IndexOf('=');
                if (at > 0) values[part.Substring(0, at)] = part.Substring(at + 1);
            }
            Fill(values, into, prefix);
        }

        private static void Fill(Dictionary<string, string> values, object into, string prefix)
        {
            foreach (FieldInfo f in into.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string name = prefix + f.Name;
                if (f.FieldType.IsArray)
                {
                    if (!values.TryGetValue(name + ".count", out string count)) continue;
                    Type item = f.FieldType.GetElementType();
                    Array list = Array.CreateInstance(item, int.Parse(count, CultureInfo.InvariantCulture));
                    for (int i = 0; i < list.Length; i++)
                    {
                        object one = Activator.CreateInstance(item);
                        Fill(values, one, name + "." + i + ".");
                        list.SetValue(one, i);
                    }
                    f.SetValue(into, list);
                }
                else if (IsPlain(f.FieldType))
                {
                    if (values.TryGetValue(name, out string v)) f.SetValue(into, FromText(v, f.FieldType));
                }
                else
                {
                    object inner = f.GetValue(into) ?? Activator.CreateInstance(f.FieldType);
                    Fill(values, inner, name + ".");
                    f.SetValue(into, inner); // a struct was a copy
                }
            }
        }

        private static bool IsPlain(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string);

        private static string ToText(object v)
        {
            if (v is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (v is Enum) return Convert.ToInt64(v).ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        private static object FromText(string s, Type t) => t.IsEnum
            ? Enum.ToObject(t, long.Parse(s, CultureInfo.InvariantCulture))
            : Convert.ChangeType(s, t, CultureInfo.InvariantCulture);
    }
}
