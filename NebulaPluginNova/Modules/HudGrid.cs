using Il2CppInterop.Runtime.Injection;
using Nebula.Behavior;
using Virial;

namespace Nebula.Modules;

public class HudGrid : MonoBehaviour
{
    static HudGrid()
    {
        ClassInjector.RegisterTypeInIl2Cpp<HudGrid>();
    }

    public List<Il2CppArgument<HudContent>>[] Contents = { new(), new() };
    private Transform ButtonsHolder = null!;
    private Transform StaticButtonsHolder = null!;

    public void Awake()
    {
        ContentsOccupyMultipleLines = [false, false];

        var bridge = AmongUsLLImpl.HudManagerBridge;

        var buttonParent = bridge.UseButtonParentTransform;
        var buttonParentObj = bridge.UseButtonParentObj;
        buttonParent.localPosition= Vector3.zero;
        buttonParent.name = "Buttons";
        GameObject.Destroy(buttonParentObj.GetComponent<GridArrange>());
        GameObject.Destroy(buttonParentObj.GetComponent<AspectPosition>());
        ButtonsHolder = buttonParent;
        StaticButtonsHolder = UnityHelper.CreateObject("StaticButtons", buttonParent.parent, new Vector3(0, 0, -90f)).transform;

        HudContent AddVanillaButtons(GameObject obj,int priority)
        {
            var content = obj.AddComponent<HudContent>();
            content.SetPriority(priority);
            content.ActiveFunc = () => obj.activeSelf && !AmongUsUtil.MapIsOpen;
            RegisterContentToRight(content);

            return content;
        }

        AddVanillaButtons(bridge.UseButtonObj,1000);
        AddVanillaButtons(bridge.PetButtonObj,1000);
        AddVanillaButtons(bridge.ImpostorVentButtonObj,997);
        AddVanillaButtons(bridge.ReportButtonObj,999);
        AddVanillaButtons(bridge.SabotageButtonObj, 998);
        AddVanillaButtons(bridge.KillButtonObj, -1).MarkAsKillButtonContent();
        

        //ベントボタンにクールダウンテキストを設定
        bridge.ImpostorVentButton.cooldownTimerText = GameObject.Instantiate(bridge.KillButton.cooldownTimerText, bridge.ImpostorVentButton.transform);
    }

    static public bool UseSmallerHud => ClientOption.GetValue(ClientOption.ClientOptionType.SmallHud) == 1;
    bool lastUseSmallerHud = false;

    public bool[] ContentsOccupyMultipleLines;

    private void UpdateHudSize()
    {
        lastUseSmallerHud = UseSmallerHud;
        Vector3 scale = lastUseSmallerHud ? new(0.72f, 0.72f, 1f) : new(1f, 1f, 1f);
        ButtonsHolder.transform.localScale = scale;
        StaticButtonsHolder.transform.localScale = scale;
    }
    private readonly List<HudLineIndent> lineIndents = [];

    public HudLineIndent AddLineIndent(bool isLeftSide, int row, int lines, float indent, Func<bool>? activeFunc = null)
    {
        var lineIndent = new HudLineIndent(isLeftSide, row, lines, indent, activeFunc);
        lineIndents.Add(lineIndent);
        return lineIndent;
    }

