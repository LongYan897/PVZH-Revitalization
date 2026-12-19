using Godot;
using System;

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
    Area2D HitBox { get; set; }
    public event Action<LevelPoint> Clicked;
    public override void _Ready()
    {
        HitBox = GetNode<Area2D>("HitBox");
        HitBox.InputEvent += OnHitBoxInputEvent;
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
