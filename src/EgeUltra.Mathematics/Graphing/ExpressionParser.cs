using System.Globalization;
using System.Text;

namespace EgeUltra.Mathematics.Graphing;

public sealed class ExpressionParser
{
    public Expression Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Enter a mathematical expression.", nameof(text));
        var tokens = Tokenize(text);
        var parser = new Parser(tokens);
        var root = parser.ParseExpression();
        if (parser.Current.Type != TokenType.End)
            throw new FormatException($"Unexpected token '{parser.Current.Text}' at position {parser.Current.Position}.");
        return new Expression(text, root);
    }

    private static IReadOnlyList<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        for (var index = 0; index < text.Length;)
        {
            if (char.IsWhiteSpace(text[index])) { index++; continue; }
            var start = index;
            var current = text[index];
            if (char.IsDigit(current) || current == '.')
            {
                var hasDecimal = false;
                while (index < text.Length && (char.IsDigit(text[index]) || text[index] == '.' || text[index] == ','))
                {
                    if (text[index] is '.' or ',')
                    {
                        if (hasDecimal) break;
                        hasDecimal = true;
                    }
                    index++;
                }
                var value = text[start..index].Replace(',', '.');
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    throw new FormatException($"Invalid number at position {start}.");
                tokens.Add(new Token(TokenType.Number, text[start..index], start));
                continue;
            }
            if (char.IsLetter(current))
            {
                index++;
                while (index < text.Length && char.IsLetterOrDigit(text[index])) index++;
                tokens.Add(new Token(TokenType.Identifier, text[start..index], start));
                continue;
            }
            var type = current switch
            {
                '+' => TokenType.Plus,
                '-' => TokenType.Minus,
                '*' => TokenType.Multiply,
                '/' => TokenType.Divide,
                '^' => TokenType.Power,
                '(' => TokenType.LeftParenthesis,
                ')' => TokenType.RightParenthesis,
                _ => throw new FormatException($"Unsupported character '{current}' at position {index}.")
            };
            tokens.Add(new Token(type, current.ToString(), index));
            index++;
        }
        tokens.Add(new Token(TokenType.End, string.Empty, text.Length));
        return tokens;
    }

    private sealed class Parser
    {
        private readonly IReadOnlyList<Token> _tokens;
        private int _index;
        public Parser(IReadOnlyList<Token> tokens) => _tokens = tokens;
        public Token Current => _tokens[_index];
        private Token Consume() => _tokens[_index++];
        private bool Match(TokenType type)
        {
            if (Current.Type != type) return false;
            _index++;
            return true;
        }

        public Node ParseExpression()
        {
            var left = ParseTerm();
            while (Current.Type is TokenType.Plus or TokenType.Minus)
            {
                var operation = Consume().Type;
                var right = ParseTerm();
                left = operation == TokenType.Plus ? new BinaryNode('+', left, right) : new BinaryNode('-', left, right);
            }
            return left;
        }

        private Node ParseTerm()
        {
            var left = ParseUnary();
            while (true)
            {
                if (Match(TokenType.Multiply)) left = new BinaryNode('*', left, ParseUnary());
                else if (Match(TokenType.Divide)) left = new BinaryNode('/', left, ParseUnary());
                else if (Current.Type is TokenType.Number or TokenType.Identifier or TokenType.LeftParenthesis)
                    left = new BinaryNode('*', left, ParseUnary());
                else break;
            }
            return left;
        }

        private Node ParseUnary()
        {
            if (Match(TokenType.Plus)) return ParseUnary();
            if (Match(TokenType.Minus)) return new UnaryNode('-', ParseUnary());
            return ParsePower();
        }

        private Node ParsePower()
        {
            var left = ParsePrimary();
            if (Match(TokenType.Power))
            {
                var right = ParseUnary();
                return new BinaryNode('^', left, right);
            }
            return left;
        }

        private Node ParsePrimary()
        {
            var token = Consume();
            if (token.Type == TokenType.Number)
                return new ConstantNode(double.Parse(token.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture));
            if (token.Type == TokenType.Identifier)
            {
                var name = token.Text.ToLowerInvariant();
                if (name == "x") return new VariableNode();
                if (name == "pi") return new ConstantNode(Math.PI);
                if (name is "e") return new ConstantNode(Math.E);
                if (Match(TokenType.LeftParenthesis))
                {
                    var argument = ParseExpression();
                    if (!Match(TokenType.RightParenthesis))
                        throw new FormatException($"Closing parenthesis expected for {name}.");
                    return name switch
                    {
                        "sin" => new FunctionNode(name, argument),
                        "cos" => new FunctionNode(name, argument),
                        "tan" => new FunctionNode(name, argument),
                        "sqrt" => new FunctionNode(name, argument),
                        "abs" => new FunctionNode(name, argument),
                        "ln" => new FunctionNode(name, argument),
                        "log" => new FunctionNode(name, argument),
                        _ => throw new FormatException($"Unknown function '{name}'.")
                    };
                }
                throw new FormatException($"Unknown identifier '{token.Text}'. Use x or a supported function.");
            }
            if (token.Type == TokenType.LeftParenthesis)
            {
                var node = ParseExpression();
                if (!Match(TokenType.RightParenthesis))
                    throw new FormatException("Closing parenthesis expected.");
                return node;
            }
            throw new FormatException($"Expected a number, x, function or parenthesis at position {token.Position}.");
        }
    }

    private enum TokenType { Number, Identifier, Plus, Minus, Multiply, Divide, Power, LeftParenthesis, RightParenthesis, End }
    private sealed record Token(TokenType Type, string Text, int Position);

    internal abstract class Node { public abstract double Evaluate(double x); }
    private sealed class ConstantNode(double value) : Node { public override double Evaluate(double x) => value; }
    private sealed class VariableNode : Node { public override double Evaluate(double x) => x; }
    private sealed class UnaryNode(char operation, Node operand) : Node
    {
        public override double Evaluate(double x) => operation == '-' ? -operand.Evaluate(x) : operand.Evaluate(x);
    }
    private sealed class BinaryNode(char operation, Node left, Node right) : Node
    {
        public override double Evaluate(double x)
        {
            var a = left.Evaluate(x);
            var b = right.Evaluate(x);
            return operation switch
            {
                '+' => a + b,
                '-' => a - b,
                '*' => a * b,
                '/' => a / b,
                '^' => Math.Pow(a, b),
                _ => throw new InvalidOperationException()
            };
        }
    }
    private sealed class FunctionNode(string name, Node argument) : Node
    {
        public override double Evaluate(double x)
        {
            var value = argument.Evaluate(x);
            return name switch
            {
                "sin" => Math.Sin(value),
                "cos" => Math.Cos(value),
                "tan" => Math.Tan(value),
                "sqrt" => value < 0 ? double.NaN : Math.Sqrt(value),
                "abs" => Math.Abs(value),
                "ln" => value <= 0 ? double.NaN : Math.Log(value),
                "log" => value <= 0 ? double.NaN : Math.Log10(value),
                _ => throw new InvalidOperationException()
            };
        }
    }
}

public sealed class Expression
{
    private readonly ExpressionParser.Node _root;
    internal Expression(string source, ExpressionParser.Node root)
    {
        Source = source;
        _root = root;
    }
    public string Source { get; }
    public double Evaluate(double x) => _root.Evaluate(x);
    public override string ToString() => Source;
}
