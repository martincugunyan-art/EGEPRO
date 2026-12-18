using System.Text;

namespace EgeUltra.Informatics.Algorithms;

public sealed record TruthTableRow(IReadOnlyDictionary<string, bool> Values, bool Result);

public sealed class TruthTableGenerator
{
    public IReadOnlyList<TruthTableRow> Generate(string expression)
    {
        var variables = ExtractVariables(expression).OrderBy(value => value, StringComparer.Ordinal).ToArray();
        if (variables.Length == 0) throw new ArgumentException("The expression must contain at least one variable.", nameof(expression));
        if (variables.Length > 12) throw new ArgumentException("No more than 12 variables are supported for an interactive table.", nameof(expression));
        var rows = new List<TruthTableRow>();
        var count = 1 << variables.Length;
        for (var mask = 0; mask < count; mask++)
        {
            var values = variables.ToDictionary(variable => variable, variable => (mask & (1 << Array.IndexOf(variables, variable))) != 0, StringComparer.OrdinalIgnoreCase);
            var result = new BooleanExpressionParser(expression).Evaluate(values);
            rows.Add(new TruthTableRow(values, result));
        }
        return rows;
    }

    public bool Evaluate(string expression, IReadOnlyDictionary<string, bool> values) =>
        new BooleanExpressionParser(expression).Evaluate(values);

    public static IReadOnlyList<string> ExtractVariables(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) throw new ArgumentException("Expression is required.", nameof(expression));
        var variables = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var token = new StringBuilder();
        foreach (var character in expression + " ")
        {
            if (char.IsLetterOrDigit(character) || character == '_') token.Append(character);
            else
            {
                AddToken(token, variables);
            }
        }
        return variables.ToArray();
    }

    private static void AddToken(StringBuilder token, SortedSet<string> variables)
    {
        if (token.Length == 0) return;
        var value = token.ToString();
        token.Clear();
        if (value.Equals("and", StringComparison.OrdinalIgnoreCase) || value.Equals("or", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("not", StringComparison.OrdinalIgnoreCase) || value.Equals("xor", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("false", StringComparison.OrdinalIgnoreCase)) return;
        variables.Add(value);
    }

    private sealed class BooleanExpressionParser
    {
        private readonly List<Token> _tokens;
        private int _index;
        public BooleanExpressionParser(string expression) => _tokens = Tokenize(expression);
        private Token Current => _tokens[_index];

        public bool Evaluate(IReadOnlyDictionary<string, bool> values)
        {
            var result = ParseImplication(values);
            if (Current.Kind != TokenKind.End) throw new FormatException($"Unexpected token '{Current.Text}'.");
            return result;
        }

        private bool ParseImplication(IReadOnlyDictionary<string, bool> values)
        {
            var left = ParseOr(values);
            if (Match(TokenKind.Implication))
            {
                var right = ParseImplication(values);
                return !left || right;
            }
            return left;
        }

        private bool ParseOr(IReadOnlyDictionary<string, bool> values)
        {
            var value = ParseXor(values);
            while (Match(TokenKind.Or)) value = ParseXor(values) || value;
            return value;
        }

        private bool ParseXor(IReadOnlyDictionary<string, bool> values)
        {
            var value = ParseAnd(values);
            while (Match(TokenKind.Xor)) value = ParseAnd(values) ^ value;
            return value;
        }

        private bool ParseAnd(IReadOnlyDictionary<string, bool> values)
        {
            var value = ParseNot(values);
            while (Match(TokenKind.And)) value = ParseNot(values) && value;
            return value;
        }

        private bool ParseNot(IReadOnlyDictionary<string, bool> values)
        {
            if (Match(TokenKind.Not)) return !ParseNot(values);
            return ParsePrimary(values);
        }

        private bool ParsePrimary(IReadOnlyDictionary<string, bool> values)
        {
            if (Match(TokenKind.Left)) 
            {
                var value = ParseImplication(values);
                if (!Match(TokenKind.Right)) throw new FormatException("Closing parenthesis expected.");
                return value;
            }
            var token = Current;
            _index++;
            if (token.Kind == TokenKind.Identifier)
            {
                if (token.Text.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
                if (token.Text.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
                var pair = values.FirstOrDefault(pair => pair.Key.Equals(token.Text, StringComparison.OrdinalIgnoreCase));
                if (pair.Key is null) throw new ArgumentException($"Value for variable '{token.Text}' was not supplied.");
                return pair.Value;
            }
            throw new FormatException($"Expected a variable at '{token.Text}'.");
        }

        private bool Match(TokenKind kind)
        {
            if (Current.Kind != kind) return false;
            _index++;
            return true;
        }

        private static List<Token> Tokenize(string expression)
        {
            var tokens = new List<Token>();
            for (var index = 0; index < expression.Length;)
            {
                if (char.IsWhiteSpace(expression[index])) { index++; continue; }
                if (char.IsLetter(expression[index]) || expression[index] == '_')
                {
                    var start = index++;
                    while (index < expression.Length && (char.IsLetterOrDigit(expression[index]) || expression[index] == '_')) index++;
                    var text = expression[start..index];
                    var kind = text.ToLowerInvariant() switch
                    {
                        "and" => TokenKind.And,
                        "or" => TokenKind.Or,
                        "xor" => TokenKind.Xor,
                        "not" => TokenKind.Not,
                        _ => TokenKind.Identifier
                    };
                    tokens.Add(new Token(kind, text));
                    continue;
                }
                if (index + 1 < expression.Length && expression[index..(index + 2)] == "->")
                {
                    tokens.Add(new Token(TokenKind.Implication, "->")); index += 2; continue;
                }
                var single = expression[index++] switch
                {
                    '&' => TokenKind.And,
                    '|' => TokenKind.Or,
                    '^' => TokenKind.Xor,
                    '!' or '¬' => TokenKind.Not,
                    '(' => TokenKind.Left,
                    ')' => TokenKind.Right,
                    _ => TokenKind.Invalid
                };
                if (single == TokenKind.Invalid) throw new FormatException($"Unsupported character '{expression[index - 1]}'.");
                tokens.Add(new Token(single, expression[index - 1].ToString()));
            }
            tokens.Add(new Token(TokenKind.End, string.Empty));
            return tokens;
        }

        private enum TokenKind { Identifier, And, Or, Xor, Not, Implication, Left, Right, End, Invalid }
        private sealed record Token(TokenKind Kind, string Text);
    }
}
