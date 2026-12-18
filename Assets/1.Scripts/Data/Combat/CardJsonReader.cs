using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Game.Core.Combat;
using Arr = System.Collections.Generic.IReadOnlyList<object>;
using Obj = System.Collections.Generic.IReadOnlyDictionary<string, object>;

namespace Game.Data.Combat
{
    /// <summary>
    /// 카드 JSON 형식 오류. 카드 id(<see cref="CardId"/>, 카탈로그 전체 오류면 null)와 JSON 안의 위치(<see cref="Location"/>,
    /// <c>cards[12].dice[1].effects[0].do[0].v</c>처럼 0부터 센 경로, JSON 문법 오류면 <c>line 3, column 7</c>)를 담는다.
    /// </summary>
    public sealed class CardDataException : FormatException
    {
        public string SourceName { get; }
        public string CardId { get; }
        public string Location { get; }

        public CardDataException(string source, string cardId, string location, string message, Exception inner = null)
            : base(Format(source, cardId, location, message), inner)
        {
            SourceName = source;
            CardId = cardId;
            Location = location;
        }

        private static string Format(string source, string cardId, string location, string message) =>
            cardId == null
                ? $"{source} at {location}: {message}"
                : $"{source} card '{cardId}' at {location}: {message}";
    }

    /// <summary>
    /// 카드 JSON(CARD_SET_1 6-3·6-4·6-5·6-6, SPEC 5절 산술 값 참조) 텍스트 → 카드 정의 목록. Unity와 무관해서 헤드리스 테스트가
    /// 파일 텍스트로 바로 부를 수 있다. 모르는 필드·값·옛 형식(<c>name</c>, <c>steps</c>, <c>hit</c>)은 <see cref="CardDataException"/>으로 막는다.
    /// </summary>
    public static class CardJsonReader
    {
        /// <summary>
        /// 카탈로그 텍스트(<c>{"cards":[…]}</c>)를 읽어 카드 정의를 파일 순서대로 돌려준다(기본 카드 포함).
        /// 카드 id 중복, 모델 검증(참조 가능한 주사위·대상 위치·재굴림 단계) 실패도 <see cref="CardDataException"/>이다.
        /// </summary>
        /// <param name="json">카탈로그 JSON 텍스트.</param>
        /// <param name="source">오류 메시지에 붙일 출처 이름(리소스 경로·파일 이름).</param>
        public static IReadOnlyList<CardDefinition> ReadCatalog(string json, string source = "Card catalog") =>
            new Reader(source ?? "Card catalog").ReadCatalog(json);

        private sealed class Reader
        {
            private readonly string source;
            private string cardId;

            public Reader(string source) => this.source = source;

            private CardDataException Fail(string path, string message, Exception inner = null) =>
                new CardDataException(source, cardId, path, message, inner);

            // 모델 팩터리가 던지는 인자 오류를 위치가 붙은 형식 오류로 바꾼다.
            private T Wrap<T>(string path, Func<T> create)
            {
                try
                {
                    return create();
                }
                catch (ArgumentException exception)
                {
                    throw Fail(path, exception.Message, exception);
                }
            }

            public IReadOnlyList<CardDefinition> ReadCatalog(string json)
            {
                object rootNode = JsonLite.Parse(json, source);
                var root = rootNode as Obj ?? throw Fail("$", "the root must be a JSON object.");
                Reject(root, "$", "cards");
                var nodes = ArrayOf(root, "cards", "$");
                if (nodes.Count == 0)
                    throw Fail("cards", "the card list is empty.");

                var cards = new List<CardDefinition>(nodes.Count);
                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int index = 0; index < nodes.Count; index++)
                {
                    cardId = null;
                    string path = $"cards[{index}]";
                    var node = nodes[index] as Obj ?? throw Fail(path, "every card must be an object.");
                    var card = ReadCard(node, path);
                    if (!ids.Add(card.Id))
                        throw Fail(path + ".id", "duplicate card ID.");
                    cards.Add(card);
                }

