using Controller;
using Godot;
using Map;
using Scene;
using System.Collections.Generic;
using System.Threading.Tasks;
/// <summary>
/// A top-down, hand-painted 2D book with genuinely bending sheets of paper.
/// Page content comes from PageContainer: one SubViewport per 1920×1080 spread.
/// Each spread supplies two pages (left/right half) through page_surface.gdshader.
/// With N spreads there are N-1 double-sided turning leaves.
/// Every button press goes into a FIFO queue and accelerates the active turn.
/// </summary>
[GlobalClass]
public partial class BookFlipStage : SubMenuScene
{
    [Signal]
    public delegate void TurnStartedEventHandler(int direction);

    [Signal]
    public delegate void TurnFinishedEventHandler(int direction);

    [Signal]
    public delegate void QueueChangedEventHandler(int pendingCount);

    [Signal]
    public delegate void PageStateChangedEventHandler(int spreadIndex);

    private static readonly Vector2 BookCenter = new(960f, 490.5f);
    private const float DisplayW = 840f;
    private const float DisplayH = 945f;
    private const float CameraDistance = 10000f;

    // Mesh resolution. 40 × 16 cells per sheet is smooth and very light.
    private const int Slices = 40;
    private const int Rows = 16;

    // Soft key light from the upper-left; also used to project the page shadow.
    private static readonly Vector3 LightDirection = new(-0.20f, -0.25f, 0.947f);
    private const float Ambient = 0.5f;
    private const float Diffuse = 0.5f;
    private const float RestShade = 0.96f;

    [ExportGroup("翻页节奏")]
    [Export(PropertyHint.Range, "0.35,3.0,0.01")]
    public float TurnDuration { get; set; } = 1.18f;

    [Export(PropertyHint.Range, "0.04,0.5,0.01")]
    public float MinRemainingTime { get; set; } = 0.11f;

    [ExportGroup("纸张形态")]
    [Export(PropertyHint.Range, "0.2,1.9,0.01")]
    public float BendAmount { get; set; } = 1.20f;

    [Export(PropertyHint.Range, "0.5,2.5,0.01")]
    public float BendPower { get; set; } = 1.40f;

    [Export(PropertyHint.Range, "0.0,0.6,0.01")]
    public float TwistAmount { get; set; } = 0.24f;

    [Export(PropertyHint.Range, "0.0,0.25,0.001")]
    public float SkewAmount { get; set; } = 0.05f;

    [ExportGroup("光影")]
    [Export(PropertyHint.Range, "0.0,1.0,0.01")]
    public float CastShadowStrength { get; set; } = 0.42f;

    [ExportGroup("页面交互")]
    /// <summary>
    /// 把落在当前对开页范围内的鼠标事件转发到对应页面的 SubViewport。
    /// 这样页面里的 Area2D（例如 LevelPoint 的 HitBox）和 Control 才能收到点击。
    /// 翻页动画进行中暂不转发，停稳后生效。
    /// </summary>
    [Export]
    public bool ForwardPageInput { get; set; } = true;

    public int LeafState { get; private set; }
    public bool Active { get; private set; }
    public int ActiveDirection { get; private set; }
    public int ActiveStartState { get; private set; }
    public int ActiveLeaf { get; private set; } = -1;
    public float Progress { get; private set; }
    public int AccelerationCount { get; private set; }

    private PageContainer _pageContainer;
    private Node2D _leavesRoot;
    private MeshInstance2D _baseLeft;
    private MeshInstance2D _baseRight;
    private MeshInstance2D _shadowDisplay;
    private Button _previousButton;
    private Button _nextButton;
    private Shader _pageSurfaceShader;
    private ReadyPageHologram _readyPage;

    private float _speed;
    private readonly List<int> _pending = new();
    private Vector3 _light;
    private float _flatDenominator = 1f;
    private int _spreadCount;
    private int _leafCount;
    private readonly List<MeshInstance2D> _leafDisplays = new();
    private readonly List<float> _leafLastTheta = new();
    private readonly List<bool> _leafLastShadow = new();

