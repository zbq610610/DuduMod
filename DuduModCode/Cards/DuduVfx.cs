using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;

namespace DuduMod.DuduModCode.Cards;

/// <summary>
/// 嘟嘟自制特效积木（方案 C，2026-12-10）。
/// - 全部用代码现场生成：Godot 自带节点（Sprite2D / Line2D / Polygon2D / CpuParticles2D / ColorRect）+ 代码写的着色器，
///   贴图用 GradientTexture2D 现场生成，不新增任何图片文件（塔罗牌除外，用户允许用塔罗卡图）。
///   做法和选角背景 DuduCharSelectBg 一样（那里的呼吸/雾气/魔法阵也是代码着色器）。
/// - 不定义自定义节点类，全部用 Tween 做动画，结束后 QueueFree。
/// - 挂在 NCombatRoom.Instance.CombatVfxContainer 下，坐标用全局坐标，和原版 VfxCmd 一致。
/// - 时长跟随游戏“快速模式”：Normal 1 倍、Fast 0.6 倍、Instant 不播。
/// </summary>
public static class DuduVfx
{
    // ───────────────────────── 基础 ─────────────────────────

    private static FastModeType Mode => SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;

    /// <summary>是否播放自制特效（测试模式 / 瞬间模式不播）。</summary>
    public static bool On => !TestMode.IsOn && Mode != FastModeType.Instant && NCombatRoom.Instance != null;

    /// <summary>时长系数：快速模式缩短到 0.6 倍。</summary>
    public static float K => Mode == FastModeType.Fast ? 0.6f : 1f;

    private static Node? Layer => NCombatRoom.Instance?.CombatVfxContainer;

    private static T? Add<T>(T node, Vector2 globalPos) where T : Node2D
    {
        var layer = Layer;
        if (layer == null) { node.QueueFree(); return null; }
        layer.AddChildSafely(node);
        node.GlobalPosition = globalPos;
        return node;
    }

    /// <summary>按快速模式缩放后等待（演出节奏用）。</summary>
    public static Task Wait(float seconds) => On ? Cmd.CustomScaledWait(seconds * 0.6f, seconds) : Task.CompletedTask;

    public static Vector2? Center(Creature c) => NCombatRoom.Instance?.GetCreatureNode(c)?.VfxSpawnPosition;
    public static Vector2? Floor(Creature c) => NCombatRoom.Instance?.GetCreatureNode(c)?.GetBottomOfHitbox();
    /// <summary>头部附近：从脚底指向中心再往上延伸 0.6 倍。</summary>
    public static Vector2? Head(Creature c) =>
        Center(c) is { } m && Floor(c) is { } f ? m + (m - f) * 0.6f : null;

    public static Vector2 ScreenSize => NGame.Instance?.GetViewportRect().Size ?? new Vector2(1920, 1080);

    private static readonly CanvasItemMaterial AddBlend = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

    private static GradientTexture2D? _soft;
    /// <summary>柔光圆点（中心白、边缘透明）。</summary>
    private static GradientTexture2D Soft => _soft ??= new GradientTexture2D
    {
        Gradient = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0)], Offsets = [0f, 1f] },
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Width = 128,
        Height = 128,
    };

    private static GradientTexture2D? _streak;
    /// <summary>细长光条（火花拖尾用，竖向）。</summary>
    private static GradientTexture2D Streak => _streak ??= new GradientTexture2D
    {
        Gradient = new Gradient { Colors = [new Color(1, 1, 1, 0), Colors.White, new Color(1, 1, 1, 0)], Offsets = [0f, 0.5f, 1f] },
        Fill = GradientTexture2D.FillEnum.Linear,
        FillFrom = new Vector2(0.5f, 0f),
        FillTo = new Vector2(0.5f, 1f),
        Width = 6,
        Height = 48,
    };

    private static GradientTexture2D? _paper;
    /// <summary>纸片 / 碎石（实心方块）。</summary>
    private static GradientTexture2D Square => _paper ??= new GradientTexture2D
    {
        Gradient = new Gradient { Colors = [Colors.White, Colors.White], Offsets = [0f, 1f] },
        Width = 16,
        Height = 20,
    };

    private static readonly Dictionary<string, Shader> Shaders = new();
    private static ShaderMaterial Mat(string code)
    {
        if (!Shaders.TryGetValue(code, out var sh)) Shaders[code] = sh = new Shader { Code = code };
        return new ShaderMaterial { Shader = sh };
    }

    private static Sprite2D QuadSprite(float size, Material mat) => new()
    {
        Texture = Soft,
        Scale = Vector2.One * (size / 128f),
        Material = mat,
    };

    private static void FreeAfter(Node node, Tween tw) => tw.Chain().TweenCallback(Callable.From(node.QueueFree));

    // ───────────────────────── 着色器 ─────────────────────────

    /// 冲击波环：prog 0→1 半径扩大、变细、变淡
    private const string RingShader = @"shader_type canvas_item; render_mode blend_add;
uniform vec4 col : source_color = vec4(1.0);
uniform float prog = 0.0;
uniform float thick = 0.08;
void fragment(){
  float d = distance(UV, vec2(0.5)) * 2.0;
  float w = thick * (1.0 - prog * 0.7);
  float a = smoothstep(w, 0.0, abs(d - prog)) * (1.0 - prog);
  COLOR = vec4(col.rgb, col.a * a);
}";

    /// 魔法阵：多层圆环 + 刻度 + 旋转符文格
    private const string CircleShader = @"shader_type canvas_item; render_mode blend_add;
