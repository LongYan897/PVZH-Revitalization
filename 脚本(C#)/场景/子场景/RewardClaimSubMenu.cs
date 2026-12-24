using Controller;
using Godot;
using Pack;
using Play;
using Rewards;
using Scene;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace Scene;

[GlobalClass]
internal partial class RewardClaimSubMenu : SubMenuScene
{
    private static SubMenu _open;
    public static SubMenu OpenMenu
    {
        get
        {
            EnsureOpen();
            return _open;
        }
    }
    private static void EnsureOpen()
    {
        if (OpenMenu != null && GodotObject.IsInstanceValid(OpenMenu) && OpenMenu.IsInsideTree())
            return;

        _open = new SubMenu
        {
            Name = "奖励菜单",
            SubScene = "res://场景(C#)/领取奖励.tscn",
            IsPersistNess = false,
        };
        OpenMenu.AddChild(new Button { Name = "Button" });
    }
    private static TaskCompletionSource<bool> taskCompletion;
    private static Reward[] Current;
    private static TaskCompletionSource<bool> buildEnd;
    public static async Task BuildUp(params Reward[] rewards)
    {
        taskCompletion = new(false);
        buildEnd = new(false);
        SceneManager.JumpToSub(_open);
        Current = rewards;
        await taskCompletion.Task;
        int max = Math.Min(Current.Length, 3);
        for (int i = 0; i < max; i++)
        {
            await Current[i].ApplyTo(PlayerManager.HostPlayer.Asset);
        }
        buildEnd.SetResult(true);
    }
    public override async Task _Load()
    {
        var colorRect = GetNode<ColorRect>("背景");
        Tween tween = CreateTween();
        tween.TweenProperty(colorRect,"modulate",new Color(1,1,1,1),0.2f);
        await tween.ToTask();
        int max = Math.Min(Current.Length,3);
        for (int i = 0;i<max;i++)
        {
            GetNode<Node2D>($"%奖励{i + 1}").AddChild(RewardManager.GetView(Current[i]));
        }
        for (int i = 0; i < max; i++)
        {
            await RewardManager.GetView(Current[i]).PlayIntro(Current[i]);
        }
        colorRect.GuiInput += ColorRect_GuiInput;
        await buildEnd.Task;
        Tween tween1 = CreateTween();
        tween1.TweenProperty(colorRect, "modulate", new Color(1, 1, 1, 0), 0.2f);
        await tween.ToTask();
        SceneManager.ReturnToSub();
    }

    private void ColorRect_GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left && button.Pressed)
        {
            taskCompletion.SetResult(true);
        }
    }
}
