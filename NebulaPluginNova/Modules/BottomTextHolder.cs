using Nebula.Roles;
using TMPro;
using Virial;
using Virial.DI;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Game;

namespace Nebula.Modules;

internal class BottomTextHolder : AbstractModule<Virial.Game.Game>, IGameOperator
{
    private const float FadeDuration = 1f;
    private const float LineHeight = 0.3f;

    private class Entry(TextMeshPro text, float leftTime)
    {
        public TextMeshPro Text { get; } = text;
        public float LeftTime { get; set; } = leftTime;
    }

    private readonly List<Entry> entries = [];
    private readonly GameObject holder;

    public BottomTextHolder()
    {
        //部屋名の表示はy=-2.5
        holder = UnityHelper.CreateObject("BottomTextHolder", HudManager.Instance.transform, new(0f, -2.15f, -9f));
        this.RegisterPermanently();
    }

    public void Show(string text, float duration = 5f)
    {
        var textMesh = GameObject.Instantiate(HudManager.Instance.roomTracker.text, holder.transform);
        if (textMesh.TryGetComponent<RoomTracker>(out var tracker)) GameObject.DestroyImmediate(tracker);
        textMesh.name = "BottomText";
        textMesh.rectTransform.pivot = new(0.5f, 0f);
        textMesh.rectTransform.sizeDelta = new(6f, 1f);
        textMesh.transform.localScale = Vector3.one;
        textMesh.alignment = TextAlignmentOptions.Bottom;
        textMesh.enableWordWrapping = false;
        textMesh.enableAutoSizing = false;
        textMesh.fontSize = 2f;
        textMesh.color = Color.white;
        textMesh.UseRoleIcon();
        textMesh.text = text;
        textMesh.gameObject.SetActive(true);

        entries.Add(new(textMesh, duration + FadeDuration));
        UpdatePositions();
    }

    private void UpdatePositions()
    {
        for (int i = 0; i < entries.Count; i++) entries[i].Text.transform.localPosition = new(0f, (entries.Count - 1 - i) * LineHeight, 0f);
    }

    void OnUpdate(GameHudUpdateEvent ev)
    {
        if (entries.Count == 0) return;

        //イントロ中などは時間を進めない
        bool canShow = HudManager.Instance.roomTracker.gameObject.activeSelf;
        holder.SetActive(canShow);
        if (!canShow) return;

        foreach (var entry in entries)
        {
            entry.LeftTime -= ev.DeltaTime;
            entry.Text.alpha = Mathn.Clamp01(entry.LeftTime / FadeDuration);
        }
        if (entries.RemoveAll(e =>
        {
            if (e.LeftTime > 0f) return false;
            GameObject.Destroy(e.Text.gameObject);
            return true;
        }) > 0) UpdatePositions();
    }

    void OnMeetingStart(MeetingStartEvent ev)
    {
        foreach (var entry in entries) GameObject.Destroy(entry.Text.gameObject);
        entries.Clear();
    }
}
