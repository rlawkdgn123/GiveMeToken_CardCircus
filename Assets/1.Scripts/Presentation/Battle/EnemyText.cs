using Game.Core.Combat;
using Game.Presentation.Common;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 적 표시 이름. 문자열 표 키 enemy.{NameId}.name 로 조회(보스는 진입 순서 9행이 같은 NameId를 공유, N39)하고, 키가 없으면 ID 원문을 보이지 않고
    /// 「이름 미정」 표시(문자열 표 키 battle.enemy.unnamed)를 보인다. 누락이 눈에 띄되 내부 키는 노출하지 않는다.
    /// </summary>
    public static class EnemyText
    {
        public static string NameKey(string enemyId) => "enemy." + enemyId + ".name";

        public static string Name(EnemyDefinition enemy)
        {
            var name = UiText.Get(NameKey(enemy.NameId), string.Empty);
            return string.IsNullOrEmpty(name) ? UiText.Get("battle.enemy.unnamed", "(이름 미정)") : name;
        }
    }
}