    public void LateUpdate()
    {
        if (UseSmallerHud != lastUseSmallerHud) UpdateHudSize();

        ContentsOccupyMultipleLines[0] = false;
        ContentsOccupyMultipleLines[1] = false;

        bool inMeetingOrExile = MeetingHud.Instance.AsBoolFast() || ExileController.Instance.AsBoolFast();

        for (int i = 0; i < 2; i++)
        {
            float GetIndent(int row)
            {
                if (inMeetingOrExile) return 0f;
                float indent = 0f;
                foreach (var lineIndent in lineIndents)
                {
                    if (lineIndent.IsLeftSide != (i == 0) || !lineIndent.IsActive) continue;
                    if (lineIndent.Row <= row && row < lineIndent.Row + lineIndent.Lines) indent = Math.Max(indent, lineIndent.Indent);
                }
                return indent;
            }

            for (int r = 1; r < 8 && !ContentsOccupyMultipleLines[i]; r++) if (GetIndent(r) > 0.01f) ContentsOccupyMultipleLines[i] = true;

            Contents[i].RemoveAll(c => !c.Value);

            Contents[i].Sort((c1, c2) => { 
                int num = c2.Value.Priority - c1.Value.Priority;
                if (num == 0) num = c1.Value.SubPriority - c2.Value.SubPriority;
                return num;
            });


            if (Contents[i].Count == 0) continue;

            bool killButtonPosArranged = false;

            int row = 0, column = 0;

            bool ShouldBeShown(HudContent c)
            {
                if (!c.IsActive) return false;
                if (inMeetingOrExile && (!c.ModGameObject(false).ActiveInHierarchy || !c.IsStaticContent)) return false; //会議中はstaticContents以外除外する
                return true;
            }
            for (int e = 0; e < Contents[i].Count; e++)
            {
                var c = Contents[i][e];

                if(!ShouldBeShown(c.Value)) continue;

                if (row > 0) ContentsOccupyMultipleLines[i] |= true;

                if (c.Value.ShouldBeInLastLine)
                {
                    void DoForRemains(Action<HudContent> action)
                    {
                        for (int k = e; k < Contents[i].Count; k++)
                        {
                            var cc = Contents[i][k];
                            if (ShouldBeShown(cc.Value)) action.Invoke(cc.Value);
                        }
                    }

                    //最後の行に全て圧縮して並べる
                    int numOfLastLineContents = 0;
                    DoForRemains(_ => numOfLastLineContents++);
                    if (numOfLastLineContents <= 3 - column)
                    {
                        DoForRemains(c =>
                        {
                            c.CurrentPos = new(column + GetIndent(row), row);
                            column++;
                        });
                    }
                    else if(numOfLastLineContents == 1)
                    {
                        //間違いなくいらないけど。
                        DoForRemains(c => c.CurrentPos = new(column + GetIndent(row), row));
                    } else
                    {
                        float widthSum = 3 - column - 1;
                        float div = numOfLastLineContents - 1;
                        if (widthSum < 0.1f) widthSum = Mathn.Min(div, 3) * 0.1f;
                        int index = 0;
                        DoForRemains(c =>
                        {
                            c.CurrentPos = new(column + GetIndent(row) + widthSum * (float)index / div , row);
                            index++;
                        });
                    }
                    break;
                }

                if (!killButtonPosArranged && c.Value.MarkedAsKillButtonContent)
                {
                    killButtonPosArranged = true;
                    c.Value.CurrentPos = new Vector2(GetIndent(1), 1);
                    continue;
                }

                c.Value.CurrentPos = new Vector2(column + GetIndent(row), row);

                if (column < 2 && !c.Value.OccupiesLine)
                    column++;
                else
                {
                    row++;
                    column = 0;
                    if (row == 1 && killButtonPosArranged) column = 1;
                }
            }
        }
    }

    public void RegisterContentToLeft(Il2CppArgument<HudContent> content) => RegisterContent(content, true);
    
    public void RegisterContentToRight(Il2CppArgument<HudContent> content) => RegisterContent(content, false);

    public void RegisterContent(Il2CppArgument<HudContent> content,bool toLeft)
    {
        Contents[toLeft ? 0 : 1].Add(content);
        content.Value.SetSide(toLeft);

        if (content.Value.IsStaticContent) content.Value.transform.SetParent(NebulaGameManager.Instance!.HudGrid.StaticButtonsHolder);
    }

    private int availableSubPriority = 0;
    public int AvailableSubPriority { get { return availableSubPriority++; } }
}

public class HudLineIndent
{
    public bool IsLeftSide { get; }
    public int Row { get; set; }
    public int Lines { get; set; }
    
    public float Indent { get; set; }
    private Func<bool>? activeFunc;
    public bool IsActive => activeFunc?.Invoke() ?? true;

    internal HudLineIndent(bool isLeftSide, int row, int lines, float indent, Func<bool>? activeFunc)
    {
        IsLeftSide = isLeftSide;
        Row = row;
        Lines = lines;
        Indent = indent;
        this.activeFunc = activeFunc;
    }
}

public class HudContent : MonoBehaviour
{
    static HudContent()
    {
        ClassInjector.RegisterTypeInIl2Cpp<HudContent>();
    }

    public VVector2 CurrentPos { get; set; }

    //Priorityの大きいものから配置される
    public int Priority { get => (OccupiesLine ? 20000 : onKillButtonPos ? 10000 : 0) + priority; }
    public int SubPriority => subPriority;
    private int priority;
    private int subPriority;
    private bool onKillButtonPos;
    private bool isLeftSide;
    private bool isDirty = true;
    public bool OccupiesLine = false;
    public bool IsStaticContent = false;
    private bool shouldBeInLastLine = false;
    public bool ShouldBeInLastLine { get => !OccupiesLine && shouldBeInLastLine; set => shouldBeInLastLine = value; }

