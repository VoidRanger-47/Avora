using System.Globalization;

namespace WinPersonalization.DynamicIsland;

/// <summary>
/// Safe deterministic arithmetic expression evaluator (+ - * / % parentheses) with zero dynamic code execution.
/// </summary>
public static class QuickCalculatorEngine
{
    public static (bool Success, double Value, string Display) Evaluate(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > 128)
        {
            return (false, 0, "Invalid expression");
        }

        try
        {
            var parser = new Parser(expression);
            var value = parser.ParseExpression();
            parser.SkipWhitespace();
            if (!parser.IsAtEnd || double.IsNaN(value) || double.IsInfinity(value))
            {
                return (false, 0, "Syntax error");
            }

            var rounded = Math.Round(value, 8);
            return (true, rounded, rounded.ToString("G12", CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is FormatException or DivideByZeroException)
        {
            return (false, 0, ex is DivideByZeroException ? "Cannot divide by 0" : "Syntax error");
        }
    }

    private ref struct Parser
    {
        private readonly string _text;
        private int _pos;

        public Parser(string text)
        {
            _text = text;
            _pos = 0;
        }

        public bool IsAtEnd => _pos >= _text.Length;

        public void SkipWhitespace()
        {
            while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos]))
            {
                _pos++;
            }
        }

        public double ParseExpression()
        {
            var value = ParseTerm();
            while (true)
            {
                SkipWhitespace();
                if (Match('+'))
                {
                    value += ParseTerm();
                }
                else if (Match('-'))
                {
                    value -= ParseTerm();
                }
                else
                {
                    return value;
                }
            }
        }

        private double ParseTerm()
        {
            var value = ParseFactor();
            while (true)
            {
                SkipWhitespace();
                if (Match('*'))
                {
                    value *= ParseFactor();
                }
                else if (Match('/'))
                {
                    var divisor = ParseFactor();
                    if (Math.Abs(divisor) < 1e-12)
                    {
                        throw new DivideByZeroException();
                    }

                    value /= divisor;
                }
                else if (Match('%'))
                {
                    var mod = ParseFactor();
                    if (Math.Abs(mod) < 1e-12)
                    {
                        throw new DivideByZeroException();
                    }

                    value %= mod;
                }
                else
                {
                    return value;
                }
            }
        }

        private double ParseFactor()
        {
            SkipWhitespace();
            if (Match('+'))
            {
                return ParseFactor();
            }

            if (Match('-'))
            {
                return -ParseFactor();
            }

            if (Match('('))
            {
                var inner = ParseExpression();
                SkipWhitespace();
                if (!Match(')'))
                {
                    throw new FormatException("Missing ')'");
                }

                return inner;
            }

            var start = _pos;
            var sawDigit = false;
            var sawDot = false;
            while (_pos < _text.Length)
            {
                var c = _text[_pos];
                if (char.IsDigit(c))
                {
                    sawDigit = true;
                    _pos++;
                }
                else if (c == '.' && !sawDot)
                {
                    sawDot = true;
                    _pos++;
                }
                else
                {
                    break;
                }
            }

            if (!sawDigit)
            {
                throw new FormatException("Expected number");
            }

            return double.Parse(_text.AsSpan(start, _pos - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private bool Match(char expected)
        {
            if (_pos < _text.Length && _text[_pos] == expected)
            {
                _pos++;
                return true;
            }

            return false;
        }
    }
}
