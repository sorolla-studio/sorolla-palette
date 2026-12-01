using System.Globalization;
using System.Text;

namespace Sorolla.Palette
{
    internal static class QaJson
    {
        internal static void Comma(StringBuilder sb, ref bool first)
        {
            if (!first) sb.Append(',');
            first = false;
        }

        internal static void Key(StringBuilder sb, string key)
        {
            AppendString(sb, key);
            sb.Append(':');
        }

        internal static void StringMember(StringBuilder sb, ref bool first, string key, string value)
        {
            Comma(sb, ref first);
            Key(sb, key);
            AppendString(sb, value);
        }

        internal static void BoolMember(StringBuilder sb, ref bool first, string key, bool value)
        {
            Comma(sb, ref first);
            Key(sb, key);
            sb.Append(value ? "true" : "false");
        }

        internal static void IntMember(StringBuilder sb, ref bool first, string key, long value)
        {
            Comma(sb, ref first);
            Key(sb, key);
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        internal static void DoubleMember(StringBuilder sb, ref bool first, string key, double value)
        {
            Comma(sb, ref first);
            Key(sb, key);
            sb.Append(value.ToString("0.######", CultureInfo.InvariantCulture));
        }

        internal static void AppendString(StringBuilder sb, string value)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ')
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
