using Virial.Game;
using Virial.Utilities;

namespace Nebula.Player;


public abstract class TimeLimitedModulator
{
    public float Timer { get; private set; }
    public float MaxTime { get; private set; }
    public bool CanPassMeeting { get; private set; }
    public int Priority { get; private set; }
    public string DuplicateTag { get; private set; }
    public bool IsPermanent => Timer > 10000f;

    public abstract bool CanBeAware { get; }

    /// <summary>
    /// このモジュレータが与える効果の良し悪しです。Positive、Negative、Neutralのいずれかを返します。
    /// </summary>
    public abstract PlayerAttributeValence ActualValence { get; }

    /// <summary>
    /// 正の効果を与えるモジュレータかどうか。
    /// </summary>
    public bool IsPositive => ActualValence == PlayerAttributeValence.Positive;

    /// <summary>
    /// 負の効果を与えるモジュレータかどうか。
    /// </summary>
    public bool IsNegative => ActualValence == PlayerAttributeValence.Negative;

    /// <summary>
    /// 効果の良し悪しと倍率から、実際の効果の良し悪しを判定します。
    /// </summary>
    static protected PlayerAttributeValence ResolveValence(PlayerAttributeValence valence, float ratio) => valence switch
    {
        PlayerAttributeValence.FollowRatio => ratio > 1f ? PlayerAttributeValence.Positive : ratio < 1f ? PlayerAttributeValence.Negative : PlayerAttributeValence.Neutral,
        PlayerAttributeValence.InvertRatio => ratio < 1f ? PlayerAttributeValence.Positive : ratio > 1f ? PlayerAttributeValence.Negative : PlayerAttributeValence.Neutral,
        _ => valence
    };

    /// <summary>
    /// 指定の効果を持っているかどうか調べます。
    /// </summary>
    /// <param name="attribute">効果</param>
    /// <returns></returns>
    abstract public bool HasAttribute(IPlayerAttribute attribute);

    /// <summary>
    /// カテゴリ上の、目に見える形で指定の効果を持っているかどうか調べます。
    /// </summary>
    /// <param name="attribute">効果</param>
    /// <param name="watcher">視点</param>
    /// <returns></returns>
    virtual public bool HasCategorizedAttribute(IPlayerAttribute attribute, GamePlayer watcher) => CanBeAware && HasAttribute(attribute);

    public void Update(float deltaTime)
    {
        if (Timer < 9999f) Timer -= deltaTime;
    }

    public void OnMeetingStart()
    {
        if (!CanPassMeeting) Timer = -1f;
    }

    public bool IsBroken => Timer < 0f;

    public TimeLimitedModulator(float timer, bool canPassMeeting, int priority, string? duplicateTag)
    {
        this.MaxTime = this.Timer = timer;
        this.CanPassMeeting = canPassMeeting;
        this.Priority = priority;
        this.DuplicateTag = duplicateTag ?? "";
    }
}

public class AttributeModulator : TimeLimitedModulator
{
    public IPlayerAttribute Attribute;
    public override bool CanBeAware => canBeAware;
    private bool canBeAware;

    public AttributeModulator(IPlayerAttribute attribute, float timer, bool canPassMeeting, int priority, string? duplicateTag = null, bool canBeAware = true) : base(timer, canPassMeeting, priority, duplicateTag)
    {
        Attribute = attribute;
        this.canBeAware = canBeAware;
    }

    public override bool HasAttribute(IPlayerAttribute attribute) => Attribute == attribute;
    //倍率を持たないモジュレータは、倍率1として扱う。
    public override PlayerAttributeValence ActualValence => ResolveValence(Attribute.Valence, 1f);
    public override bool HasCategorizedAttribute(IPlayerAttribute attribute, GamePlayer watcher) => Attribute.CategorizedAttribute == attribute && Attribute.CanCognize(watcher) && canBeAware;
}

public class SizeModulator : AttributeModulator
{
    public VVector2 Size;
    public bool Smooth;

    public SizeModulator(VVector2 size, float timer, bool canPassMeeting, int priority, string? duplicateTag = null, bool canBeAware = true, bool smooth = true) : base(PlayerAttributes.Size, timer, canPassMeeting, priority, duplicateTag, canBeAware)
    {
        Size = size;
        Smooth = smooth;
    }

    public override PlayerAttributeValence ActualValence => ResolveValence(Attribute.Valence, Size.x * Size.y);
}

public class FloatModulator : AttributeModulator
{
    public float Num;