                cardId = null;
                return cards.AsReadOnly();
            }

            // ---- 카드·주사위·효과 ----

            private CardDefinition ReadCard(Obj card, string path)
            {
                // 오류 메시지에 카드 id가 붙도록 id부터 알아 둔다(다른 필드 오류보다 먼저).
                if (card.TryGetValue("id", out var idNode) && idNode is string knownId)
                    cardId = knownId;
                Reject(card, path, "id", "tier", "cost", "price", "removable", "dice");
                string id = Text(card, "id", path);
                if (string.IsNullOrWhiteSpace(id))
                    throw Fail(path + ".id", "'id' must not be empty.");
                cardId = id;

                CardTier tier;
                switch (Text(card, "tier", path))
                {
                    case "basic": tier = CardTier.Basic; break;
                    case "normal": tier = CardTier.Normal; break;
                    case "strong": tier = CardTier.Strong; break;
                    default: throw Fail(path + ".tier", "'tier' must be \"basic\", \"normal\" or \"strong\".");
                }

                int cost = Int(card, "cost", path);
                int? price = null;
                if (card.TryGetValue("price", out var priceNode) && priceNode != null)
                    price = IntOf(priceNode, path + ".price");
                if (tier == CardTier.Basic && price.HasValue)
                    throw Fail(path + ".price", "a basic card has no price (null).");
                if (tier != CardTier.Basic && !price.HasValue)
                    throw Fail(path + ".price", "a shop card needs a price.");
                bool removable = Flag(card, "removable", path);

                var diceNodes = ArrayOf(card, "dice", path);
                if (diceNodes.Count < 1 || diceNodes.Count > CardEvaluator.DiceCount)
                    throw Fail(path + ".dice", $"'dice' must have 1 to {CardEvaluator.DiceCount} entries.");
                var dice = new List<CardDie>(diceNodes.Count);
                for (int index = 0; index < diceNodes.Count; index++)
                {
                    string diePath = $"{path}.dice[{index}]";
                    var node = diceNodes[index] as Obj ?? throw Fail(diePath, "a die must be an object.");
                    dice.Add(ReadDie(node, index + 1, diePath));
                }

                return Wrap(path, () => new CardDefinition(id, tier, cost, price, removable, dice));
            }

            private CardDie ReadDie(Obj die, int number, string path)
            {
                Reject(die, path, "kind", "roll", "effects");
                CardDieKind kind;
                switch (Text(die, "kind", path))
                {
                    case "attack": kind = CardDieKind.Attack; break;
                    case "guard": kind = CardDieKind.Guard; break;
                    default: throw Fail(path + ".kind", "'kind' must be \"attack\" or \"guard\".");
                }

                var roll = CardRoll.Single;
                if (die.TryGetValue("roll", out var rollNode))
                    roll = ReadRoll(rollNode as Obj ?? throw Fail(path + ".roll", "'roll' must be an object."), path + ".roll");

                var effects = new List<CardEffect>();
                if (die.TryGetValue("effects", out var effectsNode))
                {
                    var list = effectsNode as Arr ?? throw Fail(path + ".effects", "'effects' must be an array.");
                    for (int index = 0; index < list.Count; index++)
                    {
                        string effectPath = $"{path}.effects[{index}]";
                        var node = list[index] as Obj ?? throw Fail(effectPath, "an effect must be an object.");
                        effects.Add(ReadEffect(node, effectPath));
                    }
                }

                return Wrap(path, () => new CardDie(number, kind, roll, effects));
            }

            private CardRoll ReadRoll(Obj roll, string path)
            {
                Reject(roll, path, "mode", "n");
                string mode = Text(roll, "mode", path);
                switch (mode)
                {
                    case "single":
                        if (roll.TryGetValue("n", out var single) && IntOf(single, path + ".n") != 1)
                            throw Fail(path + ".n", "a single roll has no 'n' (or 1).");
                        return CardRoll.Single;
                    case "maxOf":
                        return Wrap(path, () => CardRoll.MaxOf(Int(roll, "n", path)));
                    case "minOf":
                        return Wrap(path, () => CardRoll.MinOf(Int(roll, "n", path)));
                    default:
                        throw Fail(path + ".mode", "'mode' must be \"single\", \"maxOf\" or \"minOf\".");
                }
            }