    public Func<bool>? ActiveFunc = null;
    public bool IsActive => ActiveFunc?.Invoke() ?? gameObject.activeSelf;
    public bool IsLeftSide => isLeftSide;
    Virial.Compat.ModGameObject myTransform;

    private static float EdgeY => HudGrid.UseSmallerHud ? 
        -(3.0f / 0.72f - 0.65f) :
        -(3.0f - 0.7f);
    private static float EdgeX
    {
        get
        {
            int width = NebulaAPI.AmongUs.ScreenWidth;
            int height = NebulaAPI.AmongUs.ScreenHeight;

            var edge = HudGrid.UseSmallerHud ?
        (3.0f / 0.72f) * (float)width / (float)height - 0.67f :
        3.0f * (float)width / (float)height - 0.8f;
            //if (Input.GetKey(KeyCode.L)) edge += 5f;
            return edge;
        }
    }

    public VVector3 ToLocalPos
    {
        get
        {
            var pos = new VVector3((EdgeX - CurrentPos.x) * (isLeftSide ? -1 : 1), EdgeY + CurrentPos.y, CurrentPos.x * 0.05f);

#if PC
            var arrangement = ClientOption.AllOptions[ClientOption.ClientOptionType.ButtonArrangement].Value;
            if (!MeetingHud.Instance.AsBoolFast() && ((arrangement == 1 && isLeftSide) || arrangement == 2)) pos.y += 0.85f;
#endif

            return pos;
        }
    }
    public bool MarkedAsKillButtonContent => onKillButtonPos;
    public void MarkAsKillButtonContent(bool mark = true)
    {
        onKillButtonPos = mark;
    }
    public HudContent SetPriority(int priority)
    {
        this.priority = priority;
        return this;
    }
    public HudContent UpdateSubPriority()
    {
        this.subPriority = NebulaGameManager.Instance?.HudGrid.AvailableSubPriority ?? 0;
        return this;
    }

    public void SetSide(bool asLeftSide)
    {
        isLeftSide = asLeftSide;
    }

    public void OnDisable()
    {
        CurrentPos = new(-1,-1);
        isDirty = true;
    }

    public void Start()
    {
        CurrentPos = new(-1, -1);
        myTransform = this.ModGameObject(true);
    }

    public void LateUpdate()
    {
        if (CurrentPos.x < 0) return;
        if (isDirty)
        {
            myTransform.LocalPosition = ToLocalPos;
            isDirty = false;
        }
        else
        {
            var diff = ToLocalPos - myTransform.LocalPosition;
            myTransform.LocalPosition += (diff * FastMethods.GetDeltaTimeFast() * 5.2f);
        }
    }

    static public HudContent InstantiateContent(string name, bool isLeftSide = true, bool occupiesLine = false,bool asKillButtonContent = false, bool isStaticContent = false)
    {
        var obj = UnityHelper.CreateObject<HudContent>(name, AmongUsLLImpl.HudManagerBridge.KillButton.transform.parent, Vector3.zero);
        obj.OccupiesLine= occupiesLine;
        obj.MarkAsKillButtonContent(asKillButtonContent);
        obj.IsStaticContent = isStaticContent;

        NebulaGameManager.Instance?.HudGrid.RegisterContent(obj,isLeftSide);
        obj.UpdateSubPriority();

        return obj;
    }

    static public Transform InstantiateStretchContent(ILifespan lifespan, string name, bool isLeftSide, bool occupiesLine)
    {
        var holder = InstantiateContent(name, isLeftSide, occupiesLine, false, true);
        lifespan.BindGameObject(holder.gameObject);
        var adjust = UnityHelper.CreateObject<ScriptBehaviour>("Adjust", holder.transform, Vector3.zero);
        var adjustObj = adjust.ModGameObject();
        adjust.UpdateHandler += () =>
        {
            if (MeetingHud.Instance.AsBoolFast())
            {
                adjustObj.LocalScale = new(0.65f, 0.65f, 1f);
                adjustObj.LocalPosition = new(-0.45f, -0.37f, 0f);
            }
            else
            {
                adjustObj.LocalScale = VVector3.One;
                adjustObj.LocalPosition = VVector3.Zero;
            }
        };
        return adjust.transform;
    }
}
