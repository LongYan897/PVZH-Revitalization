using Godot;

namespace Spine;

/// <summary>
/// C# 侧可用的 SpineSprite 包装节点：属性名与 SpineSprite 保持一致，
/// 并把配置同步给内部真正的 SpineSprite，因此在编辑器中也能直接预览。
/// </summary>
[GlobalClass]
[Tool]
public partial class SpineNode : SpineHandler
{
    private Resource _skeletonDataRes;
    private int _updateMode;
    private Material _normalMaterial;
    private Material _additiveMaterial;
    private Material _multiplyMaterial;
    private Material _screenMaterial;
    private string _previewSkin = "Default";
    private string _previewAnimation = "-- Empty --";
    private bool _previewFrame;
    private float _previewTime;

    /// <summary>内部真正的 SpineSprite。需要调用未封装的底层接口时使用它。</summary>
    public Node2D RawSpineSprite => GetNodeOrNull<Node2D>("SpineNode");

    [Export]
    public Resource skeleton_data_res
    {
        get => _skeletonDataRes;
        set
        {
            _skeletonDataRes = value;
            ApplySkeletonData();
        }
    }

    [Export]
    public int update_mode
    {
        get => _updateMode;
        set
        {
            _updateMode = value;
            RawSpineSprite?.Set("update_mode", value);
        }
    }

    [Export]
    public Material normal_material
    {
        get => _normalMaterial;
        set
        {
            _normalMaterial = value;
            RawSpineSprite?.Set("normal_material", value);
        }
    }

    [Export]
    public Material additive_material
    {
        get => _additiveMaterial;
        set
        {
            _additiveMaterial = value;
            if (value != null) RawSpineSprite?.Set("additive_material", value);
        }
    }

    [Export]
    public Material multiply_material
    {
        get => _multiplyMaterial;
        set
        {
            _multiplyMaterial = value;
            if (value != null) RawSpineSprite?.Set("multiply_material", value);
        }
    }

    [Export]
    public Material screen_material
    {
        get => _screenMaterial;
        set
        {
            _screenMaterial = value;
            if (value != null) RawSpineSprite?.Set("screen_material", value);
        }
    }

    [Export]
    public string preview_skin
    {
        get => _previewSkin;
        set
        {
            _previewSkin = value;
            SetRawEditorProperty("preview_skin", value);
        }
    }

    [Export]
    public string preview_animation
    {
        get => _previewAnimation;
        set
        {
            _previewAnimation = value;
            SetRawEditorProperty("preview_animation", value);
        }
    }

    [Export]
    public bool preview_frame
    {
        get => _previewFrame;
        set
        {
            _previewFrame = value;
            SetRawEditorProperty("preview_frame", value);
        }
    }

    [Export]
    public float preview_time
    {
        get => _previewTime;
        set
        {
            _previewTime = value;
            SetRawEditorProperty("preview_time", value);
        }
    }

    public override void _Ready()
    {
        ApplySkeletonData();
        RawSpineSprite?.Set("update_mode", _updateMode);
        if (_normalMaterial != null) RawSpineSprite?.Set("normal_material", _normalMaterial);
        if (_additiveMaterial != null) RawSpineSprite?.Set("additive_material", _additiveMaterial);
        if (_multiplyMaterial != null) RawSpineSprite?.Set("multiply_material", _multiplyMaterial);
        if (_screenMaterial != null) RawSpineSprite?.Set("screen_material", _screenMaterial);
        SetRawEditorProperty("preview_skin", _previewSkin);
        SetRawEditorProperty("preview_animation", _previewAnimation);
        SetRawEditorProperty("preview_frame", _previewFrame);
        SetRawEditorProperty("preview_time", _previewTime);
    }

    private void ApplySkeletonData()
    {
        if (_skeletonDataRes != null)
            RawSpineSprite?.Set("skeleton_data_res", _skeletonDataRes);
    }

    private void SetRawEditorProperty(string name, Variant value)
    {
        var raw = RawSpineSprite;
        if (raw == null)
            return;

        foreach (var property in raw.GetPropertyList())
        {
            if (property["name"].AsString() == name)
            {
                raw.Set(name, value);
                return;
            }
        }
    }

    public void SetSkeletonDataRes(Resource data) => skeleton_data_res = data;

    public Resource GetSkeletonDataRes() => skeleton_data_res;

    public GodotObject GetSkeleton()
    {
        return RawSpineSprite?.Call("get_skeleton").AsGodotObject();
    }

    public GodotObject GetAnimationState()
    {
        return RawSpineSprite?.Call("get_animation_state").AsGodotObject();
    }

    public Transform2D GetGlobalBoneTransform(string boneName)
    {
        return RawSpineSprite.Call("get_global_bone_transform", boneName).AsTransform2D();
    }

    public void SetGlobalBoneTransform(string boneName, Transform2D transform)
    {
        RawSpineSprite.Call("set_global_bone_transform", boneName, transform);
    }

    public void SetUpdateMode(int mode) => update_mode = mode;

    public int GetUpdateMode() => update_mode;

    public Material GetNormalMaterial() => RawSpineSprite?.Call("get_normal_material").As<Material>();

    public Material GetAdditiveMaterial() => RawSpineSprite?.Call("get_additive_material").As<Material>();

    public Material GetMultiplyMaterial() => RawSpineSprite?.Call("get_multiply_material").As<Material>();

    public Material GetScreenMaterial() => RawSpineSprite?.Call("get_screen_material").As<Material>();

    public float GetTimeScale() => RawSpineSprite?.Call("get_time_scale").AsSingle() ?? 1f;

    public void UpdateSkeleton(float delta)
    {
        RawSpineSprite?.Call("update_skeleton", delta);
    }

    public GodotObject NewSkin(string name)
    {
        return RawSpineSprite?.Call("new_skin", name).AsGodotObject();
    }
}