            private CardEffect ReadEffect(Obj effect, string path)
            {
                Reject(effect, path, "phase", "if", "do", "else", "firstUseOnly");
                CardPhase phase;
                switch (Text(effect, "phase", path))
                {
                    case "before": phase = CardPhase.Before; break;
                    case "after": phase = CardPhase.After; break;
                    default: throw Fail(path + ".phase", "'phase' must be \"before\" or \"after\".");
                }

                CardCondition condition = null;
                if (effect.TryGetValue("if", out var ifNode))
                    condition = ReadCondition(ifNode, path + ".if");

                var doOps = ReadOps(effect, "do", path, required: true);
                var elseOps = ReadOps(effect, "else", path, required: false);
                bool first = effect.ContainsKey("firstUseOnly") && Flag(effect, "firstUseOnly", path);
                return Wrap(path, () => new CardEffect(phase, condition, doOps, elseOps, first));
            }

            private List<CardOp> ReadOps(Obj effect, string key, string path, bool required)
            {
                var ops = new List<CardOp>();
                if (!effect.TryGetValue(key, out var node))
                {
                    if (required)
                        throw Fail(path + "." + key, $"'{key}' is required.");
                    return ops;
                }

                var list = node as Arr ?? throw Fail($"{path}.{key}", $"'{key}' must be an array.");
                if (list.Count == 0)
                    throw Fail($"{path}.{key}", $"'{key}' must have at least one result.");
                for (int index = 0; index < list.Count; index++)
                    ops.Add(ReadOp(list[index], $"{path}.{key}[{index}]"));
                return ops;
            }

            // ---- 결과(6-6) ----

            private CardOp ReadOp(object node, string path)
            {
                var op = node as Obj ?? throw Fail(path, "a result must be an object.");
                string name = Text(op, "op", path);
                switch (name)
                {
                    case "add":
                    case "sub":
                    case "mul":
                    case "set":
                    {
                        Reject(op, path, "op", "to", "v");
                        var to = ReadTarget(Need(op, "to", path), path + ".to");
                        var v = ReadValue(Need(op, "v", path), path + ".v");
                        return Wrap(path, () => name == "add" ? CardOp.Add(to, v)
                            : name == "sub" ? CardOp.Sub(to, v)
                            : name == "mul" ? CardOp.Mul(to, v)
                            : CardOp.Set(to, v));
                    }
                    case "half":
                    {
                        Reject(op, path, "op", "to", "round");
                        return CardOp.Half(ReadTarget(Need(op, "to", path), path + ".to"), ReadRound(op, path));
                    }
                    case "extraDamage":
                    {
                        Reject(op, path, "op", "v");
                        return CardOp.ExtraDamage(ReadValue(Need(op, "v", path), path + ".v"));
                    }
                    case "extraBlock":
                    {
                        Reject(op, path, "op", "v");
                        return CardOp.ExtraBlock(ReadValue(Need(op, "v", path), path + ".v"));
                    }
                    case "randomDamage":
                    {
                        Reject(op, path, "op", "min", "max");
                        int min = Int(op, "min", path), max = Int(op, "max", path);
                        return Wrap(path, () => CardOp.RandomDamage(min, max));
                    }
                    case "halveBlock":
                    {
                        Reject(op, path, "op", "who", "round");
                        if (op.TryGetValue("who", out var who) && !Equals(who, "own"))
                            throw Fail(path + ".who", "'who' must be \"own\".");
                        return CardOp.HalveBlock(ReadRound(op, path));
                    }
                    case "spendBlock":
                    {
                        Reject(op, path, "op", "max", "addTo");
                        int max = Int(op, "max", path);
                        var to = ReadTarget(Need(op, "addTo", path), path + ".addTo");
                        return Wrap(path, () => CardOp.SpendBlock(max, to));
                    }
                    case "reroll":
                    {
                        Reject(op, path, "op", "max");
                        int max = Int(op, "max", path);
                        return Wrap(path, () => CardOp.Reroll(max));
                    }
                    case "reuse":
                    {
                        Reject(op, path, "op", "to", "times", "max");
                        var to = ReadTarget(Need(op, "to", path), path + ".to");
                        var times = ReadValue(Need(op, "times", path), path + ".times");
                        int max = Int(op, "max", path);
                        return Wrap(path, () => CardOp.Reuse(to, times, max));
                    }
                    default:
                        throw Fail(path + ".op", $"unknown result '{name}'.");
                }
            }

