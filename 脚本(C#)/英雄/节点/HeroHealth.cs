using Card;
using Controller;
using Godot;
using Hero.Model;
using Pack;
using Spine;
using System.Linq;
using System.Threading.Tasks;

namespace Hero;

[GlobalClass]
/// <summary>
/// 英雄血量和护盾
/// </summary>
public partial class HeroHealth : Node2D
{
    public void ExchangeColor(Camp camp)
    {
        var mat = _shieldMat;
        foreach (var sp in GetChildren().OfType<Sprite2D>().Where(s => s.Name.ToString().Contains("护盾值")))
        {
            sp.Texture = camp switch
            {
                Camp.Zombie => "res://素材/ui/护盾/pip_zombie.png".Load<Texture2D>(),
                Camp.Plant => "res://素材/ui/护盾/pip_glow.png".Load<Texture2D>(),
                _ => "res://素材/ui/护盾/pip_glow.png".Load<Texture2D>()
            };
        }
    }
    public static float GetRot(int index)
    {
        return index * (1f / 8f);
    }
    public async Task LoseShield(HeroModel hero, int amount, SpineHandler shield)
    {
        var mat = _shieldMat;
        Tween tween = CreateTween();
        tween.TweenMethod(Callable.From((float v) =>
        {
            mat.SetShaderParameter("progress", v);
        }), GetRot(hero.Shield.Current), GetRot(hero.Shield.Current - amount), amount * 0.1f).SetTrans(Tween.TransitionType.Quad);
        await ToSignal(tween, Tween.SignalName.Finished);
    }
    public async Task Hurt(HeroModel hero, int amount, int shieldAmount, SpineHandler shield)
    {
        var mat = _shieldMat;
        var i = shieldAmount;
        var str = hero.Camp switch
        {
            Camp.Plant => $"p{i}",
            Camp.Zombie => $"z{i}",
            _ => null
        };
        // %动画 是血条图标内部的小护盾（护盾槽位 / shieldIntro）；
        // shield 是战斗场景顶部的大号护盾，满盾时在人物中间播放。
        var shieldAnim = GetNode<SpineHandler>("%动画");
        shield.Visible = false;

        var hpNode = GetNode<Sprite2D>("生命值");
        var originScale = hpNode.Scale;
        var originModulate = hpNode.Modulate;
        hpNode.Modulate = new Color(1, 1, 1, 1);

        Tween hurtTween = CreateTween();
        hurtTween.SetParallel(true);

        hurtTween.TweenProperty(hpNode, "scale", originScale * 1.5f, 0.15f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        hurtTween.TweenProperty(hpNode, "scale", originScale, 0.35f)
            .SetDelay(0.15f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);

        hurtTween.TweenProperty(hpNode, "modulate", new Color("ffb3b3"), 0.15f)
            .SetEase(Tween.EaseType.Out);
        hurtTween.TweenProperty(hpNode, "modulate", originModulate, 0.35f)
            .SetDelay(0.15f)
            .SetEase(Tween.EaseType.Out);

        if (_hurtScaleTween != null && _hurtScaleTween.IsValid())
            _hurtScaleTween.Kill();
        Scale = _baseScale;

        //_hurtScaleTween = CreateTween();
        //_hurtScaleTween.TweenProperty(this, "scale", _baseScale * new Vector2(1.15f, 0.85f), 0.15f)
        //    .SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Quad);
        //_hurtScaleTween.TweenProperty(this, "scale", _baseScale * new Vector2(0.9f, 1.1f), 0.15f)
        //    .SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Quad);
        //_hurtScaleTween.TweenProperty(this, "scale", _baseScale, 0.15f)
        //    .SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Quad);
        if (hero.Shield.Current + i >= 8 && shieldAmount > 0)
        {
            shieldAnim.Visible = true;
            shieldAnim.SetAttachment("护盾槽位", str);

            var introTask = shieldAnim.SetAnimationTask(0, "shieldIntro", false);

            Tween tween3 = CreateTween();
            tween3.TweenMethod(Callable.From((float v) =>
            {
                mat.SetShaderParameter("progress", v);
            }), GetRot(hero.Shield.Current), GetRot(hero.Shield.Current + i), i * 0.1f).SetTrans(Tween.TransitionType.Quad);
            var addShieldTask = ToSignal(tween3, Tween.SignalName.Finished).ToTask();

            await Task.WhenAll(introTask, addShieldTask);

            shield.Visible = true;
            shield.Modulate = hero.Camp switch
            {
                Camp.Plant => new("08ff00"),
                Camp.Zombie => new("f34dff"),
                _ => new("08ff00")
            };
            Tween tween2 = CreateTween();
            tween2.TweenMethod(Callable.From((float v) =>
            {
                mat.SetShaderParameter("progress", v);
            }), GetRot(hero.Shield.Current), GetRot(0), 4 * 0.1f).SetTrans(Tween.TransitionType.Quad);
            await Task.WhenAll(shield.SetAnimationTask(0, hero.Camp switch
            {
                Camp.Zombie => "zombieshield",
                Camp.Plant => "plantshield",
                _ => null
            }
            ), ToSignal(tween2, Tween.SignalName.Finished).ToTask());
            // 播完隐藏，避免 Spine 停在最后一帧，留下一个紫色轮盘
            shield.Visible = false;
            return;
        }

        var final = GetNode<Label>("%数值").Text.ToInt() - amount;
        GetNode<Label>("%数值").Text = $"{final}";
        if (shieldAmount <= 0) return;

        shieldAnim.Visible = true;
        shieldAnim.SetAttachment("护盾槽位", str);

        var introTask2 = shieldAnim.SetAnimationTask(0, "shieldIntro", false);

        Tween tween = CreateTween();
        tween.TweenMethod(Callable.From((float v) =>
        {
            mat.SetShaderParameter("progress", v);
        }), GetRot(hero.Shield.Current), GetRot(hero.Shield.Current + i), i * 0.1f).SetTrans(Tween.TransitionType.Quad);
        var addShieldTask2 = ToSignal(tween, Tween.SignalName.Finished).ToTask();

        await Task.WhenAll(introTask2, addShieldTask2);
    }
    private ShaderMaterial _shieldMat;
    private Vector2 _baseScale = Vector2.One;
    private Tween _hurtScaleTween;

    public void SetReady()
    {
        _baseScale = Scale;
        GetNode<SpineHandler>("%动画").Visible = false;
        GetNode<SpineHandler>("%动画").LoadSkeletonData("res://素材/ui/护盾/动画/护盾动画.tres");

        var sp = GetNode<Sprite2D>("%护盾高亮");
        _shieldMat = (ShaderMaterial)sp.Material.Duplicate();
        sp.Material = _shieldMat;
        _shieldMat.SetShaderParameter("progress", 0);
    }
}