    private struct Cell
    {
        public float Depth;
        public int A, B, C, D;
    }
    public override Task _Load()
    {
        Main.SceneContainer.GetNode<Control>("%设置按钮").Hide();
        return Task.CompletedTask;
    }
    public override bool HideReturnButton => true;
    public override void _Ready()
    {
        _pageContainer = GetNode<PageContainer>("PageContainer");
        _leavesRoot = GetNode<Node2D>("Leaves");
        _baseLeft = GetNode<MeshInstance2D>("BasePages/BaseLeft");
        _baseRight = GetNode<MeshInstance2D>("BasePages/BaseRight");
        _shadowDisplay = GetNode<MeshInstance2D>("LeafShadow");
        _previousButton = GetNode<Button>("UI/Buttons/PreviousButton");
        _nextButton = GetNode<Button>("UI/Buttons/NextButton");
        _pageSurfaceShader = GD.Load<Shader>("res://场景(C#)/地图/book_flip/scripts/page_surface.gdshader");
        _light = LightDirection.Normalized();
        _flatDenominator = Ambient + Diffuse * _light.Z;
        _shadowDisplay.Mesh = new ArrayMesh();
        _readyPage = GetNode<ReadyPageHologram>("UI/战斗准备菜单");
        SetupRuntimePages();
        SetupButtons();
        _previousButton.Pressed += OnPreviousPressed;
        _nextButton.Pressed += OnNextPressed;
        RefreshVisuals();
        UpdateButtons();
        _readyPage.Hide();
        BindLevelPointClicks();
        PreloadStartTarget();
    }

    public override void _WhenEnterTree()
    {
        var ui = GetNode<CanvasLayer>("UI");

        bool isBackground = GetParent() == Main.SubSceneContainer;

        ui.Visible = !isBackground;
    }
    /// <summary>
    /// 战斗准备菜单的节点。漫画卡牌冲击演出与控制器的入口在 ReadyPageHologram 上：
    /// 由外部逻辑自行调用 PlayIntro() / PlayOutro()。
    /// </summary>
    public ReadyPageHologram ReadyPage => _readyPage;

    public bool IsReadyPageTransitioning => _readyPage != null && _readyPage.IsTransitioning;

    /// <summary>外部调用：让战斗准备菜单播放底部射光→平铺展开到立起的出场动画。</summary>
    public void PlayReadyPageIntro()
    {
        PreloadStartTarget();
        _readyPage?.PlayIntro();
    }

