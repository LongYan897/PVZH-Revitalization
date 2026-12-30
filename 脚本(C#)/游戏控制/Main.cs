using Battle.Texture;
using Card;
using Card.Cmd;
using Card.Pack;
using Controller.WavPlay;
using Godot;
using Pack;
using Play;
using Quest;
using Scene;
using Spine;
using Target;

namespace Controller;

/// <summary>
/// 游戏的主控
/// </summary>
[GlobalClass]
public partial class Main : Node
{
    private static Main Instance;
    public static Node Animator { get; private set; }
    public static Node AmmoAnimator { get; private set; }
    public static Node CardContainer { get; private set; }
    public static Node FighterContainer { get; private set; }
    public static Node HeroContainer { get; private set; }
    public static Node GuestHeroContainer { get; private set; }
    public static Node FighterUp { get; private set; }
    public static Node FighterDown { get; private set; }
    public static Node FighterFrontUp { get; private set; }
    public static Node FighterFrontDown { get; private set; }
    public static Node DesLayer { get; private set; }
    public static Node AudioContainer { get; private set; }
    public static Node SceneContainer { get; private set; }
    public static Node SubSceneContainer { get; private set; }
    public static Loading Load { get; private set; }
    public static Vector2 GetGlobal<T>(string nodePath) where T : Node
    {
        if (GenericExtension.Equal<T, Node2D>())
            return (Instance.GetNode<T>(nodePath) as Node2D).GlobalPosition;
        if (GenericExtension.Equal<T, Control>())
            return (Instance.GetNode<T>(nodePath) as Control).GlobalPosition;
        return new();
    }
    public override async void _Ready()
    {
        Instance = this;
        //初始化各各组件
        HpType.Init();
        AtkType.Init();
        Icon.Init();
        CardModel.Init();
        PresetPack.Init();
        SceneAnimaActor.Init(this);
        SpineHandler.Init("res://数据资源");
        QuestRefreshService.Instance.Init();
        //初始化容器
        Animator = GetNode<CanvasLayer>("Animators");
        CardContainer = GetNode<CanvasLayer>("Cards");
        FighterContainer = GetNode<CanvasLayer>("Fighters");
        HeroContainer = GetNode<CanvasLayer>("Hero");
        GuestHeroContainer = GetNode<CanvasLayer>("Hero2");
        SceneContainer = GetNode<CanvasLayer>("Scene");
        SubSceneContainer = GetNode<CanvasLayer>("%SubScene");
        FighterUp = FighterContainer.GetNode<Node>("Up");
        FighterFrontUp = FighterContainer.GetNode<Node>("FrontUp");
        FighterDown = FighterContainer.GetNode<Node>("Down");
        FighterFrontDown = FighterContainer.GetNode<Node>("FrontDown");
        AmmoAnimator = FighterContainer.GetNode<Node>("Ammo");
        DesLayer = GetNode<CanvasLayer>("Des");
        AudioContainer = GetNode<Node2D>("Audios");
        Load = GetNode<Loading>("%Load");
        //
        WavPlayer.SetBgMusic<MainMenuWav>();
        TextureBag.SetCurrent<DiscoBag>();
        //
        var p1 = new Player("MME")
        {
            SelectedPreset = PresetPack.Load<AllDancer>()
        };
        var p2 = new AiPlayer("Ai")
        {
            SelectedPreset = PresetPack.Load<AllPea>()
        };
        PlayerManager.Hosting(p1);
        PlayerManager.FillPlayer(PlayerManager.HostPlayer, p2);
        p1.Asset.GainAllCards();

        // F6 运行任意当前场景时，autoload 的 MainController 仍会存在。
        // 等当前场景挂上树后再判断，避免主界面的相机和图层把独立预览带偏或盖住。
        Callable.From(ApplyStandalonePreviewIfNeeded).CallDeferred();
    }

    /// <summary>F6 独立预览其他场景时，主界面的图层里仍然需要保留的容器。</summary>
    private static readonly string[] StandaloneKeepLayers = { "Cards", "Des" };

    private int _standalonePreviewChecks;

    /// <summary>
    /// 正常 F5 运行时，当前场景是空的入口场景，由本 autoload 显示主界面；
    /// F6 运行时，当前场景则是用户正在编辑的场景，本 autoload 只是额外挂载。
    /// 此时关闭主界面的 Camera2D（它的 offset 是按主界面布置的），并隐藏主界面图层，
    /// 让预览使用和编辑器一致的默认视口，而不是被主界面相机推偏。
    /// </summary>
    private void ApplyStandalonePreviewIfNeeded()
    {
        SceneTree tree = GetTree();
        Node currentScene = tree.CurrentScene;
        if (currentScene == null)
        {
            // 极少数情况下延迟调用仍早于 CurrentScene 赋值，再重试几次，避免死循环。
            if (_standalonePreviewChecks++ < 2)
                Callable.From(ApplyStandalonePreviewIfNeeded).CallDeferred();
            return;
        }
        if (currentScene == this || IsProjectEntryScene(currentScene)) return;

        if (GetNodeOrNull<Camera2D>("Camera2D") is { } camera)
            camera.Enabled = false;

        foreach (Node child in GetChildren())
            HideStandaloneLayer(child);
    }

    private static bool IsProjectEntryScene(Node scene)
    {
        string mainSceneSetting = ProjectSettings.GetSetting("application/run/main_scene", "").AsString();
        if (string.IsNullOrEmpty(mainSceneSetting)) return false;

        // project.godot 里保存的是 uid://...，ResourcePath 才是 res://... 的真实场景路径。
        PackedScene entryScene = ResourceLoader.Load<PackedScene>(mainSceneSetting);
        string entryScenePath = entryScene?.ResourcePath ?? mainSceneSetting;
        return scene.SceneFilePath == entryScenePath;
    }

    private static void HideStandaloneLayer(Node node)
    {
        if (node == null) return;

        if (node is CanvasLayer layer)
        {
            if (System.Array.IndexOf(StandaloneKeepLayers, layer.Name.ToString()) >= 0) return;
            layer.Visible = false;
        }
        else if (node is CanvasItem item)
        {
            item.Visible = false;
        }

        foreach (Node child in node.GetChildren())
            HideStandaloneLayer(child);
    }

    public void Clear()
    {
        foreach (var item in Animator.GetChildren())
        {
            item.QueueFree();
        }
        foreach (var item in CardContainer.GetChildren())
        {
            item.QueueFree();
        }
        foreach (var item in FighterContainer.GetChildren())
        {
            item.QueueFree();
        }
        foreach (var item in DesLayer.GetChildren())
        {
            item.QueueFree();
        }
        foreach (var item in AudioContainer.GetChildren())
        {
            item.QueueFree();
        }
        TargetRegistry.Clear();
        CardCmd.Clear();
    }

    private readonly System.Text.StringBuilder _cheatBuffer = new();
    private const string CheatCode = "pvzhtest";
    private bool _cheatTriggered;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_cheatTriggered) return;
        if (@event is not InputEventKey key) return;
        if (!key.Pressed || key.Echo) return;
        if (key.Unicode == 0) return;

        char ch = char.ToLowerInvariant((char)key.Unicode);
        if (ch < 0x20) return;

        _cheatBuffer.Append(ch);
        if (_cheatBuffer.Length > CheatCode.Length)
            _cheatBuffer.Remove(0, _cheatBuffer.Length - CheatCode.Length);

        if (_cheatBuffer.Length != CheatCode.Length) return;
        if (_cheatBuffer.ToString() != CheatCode) return;

        _cheatBuffer.Clear();
        _cheatTriggered = true;
        Callable.From(TryEnterTestBattle).CallDeferred();
    }

    private void TryEnterTestBattle()
    {
        try
        {
            var menu = GetNodeOrNull<SubMenu>("%TestBattle");
            if (menu == null)
            {
                GD.PushError("[Cheat] Main 下未找到 %TestBattle");
                return;
            }
            SceneManager.JumpToSub(menu);
        }
        finally
        {
            _cheatTriggered = false;
        }
    }
}
