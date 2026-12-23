using Card;
using Godot;
using Spine;
using System;
using System.Threading.Tasks;

namespace Map;
public enum LevelPointType{
	COMMON,
    MINIGAME,
    SPECIAL,
    BOSS,
}
public partial class LevelPoint : Node2D
{
    [Export]
    public LevelPointType Type { get; set; } = LevelPointType.COMMON;
    [Export]
    public Camp CampField { get; set; } = Camp.Plant;
    Area2D HitBox { get; set; }
    SpineNode Pot { get; set; }
    SpineNode Tomb { get; set; }
    public event Action<LevelPoint> Clicked;
    public override void _Ready()
    {
        Pot = GetNode<SpineNode>("%Pot");
        Tomb = GetNode<SpineNode>("%Tomb");
        SpineNode active;
        SpineNode inactive;
        if (CampField == Camp.Plant)
        {
            Pot.Show();
            Tomb.Hide();
            active = Pot;
            inactive = Tomb;
        }
        else
        {
            Pot.Hide();
            Tomb.Show();
            active = Tomb;
            inactive = Pot;
        }
        HitBox = GetNode<Area2D>("HitBox");
        HitBox.InputEvent += OnHitBoxInputEvent;
        // 隐藏的 SpineSprite 不会推进队列动画，所以只让当前显示的节点播 intro；
        // 另一个节点直接播 idle，之后切显示时也能立即播放。
        inactive.SetAnimation(10, "idle", true);
        active.SetAnimation(10, "intro", false);
        active.AddAnimation(10, "idle", true);
    }
    private void OnHitBoxInputEvent(Node viewport, InputEvent @event, long shapeIdx)
    {
        if (@event is InputEventMouseButton mb
            && mb.ButtonIndex == MouseButton.Left
            && mb.Pressed)
        {
            GD.Print($"点击了关卡点: {Type}");
            Clicked?.Invoke(this);
        }
    }
}