            private CardRound ReadRound(Obj node, string path)
            {
                switch (Text(node, "round", path))
                {
                    case "floor": return CardRound.Floor;
                    case "ceil": return CardRound.Ceil;
                    default: throw Fail(path + ".round", "'round' must be \"floor\" or \"ceil\".");
                }
            }

            // ---- 조건(6-5) ----

            private CardCondition ReadCondition(object node, string path)
            {
                var cond = node as Obj ?? throw Fail(path, "a condition must be an object.");
                string type = Text(cond, "t", path);
                switch (type)
                {
                    case "eq":
                    case "ne":
                    case "ge":
                    case "le":
                    case "gt":
                    case "lt":
                    {
                        Reject(cond, path, "t", "v", "w");
                        var left = ReadValue(Need(cond, "v", path), path + ".v");
                        var right = ReadValue(Need(cond, "w", path), path + ".w");
                        return Wrap(path, () =>
                            type == "eq" ? CardCondition.Eq(left, right)
                            : type == "ne" ? CardCondition.Ne(left, right)
                            : type == "ge" ? CardCondition.Ge(left, right)
                            : type == "le" ? CardCondition.Le(left, right)
                            : type == "gt" ? CardCondition.Gt(left, right)
                            : CardCondition.Lt(left, right));
                    }
                    case "odd":
                    case "even":
                    {
                        Reject(cond, path, "t", "v");
                        var value = ReadValue(Need(cond, "v", path), path + ".v");
                        return type == "odd" ? CardCondition.Odd(value) : CardCondition.Even(value);
                    }
                    case "mulOf":
                    {
                        Reject(cond, path, "t", "v", "n");
                        var value = ReadValue(Need(cond, "v", path), path + ".v");
                        int n = Int(cond, "n", path);
                        return Wrap(path, () => CardCondition.MulOf(value, n));
                    }
                    case "faces":
                        return ReadFaces(cond, path);
                    case "all":
                    case "any":
                    {
                        Reject(cond, path, "t", "of");
                        var children = ConditionList(Need(cond, "of", path), path + ".of");
                        return Wrap(path, () => type == "all"
                            ? CardCondition.All(children.ToArray())
                            : CardCondition.Any(children.ToArray()));
                    }
                    case "not":
                    {
                        Reject(cond, path, "t", "of");
                        return CardCondition.Not(ReadCondition(Need(cond, "of", path), path + ".of"));
                    }
                    case "distinctValues":
                    {
                        Reject(cond, path, "t", "v");
                        var values = ValueList(Need(cond, "v", path), path + ".v");
                        return Wrap(path, () => CardCondition.DistinctValues(values.ToArray()));
                    }
                    default:
                        throw Fail(path + ".t", $"unknown condition '{type}'.");
                }
            }