uniform vec4 col : source_color = vec4(1.0);
uniform float alpha = 1.0;
uniform float spin = 0.0;
uniform float ticks = 24.0;
void fragment(){
  vec2 p = (UV - 0.5) * 2.0;
  float r = length(p);
  float ang = atan(p.y, p.x) + spin;
  float ring1 = smoothstep(0.03, 0.0, abs(r - 0.95));
  float ring2 = smoothstep(0.02, 0.0, abs(r - 0.78));
  float ring3 = smoothstep(0.015, 0.0, abs(r - 0.45));
  float tk = step(0.82, r) * step(r, 0.92) * smoothstep(0.25, 0.0, abs(fract(ang / 6.28318 * ticks) - 0.5) - 0.2);
  float runes = step(0.5, r) * step(r, 0.74) * step(0.55, fract(ang / 6.28318 * 12.0 + r * 3.0)) * 0.35;
  float star = smoothstep(0.02, 0.0, abs(sin(ang * 3.0 - spin * 2.0) * r - 0.0)) * step(r, 0.78) * 0.5;
  float a = (ring1 + ring2 + ring3 + tk + runes + star) * step(r, 1.0);
  COLOR = vec4(col.rgb, col.a * a * alpha);
}";

    /// 光柱：上下渐隐、边缘柔和、内部向上流动的噪声
    private const string PillarShader = @"shader_type canvas_item; render_mode blend_add;
