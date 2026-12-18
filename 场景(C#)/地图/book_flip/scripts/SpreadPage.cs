using Godot;

/// <summary>
/// Root script of one editable 1920×1080 open-spread UI page.
/// Open pages/spread_01.tscn (or another page scene) in the editor to edit:
///   PageArt      – the raw 1080p spread texture
///   PageFrame    – optional transparent frame overlay
///   EffectLayer  – add any nodes here (Controls, Particles, lights, shaders…)
/// PageContainer collects its SpreadPage children in scene-tree order, moves
/// them into SubViewports when the game starts, and hides the editor container.
/// </summary>
[GlobalClass]
public partial class SpreadPage : Control
{
    [Export]
    public string DisplayName { get; set; } = "";

    public TextureRect PageArt { get; private set; }
    public TextureRect PageFrame { get; private set; }
    public Control EffectLayer { get; private set; }

    public override void _Ready()
    {
        PageArt = GetNode<TextureRect>("PageArt");
        PageFrame = GetNode<TextureRect>("PageFrame");
        EffectLayer = GetNode<Control>("EffectLayer");
    }
}