            private CardCondition ReadFaces(Obj cond, string path)
            {
                Reject(cond, path, "t", "die", "test", "set");
                CardFaceTest test;
                switch (Text(cond, "test", path))
                {
                    case "distinct": test = CardFaceTest.Distinct; break;
                    case "same": test = CardFaceTest.Same; break;
                    case "set": test = CardFaceTest.Set; break;
                    default: throw Fail(path + ".test", "'test' must be \"distinct\", \"same\" or \"set\".");
                }

                List<int> set = null;
                if (cond.TryGetValue("set", out var setNode))
                    set = IntList(setNode, path + ".set");
                if (test == CardFaceTest.Set && set == null)
                    throw Fail(path + ".set", "a 'set' face test needs the 'set' list.");
                if (test != CardFaceTest.Set && set != null)
                    throw Fail(path + ".set", "only a 'set' face test takes a 'set' list.");

                var dieNode = Need(cond, "die", path);
                if (Equals(dieNode, "all"))
                    return Wrap(path, () => CardCondition.AllFaces(test, set));
                var die = ReadDieRef(dieNode, path + ".die");
                return Wrap(path, () => CardCondition.Faces(die, test, set));
            }

            private List<CardCondition> ConditionList(object node, string path)
            {
                var list = node as Arr ?? throw Fail(path, "must be an array of conditions.");
                var result = new List<CardCondition>(list.Count);
                for (int index = 0; index < list.Count; index++)
                    result.Add(ReadCondition(list[index], $"{path}[{index}]"));
                return result;
            }

            // ---- 값 참조(6-4 + SPEC 5절) ----

            private CardValue ReadValue(object node, string path)
            {
                if (node is JsonLite.Number)
                    return Wrap(path, () => CardValue.Const(IntOf(node, path)));

                var value = node as Obj ?? throw Fail(path, "a value must be a number or an object.");
                if (value.Count == 0)
                    throw Fail(path, "an empty value object.");

                if (value.ContainsKey("half"))
                {
                    Reject(value, path, "half", "round");
                    var inner = ReadValue(value["half"], path + ".half");
                    return CardValue.Half(inner, ReadRound(value, path));
                }

                if (value.Count != 1)
                    throw Fail(path, "a value object has exactly one reference key.");
                string key = value.Keys.First();
                object arg = value[key];
                string at = $"{path}.{key}";
                switch (key)
                {
                    case "cur": return CardValue.Cur(ReadDieRef(arg, at));
                    case "orig": return CardValue.Orig(ReadDieRef(arg, at));
                    case "faceMax": return CardValue.FaceMax(ReadDieRef(arg, at));
                    case "faceMin": return CardValue.FaceMin(ReadDieRef(arg, at));
                    case "faceSpread": return CardValue.FaceSpread(ReadDieRef(arg, at));
                    case "minCur":
                    {
                        var dice = IntList(arg, at);
                        return Wrap(at, () => CardValue.MinCur(dice.ToArray()));
                    }
                    case "sumOrig":
                    {
                        var dice = IntList(arg, at);
                        return Wrap(at, () => CardValue.SumOrig(dice.ToArray()));
                    }
                    case "lostSum":
                    {
                        var dice = IntList(arg, at);
                        return Wrap(at, () => CardValue.LostSum(dice.ToArray()));
                    }
                    case "countCur":
                    {
                        var count = arg as Obj ?? throw Fail(at, "'countCur' must be an object with dice and eq.");
                        Reject(count, at, "dice", "eq");
                        var dice = IntList(Need(count, "dice", at), at + ".dice");
                        int eq = Int(count, "eq", at);
                        return Wrap(at, () => CardValue.CountCur(dice, eq));
                    }
                    case "countBelowSelf":
                        if (!Equals(arg, "before"))
                            throw Fail(at, "'countBelowSelf' must be \"before\".");
                        return CardValue.CountBelowSelf();
                    case "absDiff":
                    {
                        var pair = ValueList(arg, at);
                        if (pair.Count != 2)
                            throw Fail(at, "'absDiff' takes exactly two values.");
                        return CardValue.AbsDiff(pair[0], pair[1]);
                    }
                    case "block":
                        if (Equals(arg, "own")) return CardValue.Block(CardBlockSide.Own);
                        if (Equals(arg, "opponent")) return CardValue.Block(CardBlockSide.Opponent);
                        throw Fail(at, "'block' must be \"own\" or \"opponent\".");
                    case "blockedThisCard":
                        if (!Equals(arg, true))
                            throw Fail(at, "'blockedThisCard' must be true.");
                        return CardValue.BlockedThisCard();
                    case "unblockedThisDie":
                        if (!Equals(arg, true))
                            throw Fail(at, "'unblockedThisDie' must be true.");
                        return CardValue.UnblockedThisDie();
                    case "add":
                    {
                        var operands = ValueList(arg, at);
                        return Wrap(at, () => CardValue.Add(operands.ToArray()));
                    }
                    case "mul":
                    {
                        var operands = ValueList(arg, at);
                        return Wrap(at, () => CardValue.Mul(operands.ToArray()));
                    }
                    case "sub":
                    {
                        var pair = ValueList(arg, at);
                        if (pair.Count != 2)
                            throw Fail(at, "'sub' takes exactly two values.");
                        return CardValue.Sub(pair[0], pair[1]);
                    }
                    default:
                        throw Fail(path, $"unknown value reference '{key}'.");
                }
            }

