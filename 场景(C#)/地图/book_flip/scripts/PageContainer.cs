using System.Collections.Generic;
using Godot;

/// <summary>
/// Editor-visible page workspace that becomes the runtime SubViewport rig.
/// Put SpreadPage scenes as direct children in the editor (order = page order).
/// Each child is a complete 1920×1080 interface you can edit in the editor.
/// At runtime every SpreadPage child is reparented, in order, into its own
/// 1920×1080 SubViewport, then this container hides the editor workspace.
/// Adding another SpreadPage child grows the book by one spread and one leaf.
/// </summary>
[GlobalClass]
public partial class PageContainer : Control
{
    [Export]
    public SubViewport.UpdateMode UpdateMode { get; set; } = SubViewport.UpdateMode.Always;

    public static readonly Vector2I SpreadSize = new(1920, 1080);
    public const int HalfWidth = 960;

    public List<SubViewport> Viewports { get; } = new();
    public List<SpreadPage> Pages { get; } = new();

    private Node _viewportsRoot;
    private bool _activated;

    public override void _Ready()
    {
        ActivatePages();
    }

    private void ActivatePages()
    {
        if (_activated)
            return;
        _activated = true;

        var sourcePages = new List<SpreadPage>();
        foreach (Node child in GetChildren())
        {
            if (child is SpreadPage page)
                sourcePages.Add(page);
        }
        if (sourcePages.Count == 0)
            GD.PushWarning("PageContainer: add SpreadPage scene instances as children to define pages");

        _viewportsRoot = new Node { Name = "Viewports" };
        AddChild(_viewportsRoot);

        // Editor-only workspace is never drawn in the running game. Its children
        // are about to leave this canvas and live inside SubViewports instead.
        Hide();

        for (int i = 0; i < sourcePages.Count; i++)
        {
            SpreadPage page = sourcePages[i];
            var viewport = new SubViewport
            {
                Name = $"SpreadViewport{i + 1:00}",
                Size = SpreadSize,
                TransparentBg = false,
                Disable3D = true,
                // Forwarded page input should reach both Controls and Area2D
                // nodes (e.g. LevelPoint HitBox) inside the page SubViewport.
                GuiDisableInput = false,
                HandleInputLocally = true,
                PhysicsObjectPicking = true,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
            };
            _viewportsRoot.AddChild(viewport);

            // Move the actual edited scene node (not a copy) into the SubViewport.
            // keepGlobalTransform = false: the page's local (0,0) becomes the
            // SubViewport's (0,0) regardless of where the editor workspace sits.
            page.Reparent(viewport, false);
            page.Position = Vector2.Zero;
            page.Size = new Vector2(SpreadSize.X, SpreadSize.Y);
            viewport.RenderTargetUpdateMode = UpdateMode;

            Viewports.Add(viewport);
            Pages.Add(page);
        }
    }

    public int GetSpreadCount() => Viewports.Count;

    public int GetPageCount() => Viewports.Count * 2;

    public SubViewport GetSpreadViewport(int index) => Viewports[index];

    public Texture2D GetViewportTexture(int index) => Viewports[index].GetTexture();

    public List<Texture2D> GetViewportTextures()
    {
        var textures = new List<Texture2D>();
        foreach (SubViewport viewport in Viewports)
            textures.Add(viewport.GetTexture());
        return textures;
    }

    /// <summary>Use after changing visible page nodes at runtime (only needed if static).</summary>
    public void RefreshSpread(int index)
    {
        if (index >= 0 && index < Viewports.Count)
            Viewports[index].RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }
}
