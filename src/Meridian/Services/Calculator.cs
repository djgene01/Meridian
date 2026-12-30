using System.Globalization;

namespace Meridian.Services;

/// <summary>Works out a sum typed in the launcher: + - * / % ^, brackets, and a few functions.</summary>
public static class Calculator
{
    public static bool TryWorkOut(string text, out string answer)
    {
        answer = "";
        // Something to work out: a digit and an operator, or a function. "2026" or "7-zip" isn't a sum.
        if (!text.Any(char.IsDigit) || !text.Any(c => "+-*/^%(".Contains(c)))
        {
            return false;
        }

        var reader = new Reader(text);
        if (!reader.Sum(out double value) || !reader.AtEnd || !double.IsFinite(value))
        {
            return false;
        }

        answer = Math.Round(value, 10).ToString("#,0.##########", CultureInfo.CurrentCulture);
        return true;
    }

    /// <summary>A comma is a decimal point where it is written so, unless a point is there too.</summary>
    public static bool TryNumber(string number, out double value)
    {
        bool comma = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator == "," && !number.Contains('.');
        number = comma ? number.Replace(',', '.') : number.Replace(",", "");
        return double.TryParse(number, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private ref struct Reader(string text)
    {
        private readonly string _text = text;
        private int _at;

        public bool AtEnd
        {
            get
            {
                Skip();
                return _at == _text.Length;
            }
        }

        private void Skip()
        {
            while (_at < _text.Length && _text[_at] == ' ')
            {
                _at++;
            }
        }

        private bool Take(char wanted)
        {
            Skip();
            if (_at < _text.Length && _text[_at] == wanted)
            {
                _at++;
                return true;
            }

            return false;
        }

        public bool Sum(out double value)
        {
            if (!Product(out value))
            {
                return false;
            }

            while (true)
            {
                int sign = Take('+') ? 1 : Take('-') ? -1 : 0;
                if (sign == 0)
                {
                    return true;
                }

                if (!Product(out double next))
                {
                    return false;
                }

                value += sign * next;
            }
        }

        private bool Product(out double value)
        {
            if (!Power(out value))
            {
                return false;
            }

            while (true)
            {
                bool times = Take('*') || Take('×') || Take('x');
                bool over = !times && (Take('/') || Take('÷'));
                if (!times && !over)
                {
                    return true;
                }

                if (!Power(out double next))
                {
                    return false;
                }

                value = times ? value * next : value / next;
            }
        }

        private bool Power(out double value)
        {
            if (Take('-'))
            {
                bool read = Power(out value);
                value = -value;
                return read;
            }

            if (!Unit(out value))
            {
                return false;
            }

            if (Take('%'))
            {
                value /= 100;
            }

            if (Take('^'))
            {
                if (!Power(out double exponent))
                {
                    return false;
                }

                value = Math.Pow(value, exponent);
            }

            return true;
        }

        private bool Unit(out double value)
        {
            value = 0;
            if (Take('('))
            {
                return Sum(out value) && Take(')');
            }

            Skip();
            int start = _at;
            while (_at < _text.Length && char.IsLetter(_text[_at]))
            {
                _at++;
            }

            if (_at > start)
            {
                string name = _text[start.._at].ToLowerInvariant();
                if (name == "pi")
                {
                    value = Math.PI;
                    return true;
                }

                if (!Take('(') || !Sum(out double inside) || !Take(')'))
                {
                    return false;
                }

                value = name switch
                {
                    "sqrt" => Math.Sqrt(inside),
                    "sin" => Math.Sin(inside * Math.PI / 180),
                    "cos" => Math.Cos(inside * Math.PI / 180),
                    "tan" => Math.Tan(inside * Math.PI / 180),
                    "ln" => Math.Log(inside),
                    "log" => Math.Log10(inside),
                    "abs" => Math.Abs(inside),
                    "round" => Math.Round(inside),
                    _ => double.NaN,
                };
                return !double.IsNaN(value);
            }

            while (_at < _text.Length && (char.IsDigit(_text[_at]) || _text[_at] is '.' or ','))
            {
                _at++;
            }

            return TryNumber(_text[start.._at], out value);
        }
    }
}
