using System;
using Game.Presentation.Battle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace Game.Presentation
{
    [DefaultExecutionOrder(-900)]
    public sealed class SettingsOverlay : MonoBehaviour
    {
        static SettingsOverlay instance;
        static int closedFrame = -1;
        public static bool Blocked => (instance != null && instance.open) || Time.frameCount == closedFrame;
        public static bool English {get; private set;}
        public static float Music {get; private set;}
        public static float Effects {get; private set;}
        public static event Action LanguageChanged;
        float master, oldScale;
        bool open;
        RectTransform root, plate;
        readonly RectTransform[] fills = new RectTransform[3];
        readonly TextMeshProUGUI[] values = new TextMeshProUGUI[3], labels=new TextMeshProUGUI[10];
        int slider = -1;
        static readonly Color Gold = new Color32(236,180,83,255), Cream = new Color32(255,239,203,255),
            Dark = new Color32(32,20,20,255), Panel = new Color32(61,40,34,255);
        static readonly string[] Ko={"설 정","언어","전체 화면","전체 음량","배경 음악","효과음","언어 적용 범위 · 타이틀 및 설정","돌아가기    ESC","<   한국어   >"};
        static readonly string[] En={"SETTINGS","Language","Full screen","Master","Music","Effects","Language preview · Title and settings","Resume    ESC","<   English   >"};

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if(instance != null)return;
            var go = new GameObject("GameSettings");
            DontDestroyOnLoad(go);
            instance=go.AddComponent<SettingsOverlay>();
            go.AddComponent<KeywordTips>();
        }

        void Awake()
        {
            closedFrame=-1;
            English=PlayerPrefs.GetInt("circus.en",0)==1;
            master=PlayerPrefs.GetFloat("circus.master",1);
            Music=PlayerPrefs.GetFloat("circus.music",1);
            Effects=PlayerPrefs.GetFloat("circus.effects",1);
            AudioListener.volume=master;
            if(!Application.isEditor && PlayerPrefs.HasKey("circus.full"))
                Screen.fullScreen=PlayerPrefs.GetInt("circus.full")==1;
        }

        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
            rt.anchoredPosition=new Vector2(x,y);
            rt.sizeDelta=new Vector2(w,h);
            var img=rt.gameObject.AddComponent<Image>();
            img.color=color;img.raycastTarget=false;
            return rt;
        }

        TextMeshProUGUI Label(float x,float y,float w,int size,Color color,bool left=false)
        {
            var t=new GameObject("Label",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(plate,false);
            t.rectTransform.anchoredPosition=new Vector2(x,y);
            t.rectTransform.sizeDelta=new Vector2(w,56);
            t.color=color;t.fontSize=size;t.alignment=left?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center;
            t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;
            return t;
        }

        void Build()
        {
            var go=new GameObject("Settings",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            go.transform.SetParent(transform,false);
            var canvas=go.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=1800;
            var scaler=go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1000,1080);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            root=(RectTransform)go.transform;
            Box(root,"Shade",0,0,10000,10000,new Color(0,0,0,.75f));
            Box(root,"Edge",0,0,750,708,Gold);
            plate=Box(root,"Plate",0,0,744,702,Dark);
            Box(plate,"Header",0,284,720,106,new Color32(111,35,29,255));
            labels[0]=Label(0,286,500,40,Cream);
            labels[1]=Label(-190,175,240,27,Cream,true);
            labels[2]=Label(-190,95,240,27,Cream,true);
            Box(plate,"Language",146,175,324,60,Panel);
            labels[8]=Label(146,175,300,26,Gold);
            Box(plate,"Fullscreen",146,95,324,60,Panel);
            labels[9]=Label(146,95,300,26,Gold);
            for(int i=0;i<3;i++)
            {
                float y=8-72*i;
                labels[i+3]=Label(-190,y,240,26,Cream,true);
                var track=Box(plate,"Track",77,y,330,8,Panel);
                fills[i]=Box(track,"Fill",0,0,330,8,Gold);
                fills[i].anchorMin=fills[i].anchorMax=fills[i].pivot=new Vector2(0,.5f);
                var knob=Box(fills[i],"Knob",0,0,14,30,Cream);
                knob.anchorMin=knob.anchorMax=new Vector2(1,.5f);
                values[i]=Label(288,y,78,23,Gold);
            }
            labels[6]=Label(0,-208,680,21,Cream);
            Box(plate,"Resume",0,-282,620,68,Gold);
            labels[7]=Label(0,-282,500,27,Dark);
        }

        void Refresh()
        {
            for(int i=0;i<Ko.Length;i++)labels[i].text=English?En[i]:Ko[i];
            for(int i=0;i<3;i++)
            {
                float v=i==0?master:i==1?Music:Effects;
                fills[i].sizeDelta=new Vector2(v*330,8);
                values[i].text=Mathf.RoundToInt(v*100).ToString();
            }
        }

        void Update()
        {
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)
            {
                if(open){Close();return;}
                if(root==null)Build();
                open=true;oldScale=Time.timeScale;Time.timeScale=0;
                root.gameObject.SetActive(true);
                Refresh();
            }
            if(!open)return;
            labels[9].text=Screen.fullScreen?(English?"On":"켜짐"):(English?"Off":"꺼짐");
            var m=Mouse.current;if(m==null)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(plate,m.position.ReadValue(),null,out var p);
            if(m.leftButton.wasPressedThisFrame)
            {
                if(Mathf.Abs(p.x)<310 && Mathf.Abs(p.y+282)<34){Close();return;}
                if(Mathf.Abs(p.x-146)<162)
                {
                    if(Mathf.Abs(p.y-175)<30)
                    {
                        English=!English; PlayerPrefs.SetInt("circus.en",English?1:0);
                        Refresh(); LanguageChanged?.Invoke();
                    }
                    if(Mathf.Abs(p.y-95)<30)
                    {
                        bool enabledFull=!Screen.fullScreen;
                        PlayerPrefs.SetInt("circus.full",enabledFull?1:0);
                        Screen.fullScreen=enabledFull;
                    }
                }
                for(int i=0;i<3;i++)
                    if(Mathf.Abs(p.y-8+72*i)<25 && Mathf.Abs(p.x-77)<176)slider=i;
            }
            if(slider<0)return;
            float v=Mathf.Clamp01((p.x+88)/330f);
            if(slider==0)AudioListener.volume=master=v;
            if(slider==1)Music=v;
            if(slider==2)Effects=v;
            Refresh();
            if(!m.leftButton.isPressed)slider=-1;
        }

        void Close()
        {
            PlayerPrefs.SetFloat("circus.master",master);
            PlayerPrefs.SetFloat("circus.music",Music);
            PlayerPrefs.SetFloat("circus.effects",Effects);
            PlayerPrefs.Save();
            slider=-1;open=false;closedFrame=Time.frameCount;
            if(root!=null)root.gameObject.SetActive(false);
            Time.timeScale=oldScale;
        }

        void OnDestroy(){if(open)Close();if(instance==this)instance=null;}
    }
}