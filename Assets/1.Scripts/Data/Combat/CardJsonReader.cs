using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Game.Core.Combat;

namespace Game.Data.Combat
{
    /// <summary>
    /// 카드 JSON(CARD_SET_1 3절, T72) 읽기. JsonUtility는 숫자·문자열이 섞인 target, null인 hit,
    /// 소수 배율의 정확한 값을 다루지 못해 작은 JSON 리더로 읽는다. 배율은 소수 표기 그대로 분수로 바꾼다(0.6 → 6/10).
    /// 옛 형식(src, damage)이나 모르는 필드는 오류로 막는다.
    /// </summary>
    internal static class CardJsonReader
    {
        internal static IReadOnlyDictionary<string, object> ParseObject(string json, string context)
        {
            return JsonLite.Parse(json, context) as IReadOnlyDictionary<string, object>
                   ?? throw new InvalidDataException($"{context}: the root must be a JSON object.");
        }

        internal static IReadOnlyList<object> GetArray(IReadOnlyDictionary<string, object> node, string key, string context)
        {
            return node.TryGetValue(key, out var value) && value is IReadOnlyList<object> list
                ? list
                : throw new InvalidDataException($"{context}: '{key}' must be an array.");
        }

        internal static IReadOnlyDictionary<string, object> GetObject(IReadOnlyDictionary<string, object> node, string key,
            string context)
        {
            return node.TryGetValue(key, out var value) && value is IReadOnlyDictionary<string, object> child
                ? child
                : throw new InvalidDataException($"{context}: '{key}' must be an object.");
        }

        internal static string GetString(IReadOnlyDictionary<string, object> node, string key, string context,
            bool required = true)
        {
            if (!node.TryGetValue(key, out var value) || value == null)
            {
                if (required)
                    throw new InvalidDataException($"{context}: '{key}' is required.");
                return null;
            }
            return value as string ?? throw new InvalidDataException($"{context}: '{key}' must be a string.");
        }

        internal static int GetInt(IReadOnlyDictionary<string, object> node, string key, string context)
        {
            if (!node.TryGetValue(key, out var value) || !(value is JsonLite.Number number) ||
                !int.TryParse(number.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed))
                throw new InvalidDataException($"{context}: '{key}' must be an integer.");
            return parsed;
        }

        /// <summary>카드 하나를 읽는다. 상점 카드는 tier·price·name을 따로 확인한다(호출 쪽).</summary>
        internal static CardDefinition ReadDefinition(IReadOnlyDictionary<string, object> card, string context)
        {
            RejectUnknown(card, context, "id", "name", "tier", "cost", "price", "dice", "steps", "artKey");
            string id = GetString(card, "id", context);
            context = $"{context} card '{id}'";
            int cost = GetInt(card, "cost", context);
            int diceCount = GetInt(card, "dice", context);
            if (diceCount < 1 || diceCount > CardEvaluator.DiceCount)
                throw new InvalidDataException($"{context}: 'dice' must be 1 to {CardEvaluator.DiceCount}.");

            var stepNodes = GetArray(card, "steps", context);
            if (stepNodes.Count != diceCount)
                throw new InvalidDataException($"{context}: 'steps' must have exactly {diceCount} entries.");

            var steps = new List<CardStep>(diceCount);
            for (int index = 0; index < stepNodes.Count; index++)
            {
                var step = stepNodes[index] as IReadOnlyDictionary<string, object>
                           ?? throw new InvalidDataException($"{context}: step {index + 1} must be an object.");
                steps.Add(ReadStep(step, index + 1, $"{context} step {index + 1}"));
            }

            try
            {
                return new CardDefinition(id, cost, steps, GetString(card, "artKey", context, required: false),
                    GetString(card, "name", context, required: false));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"{context}: {exception.Message}", exception);
            }
        }

        private static CardStep ReadStep(IReadOnlyDictionary<string, object> step, int expectedDie, string context)
        {
            RejectUnknown(step, context, "die", "rules", "hit");
            int die = GetInt(step, "die", context);
            if (die != expectedDie)
                throw new InvalidDataException($"{context}: 'die' must be {expectedDie} (steps run from die 1 in order).");

            var rules = GetArray(step, "rules", context).Select((node, index) =>
                ReadRule(node as IReadOnlyDictionary<string, object>
                         ?? throw new InvalidDataException($"{context}: rule {index + 1} must be an object."),
                    die, $"{context} rule {index + 1}")).ToList();

            if (!step.ContainsKey("hit"))
                throw new InvalidDataException($"{context}: 'hit' is required (null for a preparation die).");
            CardHit hit = null;
            if (step["hit"] != null)
            {
                var hitNode = step["hit"] as IReadOnlyDictionary<string, object>
                              ?? throw new InvalidDataException($"{context}: 'hit' must be an object or null.");
                RejectUnknown(hitNode, context + " hit", "factor");
                hit = ReadFactor(hitNode, context + " hit");
            }

            return new CardStep(die, rules, hit);
        }

