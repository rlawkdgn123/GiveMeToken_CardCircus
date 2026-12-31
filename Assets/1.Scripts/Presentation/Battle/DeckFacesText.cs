using System.Collections.Generic;
using System.Linq;
using Game.Presentation.Common;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 적 덱 행의 주사위 면을 최대 두 줄로 적는다. 면이 같은 주사위는 「1·3번 0/1/2/…」처럼 묶는다(값은 덱 정의 그대로).
    /// 두 자리 눈 네 개를 따로 적으면 간판 폭을 넘기 때문이다. 묶음이 셋 이상이면 한 줄에 둘씩 적는다.
    /// </summary>
    public static class DeckFacesText
    {
        public const int MaxLines = 2;

        public static IReadOnlyList<string> Lines(IReadOnlyList<IReadOnlyList<int>> diceFaces)
        {
            var groups = Enumerable.Range(0, diceFaces.Count)
                .GroupBy(die => string.Join("/", diceFaces[die]))
                .Select(group => UiText.Format("battle.enemy.dieFaces", "{0}번 {1}",
                    string.Join("·", group.Select(die => BigNumberFormat.ToText(die + 1))), group.Key))
                .ToArray();
            var perLine = groups.Length <= MaxLines ? 1 : (groups.Length + MaxLines - 1) / MaxLines;
            return Enumerable.Range(0, (groups.Length + perLine - 1) / perLine)
                .Select(line => string.Join(" · ", groups.Skip(line * perLine).Take(perLine)))
                .ToArray();
        }
    }
}