    /// <summary>外部调用：让战斗准备菜单压平收束回底光并隐藏的离场动画。</summary>
    public void PlayReadyPageOutro() => _readyPage?.PlayOutro();

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!ForwardPageInput || Active)
            return;
        if (!(@event is InputEventMouseButton || @event is InputEventMouseMotion))
            return;

        var mouseEvent = (InputEventMouse)@event;
        var localEvent = (InputEventMouse)MakeInputLocal(mouseEvent);
        Vector2? pagePositionOrNull = FlatSpreadToPagePosition(localEvent.Position);
        if (pagePositionOrNull == null)
            return;

        Vector2 pagePosition = pagePositionOrNull.Value;
        SpreadPage targetPage = _pageContainer.Pages[LeafState];
        SubViewport targetViewport = _pageContainer.GetSpreadViewport(LeafState);
        var forwarded = (InputEventMouse)mouseEvent.Duplicate();
        forwarded.Position = pagePosition;
        forwarded.GlobalPosition = pagePosition;
        targetViewport.PushInput(forwarded, true);

        // SubViewport.push_input delivers to GUI Controls. A plain off-screen
        // SubViewport doesn't run host physics picking, so mouse-button events
        // are also delivered to input-pickable CollisionObject2D nodes inside
        // THIS page (e.g. LevelPoint/HitBox Area2D). SubViewport marks mouse
        // events handled itself, so use the hovered Control as the GUI test.
        if (@event is InputEventMouseButton && targetViewport.GuiGetHoveredControl() == null)
            DispatchPagePhysicsInput(targetViewport, targetPage, pagePosition, forwarded);
        GetViewport().SetInputAsHandled();
    }

    private void DispatchPagePhysicsInput(SubViewport targetViewport, SpreadPage targetPage, Vector2 pagePosition, InputEvent @event)
    {
        if (targetViewport.World2D == null)
            return;
        var query = new PhysicsPointQueryParameters2D
        {
            Position = pagePosition,
            CollisionMask = 0xFFFFFFFF,
            CollideWithAreas = true,
            CollideWithBodies = true,
        };
        var hits = targetViewport.World2D.DirectSpaceState.IntersectPoint(query, 32);
        foreach (var hit in hits)
        {
            var collider = hit["collider"].AsGodotObject() as CollisionObject2D;
            if (collider == null || !collider.InputPickable)
                continue;
            // Only objects belonging to the displayed page may receive the
            // event; ignore unrelated gameplay colliders in the same world.
            if (!targetPage.IsAncestorOf(collider))
                continue;
            collider.EmitSignal("input_event", targetViewport, @event, hit["shape"].AsInt32());
        }
    }

    public Vector2? FlatSpreadToPagePosition(Vector2 localPosition)
    {
        // 停稳时对开页是设计空间里的 2×DisplayW × DisplayH 矩形。
        // 换算成 SpreadPage 的 1920×1080 局部坐标。
        if (Active)
            return null;
        Vector2 origin = new(BookCenter.X - DisplayW, BookCenter.Y - DisplayH * 0.5f);
        Vector2 relative = localPosition - origin;
        if (relative.X < 0f || relative.X > DisplayW * 2f || relative.Y < 0f || relative.Y > DisplayH)
            return null;
        return new Vector2(relative.X / (DisplayW * 2f) * 1920f, relative.Y / DisplayH * 1080f);
    }

    private ShaderMaterial MakePageMaterial(Texture2D front, Texture2D back)
    {
        var material = new ShaderMaterial { Shader = _pageSurfaceShader };
        material.SetShaderParameter("front_tex", front);
        material.SetShaderParameter("back_tex", back);
        return material;
    }

    private void SetupRuntimePages()
    {
        // PageContainer has already built its SubViewports: children become
        // ready before their parent. Every SpreadPage is two logical pages.
        _spreadCount = _pageContainer.GetSpreadCount();
        foreach (Node child in _leavesRoot.GetChildren())
        {
            _leavesRoot.RemoveChild(child);
            child.QueueFree();
        }
        _leafDisplays.Clear();
        _leafLastTheta.Clear();
        _leafLastShadow.Clear();

        if (_spreadCount < 1)
        {
            GD.PushError("PageContainer has no spreads: nothing to render");
            _leafCount = 0;
            return;
        }

        List<Texture2D> textures = _pageContainer.GetViewportTextures();
        _leafCount = Mathf.Max(_spreadCount - 1, 0);
        for (int k = 0; k < _leafCount; k++)
        {
            var leaf = new MeshInstance2D
            {
                Name = $"Leaf{k + 1}",
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                Mesh = new ArrayMesh(),
            };
            // Leaf between adjacent spreads: front = right half of spread k,
            // back = left half of spread k+1. Both are live ViewportTextures.
            leaf.Material = MakePageMaterial(textures[k], textures[k + 1]);
            _leavesRoot.AddChild(leaf);
            _leafDisplays.Add(leaf);
            _leafLastTheta.Add(-100f);
            _leafLastShadow.Add(false);
        }

        // Bottom pages are live surfaces too. Left pages sample the left half
        // (back sampling); right pages sample the right half (front sampling).
        _baseLeft.Mesh = new ArrayMesh();
        _baseRight.Mesh = new ArrayMesh();
        _baseLeft.Material = MakePageMaterial(textures[0], textures[0]);
        _baseRight.Material = MakePageMaterial(textures[_spreadCount - 1], textures[_spreadCount - 1]);
        _baseLeft.ZIndex = 1;
        _baseRight.ZIndex = 1;
        BuildSheetMesh(_baseLeft, Mathf.Pi, false);
        BuildSheetMesh(_baseRight, 0f, false);
        _shadowDisplay.ZIndex = 1000;
    }

    public override void _Process(double delta)
    {
        if (Active)
            Advance((float)delta);
    }

    // -----------------------------------------------------------------------
    // Public state / commands
    // -----------------------------------------------------------------------

    public int[] GetSpreadPages() => new[] { LeafState * 2 + 1, LeafState * 2 + 2 };

    public int GetSpreadCount() => _spreadCount;

    public int GetLeafCount() => _leafCount;

    public int GetQueueSize() => _pending.Count;

    public int[] GetQueue() => _pending.ToArray();

    public float GetSpeed() => _speed;

    /// <summary>
    /// Press "next" (+1) or "previous" (-1). Same entry point as the buttons.
    /// Invalid rest-state commands are ignored. During a turn every command is
    /// queued and accelerates the turn in progress.
    /// </summary>
    public void RequestTurn(int direction)
    {
        if (direction != 1 && direction != -1)
            return;

        if (Active)
        {
            _pending.Add(direction);
            AccelerateActiveTurn();
            EmitSignal(SignalName.QueueChanged, _pending.Count);
            UpdateButtons();
            return;
        }

        if (!IsValidTurn(direction, LeafState))
            return;

        _pending.Add(direction);
        EmitSignal(SignalName.QueueChanged, _pending.Count);
        StartNextQueuedTurn();
        RefreshVisuals();
        UpdateButtons();
    }

    // -----------------------------------------------------------------------
    // Queue + clock. Kept free of frame waiting for deterministic Advance().
    // -----------------------------------------------------------------------

    private bool IsValidTurn(int direction, int state)
    {
        if (direction == 1)
            return state < _spreadCount - 1;
        if (direction == -1)
            return state > 0;
        return false;
    }

    private void StartNextQueuedTurn()
    {
        while (_pending.Count > 0)
        {
            int direction = _pending[0];
            _pending.RemoveAt(0);
            EmitSignal(SignalName.QueueChanged, _pending.Count);
            if (!IsValidTurn(direction, LeafState))
            {
                // A queued action may have become impossible because an earlier
                // queued turn moved the spread. Skip it, never replay sideways.
                continue;
            }
            Active = true;
            ActiveDirection = direction;
            ActiveStartState = LeafState;
            ActiveLeaf = Mathf.Min(ActiveStartState, ActiveStartState + direction);
            Progress = 0f;
            _speed = 1f / TurnDuration;
            AccelerationCount = 0;
            EmitSignal(SignalName.TurnStarted, direction);
            return;
        }
        Active = false;
        ActiveDirection = 0;
        ActiveLeaf = -1;
        Progress = 0f;
        _speed = 0f;
    }

    private void AccelerateActiveTurn()
    {
        float remainingProgress = 1f - Progress;
        if (remainingProgress <= 0f || _speed <= 0f)
            return;
        AccelerationCount++;
        float remainingTime = remainingProgress / _speed;
        if (remainingTime <= MinRemainingTime + 0.0001f)
            return;
        float newRemaining = Mathf.Max(remainingTime * 0.5f, MinRemainingTime);
        _speed = remainingProgress / newRemaining;
    }

    public void Advance(float delta)
    {
        if (!Active)
            return;
        float remaining = Mathf.Max(delta, 0f);
        while (Active)
        {
            float timeToFinish = (1f - Progress) / _speed;
            if (remaining < timeToFinish - 0.0000001f)
            {
                Progress += _speed * remaining;
                break;
            }
            remaining -= timeToFinish;
            Progress = 1f;
            FinishActiveTurn();
            if (remaining <= 0f)
                break;
        }
        RefreshVisuals();
        UpdateButtons();
    }

    private void FinishActiveTurn()
    {
        int finishedDirection = ActiveDirection;
        LeafState = ActiveStartState + finishedDirection;
        Active = false;
        ActiveDirection = 0;
        ActiveLeaf = -1;
        Progress = 0f;
        _speed = 0f;
        EmitSignal(SignalName.TurnFinished, finishedDirection);
        EmitSignal(SignalName.PageStateChanged, LeafState);
        // Start the next queued action immediately. Visual refresh happens after
        // Advance's loop so several actions can settle in one tick.
        StartNextQueuedTurn();
    }

    private void OnPreviousPressed() => RequestTurn(-1);

    private void OnNextPressed() => RequestTurn(1);

    private void UpdateButtons()
    {
        // While a page moves both buttons stay clickable; either queues a
        // command and speeds the current turn. At rest only valid ones enable.
        _previousButton.Disabled = !Active && LeafState <= 0;
        _nextButton.Disabled = !Active && LeafState >= _spreadCount - 1;
    }

    // -----------------------------------------------------------------------
    // Leaf geometry
    // -----------------------------------------------------------------------

    private static float BendProfile(float s) => s * s * (3f - 2f * s);

    private static float EasedProgress(float value) => value * value * (3f - 2f * value);

    private static Vector2 ProjectPoint(Vector3 p)
    {
        float k = CameraDistance / (CameraDistance - p.Z);
        return new Vector2(BookCenter.X + p.X * k, BookCenter.Y + p.Y * k);
    }

    private static float SmoothStepRange(float from, float to, float x)
    {
        float t = Mathf.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private void RefreshVisuals()
    {
        var shadowMesh = (ArrayMesh)_shadowDisplay.Mesh;
        shadowMesh.ClearSurfaces();

        for (int k = 0; k < _leafCount; k++)
        {
            float theta;
            bool withShadow;
            if (Active && k == ActiveLeaf)
            {
                float eased = EasedProgress(Progress);
                theta = ActiveDirection == 1 ? Mathf.Pi * eased : Mathf.Pi * (1f - eased);
                withShadow = true;
            }
            else if (Active)
            {
                // The other leaf stays where it was before this turn started.
                theta = ActiveStartState > k ? Mathf.Pi : 0f;
                withShadow = false;
            }
            else
            {
                theta = LeafState > k ? Mathf.Pi : 0f;
                withShadow = false;
            }

            // Stack order: sheets on the left rise with k; sheets on the right
            // rise with smaller k. The moving sheet is on top and its shadow
            // sits immediately below it. Base pages stay at z=1.
            bool restsLeft = Active ? ActiveStartState > k : LeafState > k;
            int z;
            if (Active && k == ActiveLeaf)
                z = 1001;
            else if (restsLeft)
                z = 2 + k;
            else
                z = 2 * _spreadCount - k;
            _leafDisplays[k].ZIndex = z;
            bool changed = Mathf.Abs(theta - _leafLastTheta[k]) > 0.00001f
                || withShadow != _leafLastShadow[k];
            if (changed)
            {
                BuildSheetMesh(_leafDisplays[k], theta, withShadow);
                _leafLastTheta[k] = theta;
                _leafLastShadow[k] = withShadow;
            }
        }
    }

    private void BuildSheetMesh(MeshInstance2D display, float theta, bool withShadow)
    {
        int ns1 = Slices + 1;
        int nv1 = Rows + 1;
        var points = new Vector3[ns1 * nv1];
        var shadowMesh = (ArrayMesh)_shadowDisplay.Mesh;

        // Original bend envelope: rises smoothly, peaks upright, falls flat.
        // Same geometry/motion as the earlier smooth version; no camera offset.
        float envelope = Mathf.Max(Mathf.Sin(theta), 0f);
        float amplitude = BendAmount * Mathf.Pow(envelope, BendPower);
        float skewTerm = SkewAmount * Mathf.Sin(theta);
        float step = 1f / Slices;

        // Integrate a strip of little rigid cross-sections. Each row v has its
        // own slightly different bend/twist so the corners lift unevenly.
        for (int j = 0; j < nv1; j++)
        {
            float v = (float)j / Rows;
            float centredV = v - 0.5f;
            float twistFactor = 1f + TwistAmount * centredV;
            float skewOffset = skewTerm * centredV;
            int rowStart = j * ns1;
            float x = 0f;
            float z = 0f;
            float y = centredV * DisplayH;
            points[rowStart] = new Vector3(0f, y, 0f);
            float previousPhi = Mathf.Clamp(
                theta - amplitude * BendProfile(0f) * twistFactor + skewOffset,
                0f, Mathf.Pi);
            for (int i = 1; i < ns1; i++)
            {
                float s = (float)i / Slices;
                float phi = Mathf.Clamp(
                    theta - amplitude * BendProfile(s) * twistFactor + skewOffset,
                    0f, Mathf.Pi);
                x += 0.5f * (Mathf.Cos(previousPhi) + Mathf.Cos(phi)) * step * DisplayW;
                z += 0.5f * (Mathf.Sin(previousPhi) + Mathf.Sin(phi)) * step * DisplayW;
                points[rowStart + i] = new Vector3(x, y, z);
                previousPhi = phi;
            }
        }

        // Normals come from the grid itself. They drive painted lighting and
        // tell us which printed side faces the top-down camera.
        var normals = new Vector3[ns1 * nv1];
        for (int j = 0; j < nv1; j++)
        {
            int j0 = Mathf.Max(j - 1, 0);
            int j1 = Mathf.Min(j + 1, Rows);
            for (int i = 0; i < ns1; i++)
            {
                int i0 = Mathf.Max(i - 1, 0);
                int i1 = Mathf.Min(i + 1, Slices);
                Vector3 alongS = points[j * ns1 + i1] - points[j * ns1 + i0];
                Vector3 alongV = points[j1 * ns1 + i] - points[j0 * ns1 + i];
                Vector3 normal = alongS.Cross(alongV);
                if (normal.LengthSquared() < 0.000000001f)
                    normal = new Vector3(0f, 0f, 1f);
                else
                    normal = normal.Normalized();
                normals[j * ns1 + i] = normal;
            }
        }

        // DISPLAY-ONLY FIX: choose ONE dominant printed side for the whole
        // sheet. Painting per-cell made a seam where the curl crosses vertical.
        // Geometry, timing, camera and lighting are untouched.
        float netFacing = 0f;
        for (int index = 0; index < normals.Length; index++)
            netFacing += normals[index].Z;
        bool frontSide = netFacing >= 0f;

        // Vertex shading is computed once per grid vertex.
        var vertexColors = new Color[points.Length];
        for (int index = 0; index < points.Length; index++)
        {
            Vector3 normal = normals[index];
            if (normal.Z < 0f)
                normal = -normal; // the side facing the camera is the lit side
            float lambert = Mathf.Max(normal.Dot(_light), 0f);
            float shade = RestShade * (Ambient + Diffuse * lambert) / _flatDenominator;
            shade = Mathf.Clamp(shade, 0.44f, 0.995f);
            vertexColors[index] = new Color(shade, shade, shade, 1f);
        }

        // Painter-order cells from low to high, so raised (nearer) parts cover
        // lower parts if the curl ever folds back over itself.
        var cells = new List<Cell>(Slices * Rows);
        for (int j = 0; j < Rows; j++)
        {
            for (int i = 0; i < Slices; i++)
            {
                int a = j * ns1 + i;
                int b = a + 1;
                int c = a + ns1 + 1;
                int d = a + ns1;
                cells.Add(new Cell
                {
                    Depth = points[a].Z + points[b].Z + points[c].Z + points[d].Z,
                    A = a,
                    B = b,
                    C = c,
                    D = d,
                });
            }
        }
        cells.Sort((first, second) => second.Depth.CompareTo(first.Depth));

        var vertices = new List<Vector2>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        var shadowVertices = new List<Vector2>();
        var shadowUvs = new List<Vector2>();
        var shadowColors = new List<Color>();
        // Directional shadow projection onto the table plane.
        float shadowDx = _light.X / _light.Z;
        float shadowDy = _light.Y / _light.Z;
        float shadowHeight = DisplayH * 0.58f;
        var shadowTint = new Color(0.105f, 0.068f, 0.045f, 1f);
        int[] ordered = new int[6];

        foreach (Cell cell in cells)
        {
            ordered[0] = cell.A;
            ordered[1] = cell.B;
            ordered[2] = cell.C;
            ordered[3] = cell.A;
            ordered[4] = cell.C;
            ordered[5] = cell.D;

            if (withShadow)
            {
                // The whole sheet casts the shadow, including the layer hidden
                // from the camera, so the shadow stays smooth and continuous.
                foreach (int gridIndex in ordered)
                {
                    Vector3 p = points[gridIndex];
                    float s = (float)(gridIndex % ns1) / Slices;
                    float v = (float)(gridIndex / ns1) / Rows;
                    shadowVertices.Add(new Vector2(
                        BookCenter.X + p.X - p.Z * shadowDx,
                        BookCenter.Y + p.Y - p.Z * shadowDy));
                    shadowUvs.Add(new Vector2(s, v));
                    float heightFactor = SmoothStepRange(0f, shadowHeight, p.Z);
                    float alpha = CastShadowStrength * heightFactor;
                    shadowColors.Add(new Color(shadowTint.R, shadowTint.G, shadowTint.B, alpha));
                }
            }

            // LAYER OCCLUSION, DISPLAY ONLY: paint just the dominant-facing
            // layer. Points on the crest (|facing|≈0) are kept so the boundary
            // stays closed and smooth.
            float facing = normals[cell.A].Z + normals[cell.B].Z + normals[cell.C].Z + normals[cell.D].Z;
            if (frontSide)
            {
                if (facing < -0.002f)
                    continue;
            }
            else
            {
                if (facing > 0.002f)
                    continue;
            }

            // One printed side for the entire visible sheet, decided by net facing.
            foreach (int gridIndex in ordered)
            {
                float s = (float)(gridIndex % ns1) / Slices;
                float v = (float)(gridIndex / ns1) / Rows;
                vertices.Add(ProjectPoint(points[gridIndex]));
                // RGB is per-vertex light. Alpha is the side switch consumed by
                // page_surface.gdshader: 1 = front/right, 0 = back/left page.
                Color shade = vertexColors[gridIndex];
                colors.Add(new Color(shade.R, shade.G, shade.B, frontSide ? 1f : 0f));
                // (s, v) only; the shader maps it to the corresponding half of
                // the live SubViewport texture(s), no atlas or offline split.
                uvs.Add(new Vector2(s, v));
            }
        }

        var leafArrays = new Godot.Collections.Array();
        leafArrays.Resize((int)Mesh.ArrayType.Max);
        leafArrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        leafArrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        leafArrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        var leafMesh = (ArrayMesh)display.Mesh;
        leafMesh.ClearSurfaces();
        leafMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, leafArrays);

        if (withShadow && CastShadowStrength > 0f && envelope > 0.0001f)
        {
            var shadowArrays = new Godot.Collections.Array();
            shadowArrays.Resize((int)Mesh.ArrayType.Max);
            shadowArrays[(int)Mesh.ArrayType.Vertex] = shadowVertices.ToArray();
            shadowArrays[(int)Mesh.ArrayType.TexUV] = shadowUvs.ToArray();
            shadowArrays[(int)Mesh.ArrayType.Color] = shadowColors.ToArray();
            shadowMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, shadowArrays);
        }
    }

    // -----------------------------------------------------------------------
    // Buttons: inline theme so the scene runs with no extra setup.
    // -----------------------------------------------------------------------

    private static FontVariation ButtonFont(float weight)
    {
        var font = new FontVariation
        {
            BaseFont = GD.Load<FontFile>("res://场景(C#)/地图/book_flip/assets/fonts/NotoSerifSC-VF.ttf"),
            VariationOpentype = new Godot.Collections.Dictionary { { "wght", weight } },
        };
        return font;
    }

    private static StyleBoxFlat ButtonStyle(
        Color background,
        Color border,
        int borderWidth,
        Color shadowColor,
        int shadowSize,
        Vector2 shadowOffset)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            CornerDetail = 10,
            AntiAliasing = true,
            ShadowColor = shadowColor,
            ShadowSize = shadowSize,
            ShadowOffset = shadowOffset,
            ContentMarginLeft = 46f,
            ContentMarginRight = 46f,
            ContentMarginTop = 14f,
            ContentMarginBottom = 16f,
        };
        style.SetBorderWidthAll(borderWidth);
        style.SetCornerRadiusAll(28);
        return style;
    }

    private void SetupButtons()
    {
        FontVariation font = ButtonFont(650f);
        StyleBoxFlat normal = ButtonStyle(
            Color.FromHtml("#214f52"), Color.FromHtml("#d3b070"), 2,
            new Color(0.10f, 0.07f, 0.04f, 0.32f), 8, new Vector2(0f, 5f));
        StyleBoxFlat hover = ButtonStyle(
            Color.FromHtml("#2d6566"), Color.FromHtml("#f1d18d"), 2,
            new Color(0.10f, 0.07f, 0.04f, 0.36f), 10, new Vector2(0f, 6f));
        StyleBoxFlat pressed = ButtonStyle(
            Color.FromHtml("#173b3e"), Color.FromHtml("#bf9a5b"), 2,
            new Color(0.08f, 0.055f, 0.035f, 0.25f), 4, new Vector2(0f, 2f));
        StyleBoxFlat disabled = ButtonStyle(
            new Color(0.16f, 0.23f, 0.22f, 0.43f), new Color(0.72f, 0.65f, 0.52f, 0.40f), 2,
            new Color(0.08f, 0.06f, 0.04f, 0.10f), 4, new Vector2(0f, 2f));
        disabled.ContentMarginTop = 15f; // optically centred with no raised shadow

        var focus = new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0f),
            BorderColor = Color.FromHtml("#ffe2a2"),
            CornerDetail = 10,
            AntiAliasing = true,
        };
        focus.SetBorderWidthAll(3);
        focus.SetCornerRadiusAll(30);

        foreach (Button button in new[] { _previousButton, _nextButton })
        {
            button.AddThemeStyleboxOverride("normal", normal);
            button.AddThemeStyleboxOverride("hover", hover);
            button.AddThemeStyleboxOverride("pressed", pressed);
            button.AddThemeStyleboxOverride("disabled", disabled);
            button.AddThemeStyleboxOverride("focus", focus);
            button.AddThemeFontOverride("font", font);
            button.AddThemeFontSizeOverride("font_size", 34);
            button.AddThemeColorOverride("font_color", Color.FromHtml("#f7ebcf"));
            button.AddThemeColorOverride("font_hover_color", Color.FromHtml("#fff6df"));
            button.AddThemeColorOverride("font_pressed_color", Color.FromHtml("#ecd7ac"));
            button.AddThemeColorOverride("font_focus_color", Color.FromHtml("#f7ebcf"));
            button.AddThemeColorOverride("font_hover_pressed_color", Color.FromHtml("#ecd7ac"));
            button.AddThemeColorOverride("font_disabled_color", new Color(0.80f, 0.74f, 0.64f, 0.62f));
            button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        }
    }
    private void BindLevelPointClicks()
    {
        foreach (SpreadPage page in _pageContainer.Pages)
        {
            BindLevelPointClicksRecursive(page);
        }
    }

    private void BindLevelPointClicksRecursive(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is LevelPoint point)
            {
                point.Clicked += OnLevelPointClicked;
            }

            BindLevelPointClicksRecursive(child);
        }
    }

    private void OnLevelPointClicked(LevelPoint point)
    {
        // 菜单已经打开或正在播放动画时，不重复触发
        if (_readyPage.Visible || _readyPage.IsTransitioning)
            return;

        GD.Print($"打开战斗准备界面：{point.Name}");
        PlayReadyPageIntro();
    }

    private void PreloadStartTarget()
    {
        SubMenu startMenu = GetNodeOrNull<SubMenu>(
            "UI/战斗准备菜单/HoloContent/背景底版/StartButton/SubMenu");
        if (startMenu != null)
            GildedPageRift.Prewarm(startMenu, GetTree());
    }
}