uniform vec4 col : source_color = vec4(1.0);
uniform float alpha = 1.0;
float hash(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float noise(vec2 p){ vec2 i = floor(p); vec2 f = fract(p); f = f*f*(3.0-2.0*f);
  return mix(mix(hash(i), hash(i+vec2(1,0)), f.x), mix(hash(i+vec2(0,1)), hash(i+vec2(1,1)), f.x), f.y); }
void fragment(){
  float x = abs(UV.x - 0.5) * 2.0;
  float edge = smoothstep(1.0, 0.2, x);
  float core = smoothstep(0.35, 0.0, x);
  float v = smoothstep(0.0, 0.25, UV.y) * smoothstep(1.0, 0.75, UV.y);
  float n = noise(vec2(UV.x * 6.0, UV.y * 4.0 + TIME * 3.0));
  float a = (edge * (0.45 + 0.55 * n) + core) * v;
  COLOR = vec4(mix(col.rgb, vec3(1.0), core * 0.6), col.a * a * alpha);
}";

    /// 光束：中心白芯 + 外圈辉光 + 沿长度流动的波纹
    private const string BeamShader = @"shader_type canvas_item; render_mode blend_add;
uniform vec4 col : source_color = vec4(1.0);
uniform float alpha = 1.0;
void fragment(){
  float y = abs(UV.y - 0.5) * 2.0;
  float wav = sin(UV.x * 60.0 - TIME * 40.0) * 0.06;
  float core = smoothstep(0.30 + wav, 0.0, y);
  float glow = smoothstep(1.0, 0.0, y);
  vec3 c = mix(col.rgb, vec3(1.0), core);
  COLOR = vec4(c, (glow * col.a * 0.8 + core) * alpha);
}";

    /// 护盾泡：边缘亮、内部淡、表面流光
    private const string BubbleShader = @"shader_type canvas_item; render_mode blend_add;
uniform vec4 col : source_color = vec4(1.0);
uniform float alpha = 1.0;
void fragment(){
  vec2 p = (UV - 0.5) * 2.0;
  float r = length(p);
  float rim = smoothstep(0.75, 0.98, r) * step(r, 1.0);
  float fill = 0.12 * step(r, 1.0);
  float sheen = smoothstep(0.08, 0.0, abs(p.x + p.y * 0.6 - fract(TIME * 0.6) * 3.0 + 1.5)) * step(r, 1.0) * 0.5;
  float hex = step(0.92, fract((p.x + p.y * 0.577) * 6.0)) + step(0.92, fract((p.x - p.y * 0.577) * 6.0));
  float a = rim + fill + sheen + hex * 0.12 * step(r, 1.0);
  COLOR = vec4(col.rgb, col.a * a * alpha);
}";

    /// 溶解：噪声阈值 + 金色烧边（塔罗牌消散用）
    private const string DissolveShader = @"shader_type canvas_item;
uniform float amount = 0.0;
uniform vec4 edge : source_color = vec4(1.0, 0.8, 0.3, 1.0);
uniform float glow = 0.0;
float hash(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float noise(vec2 p){ vec2 i = floor(p); vec2 f = fract(p); f = f*f*(3.0-2.0*f);
  return mix(mix(hash(i), hash(i+vec2(1,0)), f.x), mix(hash(i+vec2(0,1)), hash(i+vec2(1,1)), f.x), f.y); }
void fragment(){
  vec4 t = texture(TEXTURE, UV);
  float n = noise(UV * 9.0) * 0.7 + noise(UV * 23.0) * 0.3;
  float cut = amount * 1.15;
  if (n < cut) discard;
  float e = smoothstep(cut + 0.08, cut, n) * step(0.001, amount);
  vec2 b = min(UV, 1.0 - UV);
  float border = smoothstep(0.03, 0.0, min(b.x, b.y)) * glow;
  vec3 c = mix(t.rgb, edge.rgb, max(e, border));
  c += edge.rgb * glow * 0.25;
  COLOR = vec4(c, t.a);
}";

    /// 空气扭曲冲击波：读取屏幕画面，沿一圈向外推挤（重击、爆炸、大招用）
    private const string DistortShader = @"shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float prog = 0.0;
uniform float strength = 0.035;
void fragment(){
  vec2 d = UV - 0.5;
  float r = length(d) * 2.0;
  float band = smoothstep(0.2, 0.0, abs(r - prog)) * (1.0 - prog) * step(r, 1.0);
  vec2 off = normalize(d + vec2(0.00001)) * band * strength;
  vec3 c = texture(screen_tex, SCREEN_UV - off).rgb;
  COLOR = vec4(c + vec3(band * 0.06), smoothstep(0.0, 0.04, band));
}";

    /// 光芒：一圈旋转的放射光束 + 白色中心（圣光、金光、塔罗用）
    private const string RaysShader = @"shader_type canvas_item; render_mode blend_add;
uniform vec4 col : source_color = vec4(1.0);
uniform float alpha = 1.0;
uniform float spin = 0.0;
uniform float count = 12.0;
void fragment(){
  vec2 p = (UV - 0.5) * 2.0;
  float r = length(p);
  float ang = atan(p.y, p.x);
  float ray = pow(abs(sin((ang + spin) * count * 0.5)), 10.0);
  float ray2 = pow(abs(sin((ang - spin * 0.7) * (count * 0.5 + 3.0) + 1.3)), 18.0) * 0.6;
  float fall = smoothstep(1.0, 0.1, r) * smoothstep(0.0, 0.12, r);
  float core = smoothstep(0.32, 0.0, r);
  COLOR = vec4(mix(col.rgb, vec3(1.0), core * 0.7), col.a * ((ray + ray2) * fall + core) * alpha);
}";

    /// 屏幕边缘泛光（能力牌、大招的氛围）
    private const string EdgeShader = @"shader_type canvas_item; render_mode blend_add;
uniform vec4 col : source_color = vec4(1.0);
uniform float alpha = 1.0;
void fragment(){
  vec2 p = abs(UV - 0.5) * 2.0;
  float e = smoothstep(0.6, 1.0, max(p.x * 0.92, p.y));
  float e2 = smoothstep(0.7, 1.45, length(p));
  COLOR = vec4(col.rgb, col.a * max(e * 0.55, e2) * alpha);
}";

    // ───────────────────────── 积木 ─────────────────────────

    /// <summary>柔光：从 0.5 倍放大到 1 倍并淡出。</summary>
    public static void Glow(Vector2 pos, Color c, float radius, float dur = 0.4f, float startScale = 0.5f)
    {
        if (!On) return;
        var s = Add(new Sprite2D { Texture = Soft, Material = AddBlend, Modulate = c, Scale = Vector2.One * (radius * 2 / 128f * startScale) }, pos);
        if (s == null) return;
        var tw = s.CreateTween().SetParallel();
        tw.TweenProperty(s, "scale", Vector2.One * (radius * 2 / 128f), dur * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tw.TweenProperty(s, "modulate:a", 0f, dur * K).SetEase(Tween.EaseType.In);
        FreeAfter(s, tw);
    }

    /// <summary>冲击波环。squash &lt; 1 时压扁成地面上的椭圆。</summary>
    public static void Ring(Vector2 pos, Color c, float radius, float dur = 0.45f, float thick = 0.10f, float squash = 1f, bool inward = false)
    {
        if (!On) return;
        var mat = Mat(RingShader);
        mat.SetShaderParameter("col", c);
        mat.SetShaderParameter("thick", thick);
        var s = Add(QuadSprite(radius * 2, mat), pos);
        if (s == null) return;
        s.Scale = new Vector2(s.Scale.X, s.Scale.Y * squash);
        var tw = s.CreateTween();
        // inward：从外向内收缩（蓄力），越收越亮
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("prog", v)), inward ? 1f : 0.05f, inward ? 0.08f : 1f, dur * K)
            .SetEase(inward ? Tween.EaseType.In : Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        FreeAfter(s, tw);
    }

    /// <summary>粒子爆发。dir = null 表示四面八方；streak = 拖尾火花；gravity 为正往下掉。</summary>
    public static void Burst(Vector2 pos, Color c, int amount = 24, float speed = 500f, float life = 0.5f, float size = 1f,
        float gravity = 0f, bool streak = false, Vector2? dir = null, float spread = 180f, Color? endColor = null,
        float emitRadius = 0f, bool square = false, float radialAccel = 0f, float damping = 0f)
    {
        if (!On) return;
        var p = new CpuParticles2D
        {
            Emitting = false,
            OneShot = true,
            Explosiveness = 1f,
            Amount = Math.Max(1, amount),
            Lifetime = life * K,
            Texture = streak ? Streak : square ? Square : Soft,
            Direction = dir ?? Vector2.Right,
            Spread = dir == null ? 180f : spread,
            Gravity = new Vector2(0, gravity),
            InitialVelocityMin = speed * 0.45f,
            InitialVelocityMax = speed,
            ScaleAmountMin = (square ? 0.5f : streak ? 0.6f : 0.10f) * size,
            ScaleAmountMax = (square ? 1.1f : streak ? 1.2f : 0.28f) * size,
            DampingMin = damping,
            DampingMax = damping * 1.5f,
            RadialAccelMin = radialAccel,
            RadialAccelMax = radialAccel,
            AngleMin = square ? 0 : 0,
            AngleMax = square ? 360 : 0,
            AngularVelocityMin = square ? -360 : 0,
            AngularVelocityMax = square ? 360 : 0,
            ColorRamp = new Gradient { Colors = [c, endColor ?? new Color(c, 0f)], Offsets = [0f, 1f] },
            Material = square ? null : AddBlend,
            LocalCoords = false,
        };
        if (emitRadius > 0)
        {
            p.EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere;
            p.EmissionSphereRadius = emitRadius;
        }
        if (streak) p.SetParticleFlag(CpuParticles2D.ParticleFlags.AlignYToVelocity, true);
        if (Add(p, pos) == null) return;
        p.Emitting = true;
        var tw = p.CreateTween();
        tw.TweenInterval(life * K + 0.2f);
        FreeAfter(p, tw);
    }

    /// <summary>矩形区域持续落下的粒子（代码雨、纸片雨、花瓣）。</summary>
    public static void Rain(Vector2 center, Vector2 extents, Color c, int amount, float dur, float fallSpeed, bool streak, bool square = false, float size = 1f, float sway = 0f)
    {
        if (!On) return;
        var p = new CpuParticles2D
        {
            Emitting = false,
            OneShot = true,
            Explosiveness = 0f,
            Amount = amount,
            Lifetime = dur * 0.7f * K,
            Texture = streak ? Streak : square ? Square : Soft,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = extents,
            Direction = Vector2.Down,
            Spread = 8f,
            Gravity = Vector2.Zero,
            InitialVelocityMin = fallSpeed * 0.7f,
            InitialVelocityMax = fallSpeed,
            ScaleAmountMin = (square ? 0.6f : streak ? 0.8f : 0.12f) * size,
            ScaleAmountMax = (square ? 1.1f : streak ? 1.6f : 0.25f) * size,
            TangentialAccelMin = -sway,
            TangentialAccelMax = sway,
            AngleMin = 0,
            AngleMax = square ? 360 : 0,
            AngularVelocityMin = square ? -200 : 0,
            AngularVelocityMax = square ? 200 : 0,
            ColorRamp = new Gradient { Colors = [new Color(c, 0f), c, c, new Color(c, 0f)], Offsets = [0f, 0.1f, 0.75f, 1f] },
            Material = square ? null : AddBlend,
            LocalCoords = false,
        };
        if (streak) p.SetParticleFlag(CpuParticles2D.ParticleFlags.AlignYToVelocity, true);
        if (Add(p, center) == null) return;
        p.Emitting = true;
        var tw = p.CreateTween();
        tw.TweenInterval(dur * K + 0.3f);
        FreeAfter(p, tw);
    }

    /// <summary>光束：从 a 射到 b，宽度先张开再收回。</summary>
    public static void Beam(Vector2 a, Vector2 b, Color c, float width, float dur = 0.45f)
    {
        if (!On) return;
        var mat = Mat(BeamShader);
        mat.SetShaderParameter("col", c);
        var line = new Line2D
        {
            Points = [Vector2.Zero, b - a],
            Width = 0f,
            Texture = Soft,
            TextureMode = Line2D.LineTextureMode.Stretch,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round,
            Material = mat,
        };
        if (Add(line, a) == null) return;
        var tw = line.CreateTween();
        tw.TweenProperty(line, "width", width, dur * 0.2f * K).SetEase(Tween.EaseType.Out);
        tw.TweenInterval(dur * 0.45f * K);
        tw.TweenProperty(line, "width", 0f, dur * 0.35f * K).SetEase(Tween.EaseType.In);
        FreeAfter(line, tw);
    }

    private static Vector2[] Jagged(Vector2 a, Vector2 b, float jitter, int segments)
    {
        var pts = new Vector2[segments + 1];
        var dir = b - a;
        var normal = new Vector2(-dir.Y, dir.X).Normalized();
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float j = (i == 0 || i == segments) ? 0 : (GD.Randf() * 2 - 1) * jitter;
            pts[i] = dir * t + normal * j;
        }
        return pts;
    }

    /// <summary>闪电：折线，闪烁 flickers 次（每次重新生成折线），外圈宽辉光 + 内芯白线。</summary>
    public static void Lightning(Vector2 a, Vector2 b, Color c, float dur = 0.35f, int flickers = 3, float width = 6f)
    {
        if (!On) return;
        int seg = Math.Max(6, (int)(a.DistanceTo(b) / 40f));
        float jit = Math.Min(60f, a.DistanceTo(b) * 0.08f);
        var glow = new Line2D { Width = width * 4, DefaultColor = new Color(c, 0.45f), Material = AddBlend, JointMode = Line2D.LineJointMode.Round };
        var core = new Line2D { Width = width, DefaultColor = new Color(1, 1, 1, 0.95f), Material = AddBlend, JointMode = Line2D.LineJointMode.Round };
        glow.Points = core.Points = Jagged(a, b, jit, seg);
        if (Add(glow, a) == null) return;
        Add(core, a);
        var tw = glow.CreateTween();
        float step = dur * K / (flickers + 1);
        for (int i = 0; i < flickers; i++)
        {
            tw.TweenInterval(step);
            tw.TweenCallback(Callable.From(() => { var pts = Jagged(a, b, jit, seg); glow.Points = pts; core.Points = pts; }));
        }
        tw.TweenProperty(glow, "modulate:a", 0f, step);
        tw.Parallel().TweenProperty(core, "modulate:a", 0f, step);
        tw.TweenCallback(Callable.From(() => { glow.QueueFree(); core.QueueFree(); }));
    }

    /// <summary>弧形斩击：两头尖中间粗的月牙，扫过 arc 度后淡出。</summary>
    public static void Slash(Vector2 center, float radius, float rotDeg, Color c, float width = 28f, float dur = 0.3f, float arcDeg = 150f)
    {
        if (!On) return;
        const int n = 24;
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = Mathf.DegToRad(-arcDeg / 2 + arcDeg * i / n);
            pts[i] = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius;
        }
        var wc = new Curve();
        wc.AddPoint(new Vector2(0, 0));
        wc.AddPoint(new Vector2(0.55f, 1));
        wc.AddPoint(new Vector2(1, 0));
        var grad = new Gradient { Colors = [new Color(c, 0f), c, Colors.White], Offsets = [0f, 0.6f, 1f] };
        var glow = new Line2D { Points = pts, Width = width * 2.2f, WidthCurve = wc, DefaultColor = new Color(c, 0.35f), Material = AddBlend };
        var core = new Line2D { Points = pts, Width = width, WidthCurve = wc, Gradient = grad, Material = AddBlend };
        var root = new Node2D { RotationDegrees = rotDeg };
        root.AddChild(glow);
        root.AddChild(core);
        if (Add(root, center) == null) return;
        root.Scale = new Vector2(0.6f, 0.6f);
        var tw = root.CreateTween().SetParallel();
        tw.TweenProperty(root, "scale", Vector2.One * 1.15f, dur * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        tw.TweenProperty(root, "rotation_degrees", rotDeg + 25f, dur * K).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(root, "modulate:a", 0f, dur * K).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        FreeAfter(root, tw);
    }

    /// <summary>飞行物：发光弹头 + 拖尾，沿弧线从 from 飞到 to，飞行时间 dur（调用方自行等待 dur*K）。</summary>
    public static void Projectile(Vector2 from, Vector2 to, Color c, float size = 40f, float dur = 0.35f, float arc = 0f, float trailLen = 14, float trailWidth = 0f)
    {
        if (!On) return;
        var head = Add(new Sprite2D { Texture = Soft, Material = AddBlend, Modulate = c, Scale = Vector2.One * (size / 128f) }, from);
        if (head == null) return;
        var core = new Sprite2D { Texture = Soft, Material = AddBlend, Modulate = Colors.White, Scale = Vector2.One * 0.45f };
        head.AddChild(core);
        var trail = new Line2D
        {
            Width = trailWidth > 0 ? trailWidth : size * 0.55f,
            Gradient = new Gradient { Colors = [new Color(c, 0f), c], Offsets = [0f, 1f] },
            Material = AddBlend,
            JointMode = Line2D.LineJointMode.Round,
            EndCapMode = Line2D.LineCapMode.Round,
        };
        var wc = new Curve();
        wc.AddPoint(new Vector2(0, 0));
        wc.AddPoint(new Vector2(1, 1));
        trail.WidthCurve = wc;
        Add(trail, Vector2.Zero);
        trail.GlobalPosition = Vector2.Zero;
        var hist = new List<Vector2>();
        var ctrl = (from + to) / 2 + new Vector2(0, -arc);
        var tw = head.CreateTween();
        tw.TweenMethod(Callable.From<float>(t =>
        {
            var p = from.Lerp(ctrl, t).Lerp(ctrl.Lerp(to, t), t);
            head.GlobalPosition = p;
            hist.Add(p);
            if (hist.Count > trailLen) hist.RemoveAt(0);
            trail.Points = hist.Select(trail.ToLocal).ToArray();
        }), 0f, 1f, dur * K).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        tw.TweenCallback(Callable.From(() => { head.QueueFree(); }));
        tw.TweenProperty(trail, "modulate:a", 0f, 0.15f);
        tw.TweenCallback(Callable.From(trail.QueueFree));
    }

    /// <summary>全屏闪光。</summary>
    public static void Flash(Color c, float alpha = 0.5f, float dur = 0.3f)
    {
        if (!On || Layer == null) return;
        var size = ScreenSize;
        var rect = new ColorRect { Color = new Color(c, alpha), Size = size * 1.2f, MouseFilter = Control.MouseFilterEnum.Ignore, Material = AddBlend };
        Layer.AddChildSafely(rect);
        rect.GlobalPosition = -size * 0.1f;
        var tw = rect.CreateTween();
        tw.TweenProperty(rect, "modulate:a", 0f, dur * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        FreeAfter(rect, tw);
    }

    /// <summary>地裂：从落点向四周的折线裂痕（深色底 + 发光芯），停留后淡出。</summary>
    public static void Crack(Vector2 floor, Color glowColor, int count = 6, float length = 160f, float dur = 0.9f)
    {
        if (!On) return;
        var root = Add(new Node2D(), floor);
        if (root == null) return;
        for (int i = 0; i < count; i++)
        {
            float ang = Mathf.Tau * (i + GD.Randf() * 0.6f) / count;
            var end = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.35f) * length * (0.6f + GD.Randf() * 0.6f);
            var pts = Jagged(Vector2.Zero, end, 14f, 6);
            var wc = new Curve(); wc.AddPoint(new Vector2(0, 1)); wc.AddPoint(new Vector2(1, 0.1f));
            root.AddChild(new Line2D { Points = pts, Width = 10, WidthCurve = wc, DefaultColor = new Color(0.08f, 0.05f, 0.03f, 0.85f) });
            root.AddChild(new Line2D { Points = pts, Width = 4, WidthCurve = wc, DefaultColor = glowColor, Material = AddBlend });
        }
        root.Scale = new Vector2(0.2f, 0.2f);
        var tw = root.CreateTween();
        tw.TweenProperty(root, "scale", Vector2.One, 0.12f * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        tw.TweenInterval(dur * 0.5f * K);
        tw.TweenProperty(root, "modulate:a", 0f, dur * 0.5f * K);
        FreeAfter(root, tw);
    }

    /// <summary>魔法阵：地面上的旋转法阵（压扁成椭圆），淡入—旋转—淡出。</summary>
    public static void Circle(Vector2 pos, Color c, float radius, float dur = 0.9f, float squash = 0.35f, float ticks = 24f, float spinTurns = 0.5f)
    {
        if (!On) return;
        var mat = Mat(CircleShader);
        mat.SetShaderParameter("col", c);
        mat.SetShaderParameter("ticks", ticks);
        mat.SetShaderParameter("alpha", 0f);
        var s = Add(QuadSprite(radius * 2, mat), pos);
        if (s == null) return;
        s.Scale = new Vector2(s.Scale.X, s.Scale.Y * squash);
        var tw = s.CreateTween().SetParallel();
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("spin", v)), 0f, Mathf.Tau * spinTurns, dur * K);
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), 0f, 1f, dur * 0.25f * K);
        tw.Chain().TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), 1f, 0f, dur * 0.35f * K).SetDelay(dur * 0.4f * K);
        FreeAfter(s, tw);
    }

    /// <summary>光柱：脚底向上（或从天而降）的流动光柱。</summary>
    public static void Pillar(Vector2 floor, Color c, float width, float height, float dur = 0.7f)
    {
        if (!On) return;
        var mat = Mat(PillarShader);
        mat.SetShaderParameter("col", c);
        var s = Add(new Sprite2D { Texture = Soft, Material = mat, Centered = true }, floor - new Vector2(0, height / 2));
        if (s == null) return;
        s.Scale = new Vector2(0.01f, height / 128f);
        var tw = s.CreateTween();
        tw.TweenProperty(s, "scale:x", width / 128f, dur * 0.2f * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        tw.TweenInterval(dur * 0.45f * K);
        tw.TweenProperty(s, "scale:x", 0.01f, dur * 0.35f * K).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), 1f, 0f, dur * 0.35f * K);
        FreeAfter(s, tw);
    }

    /// <summary>护盾泡：罩住角色，弹出—停留—淡出。</summary>
    public static void Bubble(Vector2 center, Color c, float radius, float dur = 0.8f)
    {
        if (!On) return;
        var mat = Mat(BubbleShader);
        mat.SetShaderParameter("col", c);
        var s = Add(QuadSprite(radius * 2, mat), center);
        if (s == null) return;
        var full = s.Scale;
        s.Scale = full * 0.3f;
        var tw = s.CreateTween();
        tw.TweenProperty(s, "scale", full, 0.22f * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        tw.TweenInterval(dur * 0.45f * K);
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), 1f, 0f, dur * 0.4f * K);
        FreeAfter(s, tw);
    }

    /// <summary>飞剑：在 center 周围排成扇形出现，旋转后朝 dir 射出并淡出。</summary>
    public static void Swords(Vector2 center, int count, Color c, float radius = 150f, float dur = 0.9f)
    {
        if (!On) return;
        var root = Add(new Node2D(), center);
        if (root == null) return;
        var blade = new Vector2[] { new(0, -46), new(7, -30), new(5, 18), new(0, 26), new(-5, 18), new(-7, -30) };
        for (int i = 0; i < count; i++)
        {
            float ang = Mathf.DegToRad(-160f + 140f * i / Math.Max(1, count - 1));
            var arm = new Node2D { Position = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius, Rotation = ang + Mathf.Pi / 2, Modulate = new Color(1, 1, 1, 0) };
            arm.AddChild(new Sprite2D { Texture = Soft, Material = AddBlend, Modulate = new Color(c, 0.6f), Scale = new Vector2(0.35f, 0.9f) });
            arm.AddChild(new Polygon2D { Polygon = blade, Color = new Color(0.92f, 0.95f, 1f) });
            arm.AddChild(new Polygon2D { Polygon = [new(-12, 18), new(12, 18), new(12, 22), new(-12, 22)], Color = c });
            root.AddChild(arm);
            var tw = arm.CreateTween();
            tw.TweenInterval(i * 0.04f * K);
            tw.TweenProperty(arm, "modulate:a", 1f, 0.12f * K);
            tw.TweenInterval(dur * 0.35f * K);
            tw.TweenProperty(arm, "position", arm.Position * 2.4f, dur * 0.3f * K).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Back);
            tw.Parallel().TweenProperty(arm, "modulate:a", 0f, dur * 0.3f * K);
        }
        var rt = root.CreateTween();
        rt.TweenProperty(root, "rotation_degrees", 40f, dur * K).SetEase(Tween.EaseType.InOut);
        FreeAfter(root, rt);
    }

    /// <summary>塔罗牌浮现：卡图从角色身前升起、翻面、金边发光，然后溶解成金色光点。</summary>
    public static async Task TarotCard(Vector2 pos, string texturePath, float dur = 1.0f)
    {
        if (!On) return;
        var tex = ResourceLoader.Exists(texturePath) ? ResourceLoader.Load<Texture2D>(texturePath) : null;
        if (tex == null) return;
        var mat = Mat(DissolveShader);
        float targetW = 260f;
        float sc = targetW / tex.GetWidth();
        var card = Add(new Sprite2D { Texture = tex, Material = mat, Scale = new Vector2(0.01f, sc), Modulate = new Color(1, 1, 1, 0) }, pos + new Vector2(0, 60));
        if (card == null) return;
        card.ZIndex = 5;
        var gold = new Color(1f, 0.85f, 0.4f);
        Glow(pos - new Vector2(0, 40), gold, 220f, 0.6f, 0.2f);
        Rays(pos - new Vector2(0, 90), gold, 330f, 0.35f + dur * 0.8f, 16f, 0.1f);
        if (NCombatRoom.Instance != null) Circle(pos + new Vector2(0, 140), new Color(0.75f, 0.5f, 1f), 200f, 0.35f + dur * 0.8f, 0.35f, 22f, 0.35f);
        Embers(pos - new Vector2(0, 90), new Color(0.8f, 0.6f, 1f), 14, 140f, 1.0f);
        var tw = card.CreateTween();
        tw.SetParallel();
        tw.TweenProperty(card, "global_position", pos - new Vector2(0, 90), 0.35f * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        tw.TweenProperty(card, "modulate:a", 1f, 0.15f * K);
        tw.TweenProperty(card, "scale:x", sc, 0.35f * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("glow", v)), 0f, 1f, 0.35f * K);
        tw.Chain().TweenInterval(dur * 0.3f * K);
        tw.Chain().TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("amount", v)), 0f, 1f, dur * 0.4f * K);
        FreeAfter(card, tw);
        await Wait(0.35f + dur * 0.3f);
        Burst(pos - new Vector2(0, 90), gold, 44, 300f, 0.8f, 1f, -120f, emitRadius: 100f, damping: 60f);
        Ring(pos - new Vector2(0, 90), gold, 260f, 0.45f, 0.08f);
        Flash(new Color(0.7f, 0.5f, 1f), 0.18f, 0.3f);
    }

    /// <summary>空气扭曲冲击波（读屏幕画面向外推挤）。</summary>
    public static void Distort(Vector2 pos, float radius, float dur = 0.5f, float strength = 0.035f)
    {
        if (!On) return;
        var mat = Mat(DistortShader);
        mat.SetShaderParameter("strength", strength);
        var s = Add(QuadSprite(radius * 2, mat), pos);
        if (s == null) return;
        var tw = s.CreateTween();
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("prog", v)), 0.05f, 1f, dur * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        FreeAfter(s, tw);
    }

    /// <summary>旋转光芒：淡入放大、慢慢转、淡出。</summary>
    public static void Rays(Vector2 pos, Color c, float radius, float dur = 0.8f, float count = 12f, float turns = 0.12f)
    {
        if (!On) return;
        var mat = Mat(RaysShader);
        mat.SetShaderParameter("col", c);
        mat.SetShaderParameter("count", count);
        mat.SetShaderParameter("alpha", 0f);
        var s = Add(QuadSprite(radius * 2, mat), pos);
        if (s == null) return;
        var full = s.Scale;
        s.Scale = full * 0.5f;
        var tw = s.CreateTween().SetParallel();
        tw.TweenProperty(s, "scale", full, dur * 0.4f * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("spin", v)), 0f, Mathf.Tau * turns, dur * K);
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), 0f, 1f, dur * 0.2f * K);
        tw.Chain().TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), 1f, 0f, dur * 0.45f * K).SetDelay(dur * 0.35f * K);
        FreeAfter(s, tw);
    }

    /// <summary>屏幕四周泛光。</summary>
    public static void EdgeGlow(Color c, float alpha = 0.7f, float dur = 0.6f)
    {
        if (!On || Layer == null) return;
        var mat = Mat(EdgeShader);
        mat.SetShaderParameter("col", c);
        var size = ScreenSize;
        var rect = new ColorRect { Size = size * 1.1f, MouseFilter = Control.MouseFilterEnum.Ignore, Material = mat };
        Layer.AddChildSafely(rect);
        rect.GlobalPosition = -size * 0.05f;
        var tw = rect.CreateTween();
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), 0f, alpha, dur * 0.25f * K);
        tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("alpha", v)), alpha, 0f, dur * 0.75f * K).SetEase(Tween.EaseType.In);
        FreeAfter(rect, tw);
    }

    private static Vector2[] StarPoints(float r, float inner, int points)
    {
        var pts = new Vector2[points * 2];
        for (int i = 0; i < points * 2; i++)
        {
            float a = Mathf.Pi * i / points;
            float rr = i % 2 == 0 ? r : r * inner;
            pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
        }
        return pts;
    }

    /// <summary>命中星：四角尖星（彩色外层 + 白芯）瞬间弹出再缩没，漫画式打击感。</summary>
    public static void Star(Vector2 pos, Color c, float size, float rotDeg = 0f, float dur = 0.22f)
    {
        if (!On) return;
        var root = new Node2D { RotationDegrees = rotDeg };
        root.AddChild(new Sprite2D { Texture = Soft, Material = AddBlend, Modulate = new Color(c, 0.8f), Scale = Vector2.One * (size * 1.6f / 128f) });
        root.AddChild(new Polygon2D { Polygon = StarPoints(size, 0.16f, 4), Color = c, Material = AddBlend });
        root.AddChild(new Polygon2D { Polygon = StarPoints(size * 0.6f, 0.14f, 4), Color = Colors.White });
        root.AddChild(new Polygon2D { Polygon = StarPoints(size * 0.45f, 0.2f, 4), Color = new Color(1, 1, 1, 0.8f), Rotation = Mathf.Pi / 4 });
        if (Add(root, pos) == null) return;
        root.Scale = Vector2.One * 0.25f;
        var tw = root.CreateTween();
        tw.TweenProperty(root, "scale", Vector2.One * 1.1f, dur * 0.3f * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        tw.TweenProperty(root, "scale", new Vector2(1.4f, 0.05f), dur * 0.7f * K).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        tw.Parallel().TweenProperty(root, "modulate:a", 0f, dur * 0.7f * K).SetEase(Tween.EaseType.In);
        FreeAfter(root, tw);
    }

    /// <summary>放射尖刺：一圈细长三角形向外冲出（漫画冲击线）。</summary>
    public static void Spikes(Vector2 pos, Color c, int count = 10, float len = 140f, float dur = 0.28f)
    {
        if (!On) return;
        var root = Add(new Node2D(), pos);
        if (root == null) return;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.Tau * (i + GD.Randf() * 0.5f) / count;
            float l = len * (0.6f + GD.Randf() * 0.6f);
            float w = 5f + GD.Randf() * 6f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var nrm = new Vector2(-dir.Y, dir.X);
            var r0 = dir * len * 0.35f;
            root.AddChild(new Polygon2D
            {
                Polygon = [r0 + nrm * w, r0 - nrm * w, r0 + dir * l],
                VertexColors = [Colors.White, Colors.White, new Color(c, 0f)],
                Material = AddBlend,
            });
        }
        root.Scale = Vector2.One * 0.5f;
        var tw = root.CreateTween().SetParallel();
        tw.TweenProperty(root, "scale", Vector2.One * 1.35f, dur * K).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        tw.TweenProperty(root, "modulate:a", 0f, dur * K).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        FreeAfter(root, tw);
    }

    /// <summary>地面光晕：脚下压扁的柔光，慢慢淡出（余韵）。</summary>
    public static void GroundGlow(Vector2 floor, Color c, float radius, float dur = 0.7f)
    {
        if (!On) return;
        var s = Add(new Sprite2D { Texture = Soft, Material = AddBlend, Modulate = new Color(c, 0.9f), Scale = new Vector2(radius * 2 / 128f, radius * 0.6f / 128f) * 0.6f }, floor);
        if (s == null) return;
        var tw = s.CreateTween().SetParallel();
        tw.TweenProperty(s, "scale", new Vector2(radius * 2 / 128f, radius * 0.6f / 128f), dur * 0.3f * K).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(s, "modulate:a", 0f, dur * K).SetEase(Tween.EaseType.In);
        FreeAfter(s, tw);
    }

    /// <summary>飘散余烬 / 光尘：慢慢往上飘的小光点（余韵）。</summary>
    public static void Embers(Vector2 pos, Color c, int amount = 16, float area = 80f, float life = 1.1f) =>
        Burst(pos, c, amount, 140f, life, 0.9f, -180f, emitRadius: area, damping: 30f);

    /// <summary>蓄力：粒子向中心汇聚 + 光环向内收 + 中心光由小变大。调用方自行等待 dur。</summary>
    public static void Charge(Vector2 pos, Color c, float radius = 160f, float dur = 0.35f)
    {
        if (!On) return;
        Burst(pos, c, (int)(radius / 6), 0f, dur, 1f, 0f, emitRadius: radius, radialAccel: -radius * 2f / (dur * dur * K * K) * 1.3f);
        Ring(pos, c, radius, dur, 0.12f, 1f, inward: true);
        Glow(pos, c, radius * 0.45f, dur * 1.1f, 0.1f);
    }

    // ───────────────────────── 组合包 ─────────────────────────

    /// <summary>
    /// 命中包（方案 A 的通用打击感）。s 是强度：
    /// 0.6–0.9 小打：命中星 + 柔光 + 冲击环 + 火花；
    /// ≥1.0 加白色外环；≥1.1 加放射尖刺 + 地面光晕；≥1.3 加空气扭曲 + 余烬 + 中震。
    /// </summary>
    public static void HitFx(Vector2 m, Vector2 f, Color c, float s = 1f)
    {
        if (!On) return;
        Star(m, c, 70 * s, GD.Randf() * 90f);
        Glow(m, c, 110 * s, 0.35f);
        Glow(m, Colors.White, 45 * s, 0.15f, 0.8f);
        Ring(m, c, 150 * s, 0.4f);
        Burst(m, c, (int)(14 * s), 700 * s, 0.35f, 1f, 700, streak: true);
        Burst(m, Colors.White, (int)(8 * s), 380 * s, 0.45f, 0.8f, 900);
        if (s >= 1.0f) Ring(m, Colors.White, 230 * s, 0.5f, 0.05f);
        if (s >= 1.1f)
        {
            Spikes(m, c, 10, 120 * s);
            GroundGlow(f, c, 170 * s, 0.7f);
        }
        if (s >= 1.3f)
        {
            Distort(m, 260 * s, 0.5f);
            Embers(m, c, (int)(10 * s), 70 * s);
        }
        Shake(s >= 1.3f ? ShakeStrength.Medium : ShakeStrength.Weak);
    }

    /// <summary>
    /// 光环包（方案 A 的技能 / 能力起手）：身上柔光 + 脚下光环 + 地面光晕 + 上升光点 + 少量火花。
    /// </summary>
    public static void AuraFx(Vector2 m, Vector2 f, Color c, float s = 1f)
    {
        if (!On) return;
        Glow(m, c, 120 * s, 0.45f);
        Ring(f, c, 170 * s, 0.5f, 0.12f, 0.35f);
        GroundGlow(f, c, 150 * s, 0.6f);
        Burst(f, c, (int)(14 * s), 300f, 0.8f, 1f, -220f, dir: Vector2.Up, spread: 20, emitRadius: 70 * s, damping: 50f);
        Burst(m, Colors.White, (int)(6 * s), 420f * s, 0.3f, 0.8f, 0f, streak: true);
    }

    /// <summary>屏幕震动（原版 NGame.ScreenShake）。</summary>
    public static void Shake(ShakeStrength s = ShakeStrength.Weak, ShakeDuration d = ShakeDuration.Short)
    {
        if (!On) return;
        NGame.Instance?.ScreenShake(s, d);
    }
}
