using System.Numerics;
using System.Text;

namespace EgeUltra.Informatics.Algorithms;

public sealed class NumberSystemConverter
{
    private const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public BigInteger Parse(string value, int fromBase)
    {
        ValidateBase(fromBase);
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A number is required.", nameof(value));
        var text = value.Trim();
        var negative = text[0] == '-';
        if (negative || text[0] == '+') text = text[1..];
        if (text.Length == 0) throw new FormatException("Digits are missing.");
        BigInteger result = BigInteger.Zero;
        foreach (var character in text)
        {
            var digit = Digits.IndexOf(char.ToUpperInvariant(character));
            if (digit < 0 || digit >= fromBase)
                throw new FormatException($"Digit '{character}' is not valid in base {fromBase}.");
            result = result * fromBase + digit;
        }
        return negative ? -result : result;
    }

    public string Convert(BigInteger value, int toBase)
    {
        ValidateBase(toBase);
        if (value.IsZero) return "0";
        var negative = value.Sign < 0;
        value = BigInteger.Abs(value);
        var builder = new StringBuilder();
        while (value > 0)
        {
            value = BigInteger.DivRem(value, toBase, out var remainder);
            builder.Insert(0, Digits[(int)remainder]);
        }
        return negative ? "-" + builder : builder.ToString();
    }

    public string Convert(string value, int fromBase, int toBase) => Convert(Parse(value, fromBase), toBase);

    public IReadOnlyList<ConversionStep> ExplainToDecimal(string value, int fromBase)
    {
        var number = Parse(value, fromBase);
        var text = value.Trim().TrimStart('+', '-');
        var steps = new List<ConversionStep>();
        for (var index = 0; index < text.Length; index++)
        {
            var power = text.Length - index - 1;
            var digit = Digits.IndexOf(char.ToUpperInvariant(text[index]));
            steps.Add(new ConversionStep(text[index].ToString(), power, digit * BigInteger.Pow(fromBase, power)));
        }
        return new[] { new ConversionStep("Итог", -1, number) }.Concat(steps).ToArray();
    }

    private static void ValidateBase(int value)
    {
        if (value is < 2 or > 36) throw new ArgumentOutOfRangeException(nameof(value), "Base must be between 2 and 36.");
    }
}

public sealed record ConversionStep(string Digit, int Power, BigInteger Value);
