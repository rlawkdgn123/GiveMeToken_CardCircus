using System.Collections.Generic;
using System.IO;
using Game.Core.Combat;
using UnityEngine;

namespace Game.Data.Combat
{
    /// <summary>
    /// 카드 카탈로그(CARD_SET_1 6-3 형식, 기본 카드 포함 103장) 리소스 읽기. Resources에서 텍스트만 꺼내고,
    /// 파싱·검증은 Unity와 무관한 <see cref="CardJsonReader.ReadCatalog"/>가 맡는다.
    /// </summary>
    internal static class CardCatalogLoader
    {
        internal static IReadOnlyList<CardDefinition> LoadCards(string resourcePath)
        {
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
                throw new InvalidDataException($"Card catalog resource '{resourcePath}' was not found.");

            return CardJsonReader.ReadCatalog(asset.text, $"Card catalog '{resourcePath}'");
        }
    }
}
