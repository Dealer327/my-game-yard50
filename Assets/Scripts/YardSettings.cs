using UnityEngine;
using UnityEngine.InputSystem;

// Runs before both the demo menu and camera so Escape belongs to one screen only.
[DefaultExecutionOrder(-120)]
public sealed class YardSettings : MonoBehaviour
{
    const string Prefix = "Yard50.";
    YardWalker player;
    YardCamera orbit;
    YardAudio sounds;
    YardPerformance graphics;
    float previousScale;
    bool releasing;
    public bool IsOpen { get; private set; }
    public bool BlocksInput => IsOpen || releasing;
    static readonly Color Amber = new Color(1,.68f,.34f);
    static readonly Color Pale = new Color(.69f,.77f,.74f);
    static readonly Color Ink = new Color(.052f,.088f,.093f);
    GUIStyle label, title, centered, small;

    void Awake()
    {
        player = GetComponent<YardWalker>();
        orbit = player.view.GetComponent<YardCamera>();
        sounds = player.Sounds;
        bool Read(string key,bool fallback) => PlayerPrefs.GetInt(Prefix+key,fallback ? 1 : 0)!=0;
        player.MoveToPointer = Read("Facing",player.MoveToPointer);
        orbit.KeyboardOrbit = Read("Keys",false);
        orbit.miniature = Read("Mini",orbit.miniature);
        graphics = new YardPerformance(orbit);
        orbit.Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"Speed",1),.35f,2);
        sounds.Volume = PlayerPrefs.GetFloat(Prefix+"Sound",.75f);
        orbit.Frame();
    }

    public void Save()
    {
        PlayerPrefs.SetInt(Prefix+"Facing",player.MoveToPointer ? 1 : 0);
        PlayerPrefs.SetInt(Prefix+"Keys",orbit.KeyboardOrbit ? 1 : 0);
        PlayerPrefs.SetInt(Prefix+"Mini",orbit.miniature ? 1 : 0);
        graphics.Save();
        PlayerPrefs.SetFloat(Prefix+"Speed",orbit.Sensitivity);
        PlayerPrefs.SetFloat(Prefix+"Sound",sounds.Volume);
        PlayerPrefs.Save();
    }

    void Update()
    {
        if (Keyboard.current!=null && Keyboard.current.f3Key.wasPressedThisFrame)
        {
            graphics.ShowFps = !graphics.ShowFps;
            Save();
        }
        graphics.Tick();
        var mouse = Mouse.current;
        if (releasing)
        {
            releasing = mouse!=null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed);
            if (releasing) return;
        }
        if (player.Demo.IsOpen || Keyboard.current==null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (IsOpen) { Resume(); return; }
        previousScale = Time.timeScale;
        Time.timeScale = 0;
        IsOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Resume()
    {
        Save();
        IsOpen = false;
        releasing = true;
        Time.timeScale = previousScale;
        orbit.Frame();
    }

    void OnDisable()
    {
        if (IsOpen) Time.timeScale = previousScale;
        releasing = IsOpen = false;
    }

    void OnDestroy() => graphics?.Restore();

    static void Fill(Rect r, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r,Texture2D.whiteTexture);
        GUI.color = old;
    }

    bool Button(Rect r, string caption, bool selected=false)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        Fill(r,selected ? Amber : hover ? new Color(.24f,.32f,.32f) : new Color(.13f,.19f,.20f));
        centered.normal.textColor = selected ? Ink : Color.white;
        GUI.Label(r,caption,centered);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }

    bool Pair(int y, string name, string a, string b, bool first)
    {
        GUI.Label(new Rect(28,y,206,38),name,label);
        if (Button(new Rect(238,y,165,38),a,first)) first=true;
        if (Button(new Rect(409,y,165,38),b,!first)) first=false;
        return first;
    }

    float Slider(int y,string name,float value,float min,float max)
    {
        GUI.Label(new Rect(28,y,206,36),name,label);
        float next = GUI.HorizontalSlider(new Rect(238,y+4,263,28),value,min,max,GUIStyle.none,GUIStyle.none);
        float width = 263*Mathf.InverseLerp(min,max,next);
        Fill(new Rect(238,y+16,263,4),new Color(.22f,.31f,.31f));
        Fill(new Rect(238,y+16,width,4),Amber);
        Fill(new Rect(234+width,y+9,8,18),Color.white);
        centered.normal.textColor = Color.white;
        GUI.Label(new Rect(508,y,66,36),$"{Mathf.RoundToInt(next*100)}%",centered);
        return next;
    }

    void OnGUI()
    {
        if (!IsOpen)
        {
            if (graphics.ShowFps && Event.current.type==EventType.Repaint && !player.Demo.IsOpen)
            {
                Fill(new Rect(14,14,192,29),Ink);
                GUI.Label(new Rect(23,18,178,23),graphics.Stats);
            }
            return;
        }
        label ??= new GUIStyle(GUI.skin.label) { fontSize=17, alignment=TextAnchor.MiddleLeft, normal={textColor=Color.white} };
        title ??= new GUIStyle(label) { fontSize=29,fontStyle=FontStyle.Bold };
        centered ??= new GUIStyle(label) { fontSize=15, alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold };
        small ??= new GUIStyle(label) { fontSize=14,normal={textColor=Pale} };
        var matrix = GUI.matrix;
        Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.01f,.025f,.03f,.63f));
        float k = Mathf.Min(1.25f,Screen.width/646f,Screen.height/732f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-602*k)/2,(Screen.height-704*k)/2,0),
                                   Quaternion.identity,Vector3.one*k);
        Fill(new Rect(0,0,602,704),Ink);
        Fill(new Rect(0,0,602,4),Amber);
        GUI.Label(new Rect(28,18,310,43),"Настройки",title);
        GUI.Label(new Rect(400,24,195,31),"ПАУЗА    /    ДВОР  50 × 50",small);
        player.MoveToPointer = Pair(79,"Движение WASD","За прицелом","По камере",player.MoveToPointer);
        GUI.Label(new Rect(28,120,550,25),player.MoveToPointer ?
            "W ведёт к прицелу. A и D — шаг в сторону относительно героя." :
            "W ведёт вверх по экрану. Герой по-прежнему смотрит на прицел.",small);
        orbit.KeyboardOrbit = !Pair(155,"Поворот камеры","Мышь · ПКМ","Клавиши · Q / E",!orbit.KeyboardOrbit);
        GUI.Label(new Rect(28,196,550,25),orbit.KeyboardOrbit ?
            "Q / E — поворот, Page Up / Down — наклон. Колесо — масштаб." :
            "Зажми правую кнопку и двигай мышь. Колесо — масштаб.",small);
        orbit.Sensitivity = Slider(228,"Скорость поворота",orbit.Sensitivity,.35f,2);
        bool mini = Pair(276,"Ракурс · V","Миниатюра","Ближний",orbit.miniature);
        if (mini!=orbit.miniature) { orbit.miniature=mini; orbit.Frame(); }
        if (YardPerformance.Safe)
            GUI.Label(new Rect(28,326,546,38),"Щадящий запуск: экономия, 30 FPS, без теней и отражений.",label);
        else
        {
            GUI.Label(new Rect(28,326,205,38),"Графика",label);
            void Quality(int x,string text,YardPerformance.Detail level)
            {
                if (Button(new Rect(x,326,108,38),text,level==graphics.Quality) && level!=graphics.Quality)
                    graphics.SetQuality(level);
            }
            Quality(238,"Эконом",YardPerformance.Detail.Economy);
            Quality(352,"Баланс",YardPerformance.Detail.Balanced);
            Quality(466,"Высокая",YardPerformance.Detail.High);
            GUI.Label(new Rect(28,376,205,38),"Лимит FPS",label);
            if (Button(new Rect(238,376,108,38),"30",graphics.Limit==30)) graphics.SetLimit(30);
            if (Button(new Rect(352,376,108,38),"60",graphics.Limit==60)) graphics.SetLimit(60);
            if (Button(new Rect(466,376,108,38),"90",graphics.Limit==90)) graphics.SetLimit(90);
            orbit.puddleReflections = Pair(426,"Отражения в лужах","Вкл.","Выкл.",orbit.puddleReflections);
        }
        graphics.ShowFps = Pair(476,"Счётчик FPS · F3","Вкл.","Выкл.",graphics.ShowFps);
        sounds.Volume = Slider(526,"Общая громкость",sounds.Volume,0,1);
        Fill(new Rect(28,572,546,1),new Color(.21f,.29f,.29f));
        GUI.Label(new Rect(28,584,555,28),"Shift — бег      Пробел — прыжок / подъём      H — добавить зомби",small);
        if (Button(new Rect(28,630,324,47),"Продолжить",true)) Resume();
        if (Button(new Rect(364,630,210,47),"Выйти из игры"))
        {
            Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        GUI.matrix = matrix;
    }
}
