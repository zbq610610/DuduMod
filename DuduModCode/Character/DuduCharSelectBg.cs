using Godot;

namespace DuduMod.DuduModCode.Character;

/// <summary>
/// 嘟嘟选角背景：先完整播放一遍视频（无特效，带声音），播完后切到定格画面，再淡入循环特效：
/// 呼吸起伏、底部雾气流动、身后魔法阵明暗呼吸、闪烁星芒、上升光点。
/// 所有坐标都按视频原尺寸 1280×720 设计，再整体缩放铺满屏幕（保持比例、超出部分裁掉）。
/// 游戏每次选中嘟嘟都会重新创建这个节点，所以每次选中都会从头播放。
/// </summary>
public partial class DuduCharSelectBg : Control
{
    private const float DesignW = 1280f, DesignH = 720f;
    private const string VideoPath = MainFile.ResPath + "/videos/dudu_select.ogv";
    private const string StillPath = MainFile.ResPath + "/videos/dudu_select_last.png";

    private Control _frame = null!;
    private VideoStreamPlayer? _video;
    private TextureRect _still = null!;
    private Control _fx = null!;
    private bool _switched;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;

        _frame = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(DesignW, DesignH) };
        AddChild(_frame);

        var stream = ResourceLoader.Exists(VideoPath) ? GD.Load<VideoStream>(VideoPath) : null;
        if (stream != null)
        {
            _video = new VideoStreamPlayer
            {
                Stream = stream,
                Expand = true,
                // 走游戏自己的 Godot 音频通道 "SFX"：游戏会按设置里的主音量、音效音量调它，后台静音也生效（见官方 NDebugAudioManager）。
                Bus = AudioServer.GetBusIndex("SFX") >= 0 ? "SFX" : "Master",
                MouseFilter = MouseFilterEnum.Ignore,
                Size = new Vector2(DesignW, DesignH),
            };
            _frame.AddChild(_video);
            _video.Finished += SwitchToStill;
        }

        _still = new TextureRect
        {
            Texture = GD.Load<Texture2D>(StillPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(DesignW, DesignH),
            Modulate = new Color(1, 1, 1, 0),
            Material = new ShaderMaterial { Shader = new Shader { Code = BreathShader } },
        };
        _frame.AddChild(_still);

        _fx = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(DesignW, DesignH), Modulate = new Color(1, 1, 1, 0) };
        _frame.AddChild(_fx);
        BuildEffects();


        Layout();

        if (_video != null) _video.Play();
        else SwitchToStill();
    }

    private Rect2 _lastVisible;

    public override void _Process(double delta) => Layout();

    /// <summary>
    /// 按“屏幕上真正看得到的区域”把 1280×720 等比铺满（cover）并居中。
    /// 不能用本节点自身的 Size：游戏的背景容器比屏幕大、还带缩放，实测会放大约 2 倍把头切掉。
    /// </summary>
    private void Layout()
    {
        var inv = GetGlobalTransform().AffineInverse();
        var vp = GetViewportRect();
        var a = inv * vp.Position;
        var b = inv * vp.End;
        var visible = new Rect2(a, b - a).Abs();
        if (visible.Size.X <= 0 || visible.Size.Y <= 0 || visible.IsEqualApprox(_lastVisible)) return;
        _lastVisible = visible;
        float scale = Mathf.Max(visible.Size.X / DesignW, visible.Size.Y / DesignH);
        _frame.Scale = new Vector2(scale, scale);
        _frame.Position = visible.Position + (visible.Size - new Vector2(DesignW, DesignH) * scale) / 2f;
    }

    private void SwitchToStill()
    {
        if (_switched || !IsInsideTree()) return;
        _switched = true;
        var tw = CreateTween();
        tw.TweenProperty(_still, "modulate:a", 1f, 0.4);
        tw.TweenProperty(_fx, "modulate:a", 1f, 1.5);
        if (_video != null) tw.TweenCallback(Callable.From(() => _video.Visible = false));
    }

    // ================= 特效 =================

    private void BuildEffects()
    {
        // 底部雾气（整条底边，缓慢横向流动）
        _fx.AddChild(ShaderRect(new Rect2(0, 430, DesignW, 290), FogShader));
        // 身后魔法阵明暗呼吸（魔法阵在头部右后方）
        _fx.AddChild(ShaderRect(new Rect2(620, -150, 600, 600), CircleShader));
        // 闪烁星芒
        _fx.AddChild(Twinkles());
        // 上升光点
        _fx.AddChild(Motes());
    }

    private static ColorRect ShaderRect(Rect2 r, string code)
    {
        var mat = new ShaderMaterial { Shader = new Shader { Code = code } };
        return new ColorRect
        {
            Position = r.Position,
            Size = r.Size,
            MouseFilter = MouseFilterEnum.Ignore,
            Material = mat,
        };
    }

    private static CpuParticles2D Twinkles()
    {
        var p = new CpuParticles2D
        {
            Amount = 12,
            Lifetime = 2.6,
            Texture = StarTexture(48),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(380, 300),
            Position = new Vector2(860, 330),
            Gravity = Vector2.Zero,
            InitialVelocityMin = 0, InitialVelocityMax = 0,
            ScaleAmountMin = 0.35f, ScaleAmountMax = 0.9f,
            ScaleAmountCurve = BellCurve(),
            Color = new Color(0.85f, 0.92f, 1f, 0.9f),
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Preprocess = 2.6,
        };
        return p;
    }

    private static CpuParticles2D Motes()
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.7f, 0.82f, 1f, 0f));
        ramp.SetColor(1, new Color(0.7f, 0.82f, 1f, 0f));
        ramp.AddPoint(0.2f, new Color(0.75f, 0.85f, 1f, 0.8f));
        ramp.AddPoint(0.75f, new Color(0.75f, 0.85f, 1f, 0.6f));
        return new CpuParticles2D
        {
            Amount = 36,
            Lifetime = 8,
            Texture = DotTexture(16),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(470, 160),
            Position = new Vector2(800, 600),
            Direction = new Vector2(0, -1),
            Spread = 25,
            Gravity = new Vector2(0, -4),
            InitialVelocityMin = 10, InitialVelocityMax = 28,
            ScaleAmountMin = 0.25f, ScaleAmountMax = 0.7f,
            ColorRamp = ramp,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Preprocess = 8,
        };
    }

    private static Curve BellCurve()
    {
        var c = new Curve();
        c.AddPoint(new Vector2(0, 0));
        c.AddPoint(new Vector2(0.5f, 1));
        c.AddPoint(new Vector2(1, 0));
        return c;
    }

    /// <summary>柔和圆点贴图。</summary>
    private static ImageTexture DotTexture(int size)
    {
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = new Vector2(x + 0.5f - r, y + 0.5f - r).Length() / r;
            float a = Mathf.Clamp(1f - d, 0f, 1f);
            img.SetPixel(x, y, new Color(1, 1, 1, a * a));
        }
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>十字星芒贴图（和定格画面里已有的星芒同款形状）。</summary>
    private static ImageTexture StarTexture(int size)
    {
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Abs(x + 0.5f - r) / r, dy = Mathf.Abs(y + 0.5f - r) / r;
            float rays = Mathf.Max(Mathf.Clamp(1f - dx, 0, 1) * Mathf.Clamp(1f - dy * 12f, 0, 1),
                                   Mathf.Clamp(1f - dy, 0, 1) * Mathf.Clamp(1f - dx * 12f, 0, 1));
            float core = Mathf.Clamp(1f - new Vector2(dx, dy).Length() * 4f, 0, 1);
            float a = Mathf.Clamp(rays * rays + core, 0, 1);
            img.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        return ImageTexture.CreateFromImage(img);
    }

    // ================= 着色器 =================

    /// <summary>胸腹区域轻微向外鼓起再收回，模拟呼吸。中心/半径为 UV（按定格画面估的位置）。</summary>
    private const string BreathShader = """
        shader_type canvas_item;
        uniform vec2 center = vec2(0.64, 0.66);
        uniform vec2 radius = vec2(0.22, 0.36);
        uniform float amp = 0.018;
        void fragment() {
            vec2 d = (UV - center) / radius;
            float m = 1.0 - smoothstep(0.35, 1.0, length(d));
            float b = sin(TIME * 1.6) * 0.5 + 0.5;
            vec2 uv = UV - (UV - center) * m * b * amp;
            COLOR = texture(TEXTURE, uv);
        }
        """;

    /// <summary>底部雾气：两层噪声横向流动，越靠下越浓。</summary>
    private const string FogShader = """
        shader_type canvas_item;
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
        }
        float fbm(vec2 p) { float v = 0.0, a = 0.5; for (int i = 0; i < 5; i++) { v += a * noise(p); p *= 2.0; a *= 0.5; } return v; }
        void fragment() {
            vec2 p = UV * vec2(4.0, 1.2);
            float n = fbm(p + vec2(TIME * 0.05, 0.0)) * 0.6 + fbm(p * 1.7 - vec2(TIME * 0.08, TIME * 0.01)) * 0.4;
            float h = smoothstep(0.0, 1.0, UV.y);
            float a = smoothstep(0.35, 0.8, n) * h * 0.35;
            COLOR = vec4(0.78, 0.84, 0.92, a);
        }
        """;

    /// <summary>魔法阵：一圈淡蓝光环 + 中心柔光，明暗缓慢呼吸（叠加混合）。</summary>
    private const string CircleShader = """
        shader_type canvas_item;
        render_mode blend_add;
        void fragment() {
            vec2 d = UV - vec2(0.5);
            float r = length(d) * 2.0;
            float pulse = 0.55 + 0.45 * sin(TIME * 1.1);
            float ring = exp(-pow((r - 0.78) / 0.035, 2.0)) * 0.14;
            float ring2 = exp(-pow((r - 0.62) / 0.02, 2.0)) * 0.08;
            float glow = (1.0 - smoothstep(0.0, 1.0, r)) * 0.10;
            float a = (ring + ring2 + glow) * pulse;
            COLOR = vec4(vec3(0.45, 0.65, 1.0) * a, 1.0);
        }
        """;
}
