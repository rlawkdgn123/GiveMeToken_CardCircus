using System.Collections.Generic;
using Game.Core.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Battle
{
    public sealed class KeywordAnchor : MonoBehaviour
    {
        public CardDefinition Card;
        public Collider Preview;
    }

    public sealed class KeywordTips : MonoBehaviour
    {
        static readonly (string word,string tip)[] glossary={
            ("정착","뽑을 때 표시된 만큼 보존을 얻습니다."),
            ("보존","손패 교체 때 버리지 않고 수치를 1 줄입니다."),
            ("잔향","손패 교체로 버려질 때 왼쪽부터 발동합니다."),
            ("기세","전투 중 쌓아 효과에 씁니다. 최대 20입니다."),
            ("행운","다음 굴림을 최댓값으로 고정하고 1 줄어듭니다."),
            ("불운","다음 굴림을 최솟값으로 고정하고 1 줄어듭니다."),
            ("출혈","굴릴 때마다 수치만큼 피해를 받고 1 줄어듭니다. 마지막 1칩은 남습니다."),
            ("깊은 상처","행동 시작 시 출혈을 더하고 일부를 관통 피해로 바꿉니다."),
            ("방벽","적 행동이 끝나도 수치만큼 남은 방어도를 유지합니다."),
            ("반격","타격을 받을 때마다 피해를 돌려주고 수치가 절반이 됩니다."),
            ("저주","상대에게 쌓입니다. 발현하면 전부 소모해 그만큼 피해를 줍니다."),
            ("예열","다음에 낼 카드의 모든 주사위 결과를 높입니다."),
            ("약화","행동이 끝날 때까지 주사위 결과를 낮춥니다."),
            ("절약","다음 카드의 사용 비용을 줄입니다. 최소 0칩입니다."),
            ("과소비","이번 행동이 끝날 때까지 카드 사용 비용이 늘어납니다."),
            ("봉인","행동이 끝날 때까지 해당 주사위를 건너뜁니다."),
            ("회복","표시된 만큼 칩을 되찾습니다. 비용은 먼저 냅니다."),
            ("재굴림","다시 굴려 마지막 결과만 사용합니다."),
            ("재사용","이 주사위를 다시 굴리고 결과를 한 번 더 적용합니다."),
            ("지연","적이 행동하기까지 남은 카드 수를 늘립니다."),
            ("귀환","사용한 카드를 뽑을 더미에 섞습니다."),
            ("관통","상대 방어도를 무시하고 직접 피해를 줍니다."),
            ("소멸","사용 후 이번 전투에서 제외됩니다."),
            ("누적","이 카드가 손패 교체를 견딘 횟수입니다."),
            ("잔여","카드를 낼 때 남아 있던 보존 수치입니다.")
        };
        public static void Bind(GameObject go,CardDefinition card)
        {
            if(card==null || string.IsNullOrEmpty(card.DraftText))return;
            (go.GetComponent<KeywordAnchor>()??go.AddComponent<KeywordAnchor>()).Card=card;
        }

        readonly List<HoverInfoPanel> tips = new();
        Collider last;
        Camera cam;
        int count;
        float since;
        void Clear()
        {
            for(int i=0;i<count;i++)tips[i].Hide();
            count=0;last=null;
        }
        void LateUpdate()
        {
            var mouse=Mouse.current;
            if (SettingsOverlay.Blocked || mouse==null || mouse.leftButton.isPressed){Clear();return;}
            if(cam==null||!cam.isActiveAndEnabled)cam=Camera.main??FindAnyObjectByType<Camera>();
            if(cam==null||!Physics.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()),out var hit,200f))
            {Clear();return;}
            var source=hit.collider.GetComponentInParent<KeywordAnchor>();
            if(source==null){Clear();return;}
            if(last!=hit.collider)
            {
                Clear();last=hit.collider;since=Time.unscaledTime;
                return;
            }
            if(Time.unscaledTime-since<.18f)return;
            if(count==0)
            {
                string body=source.Card.DraftText;
                foreach(var entry in glossary)
                {
                    if(!body.Contains(entry.word)) continue;
                    if(tips.Count<=count)tips.Add(HoverInfoPanel.Create(transform));
                    tips[count++].Show("<b><color=#FFD27A>"+entry.word+"</color></b>\n"+entry.tip,
                        new Rect(),HoverInfoPanel.Side.Above);
                }
            }
            var bounds=source.Preview!=null && source.Preview.gameObject.activeInHierarchy
                ? source.Preview.bounds : last.bounds;
            float left=Screen.width,right=0,top=0,height=0,width=0;
            for(int i=0;i<8;i++)
            {
                var p=cam.WorldToScreenPoint(bounds.center+Vector3.Scale(bounds.extents,
                    new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                left=Mathf.Min(left,p.x);right=Mathf.Max(right,p.x);top=Mathf.Max(top,p.y);
            }
            for(int i=0;i<count;i++){height+=tips[i].Size.y+7;width=Mathf.Max(width,tips[i].Size.x);}
            float scale=1080f/Mathf.Max(1,Screen.height);
            float available=Screen.width*scale;
            float x=right*scale+14;
            if(x+width>available-18)x=left*scale-14-width;
            x=Mathf.Clamp(x,18,Mathf.Max(18,available-width-18));
            float y=Mathf.Clamp(top*scale,height+18,1062);
            for(int i=0;i<count;i++)
            {
                y-=tips[i].Size.y;
                tips[i].PlaceAt(x,y);
                y-=7;
            }
        }
    }
}
