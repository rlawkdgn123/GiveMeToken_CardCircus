using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 그림이 들어갈 자리. 이 오브젝트가 슬롯 부모이고, 그림(임시 생성물 또는 실제 프리팹)은 자식 Content 아래에 붙는다.
    /// 반응 연출(호흡, 흔들림, 플래시)은 이 부모의 트랜스폼과 틴트에만 걸어서 내용이 바뀌어도 동작하게 한다(A-1).
    /// 숫자·글자는 슬롯 안에 굽지 않고 별도 텍스트 오브젝트로 올린다.
    /// </summary>
    public sealed class ArtSlot : MonoBehaviour
    {
        [SerializeField] private string key;

        public string Key => key;
        /// <summary>현재 채워진 내용의 루트(없으면 null).</summary>
        public GameObject Content { get; private set; }
        /// <summary>슬롯을 채운 방식. 검수와 교체 확인용.</summary>
        public ArtFillKind FillKind { get; private set; }

        /// <summary>슬롯 키를 정한다. 코드로 만드는 임시 화면은 만들 때 한 번 부른다.</summary>
        public void Bind(string slotKey)
        {
            key = slotKey;
        }

        public void SetContent(GameObject content, ArtFillKind kind)
        {
            Clear();
            Content = content;
            FillKind = kind;
            if (content != null)
            {
                content.transform.SetParent(transform, false);
            }
        }

        public void Clear()
        {
            if (Content != null)
            {
                if (Application.isPlaying) Destroy(Content);
                else DestroyImmediate(Content);
            }

            Content = null;
            FillKind = ArtFillKind.Empty;
        }
    }

    public enum ArtFillKind
    {
        Empty,
        /// <summary>코드로 만든 임시 표현.</summary>
        Placeholder,
        /// <summary>카탈로그에 등록된 실제 그림(프리팹·스프라이트).</summary>
        Authored,
        /// <summary>등록도 임시 생성기도 없어 표시용 상자로 채움(누락 확인용).</summary>
        Missing
    }
}
