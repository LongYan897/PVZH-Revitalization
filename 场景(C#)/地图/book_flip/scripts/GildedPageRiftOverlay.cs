using Godot;

/// <summary>
/// 鎏金书缝专用的运行时 CanvasLayer。给着色器提供一个可控的动画时钟：
/// 目标场景实例化/挂树期间可以冻结，避免加载造成的短暂掉帧表现为金线呼吸突然卡顿。
/// </summary>
public partial class GildedPageRiftOverlay : CanvasLayer
{
    private ShaderMaterial _material;
    private float _motionTime;
    private bool _motionRunning = true;

    public void BindMaterial(ShaderMaterial material)
    {
        _material = material;
        PushMotionTime();
    }

    /// <summary>冻结或恢复 shader 的 motion_time；不创建/销毁 Tween，恢复时不会跳相位。</summary>
    public void SetMotionRunning(bool running)
    {
        _motionRunning = running;
    }

    public override void _Process(double delta)
    {
        if (!_motionRunning)
            return;
        _motionTime += (float)delta;
        PushMotionTime();
    }

    private void PushMotionTime()
    {
        if (_material != null && GodotObject.IsInstanceValid(_material))
            _material.SetShaderParameter("motion_time", _motionTime);
    }
}