            private List<CardValue> ValueList(object node, string path)
            {
                var list = node as Arr ?? throw Fail(path, "must be an array of values.");
                var result = new List<CardValue>(list.Count);
                for (int index = 0; index < list.Count; index++)
                    result.Add(ReadValue(list[index], $"{path}[{index}]"));
                return result;
            }

            private List<int> IntList(object node, string path)
            {
                var list = node as Arr ?? throw Fail(path, "must be an array of integers.");
                var result = new List<int>(list.Count);
                for (int index = 0; index < list.Count; index++)
                    result.Add(IntOf(list[index], $"{path}[{index}]"));
                return result;
            }

            private CardDieRef ReadDieRef(object node, string path)
            {
                if (Equals(node, "self")) return CardDieRef.Self;
                if (Equals(node, "prev")) return CardDieRef.Prev;
                if (node is JsonLite.Number)
                {
                    int number = IntOf(node, path);
                    return Wrap(path, () => CardDieRef.Die(number));
                }

                throw Fail(path, "a die must be \"self\", \"prev\" or a die number 1 to 4.");
            }

            private CardTarget ReadTarget(object node, string path)
            {
                switch (node as string)
                {
                    case "self": return CardTarget.Self;
                    case "next": return CardTarget.Next;
                    case "nextTwo": return CardTarget.NextTwo;
                    case "last": return CardTarget.Last;
                }

                if (node is JsonLite.Number)
                {
                    int number = IntOf(node, path);
                    return Wrap(path, () => CardTarget.Die(number));
                }

                throw Fail(path, "a target must be \"self\", \"next\", \"nextTwo\", \"last\" or a die number 1 to 4.");
            }

            // ---- JSON 필드 읽기 ----

            private void Reject(Obj node, string path, params string[] allowed)
            {
                foreach (var key in node.Keys)
                {
                    if (Array.IndexOf(allowed, key) < 0)
                        throw Fail($"{path}.{key}", $"unknown field '{key}' (allowed: {string.Join(", ", allowed)}).");
                }
            }

            private object Need(Obj node, string key, string path) =>
                node.TryGetValue(key, out var value) && value != null
                    ? value
                    : throw Fail($"{path}.{key}", $"'{key}' is required.");

            private string Text(Obj node, string key, string path) =>
                Need(node, key, path) as string ?? throw Fail($"{path}.{key}", $"'{key}' must be a string.");

            private int Int(Obj node, string key, string path) => IntOf(Need(node, key, path), $"{path}.{key}");

            private bool Flag(Obj node, string key, string path)
            {
                var value = Need(node, key, path);
                return value is bool flag ? flag : throw Fail($"{path}.{key}", $"'{key}' must be true or false.");
            }

            private Arr ArrayOf(Obj node, string key, string path) =>
                Need(node, key, path) as Arr ?? throw Fail($"{path}.{key}", $"'{key}' must be an array.");