        private static CardDiceRule ReadRule(IReadOnlyDictionary<string, object> rule, int sourceDie, string context)
        {
            RejectUnknown(rule, context, "cond", "n", "target", "op", "value");
            if (!rule.TryGetValue("value", out var valueNode) || !(valueNode is JsonLite.Number value) ||
                !BigInteger.TryParse(value.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var operand))
                throw new InvalidDataException($"{context}: 'value' must be a non-negative integer.");

            BigInteger threshold = BigInteger.Zero;
            if (rule.TryGetValue("n", out var nNode) && (!(nNode is JsonLite.Number n) ||
                !BigInteger.TryParse(n.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out threshold)))
                throw new InvalidDataException($"{context}: 'n' must be an integer.");

            try
            {
                return new CardDiceRule(sourceDie, GetString(rule, "cond", context), threshold,
                    ReadTarget(rule, sourceDie, context), GetString(rule, "op", context), operand);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"{context}: {exception.Message}", exception);
            }
        }

        private static CardDiceTarget ReadTarget(IReadOnlyDictionary<string, object> rule, int sourceDie, string context)
        {
            rule.TryGetValue("target", out var target);
            switch (target)
            {
                case "self":
                    return CardDiceTarget.Self;
                case "after_all":
                    return CardDiceTarget.AllFollowing;
                case JsonLite.Number number when int.TryParse(number.Text, NumberStyles.None, CultureInfo.InvariantCulture,
                    out int die):
                    if (die <= sourceDie)
                        throw new InvalidDataException($"{context}: a numbered target must be a later die than {sourceDie}.");
                    return CardDiceTarget.Die(die);
                default:
                    throw new InvalidDataException($"{context}: 'target' must be \"self\", \"after_all\" or a later die number.");
            }
        }

        /// <summary>배율 소수 표기를 정확한 분수로 바꾼다(지수 표기·음수 불가).</summary>
        private static CardHit ReadFactor(IReadOnlyDictionary<string, object> hit, string context)
        {
            if (!hit.TryGetValue("factor", out var node) || !(node is JsonLite.Number number))
                throw new InvalidDataException($"{context}: 'factor' must be a number.");

            string[] parts = number.Text.Split('.');
            if (parts.Length > 2 || parts.Any(string.IsNullOrEmpty) ||
                !BigInteger.TryParse(string.Concat(parts), NumberStyles.None, CultureInfo.InvariantCulture, out var numerator))
                throw new InvalidDataException($"{context}: 'factor' must be a plain decimal such as 1 or 0.75.");
            if (numerator.IsZero)
                throw new InvalidDataException($"{context}: 'factor' must be positive (use null hit for a preparation die).");

            var denominator = parts.Length == 1 ? BigInteger.One : BigInteger.Pow(10, parts[1].Length);
            return new CardHit(numerator, denominator);
        }

        private static void RejectUnknown(IReadOnlyDictionary<string, object> node, string context, params string[] allowed)
        {
            foreach (var key in node.Keys)
            {
                if (Array.IndexOf(allowed, key) < 0)
                    throw new InvalidDataException($"{context}: unknown field '{key}' (old fields 'src' and 'damage' were replaced by steps).");
            }
        }
    }

    /// <summary>
    /// 최소 JSON 리더. 객체 → IReadOnlyDictionary, 배열 → IReadOnlyList, 문자열 → string, 숫자 → Number(원문),
    /// true/false → bool, null → null. 숫자를 원문으로 두어 배율을 정확히 읽는다.
    /// </summary>
    internal static class JsonLite
    {
        internal sealed class Number
        {
            public string Text { get; }
            public Number(string text) => Text = text;
            public override string ToString() => Text;
        }

        internal static object Parse(string json, string context)
        {
            if (json == null)
                throw new InvalidDataException($"{context}: no JSON text.");

            int position = 0;
            object value = ReadValue(json, ref position, context);
            SkipWhitespace(json, ref position);
            if (position != json.Length)
                throw Error(context, position, "unexpected text after the JSON value");
            return value;
        }

        private static object ReadValue(string json, ref int position, string context)
        {
            SkipWhitespace(json, ref position);
            if (position >= json.Length)
                throw Error(context, position, "unexpected end");

            char c = json[position];
            switch (c)
            {
                case '{': return ReadObject(json, ref position, context);
                case '[': return ReadArray(json, ref position, context);
                case '"': return ReadString(json, ref position, context);
                case 't': ReadLiteral(json, ref position, "true", context); return true;
                case 'f': ReadLiteral(json, ref position, "false", context); return false;
                case 'n': ReadLiteral(json, ref position, "null", context); return null;
                default:
                    if (c == '-' || char.IsDigit(c))
                        return ReadNumber(json, ref position, context);
                    throw Error(context, position, $"unexpected character '{c}'");
            }
        }

        private static IReadOnlyDictionary<string, object> ReadObject(string json, ref int position, string context)
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            position++;
            SkipWhitespace(json, ref position);
            if (position < json.Length && json[position] == '}')
            {
                position++;
                return result;
            }

            while (true)
            {
                SkipWhitespace(json, ref position);
                if (position >= json.Length || json[position] != '"')
                    throw Error(context, position, "expected a property name");
                string key = ReadString(json, ref position, context);
                SkipWhitespace(json, ref position);
                if (position >= json.Length || json[position] != ':')
                    throw Error(context, position, "expected ':'");
                position++;
                if (result.ContainsKey(key))
                    throw Error(context, position, $"duplicate property '{key}'");
                result.Add(key, ReadValue(json, ref position, context));
                SkipWhitespace(json, ref position);
                if (position < json.Length && json[position] == ',')
                {
                    position++;
                    continue;
                }

                if (position < json.Length && json[position] == '}')
                {
                    position++;
                    return result;
                }

                throw Error(context, position, "expected ',' or '}'");
            }
        }

        private static IReadOnlyList<object> ReadArray(string json, ref int position, string context)
        {
            var result = new List<object>();
            position++;
            SkipWhitespace(json, ref position);
            if (position < json.Length && json[position] == ']')
            {
                position++;
                return result.AsReadOnly();
            }

            while (true)
            {
                result.Add(ReadValue(json, ref position, context));
                SkipWhitespace(json, ref position);
                if (position < json.Length && json[position] == ',')
                {
                    position++;
                    continue;
                }

                if (position < json.Length && json[position] == ']')
                {
                    position++;
                    return result.AsReadOnly();
                }

                throw Error(context, position, "expected ',' or ']'");
            }
        }

        private static string ReadString(string json, ref int position, string context)
        {
            var builder = new StringBuilder();
            position++;
            while (position < json.Length)
            {
                char c = json[position++];
                if (c == '"')
                    return builder.ToString();
                if (c != '\\')
                {
                    builder.Append(c);
                    continue;
                }

                if (position >= json.Length)
                    break;
                char escape = json[position++];
                switch (escape)
                {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (position + 4 > json.Length ||
                            !int.TryParse(json.Substring(position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture,
                                out int code))
                            throw Error(context, position, "invalid unicode escape");
                        builder.Append((char)code);
                        position += 4;
                        break;
                    default:
                        throw Error(context, position, $"invalid escape '\\{escape}'");
                }
            }

            throw Error(context, position, "unterminated string");
        }

        private static Number ReadNumber(string json, ref int position, string context)
        {
            int start = position;
            if (json[position] == '-')
                position++;
            while (position < json.Length && (char.IsDigit(json[position]) || json[position] == '.' ||
                                              json[position] == 'e' || json[position] == 'E' ||
                                              json[position] == '+' || json[position] == '-'))
                position++;

            string text = json.Substring(start, position - start);
            if (!decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                throw Error(context, start, $"invalid number '{text}'");
            return new Number(text);
        }

        private static void ReadLiteral(string json, ref int position, string literal, string context)
        {
            if (string.CompareOrdinal(json, position, literal, 0, literal.Length) != 0)
                throw Error(context, position, $"expected '{literal}'");
            position += literal.Length;
        }

        private static void SkipWhitespace(string json, ref int position)
        {
            while (position < json.Length && char.IsWhiteSpace(json[position]))
                position++;
        }

        private static InvalidDataException Error(string context, int position, string message) =>
            new InvalidDataException($"{context}: invalid JSON at {position}: {message}.");
    }
}
