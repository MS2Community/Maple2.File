using System.Drawing;
using System.Numerics;
using System.Text;

namespace Maple2.File.Parser.Flat;

/// <summary>
/// Parses property values straight from ASCII text. Only the usual spellings are handled here. The rest, and
/// everything invalid, goes to <see cref="FlatProperty.ParseType"/>, so results and exceptions are the same.
/// </summary>
internal static class FlatValue {
    private static readonly object True = true;
    private static readonly object False = false;

    // For up to 15 decimals. A double holds all of these exactly.
    private static readonly double[] PowersOfTen = {
        1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11, 1e12, 1e13, 1e14, 1e15,
    };

    public static object Parse(string type, ReadOnlySpan<byte> value) {
        ReadOnlySpan<byte> rest = value;
        float x, y, z, w;
        switch (type) {
            case "Boolean":
                if (value.SequenceEqual("True"u8)) {
                    return True;
                }
                if (value.SequenceEqual("False"u8)) {
                    return False;
                }
                break;
            case "UInt16":
                if (TryParseDigits(value, out int uint16) && uint16 <= ushort.MaxValue) {
                    return (ushort) uint16;
                }
                break;
            case "UInt32":
                if (TryParseDigits(value, out int uint32)) {
                    return (uint) uint32;
                }
                break;
            case "SInt32":
                if (TryParseDigits(value, out int sint32)) {
                    return sint32;
                }
                break;
            case "Float32":
                if (TryParseFloat(value, out x)) {
                    return x;
                }
                break;
            case "Point3":
                if (TryParseNext(ref rest, out x) && TryParseNext(ref rest, out y) && TryParseFloat(rest, out z)) {
                    return new Vector3(x, y, z);
                }
                break;
            case "Point2":
                if (TryParseNext(ref rest, out x) && TryParseFloat(rest, out y)) {
                    return new Vector2(x, y);
                }
                break;
            case "Color":
                if (TryParseNext(ref rest, out x) && TryParseNext(ref rest, out y) && TryParseFloat(rest, out z)) {
                    return Color.FromArgb((int) (255 * x), (int) (255 * y), (int) (255 * z));
                }
                break;
            case "ColorA":
                if (TryParseNext(ref rest, out x) && TryParseNext(ref rest, out y) && TryParseNext(ref rest, out z) && TryParseFloat(rest, out w)) {
                    return Color.FromArgb((int) (255 * w), (int) (255 * x), (int) (255 * y), (int) (255 * z));
                }
                break;
        }

        return FlatProperty.ParseType(type, ToText(value));
    }

    // Up to nine digits, which always fit. A sign depends on the culture.
    internal static bool TryParseDigits(ReadOnlySpan<byte> value, out int result) {
        result = 0;
        if (value.Length is 0 or > 9) {
            return false;
        }
        foreach (byte character in value) {
            int digit = character - '0';
            if (digit is < 0 or > 9) {
                return false;
            }
            result = result * 10 + digit;
        }
        return true;
    }

    // Reads up to the next ", " and moves value behind it.
    private static bool TryParseNext(ref ReadOnlySpan<byte> value, out float result) {
        int end = value.IndexOf((byte) ',');
        if (end < 0 || end + 1 >= value.Length || value[end + 1] != ' ') {
            result = 0;
            return false;
        }

        ReadOnlySpan<byte> number = value[..end];
        value = value[(end + 2)..];
        return TryParseFloat(number, out result);
    }

    /// <summary>Parses digits with an optional minus and point to the nearest float, as float.Parse does.</summary>
    internal static bool TryParseFloat(ReadOnlySpan<byte> value, out float result) {
        result = 0;
        bool isNegative = !value.IsEmpty && value[0] == '-';
        if (isNegative) {
            value = value[1..];
        }
        // 15 digits stay below 2^53, so the double is exact.
        if (value.Length is 0 or > 16) {
            return false;
        }

        long digits = 0;
        int point = -1;
        for (int i = 0; i < value.Length; i++) {
            int digit = value[i] - '0';
            if (digit is >= 0 and <= 9) {
                digits = digits * 10 + digit;
            } else if (value[i] == '.' && point < 0) {
                point = i;
            } else {
                return false;
            }
        }
        if (value.Length - (point < 0 ? 0 : 1) is 0 or > 15) {
            return false;
        }

        // Dividing two exact doubles rounds once. Rounding that to a float is only wrong if the first rounding ended
        // up exactly between two floats, which are 29 bits apart from each other in a double.
        double quotient = digits / PowersOfTen[point < 0 ? 0 : value.Length - point - 1];
        if ((BitConverter.DoubleToInt64Bits(quotient) & 0x1FFFFFFF) == 0x10000000) {
            return false;
        }
        result = (float) (isNegative ? -quotient : quotient);
        return true;
    }

    public static string ToText(ReadOnlySpan<byte> value) => Encoding.UTF8.GetString(value);
}