            private int IntOf(object node, string path)
            {
                if (!(node is JsonLite.Number number) ||
                    !int.TryParse(number.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed))
                    throw Fail(path, "must be an integer.");
                return parsed;
            }
        }
    }

    /// <summary>
    /// 최소 JSON 리더. 객체 → IReadOnlyDictionary, 배열 → IReadOnlyList, 문자열 → string, 숫자 → Number(원문),
    /// true/false → bool, null → null. 숫자를 원문으로 두어 소수·지수 표기를 정수 자리에서 정확히 거절한다.
    /// 문법 오류는 줄·열이 붙은 <see cref="CardDataException"/>이다.
    /// </summary>
    internal static class JsonLite
    {
        internal sealed class Number
        {
            public string Text { get; }
            public Number(string text) => Text = text;
            public override string ToString() => Text;
        }

        private sealed class SyntaxError : Exception
        {
            public int Position { get; }
            public SyntaxError(int position, string message) : base(message) => Position = position;
        }

        internal static object Parse(string json, string context)
        {
            if (json == null)
                throw new CardDataException(context, null, "line 1, column 1", "no JSON text.");

            try
            {
                int position = 0;
                object value = ReadValue(json, ref position);
                SkipWhitespace(json, ref position);
                if (position != json.Length)
                    throw new SyntaxError(position, "unexpected text after the JSON value");
                return value;
            }
            catch (SyntaxError error)
            {
                int line = 1, column = 1;
                for (int index = 0; index < error.Position && index < json.Length; index++)
                {
                    if (json[index] == '\n')
                    {
                        line++;
                        column = 1;
                    }
                    else
                    {
                        column++;
                    }
                }

                throw new CardDataException(context, null, $"line {line}, column {column}", "invalid JSON: " + error.Message + ".");
            }
        }

        private static object ReadValue(string json, ref int position)
        {
            SkipWhitespace(json, ref position);
            if (position >= json.Length)
                throw Error(position, "unexpected end");

            char c = json[position];
            switch (c)
            {
                case '{': return ReadObject(json, ref position);
                case '[': return ReadArray(json, ref position);
                case '"': return ReadString(json, ref position);
                case 't': ReadLiteral(json, ref position, "true"); return true;
                case 'f': ReadLiteral(json, ref position, "false"); return false;
                case 'n': ReadLiteral(json, ref position, "null"); return null;
                default:
                    if (c == '-' || char.IsDigit(c))
                        return ReadNumber(json, ref position);
                    throw Error(position, $"unexpected character '{c}'");
            }
        }

        private static IReadOnlyDictionary<string, object> ReadObject(string json, ref int position)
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
                    throw Error(position, "expected a property name");
                int keyPosition = position;
                string key = ReadString(json, ref position);
                SkipWhitespace(json, ref position);
                if (position >= json.Length || json[position] != ':')
                    throw Error(position, "expected ':'");
                position++;
                if (result.ContainsKey(key))
                    throw Error(keyPosition, $"duplicate property '{key}'");
                result.Add(key, ReadValue(json, ref position));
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

                throw Error(position, "expected ',' or '}'");
            }
        }

        private static IReadOnlyList<object> ReadArray(string json, ref int position)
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
                result.Add(ReadValue(json, ref position));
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

                throw Error(position, "expected ',' or ']'");
            }
        }

        private static string ReadString(string json, ref int position)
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
                            throw Error(position, "invalid unicode escape");
                        builder.Append((char)code);
                        position += 4;
                        break;
                    default:
                        throw Error(position, $"invalid escape '\\{escape}'");
                }
            }

            throw Error(position, "unterminated string");
        }

        private static Number ReadNumber(string json, ref int position)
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
                throw Error(start, $"invalid number '{text}'");
            return new Number(text);
        }

        private static void ReadLiteral(string json, ref int position, string literal)
        {
            if (string.CompareOrdinal(json, position, literal, 0, literal.Length) != 0)
                throw Error(position, $"expected '{literal}'");
            position += literal.Length;
        }

        private static void SkipWhitespace(string json, ref int position)
        {
            while (position < json.Length && char.IsWhiteSpace(json[position]))
                position++;
        }

        private static SyntaxError Error(int position, string message) => new SyntaxError(position, message);
    }
}