    public FloatModulator(IPlayerAttribute attribute, float num, float timer, bool canPassMeeting, int priority, string? duplicateTag = null, bool canBeAware = true) : base(attribute, timer, canPassMeeting, priority, duplicateTag, canBeAware)
    {
        Num = num;
    }

    public override PlayerAttributeValence ActualValence => ResolveValence(Attribute.Valence, Num);
}

public class ColorModulator : AttributeModulator
{
    public float R;
    public float G;
    public float B;
    public bool Smooth;

    public ColorModulator(float r, float g, float b, float timer, bool canPassMeeting, int priority, string? duplicateTag = null, bool canBeAware = true, bool smooth = true) : base(smooth ? PlayerAttributes.ColorMultiplier : PlayerAttributes.ColorMultiplierImmediately, timer, canPassMeeting, priority, duplicateTag, canBeAware)
    {
        R = r;
        G = g;
        B = b;
        Smooth = smooth;
    }
}

public class SpeedModulator : TimeLimitedModulator
{
    internal class MatrixModifier
    {
        SpeedModulator Modulator;
        public MatrixModifier(SpeedModulator modulator)
        {
            this.Modulator = modulator;
        }

        public void SetDirection(Vector4 dir)
        {
            Modulator.DirectionalNum = dir;
            Modulator.AbsDirectionalNum = new(new VVector2(dir.x, dir.y).Magnitude, new VVector2(dir.z, dir.w).Magnitude);
        }
    }

    public float Num { get; private set; }
    public float AbsNum { get; private set; }
    public Vector4 DirectionalNum { get; private set; }
    public VVector2 AbsDirectionalNum { get; private set; }
    public bool IsMultiplier { get; private set; }
    public override bool CanBeAware => canBeAware;
    private bool canBeAware = true;

    public override bool HasAttribute(IPlayerAttribute attribute)
    {
        if (attribute == PlayerAttributes.Accel)
            return IsAccelModulator;
        if (attribute == PlayerAttributes.Decel)
            return IsDecelModulator;
        if (attribute == PlayerAttributes.Drunk)
            return IsInverseModulator;
        return false;
    }

    public void Calc(ref VVector4 directionalPlayerSpeed, ref float speed)
    {
        if (IsMultiplier)
            speed *= Num;
        else
            speed += Num;

        VVector4 s = directionalPlayerSpeed;
        directionalPlayerSpeed = new(
            DirectionalNum.x * s.x + DirectionalNum.z * s.y, 
            DirectionalNum.y * s.x + DirectionalNum.w * s.y,
            DirectionalNum.x * s.z + DirectionalNum.z * s.w,
            DirectionalNum.y * s.z + DirectionalNum.w * s.w);
    }


    public SpeedModulator(float? num, VVector2 dirNum, bool isMultiplier, float timer, bool canPassMeeting, int priority, string? duplicateTag = null, bool canBeAware = true) : this(num, new VVector4(dirNum.x, 0f, 0f, dirNum.y), isMultiplier, timer, canPassMeeting, priority, duplicateTag, canBeAware) { }

    public SpeedModulator(float? num, VVector4 dirNum, bool isMultiplier, float timer, bool canPassMeeting, int priority, string? duplicateTag = null, bool canBeAware = true) : base(timer, canPassMeeting, priority, duplicateTag)
    {
        this.Num = num ?? 10000f;
        this.AbsNum = Mathn.Abs(this.Num);
        this.DirectionalNum = dirNum;
        this.AbsDirectionalNum = new(new VVector2(dirNum.x, dirNum.y).Magnitude, new VVector2(dirNum.z, dirNum.w).Magnitude);
        this.IsMultiplier = isMultiplier;
        this.canBeAware = canBeAware;
    }

    //減速や反転を含む速度変化は負の効果とみなす。
    public override PlayerAttributeValence ActualValence => IsDecelModulator || IsInverseModulator ? PlayerAttributeValence.Negative : PlayerAttributeValence.Positive;

    public bool IsAccelModulator => (IsMultiplier ? AbsNum > 1f : AbsNum > 0f) || AbsDirectionalNum.x > 1f || AbsDirectionalNum.y > 1f;
    public bool IsDecelModulator => (IsMultiplier ? AbsNum < 1f : AbsNum < 0f) || AbsDirectionalNum.x < 1f || AbsDirectionalNum.y < 1f;
    public bool IsInverseModulator => (IsMultiplier ? Num < 0f : false) || DirectionalNum.x < 0f || DirectionalNum.w < 0f || Mathn.Abs(DirectionalNum.y) > 0f || Mathn.Abs(DirectionalNum.z) > 0f;
}