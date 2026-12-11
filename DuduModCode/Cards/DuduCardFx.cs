using Godot;
using MegaCrit.Sts2.Core.Audio.Debug;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Cards;

namespace DuduMod.DuduModCode.Cards;

/// <summary>一段出牌演出（动作 / 特效 / 音效）。</summary>
public delegate Task FxStep(DuduModCard card, CardPlay play);

/// <summary>给攻击命令装配命中特效。</summary>
public delegate AttackCommand HitMod(AttackCommand attack, DuduModCard card, CardPlay play);

/// <summary>一张牌的出牌特效。Cast：非攻击牌在效果前播放；Before + Hit：攻击牌。</summary>
public sealed class CardFx
{
    public FxStep? Cast { get; init; }
    public FxStep? Before { get; init; }
    public HitMod[] Hit { get; init; } = [];
    /// <summary>变身期间（升变）改用的更强特效；null = 同普通版。</summary>
    public CardFx? Ascend { get; init; }
}

/// <summary>
/// 嘟嘟全部卡牌的出牌特效表（2026-12-09）。
/// 只用游戏原版已有的特效/音效资源（用户指定），每个积木后面的注释写明原版哪张牌/哪段代码这样用；
/// 每张牌选哪块积木是按牌名 + 卡图挑的（我的建议），对照表见 嘟嘟-卡牌特效对照表.md。
/// 卡牌代码只调用 PlayCardFx / DuduAttack，具体特效全部集中在这里，gen_mod.py 重新生成也不会丢。
/// </summary>
public static class DuduCardFx
{
    // ───────────────────────── 通用工具 ─────────────────────────

    private static Creature Self(DuduModCard c) => c.Owner.Creature;

    private static void AddToRoom(Node? node)
    {
        if (node != null) NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(node);
    }

    private static Vector2? Center(Creature c) => NCombatRoom.Instance?.GetCreatureNode(c)?.VfxSpawnPosition;
    private static Vector2? Floor(Creature c) => NCombatRoom.Instance?.GetCreatureNode(c)?.GetBottomOfHitbox();

    private static FxStep Seq(params FxStep[] steps) => async (c, p) =>
    {
        foreach (var s in steps) await s(c, p);
    };

    private static FxStep Do(Action<DuduModCard, CardPlay> a) => (c, p) => { a(c, p); return Task.CompletedTask; };

    // ───────────────────────── 动作 ─────────────────────────

    /// 原版技能牌 126 张用 TriggerAnim("Cast", CastAnimDelay)
    private static readonly FxStep AnimCast = (c, _) => CreatureCmd.TriggerAnim(Self(c), "Cast", c.Owner.Character.CastAnimDelay);

    /// 原版能力牌 137 张里 109 张用 TriggerAnim("PowerUp", PowerUpAnimDelay)
    private static readonly FxStep AnimPowerUp = (c, _) => CreatureCmd.TriggerAnim(Self(c), "PowerUp", c.Owner.Character.PowerUpAnimDelay);

    // ───────────────────────── 音效 ─────────────────────────

    /// FMOD 事件音效，写法同原版 Whirlwind：SfxCmd.Play("event:/sfx/...")
    private static FxStep Sfx(string evt) => Do((_, _) => SfxCmd.Play(evt));

    /// 临时 mp3 音效，写法同原版 Timber / Judgement：NDebugAudioManager.Instance?.Play("heavy_attack.mp3")
    private static FxStep Mp3(string file) => Do((_, _) => NDebugAudioManager.Instance?.Play(file));

    private const string SfxBuff = "event:/sfx/buff";                                          // FmodSfx.buff
    private const string SfxDebuff = "event:/sfx/debuff";                                      // FmodSfx.debuff
    private const string SfxHeal = "event:/sfx/heal";                                          // FmodSfx.heal
    private const string SfxBlock = "event:/sfx/block_gain";                                   // FmodSfx.block
    private const string SfxFire = "event:/sfx/characters/attack_fire";                        // Burn / Brand / FiendFire
    private const string SfxWhirlwind = "event:/sfx/characters/ironclad/ironclad_whirlwind";   // Whirlwind
    private const string SfxJoy = "event:/sfx/characters/fugitive/fugitive_joy";               // BrightenUp / Ecstasy
    private const string SfxHum = "event:/sfx/characters/fugitive/fugitive_hum";               // Fool 角色哼唱
    private const string SfxShock = "event:/sfx/characters/fugitive/fugitive_shock";           // Fool 角色受惊
    private const string SfxWa = "event:/sfx/characters/fugitive/fugitive_wa";                 // FmodSfx.foolWah
    private const string SfxCho = "event:/sfx/characters/fugitive/fugitive_cho";               // FmodSfx.foolCho
    private const string SfxKi = "event:/sfx/characters/fugitive/fugitive_ki";                 // FmodSfx.foolKi
    private const string SfxShot = "event:/sfx/characters/fool/fool_shot";                     // RainShot
    private const string SfxGuidingStar = "event:/sfx/characters/regent/regent_guiding_star";  // GuidingStar
    private const string SfxForge = "event:/sfx/characters/regent/regent_forge";               // ForgeCmd 锻造
    private const string SfxRefine = "event:/sfx/characters/regent/regent_refine";             // ForgeCmd 精炼
    private const string SfxSovereign = "event:/sfx/characters/regent/regent_sovereign_blade"; // SovereignBlade
    private const string SfxSummon = "event:/sfx/characters/necrobinder/necrobinder_summon";   // OstyCmd 召唤
    private const string SfxDoomKill = "event:/sfx/characters/necrobinder/necrobinder_doom_kill"; // 灾厄斩杀
    private const string SfxFrost = "event:/sfx/characters/defect/defect_frost_channel";       // FrostOrb
    private const string SfxLightning = "event:/sfx/characters/defect/defect_lightning_channel"; // LightningOrb
    private const string SfxLightningEvoke = "event:/sfx/characters/defect/defect_lightning_evoke"; // LightningOrb 激发
    private const string SfxDaggerSpray = "event:/sfx/characters/silent/silent_dagger_spray";  // DaggerSpray
    private const string SfxBird = "event:/sfx/byrdpip/byrdpip_attack";                        // ByrdSwoop 鸟啄
    private const string SfxEnchant = "event:/sfx/ui/enchant_shimmer";                         // FmodSfx.enchant
    private const string SfxTransform = "event:/sfx/ui/cards/card_transform";                  // FmodSfx.transform
    private const string SfxMulti = "event:/sfx/ui/cards/card_impact_into_multi";              // FmodSfx.cardImpactIntoMulti
    private const string SfxRelic = "event:/sfx/ui/relic_activate_general";                    // FmodSfx.relicFlashGeneral
    private const string SfxEnergy = "event:/sfx/ui/gain_energy";                              // FmodSfx.gainEnergy
    private const string SfxEpoch = "event:/sfx/ui/timeline/ui_timeline_open_epoch";           // 时间线开启纪元
    private const string SfxTimelineUnlock = "event:/sfx/ui/timeline/ui_timeline_unlock";     // 时间线解锁

    // ───────────────────────── 自身特效积木 ─────────────────────────

    /// Inflame / Corruption / Unmovable：NPowerUpVfx.CreateNormal(Owner.Creature)
    private static readonly FxStep PowerUpVfx = Do((c, _) => NPowerUpVfx.CreateNormal(Self(c)));
    /// NPowerUpVfx 的“幽灵”版本（半透明）
    private static readonly FxStep GhostlyVfx = Do((c, _) => NPowerUpVfx.CreateGhostly(Self(c)));

    /// Hellraiser：CombatVfxContainer.AddChildSafely(NAdditiveOverlayVfx.Create())，全屏叠色闪光
    private static FxStep Overlay(VfxColor color) => Do((_, _) => AddToRoom(NAdditiveOverlayVfx.Create(color)));

    /// Adrenaline / DramaticEntrance：VfxCmd.PlayFullScreenInCombat（只给本机玩家看）
    private static FxStep FullScreen(string path) => Do((c, _) =>
    {
        if (LocalContext.IsMe(c.Owner)) VfxCmd.PlayFullScreenInCombat(path, Self(c));
    });
    private const string Adrenaline = "vfx/vfx_adrenaline";
    private const string DramaticEntrance = "vfx/vfx_dramatic_entrance_fullscreen";

    /// BloodWall / EvilEye / Expose：VfxCmd.PlayOnCreatureCenter(Owner.Creature, path)
    private static FxStep OnSelf(string path) => Do((c, _) => VfxCmd.PlayOnCreatureCenter(Self(c), path));
    /// BloodWall：VfxCmd.PlayOnCreature(Owner.Creature, path)（脚下）
    private static FxStep OnSelfBase(string path) => Do((c, _) => VfxCmd.PlayOnCreature(Self(c), path));

    /// Inflame / Brand：NGroundFireVfx.Create(Owner.Creature)；ForgottenRitual 用紫色
    private static FxStep GroundFire(VfxColor color = VfxColor.Red) => Do((c, _) => AddToRoom(NGroundFireVfx.Create(Self(c), color)));

    /// FlameBarrier（0.75）/ Pyre / Overclock（1.0）：NFireBurningVfx.Create(Owner.Creature, scale, goingRight:false)
    private static FxStep FireBurning(float scale) => Do((c, _) => AddToRoom(NFireBurningVfx.Create(Self(c), scale, goingRight: false)));
    private static FxStep FireBurning(float scale, Color tint) => Do((c, _) =>
    {
        if (Floor(Self(c)) is { } pos) AddToRoom(NFireBurningVfx.Create(pos, scale, false, tint));
    });

    /// Cinder：NFireBurstVfx.Create(t, 0.75f)
    private static FxStep FireBurstSelf(float scale, Color tint) => Do((c, _) =>
    {
        if (Floor(Self(c)) is { } pos) AddToRoom(NFireBurstVfx.Create(pos, scale, tint));
    });

    /// Haze / Nightmare / Whirlwind：NSmokyVignetteVfx.Create(tint, highlight) 全屏烟雾暗角
    private static FxStep Vignette(Color tint, Color highlight) => Do((_, _) => AddToRoom(NSmokyVignetteVfx.Create(tint, highlight)));

    /// Whirlwind：NHorizontalLinesVfx.Create(color, duration) 全屏速度线
    private static FxStep Lines(Color color, double duration = 0.8) => Do((_, _) => AddToRoom(NHorizontalLinesVfx.Create(color, duration)));

    /// BouncingFlask / BubbleBubble：NGaseousImpactVfx.Create(pos, tint)
    private static FxStep GasSelf(Color tint) => Do((c, _) => AddToRoom(NGaseousImpactVfx.Create(Self(c), tint)));
    /// BouncingFlask：NSplashVfx.Create(pos, tint)
    private static FxStep SplashSelf(Color tint) => Do((c, _) =>
    {
        if (Center(Self(c)) is { } pos) AddToRoom(NSplashVfx.Create(pos, tint));
    });
    /// BouncingFlask：NLiquidOverlayVfx.Create(creature, tint)
    private static FxStep LiquidSelf(Color tint) => Do((c, _) => AddToRoom(NLiquidOverlayVfx.Create(Self(c), tint)));
    /// Slimed：NGoopyImpactVfx.Create(...)
    private static FxStep GoopySelf(Color tint) => Do((c, _) =>
    {
        if (Center(Self(c)) is { } pos) AddToRoom(NGoopyImpactVfx.Create(pos, tint));
    });
    /// Haze / PotionOfBinding：NSmokePuffVfx.Create(creature, color)
    private static FxStep PuffSelf(NSmokePuffVfx.SmokePuffColor color) => Do((c, _) => AddToRoom(NSmokePuffVfx.Create(Self(c), color)));

    /// CeremonialBeast：creature.GetVfxContainer().AddChildSafely(NLineBurstVfx.Create(creature)) 放射线
    private static readonly FxStep LineBurstSelf = Do((c, _) => Self(c).GetVfxContainer()?.AddChildSafely(NLineBurstVfx.Create(Self(c))));
    /// VfxCmd.starryImpactVfx（FallingStar / ShiningStrike 的命中特效）
    private static readonly FxStep StarrySelf = OnSelf("vfx/vfx_starry_impact");
    /// CreatureCmd 受击火花 NHitSparkVfx
    private static readonly FxStep HitSparkSelf = Do((c, _) => Self(c).GetVfxContainer()?.AddChildSafely(NHitSparkVfx.Create(Self(c))));
    /// MelodyCmd：NKiVfx.Create(creature) 加入 CombatVfxContainer 后等 0.3/0.5 秒
    private static readonly FxStep KiSelf = async (c, _) =>
    {
        var node = NKiVfx.Create(Self(c));
        if (node == null) return;
        AddToRoom(node);
        await Cmd.CustomScaledWait(0.3f, 0.5f);
    };
    /// FanOfKnives：Owner.Creature.GetBackVfxContainer().AddChildSafely(NFanOfKnivesVfx.Create(Owner.Creature))（自带 silent_fan_of_knives 音效）
    private static readonly FxStep FanOfKnives = Do((c, _) => Self(c).GetBackVfxContainer()?.AddChildSafely(NFanOfKnivesVfx.Create(Self(c))));
    /// DaggerSpray：NDaggerSprayFlurryVfx.Create(Owner.Creature, color, goingRight:true)
    private static FxStep FlurrySelf(Color tint) => Do((c, _) => AddToRoom(NDaggerSprayFlurryVfx.Create(Self(c), tint, true)));

    private static FxStep Wait(float fast, float standard) => (_, _) => Cmd.CustomScaledWait(fast, standard);

    // ───────────────────────── 攻击积木 ─────────────────────────

    private static HitMod Fx(string? vfx, string? mp3 = null) => (a, _, _) => a.WithHitFx(vfx, null, mp3);
    private static HitMod Node(Func<Creature, Node2D?> make) => (a, _, _) => a.WithHitVfxNode(make);
    private static HitMod NodeFrom(Func<DuduModCard, Creature, Node2D?> make) => (a, c, _) => a.WithHitVfxNode(t => make(c, t));
    private static HitMod AttackerNode(Func<DuduModCard, Node2D?> make) => (a, c, _) => a.WithAttackerFx(() => make(c));
    private static HitMod AttackerSfx(string evt) => (a, _, _) => a.WithAttackerFx(null, evt);
    private static readonly HitMod NoAnim = (a, _, _) => a.WithNoAttackerAnim();
    private static HitMod Anim(string name) => (a, c, _) => a.WithAttackerAnim(name, c.Owner.Character.AttackAnimDelay);

    private static Creature Target(CardPlay p) => p.Target!;

    /// MeteorStrike / EndOfDays：NLargeMagicMissileVfx 落到目标脚下，等 WaitTime 再结算伤害
    private static FxStep MeteorOnTarget(Color tint) => async (_, p) =>
    {
        if (Floor(Target(p)) is not { } pos) return;
        var vfx = NLargeMagicMissileVfx.Create(pos, tint);
        if (vfx == null) return;
        AddToRoom(vfx);
        await Cmd.Wait(vfx.WaitTime);
    };

    /// Comet / GuidingStar：NSmallMagicMissileVfx 落到目标
    private static FxStep MissileOnTarget(Color tint) => async (_, p) =>
    {
        if (Floor(Target(p)) is not { } pos) return;
        var vfx = NSmallMagicMissileVfx.Create(pos, tint);
        if (vfx == null) return;
        AddToRoom(vfx);
        await Cmd.Wait(vfx.WaitTime);
    };

    /// Slice / FlashOfSteel：先在目标身上放 NThinSliceVfx，再攻击
    private static FxStep ThinSlice(VfxColor color) => Do((_, p) => AddToRoom(NThinSliceVfx.Create(Target(p), color)));

    /// Hyperbeam：施法动作 → NHyperbeamVfx（自带 defect_hyperbeam 音效）→ 0.5 秒 → NHyperbeamImpactVfx
    private static readonly FxStep Hyperbeam = async (c, p) =>
    {
        await CreatureCmd.TriggerAnim(Self(c), "Cast", 0.5f);
        var beam = NHyperbeamVfx.Create(Self(c), Target(p));
        if (beam == null) return;
        AddToRoom(beam);
        await Cmd.Wait(0.5f);
        AddToRoom(NHyperbeamImpactVfx.Create(Self(c), Target(p)));
    };

    /// BouncingFlask / BubbleBubble：目标身上的气体爆开 / 液体溅射
    private static FxStep GasOnTarget(Color tint) => Do((_, p) => AddToRoom(NGaseousImpactVfx.Create(Target(p), tint)));
    private static FxStep SplashOnTarget(Color tint) => Do((_, p) =>
    {
        if (Center(Target(p)) is { } pos) AddToRoom(NSplashVfx.Create(pos, tint));
    });
    /// Timber：VfxCmd.PlayOnCreatureCenter(cardPlay.Target, path)
    private static FxStep OnTarget(string path) => Do((_, p) => VfxCmd.PlayOnCreatureCenter(Target(p), path));
    /// Stomp / CrushUnder：NSpikeSplashVfx.Create(enemy)
    private static readonly FxStep SpikeOnTarget = Do((_, p) => AddToRoom(NSpikeSplashVfx.Create(Target(p))));
    /// FiendFire：NGroundFireVfx.Create(cardPlay.Target)
    private static FxStep GroundFireOnTarget(VfxColor color = VfxColor.Red) => Do((_, p) => AddToRoom(NGroundFireVfx.Create(Target(p), color)));

    // 原版命中特效路径（VfxCmd 常量）及使用它的原版牌
    private const string Slash = "vfx/vfx_attack_slash";                    // 全部 6 张原版「打击」
    private const string Blunt = "vfx/vfx_attack_blunt";                    // Bash 痛击
    private const string HeavyBlunt = "vfx/vfx_heavy_blunt";                // Bludgeon / Uppercut
    private const string GiantSlash = "vfx/vfx_giant_horizontal_slash";     // SovereignBlade / Whirlwind
    private const string FlyingSlash = "vfx/vfx_flying_slash";              // Dash / IronWave
    private const string DramaticStab = "vfx/vfx_dramatic_stab";            // Backstab / Assassinate
    private const string Bite = "vfx/vfx_bite";                             // Feed / Snakebite
    private const string Starry = "vfx/vfx_starry_impact";                  // FallingStar / ShiningStrike
    private const string Lightning = "vfx/vfx_attack_lightning";            // Defect / LightningOrb
    private const string RockShatter = "vfx/vfx_rock_shatter";              // GiantRock
    private const string Thrash = "vfx/vfx_thrash";                         // Thrash
    private const string Coins = "vfx/vfx_coin_explosion_regular";          // HandOfGreed / MyShinies
    private const string Bloody = "vfx/vfx_bloody_impact";                  // Hemokinesis / BloodWall
    private const string Gaze = "vfx/vfx_gaze";                             // EvilEye
    private const string CrossHeal = "vfx/vfx_cross_heal";                  // VfxCmd.healPath（回复生命）
    private const string BlockVfx = "vfx/vfx_block";                        // VfxCmd.blockPath（获得格挡）
    private const string Scream = "vfx/vfx_scream";                         // CeremonialBeast 咆哮
    private const string SpookyScream = "vfx/vfx_spooky_scream";            // HauntedShip / SoulFysh
    private const string Sandy = "vfx/vfx_sandy_impact";                    // VfxCmd.sandyImpactPath 沙尘
    private const string CoinsSmall = "vfx/vfx_coin_explosion_small";       // VfxCmd.coinExplosionSmallPath
    private const string CoinsJumbo = "vfx/vfx_coin_explosion_jumbo";       // VfxCmd.coinExplosionJumboPath

    private const string Mp3Blunt = "blunt_attack.mp3";   // Bash 等 54 处
    private const string Mp3Heavy = "heavy_attack.mp3";   // Bludgeon 等
    private const string Mp3Slash = "slash_attack.mp3";   // GiantHorizontalSlash 等
    private const string Mp3Dagger = "dagger_throw.mp3";  // 投掷类

    // 颜色
    private static readonly Color Ice = new("9fe8ff");
    private static readonly Color Yolk = new("f2c14e");          // 嘟嘟角色色
    private static readonly Color Teal = new("50b598");          // MeteorStrike / Comet 原色
    private static readonly Color Crimson = new("8c2447");       // EndOfDays 原色
    private static readonly Color Ember = new("ff7a2f");
    private static readonly Color Steel = new("#b1ccca");        // DaggerSpray 原色
    private static readonly Color PoisonGreen = new("83eb85");   // BubbleBubble 原色
    private static readonly Color Pink = new("ff8fc8");
    private static readonly Color SeaBlue = new("4aa3ff");
    private static readonly Color MilkWhite = new("f4f1ea");
    private static readonly Color Gold = new("ffd36a");
    private static readonly Color Smoke = new("c8c8c8");
    private static readonly Color MatrixGreen = new("39ff6a");

    // ───────────────────────── 方案 A / C 叠层工具 ─────────────────────────

    private static readonly Color Cyan = new("7fe9ff");
    private static readonly Color Violet = new("b26bff");
    private static readonly Color Orange = new("ff8a2a");
    private static readonly Color Red = new("ff3b3b");
    private static readonly Color Brown = new("b08a5a");
    private static readonly Color Rock = new("8a8580");
    private static readonly Color Blue = new("5aa0ff");
    private static readonly Color Green = new("5dffa0");
    private static readonly Color HolyWhite = new("fff4d6");
    private static readonly Color Sepia = new("d9a860");

    private static FxStep Pause(float s) => (_, _) => DuduVfx.Wait(s);

    /// 在自己身上做事：m = 身体中心，f = 脚底
    private static FxStep AtSelf(Action<Vector2, Vector2> a) => Do((c, _) =>
    {
        if (DuduVfx.Center(Self(c)) is { } m && DuduVfx.Floor(Self(c)) is { } f) a(m, f);
    });
    /// 在目标身上做事（出手前）：同上
    private static FxStep AtTarget(Action<Vector2, Vector2> a) => Do((_, p) =>
    {
        if (p.Target != null && DuduVfx.Center(p.Target) is { } m && DuduVfx.Floor(p.Target) is { } f) a(m, f);
    });
    /// 自己 → 目标（出手前）：sm/sf 自己中心/脚底，tm/tf 目标中心/脚底
    private static FxStep FromTo(Action<Vector2, Vector2, Vector2, Vector2> a) => Do((c, p) =>
    {
        if (p.Target != null && DuduVfx.Center(Self(c)) is { } sm && DuduVfx.Floor(Self(c)) is { } sf
            && DuduVfx.Center(p.Target) is { } tm && DuduVfx.Floor(p.Target) is { } tf) a(sm, sf, tm, tf);
    });
    /// 命中瞬间在目标身上做事
    private static HitMod OnHit(Action<Vector2, Vector2> a) => Node(t =>
    {
        if (DuduVfx.Center(t) is { } m && DuduVfx.Floor(t) is { } f) a(m, f);
        return null;
    });

    /// 方案 A 通用命中叠层：命中星 + 柔光 + 冲击环 + 火花；强度越大层越多（见 DuduVfx.HitFx）
    private static HitMod Impact(Color c, float s = 1f) => OnHit((m, f) => DuduVfx.HitFx(m, f, c, s));

    /// 方案 A 通用起手叠层：身上柔光 + 脚下光环 + 地面光晕 + 上升光点（见 DuduVfx.AuraFx）
    private static FxStep Pulse(Color c, float s = 1f) => AtSelf((m, f) => DuduVfx.AuraFx(m, f, c, s));

    /// 蓄力：在自己身上汇聚，等 t 秒
    private static FxStep ChargeSelf(Color c, float r = 160f, float t = 0.3f) => Seq(AtSelf((m, _) => DuduVfx.Charge(m, c, r, t)), Pause(t));

    private static void ShakeStrong() => DuduVfx.Shake(MegaCrit.Sts2.Core.Nodes.Vfx.Utilities.ShakeStrength.Strong, MegaCrit.Sts2.Core.Nodes.Vfx.Utilities.ShakeDuration.Normal);
    private static void ShakeMedium() => DuduVfx.Shake(MegaCrit.Sts2.Core.Nodes.Vfx.Utilities.ShakeStrength.Medium);

    // ───────────────────────── 共用组合 ─────────────────────────

    /// 原版能力牌惯例：PowerUp 动作 + NPowerUpVfx（Inflame）
    private static FxStep Power(params FxStep[] extra) => Seq([AnimPowerUp, PowerUpVfx, .. extra]);
    /// 原版技能牌惯例：Cast 动作
    private static FxStep Skill(params FxStep[] extra) => Seq([AnimCast, .. extra]);

    /// 塔罗统一特效（用户要求：先统一塔罗特效，再接各自特效；用户允许塔罗用卡图）：
    /// Cast + 这张塔罗的卡图从身前升起、翻面、金边发光、溶解成金色光点 + 附魔闪光音 + 紫色全屏叠色
    private static readonly FxStep TarotCommon = Seq(AnimCast, Sfx(SfxEnchant), Overlay(VfxColor.Purple),
        async (c, _) => { if (DuduVfx.Center(Self(c)) is { } m) await DuduVfx.TarotCard(m, c.CustomPortraitPath, 0.9f); });
    private static CardFx Tarot(params FxStep[] own) => new() { Cast = Seq([TarotCommon, .. own]) };

    // ───────────────────────── 方案 C：自制招牌特效（稀有牌 + 有升变的牌）─────────────────────────

    /// 地面重击：裂痕 + 尘土 + 压扁的冲击环
    private static void GroundSmash(Vector2 m, Vector2 f, Color glow, float s)
    {
        DuduVfx.Crack(f, glow, (int)(6 * s), 170 * s, 0.9f);
        DuduVfx.Burst(f, Brown, (int)(18 * s), 520 * s, 0.6f, 1.4f, 900, dir: Vector2.Up, spread: 70, damping: 80);
        DuduVfx.Ring(f, glow, 260 * s, 0.5f, 0.12f, 0.3f);
        DuduVfx.Glow(m, glow, 140 * s, 0.35f);
        DuduVfx.Star(m, glow, 80 * s, GD.Randf() * 90f);
        DuduVfx.Spikes(m, glow, 12, 140 * s);
        DuduVfx.Distort(f - new Vector2(0, 40), 300 * s, 0.55f, 0.04f);
        DuduVfx.GroundGlow(f, glow, 220 * s, 0.9f);
        DuduVfx.Embers(f - new Vector2(0, 30), Brown, (int)(10 * s), 110 * s, 1.2f);
    }

    /// 碎石飞溅
    private static void Debris(Vector2 f, float s) =>
        DuduVfx.Burst(f, Rock, (int)(16 * s), 900 * s, 0.8f, 1.3f, 2200, dir: Vector2.Up, spread: 60, square: true, endColor: Rock);

    // ───────────────────────── 每张牌的特效 ─────────────────────────

    private static readonly Dictionary<Type, CardFx> Table = new()
    {
        // ===== 攻击 =====
        [typeof(StrikeDudu)] = new() { Hit = [Fx(Slash), Impact(HolyWhite, 0.7f)] },
        // C：金色月牙斩 + 原版巨型横斩；升变「圣光」：天降光柱 + 金色十字斩 + 大斩击
        [typeof(Gilgamedu)] = new()
        {
            Before = Seq(ChargeSelf(Gold, 140, 0.2f), AtTarget((m, _) => DuduVfx.Slash(m, 170, -35, Gold, 34, 0.3f))),
            Hit = [Fx(GiantSlash, Mp3Slash), AttackerSfx(SfxSovereign), Impact(Gold, 1.2f), OnHit((m, _) => DuduVfx.Rays(m, Gold, 220, 0.5f, 10))],
            Ascend = new()
            {
                Before = Seq(AtTarget((m, f) =>
                {
                    DuduVfx.Flash(Gold, 0.35f, 0.4f);
                    DuduVfx.EdgeGlow(Gold, 0.8f, 0.9f);
                    DuduVfx.Rays(m, Gold, 420, 0.9f, 16);
                    DuduVfx.Pillar(f, HolyWhite, 200, 1100, 0.8f);
                    DuduVfx.Circle(f, Gold, 220, 0.8f);
                }), Pause(0.25f), AtTarget((m, _) =>
                {
                    DuduVfx.Slash(m, 210, -40, Gold, 44, 0.35f);
                    DuduVfx.Slash(m, 210, 40, Gold, 44, 0.35f);
                })),
                Hit = [Fx(null, Mp3Heavy), AttackerSfx(SfxSovereign),
                       Node(t => NBigSlashVfx.Create(t)), Node(t => NBigSlashImpactVfx.Create(t)), Impact(Gold, 1.7f),
                       OnHit((m, _) => { DuduVfx.Burst(m, HolyWhite, 30, 500, 0.7f, 1f, -200, damping: 120); DuduVfx.Embers(m, Gold, 18, 120); })],
            },
        },
        [typeof(DuEye)] = new() { Hit = [Fx(DramaticStab, Mp3Dagger), AttackerSfx(SfxShot), NodeFrom((c, t) => NShivThrowVfx.Create(Self(c), t, Ice)), Impact(Ice, 0.8f)] },
        [typeof(WildDudu)] = new() { Hit = [Fx(Blunt, Mp3Dagger), AttackerSfx(SfxShot), NodeFrom((c, t) => NShivThrowVfx.Create(Self(c), t, Gold)), Impact(Gold, 0.8f)] },
        // C：冰雾 + 雪花 + 冰棱碎片；升变「绝对零嘟」：冰色闪屏 + 冰法阵 + 冰柱 + 大碎冰
        [typeof(SubzeroDu)] = new()
        {
            Before = Seq(Sfx(SfxFrost), GasOnTarget(Ice), AtTarget((m, _) => DuduVfx.Burst(m, Ice, 26, 320, 0.6f, 1.1f, 250, emitRadius: 60))),
            Hit = [Fx(Blunt, Mp3Blunt), Impact(Ice, 1.1f), OnHit((m, f) => { DuduVfx.Burst(m, Colors.White, 20, 900, 0.35f, 1f, 900, streak: true); DuduVfx.Embers(m, Colors.White, 14, 100); DuduVfx.GroundGlow(f, Ice, 200); })],
            Ascend = new()
            {
                Before = Seq(Sfx(SfxFrost), Vignette(new Color(0.6f, 0.9f, 1f, 0.66f), new Color(0f, 2f, 4f, 0.33f)), AtTarget((m, f) =>
                {
                    DuduVfx.Flash(Cyan, 0.3f, 0.35f);
                    DuduVfx.EdgeGlow(Ice, 0.8f, 1.0f);
                    DuduVfx.Circle(f, Ice, 240, 0.9f);
                    DuduVfx.Pillar(f, Ice, 180, 600, 0.7f);
                    DuduVfx.Burst(m, Ice, 40, 360, 0.7f, 1.3f, 300, emitRadius: 90);
                }), Pause(0.3f)),
                Hit = [Fx(HeavyBlunt, Mp3Heavy), Node(t => DuduVfx.Floor(t) is { } v ? NFireBurstVfx.Create(v, 1f, Ice) : null), Impact(Ice, 1.7f),
                       OnHit((m, f) => { DuduVfx.Burst(m, Colors.White, 36, 1300, 0.45f, 1.4f, 1200, streak: true); DuduVfx.Crack(f, Ice, 8, 220); DuduVfx.Embers(m, Colors.White, 24, 160, 1.3f); })],
            },
        },
        // C：蓄能 + 双眼激光；升变「嘟特曼射线」：白闪 + 巨型光线
        [typeof(DuduLaser)] = new()
        {
            Before = Seq((c, _) => CreatureCmd.TriggerAnim(Self(c), "Cast", 0.3f),
                Do((c, _) => { if (DuduVfx.Head(Self(c)) is { } h) { DuduVfx.Glow(h, Cyan, 90, 0.3f, 1.5f); DuduVfx.Burst(h, Cyan, 20, 0, 0.3f, 1f, emitRadius: 120, radialAccel: -900); } }),
                Pause(0.2f), Sfx("event:/sfx/characters/defect/defect_hyperbeam"),
                Do((c, p) =>
                {
                    if (p.Target == null || DuduVfx.Head(Self(c)) is not { } h || DuduVfx.Center(p.Target) is not { } t) return;
                    DuduVfx.Beam(h + new Vector2(-6, 0), t + new Vector2(0, -12), Cyan, 26, 0.45f);
                    DuduVfx.Beam(h + new Vector2(6, 0), t + new Vector2(0, 12), Cyan, 26, 0.45f);
                }), Pause(0.12f)),
            Hit = [NoAnim, Fx(null, Mp3Blunt), Impact(Cyan, 1.2f), OnHit((m, _) => DuduVfx.Distort(m, 220, 0.4f, 0.03f))],
            Ascend = new()
            {
                Before = Seq((c, _) => CreatureCmd.TriggerAnim(Self(c), "Cast", 0.3f),
                    Do((c, _) => { if (DuduVfx.Center(Self(c)) is { } m) { DuduVfx.Glow(m, HolyWhite, 160, 0.4f, 1.5f); DuduVfx.Burst(m, Cyan, 40, 0, 0.35f, 1.2f, emitRadius: 220, radialAccel: -1400); } }),
                    Pause(0.25f), Sfx("event:/sfx/characters/defect/defect_hyperbeam"),
                    Do((c, p) =>
                    {
                        if (p.Target == null || DuduVfx.Center(Self(c)) is not { } s || DuduVfx.Center(p.Target) is not { } t) return;
                        DuduVfx.Flash(HolyWhite, 0.45f, 0.4f);
                        DuduVfx.EdgeGlow(Cyan, 0.8f, 0.8f);
                        DuduVfx.Rays(s, Cyan, 260, 0.6f, 12);
                        DuduVfx.Beam(s, t, Cyan, 110, 0.6f);
                        DuduVfx.Beam(s, t, HolyWhite, 40, 0.6f);
                        DuduVfx.Ring(s, Cyan, 200, 0.4f);
                        ShakeMedium();
                    }), Pause(0.2f)),
                Hit = [NoAnim, Fx(null, Mp3Heavy), Impact(Cyan, 1.8f), Node(t => NLineBurstVfx.Create(t))],
            },
        },
        // C：一拳砸地——裂痕 + 尘土 + 地面冲击环；升变「地壳运动制造者」：大地裂 + 地刺 + 碎石 + 强震
        [typeof(DuguQiubai)] = new()
        {
            Before = ChargeSelf(Orange, 150, 0.22f),
            Hit = [Fx(HeavyBlunt, Mp3Heavy), OnHit((m, f) => GroundSmash(m, f, Orange, 1f)), Impact(Orange, 1.2f)],
            Ascend = new()
            {
                Before = Seq(Do((_, _) => DuduVfx.EdgeGlow(Orange, 0.7f, 0.8f)), ChargeSelf(Orange, 220, 0.3f), Do((_, _) => DuduVfx.Flash(Orange, 0.25f, 0.3f))),
                Hit = [Fx(HeavyBlunt, Mp3Heavy), Node(t => NSpikeSplashVfx.Create(t)),
                       OnHit((m, f) => { GroundSmash(m, f, Orange, 2f); Debris(f, 1.5f); DuduVfx.Ring(f, Orange, 600, 0.7f, 0.08f, 0.3f); ShakeStrong(); })],
            },
        },
        // C：火拳火球飞出 + 火焰爆 + 余烬；升变「嘟市毁灭者」：红闪 + 五颗火球从天而降 + 地火 + 地裂
        [typeof(PuduZhongsheng)] = new()
        {
            Before = Seq(Sfx(SfxFire), ChargeSelf(Orange, 140, 0.2f), FromTo((sm, _, tm, _) => DuduVfx.Projectile(sm, tm, Orange, 80, 0.3f, 60)), Pause(0.3f)),
            Hit = [Fx(null, Mp3Blunt), Node(t => NFireBurstVfx.Create(t, 0.9f)), Impact(Orange, 1.3f),
                   OnHit((m, _) => DuduVfx.Burst(m, Orange, 24, 500, 0.8f, 1f, -300, damping: 100))],
            Ascend = new()
            {
                Before = Seq(Sfx(SfxFire), AtTarget((m, f) =>
                {
                    DuduVfx.Flash(Red, 0.35f, 0.4f);
                    DuduVfx.EdgeGlow(Red, 0.85f, 1.0f);
                    DuduVfx.Circle(f, Red, 260, 0.7f, 0.3f, 8, 0.3f);
                    for (int i = 0; i < 5; i++)
                    {
                        var from = new Vector2(m.X - 300 + i * 150, -150);
                        DuduVfx.Projectile(from, f + new Vector2(-80 + i * 40, 0), i % 2 == 0 ? Orange : Red, 70, 0.3f + i * 0.04f, 0, 18, 40);
                    }
                }), Pause(0.45f)),
                Hit = [Fx(HeavyBlunt, Mp3Heavy), Node(t => NGroundFireVfx.Create(t)), Node(t => NFireBurstVfx.Create(t, 1.3f)), Impact(Red, 1.9f),
                       OnHit((m, f) => { DuduVfx.Crack(f, Orange, 9, 260); DuduVfx.Burst(m, Orange, 40, 700, 0.9f, 1.2f, -300, damping: 100); ShakeStrong(); })],
            },
        },
        [typeof(DazuoDudu)] = new() { Before = ThinSlice(VfxColor.White), Hit = [Fx(null, Mp3Slash), Impact(HolyWhite, 0.8f)] },
        [typeof(DuBucket)] = new() { Hit = [Fx(Blunt, Mp3Heavy), Impact(Brown, 1f), OnHit((m, _) => DuduVfx.Burst(m, Brown, 10, 600, 0.6f, 1f, 1600, dir: Vector2.Up, spread: 70, square: true, endColor: Brown))] },
        [typeof(Beilidu)] = new() { Hit = [Fx(null, Mp3Slash), Node(t => NScratchVfx.Create(t, goingRight: true)), Impact(Red, 0.9f)] },
        [typeof(MouthDudu)] = new() { Hit = [Fx(Bite), Impact(Pink, 0.8f)] },
        [typeof(MjDudu)] = new() { Before = SplashOnTarget(MilkWhite), Hit = [Fx(Blunt, Mp3Blunt), Node(t => NGaseousImpactVfx.Create(t, MilkWhite)), Impact(MilkWhite, 0.9f)] },
        [typeof(MemberDudu)] = new() { Hit = [Fx(Coins, Mp3Blunt), Impact(Gold, 0.9f)] },
        [typeof(DuduExclaim)] = new() { Before = Seq(Lines(new Color("FFFFFF80"), 0.8), Sfx(SfxWhirlwind)), Hit = [Fx(HeavyBlunt, Mp3Heavy), Impact(HolyWhite, 1.3f)] },
        // C：巨人的脚——目标脚下先亮红色警示法阵，然后践踏：撕咬 + 地裂 + 尘土 + 强震
        [typeof(AttackOnDudu)] = new()
        {
            Before = Seq(AtTarget((_, f) => { DuduVfx.Circle(f, Red, 200, 0.55f, 0.3f, 8, 0.25f); DuduVfx.GroundGlow(f, Red, 200, 0.6f); }), Do((_, _) => DuduVfx.EdgeGlow(Red, 0.5f, 0.6f)), Pause(0.3f)),
            Hit = [Fx(Thrash, Mp3Heavy), OnHit((m, f) => { GroundSmash(m, f, Red, 1.5f); ShakeStrong(); }), Impact(Red, 1.4f)],
        },
        [typeof(DuEgg)] = new() { Hit = [Fx(null, Mp3Blunt), Node(t => DuduVfx.Center(t) is { } v ? NGoopyImpactVfx.Create(v, Yolk) : null), Impact(Yolk, 0.9f)] },
        // C：一座山从天而降——巨石带拖尾砸下 + 原版碎石 + 碎石飞溅 + 地裂 + 强震
        [typeof(DuMountain)] = new()
        {
            Before = Seq(AtTarget((m, f) => { DuduVfx.GroundGlow(f, Brown, 240, 0.5f); DuduVfx.Projectile(new Vector2(m.X + 200, -250), f + new Vector2(0, -60), Rock, 200, 0.35f, 0, 16, 120); }), Pause(0.35f)),
            Hit = [Fx(RockShatter, Mp3Heavy), OnHit((m, f) => { GroundSmash(m, f, Brown, 1.6f); Debris(f, 2f); ShakeStrong(); })],
        },
        // C：机甲连发三枚导弹（弧线 + 拖尾），命中处连环小爆炸
        [typeof(DuduArmor)] = new()
        {
            Before = Seq(Mp3(Mp3Dagger), FromTo((sm, _, tm, _) =>
            {
                for (int i = 0; i < 3; i++)
                    DuduVfx.Projectile(sm + new Vector2(20, -60 + i * 25), tm + new Vector2(-30 + i * 30, -20 + i * 20), Orange, 34, 0.32f + i * 0.06f, 180 + i * 60, 16, 14);
            }), Pause(0.4f)),
            Hit = [Fx(Blunt, Mp3Blunt), Impact(Orange, 1.2f), OnHit((m, _) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var q = m + new Vector2(-40 + i * 40, -30 + i * 25);
                    DuduVfx.Glow(q, Orange, 90, 0.4f);
                    DuduVfx.Star(q, Orange, 55, i * 30f);
                }
                DuduVfx.Distort(m, 260, 0.45f, 0.035f);
                DuduVfx.Embers(m, Orange, 12, 90);
                DuduVfx.Burst(m, Smoke, 14, 300, 0.7f, 1.8f, -200, damping: 150);
            })],
        },
        [typeof(DuHedgehog)] = new()
        {
            Hit = [Fx(null, Mp3Dagger), AttackerSfx(SfxDaggerSpray), AttackerNode(c => NDaggerSprayFlurryVfx.Create(Self(c), Steel, true)),
                   Node(t => NDaggerSprayImpactVfx.Create(t, Steel, true)), Impact(Steel, 0.9f)],
        },
        [typeof(MosquitoDu)] = new() { Hit = [Fx(Bloody, Mp3Dagger), Node(t => NStabVfx.Create(t, facingEnemies: true, VfxColor.Red)), Impact(Red, 0.8f)] },
        // C：陨石——从右上方斜砸下来的火球（长拖尾），落地：橙闪 + 火焰爆 + 地裂 + 余烬 + 强震
        [typeof(DuduMeteor)] = new()
        {
            Before = Seq(Sfx(SfxFire), AtTarget((m, f) =>
            {
                DuduVfx.EdgeGlow(Orange, 0.7f, 1.0f);
                DuduVfx.Circle(f, Red, 210, 0.6f, 0.3f, 8, 0.3f);
                DuduVfx.Projectile(new Vector2(m.X + 500, -300), f + new Vector2(0, -40), Ember, 140, 0.45f, 0, 24, 100);
            }), Pause(0.45f)),
            Hit = [Fx(null, Mp3Heavy), Node(t => NFireBurstVfx.Create(t, 1.3f)), OnHit((m, f) =>
            {
                DuduVfx.Flash(Orange, 0.3f, 0.35f);
                GroundSmash(m, f, Orange, 1.6f);
                DuduVfx.Burst(m, Ember, 40, 800, 1f, 1.3f, -200, damping: 90);
                ShakeStrong();
            }), Impact(Ember, 1.5f)],
        },
        [typeof(FightDuWithDu)] = new() { Hit = [Fx(Blunt, Mp3Blunt), Node(t => NLineBurstVfx.Create(t)), Impact(HolyWhite, 1.1f)] },
        // C：血魔——红闪 + 自身血柱，然后血色十字斩 + 血滴飞溅
        [typeof(BloodDemonDu)] = new()
        {
            Before = Seq(OnSelf(Bloody), ChargeSelf(Red, 170, 0.2f), AtSelf((m, f) => { DuduVfx.Flash(Red, 0.3f, 0.35f); DuduVfx.EdgeGlow(Crimson, 0.85f, 1.0f); DuduVfx.Pillar(f, Red, 170, 650, 0.6f); DuduVfx.Distort(m, 240, 0.45f, 0.03f); }), Pause(0.3f),
                AtTarget((m, _) => { DuduVfx.Slash(m, 190, -45, Red, 40, 0.3f); DuduVfx.Slash(m, 190, 45, Crimson, 40, 0.3f); })),
            Hit = [Fx(Bloody, Mp3Heavy), Node(t => DuduVfx.Floor(t) is { } v ? NFireBurstVfx.Create(v, 1f, Crimson) : null), Impact(Red, 1.6f),
                   OnHit((m, _) => DuduVfx.Burst(m, Red, 30, 700, 0.7f, 1.2f, 1500, dir: Vector2.Up, spread: 80))],
        },
        // 写法同原版 Bolas：先 NBolasVfx.Create(Owner.Creature, target)，再 vfx_attack_blunt + blunt_attack.mp3
        [typeof(EncircleDu)] = new() { Before = Do((c, p) => AddToRoom(NBolasVfx.Create(Self(c), Target(p)))), Hit = [Fx(Blunt, Mp3Blunt), Impact(Brown, 0.9f)] },
        [typeof(NewbornCalfDu)] = new() { Hit = [Fx(null, Mp3Heavy), Node(t => NStabVfx.Create(t, facingEnemies: true, VfxColor.White)), Impact(HolyWhite, 1.1f)] },
        [typeof(TurnBlindDu)] = new() { Hit = [Fx(Lightning, Mp3Blunt), AttackerSfx(SfxLightningEvoke), Impact(Cyan, 1f)] },
        [typeof(DuComeDuGo)] = new() { Hit = [Fx(FlyingSlash, Mp3Slash), Impact(HolyWhite, 0.8f)] },
        [typeof(OverseasDu)] = new() { Before = MissileOnTarget(Smoke), Hit = [Fx(Blunt, Mp3Blunt), Node(t => DuduVfx.Center(t) is { } v ? NSplashVfx.Create(v, SeaBlue) : null), Impact(SeaBlue, 1f)] },
        [typeof(ElbowDu)] = new() { Hit = [Fx(Blunt, Mp3Blunt), Impact(HolyWhite, 0.8f)] },
        // 小鸡嘟肠是技能牌但会造成伤害：先在自己身上放血（伤害 = 已失去的生命），再钝击
        [typeof(ChickenDuSausage)] = new() { Before = Seq(AnimCast, OnSelf(Bloody)), Hit = [NoAnim, Fx(Blunt, Mp3Blunt), Impact(Red, 1f)] },

        // ===== 技能 =====
        // 防御：原版 DefendIronclad 不加演出；方案 A 只加一层很淡的蓝色脉冲
        [typeof(DefendDudu)] = new() { Cast = Pulse(new Color("8fc8ff"), 0.6f) },
        // C：黑洞——紫色法阵旋转 + 粒子被吸入 + 半透明
        [typeof(InfiniteMidu)] = new()
        {
            Cast = Skill(GhostlyVfx, Vignette(new Color(0.8f, 0.3f, 0.8f, 0.66f), new Color(0f, 0f, 4f, 0.33f)), AtSelf((m, _) =>
            {
                DuduVfx.Circle(m, Violet, 190, 1.0f, 1f, 16, 1.5f);
                DuduVfx.Charge(m, Violet, 280, 0.6f);
                DuduVfx.EdgeGlow(Violet, 0.6f, 0.9f);
                DuduVfx.Glow(m, new Color(0.3f, 0.1f, 0.5f), 120, 0.8f, 1.2f);
            }), Pause(0.4f)),
        },
        // C：火柱冲天 + 余烬；升变「嘟火中烧」：红闪 + 更大的红色火柱 + 地火 + 中震
        [typeof(LifetimeFire)] = new()
        {
            Cast = Skill(Sfx(SfxFire), FireBurning(0.75f), AtSelf((m, f) =>
            {
                DuduVfx.Pillar(f, Orange, 160, 480, 0.7f);
                DuduVfx.Burst(f, Ember, 26, 500, 0.9f, 1f, -400, dir: Vector2.Up, spread: 30, emitRadius: 50, damping: 60);
                DuduVfx.GroundGlow(f, Orange, 200, 0.9f);
                DuduVfx.Embers(m, Ember, 14, 90, 1.2f);
            }), Pause(0.25f)),
            Ascend = new()
            {
                Cast = Skill(Sfx(SfxFire), GroundFire(), FireBurning(1f), AtSelf((m, f) =>
                {
                    DuduVfx.Flash(Red, 0.3f, 0.35f);
                    DuduVfx.EdgeGlow(Orange, 0.8f, 1.0f);
                    DuduVfx.Distort(m, 280, 0.55f, 0.03f);
                    DuduVfx.Pillar(f, Red, 240, 700, 0.8f);
                    DuduVfx.Ring(f, Orange, 320, 0.5f, 0.12f, 0.3f);
                    DuduVfx.Burst(f, Ember, 50, 700, 1f, 1.3f, -400, dir: Vector2.Up, spread: 35, emitRadius: 70, damping: 60);
                    ShakeMedium();
                }), Pause(0.35f)),
            },
        },
        // C：站稳——金色脚下光环 + 上升火花；升变「嘟步天下」：白闪 + 白蓝光柱 + 星光
        [typeof(Duli)] = new()
        {
            Cast = Power(AtSelf((m, f) =>
            {
                DuduVfx.Ring(f, Gold, 260, 0.5f, 0.12f, 0.3f);
                DuduVfx.GroundGlow(f, Gold, 200, 0.8f);
                DuduVfx.Burst(f, Gold, 20, 600, 0.6f, 1f, 300, streak: true, dir: Vector2.Up, spread: 25, emitRadius: 60);
                DuduVfx.Embers(m, Gold, 10, 80);
            })),
            Ascend = new()
            {
                Cast = Power(Sfx(SfxBuff), StarrySelf, AtSelf((m, f) =>
                {
                    DuduVfx.Flash(HolyWhite, 0.35f, 0.35f);
                    DuduVfx.EdgeGlow(HolyWhite, 0.7f, 0.9f);
                    DuduVfx.Rays(m, HolyWhite, 320, 0.9f, 14);
                    DuduVfx.Pillar(f, new Color("bfe3ff"), 220, 800, 0.8f);
                    DuduVfx.Ring(f, HolyWhite, 340, 0.6f, 0.1f, 0.3f);
                }), Pause(0.3f)),
            },
        },
        [typeof(LonelyPerformer)] = new() { Cast = Skill(Sfx(SfxHum), Pulse(Gold, 0.8f)) },
        // C：蓝色铠甲闪光 + 拖尾火花；升变「嘟统领」：蓝闪 + 蓝光柱 + 蓝色法阵
        [typeof(DuRanger)] = new()
        {
            Cast = Skill(OnSelf(FlyingSlash), Sfx(SfxBlock), AtSelf((m, f) =>
            {
                DuduVfx.Glow(m, Blue, 150, 0.45f);
                DuduVfx.Star(m, Blue, 90, 0);
                DuduVfx.Burst(m, Blue, 18, 700, 0.4f, 1f, 0, streak: true);
                DuduVfx.GroundGlow(f, Blue, 180, 0.7f);
            })),
            Ascend = new()
            {
                Cast = Skill(OnSelf(FlyingSlash), Sfx(SfxForge), AtSelf((m, f) =>
                {
                    DuduVfx.Flash(Blue, 0.3f, 0.35f);
                    DuduVfx.EdgeGlow(Blue, 0.7f, 0.9f);
                    DuduVfx.Rays(m, Blue, 300, 0.8f, 12);
                    DuduVfx.Pillar(f, Blue, 200, 650, 0.7f);
                    DuduVfx.Circle(f, Blue, 230, 0.8f);
                }), Pause(0.3f)),
            },
        },
        // C：哪吒风火轮——脚下两圈火焰法阵飞转 + 余烬 + 地火
        [typeof(Duzha)] = new()
        {
            Cast = Skill(Sfx(SfxFire), GroundFire(), AtSelf((m, f) =>
            {
                DuduVfx.Circle(f + new Vector2(-50, 0), Orange, 110, 0.8f, 0.45f, 8, 2.5f);
                DuduVfx.Circle(f + new Vector2(50, 0), Red, 110, 0.8f, 0.45f, 8, -2.5f);
                DuduVfx.Burst(f, Ember, 30, 600, 0.8f, 1f, -300, dir: Vector2.Up, spread: 50, emitRadius: 60, damping: 80);
                DuduVfx.GroundGlow(f, Orange, 220, 0.9f);
                DuduVfx.Distort(f - new Vector2(0, 30), 200, 0.5f, 0.025f);
                DuduVfx.Embers(m, Ember, 12, 80);
            }), Pause(0.3f)),
        },
        [typeof(DuGodSaveMe)] = new() { Cast = Skill(OnSelf(CrossHeal), Sfx(SfxHeal), Pulse(Green, 0.8f)) },
        [typeof(DuEggMan)] = new() { Cast = Skill(SplashSelf(Yolk), Pulse(Yolk, 0.8f)) },
        // C：受惊放射线 + 金色闪点；升变：金闪 + 金环
        [typeof(DeerTime)] = new()
        {
            Cast = Skill(LineBurstSelf, Sfx(SfxShock), AtSelf((m, _) => { DuduVfx.Star(m + new Vector2(0, -90), Gold, 70, 0); DuduVfx.Spikes(m, Gold, 10, 120); DuduVfx.Burst(m, Gold, 16, 500, 0.4f, 1f, 0, streak: true); })),
            Ascend = new()
            {
                Cast = Skill(LineBurstSelf, Sfx(SfxShock), AtSelf((m, f) =>
                {
                    DuduVfx.Flash(Gold, 0.3f, 0.35f);
                    DuduVfx.Star(m, Gold, 120, 0);
                    DuduVfx.Spikes(m, Gold, 16, 180);
                    DuduVfx.Distort(m, 260, 0.45f, 0.03f);
                    DuduVfx.Ring(m, Gold, 260, 0.5f);
                    DuduVfx.Burst(m, Gold, 36, 700, 0.6f, 1.2f, 200, streak: true);
                })),
            },
        },
        [typeof(DuduBiography)] = new() { Cast = Skill(StarrySelf, Sfx(SfxEnchant), Pulse(Gold, 0.8f)) },
        [typeof(DuCaptain)] = new() { Cast = Skill(Lines(new Color("FFFFFF80"), 1.0), Sfx(SfxWhirlwind), Pulse(SeaBlue, 0.8f)) },
        [typeof(AngelDudu)] = new() { Cast = Skill(Overlay(VfxColor.White), OnSelf(CrossHeal), Pulse(HolyWhite, 1f)) },
        [typeof(Duda)] = new() { Cast = Skill(OnSelf(Scream), Pulse(Brown, 1f)) },
        [typeof(Duhua)] = new() { Cast = Skill(GasSelf(Smoke), Sfx(SfxTransform), Pulse(Smoke, 0.8f)) },
        [typeof(NunDudu)] = new() { Cast = Skill(StarrySelf, Sfx(SfxGuidingStar), Pulse(Gold, 0.9f)) },
        // C：秀肌肉——两圈白色冲击波 + 汗珠飞溅 + 粉色柔光 + 轻震
        [typeof(DoorDoor)] = new()
        {
            Cast = Power(Sfx(SfxBuff), AtSelf((m, _) =>
            {
                DuduVfx.Ring(m, HolyWhite, 220, 0.4f);
                DuduVfx.Spikes(m, HolyWhite, 14, 170);
                DuduVfx.Distort(m, 260, 0.45f, 0.035f);
                DuduVfx.Glow(m, Pink, 160, 0.5f);
                DuduVfx.Burst(m, new Color("bfe8ff"), 18, 500, 0.6f, 1f, 1400, dir: Vector2.Up, spread: 70);
                DuduVfx.Shake();
            }), Pause(0.15f), AtSelf((m, _) => DuduVfx.Ring(m, HolyWhite, 300, 0.45f))),
        },
        // C：天降金光——金闪 + 从天而降的金色光柱 + 金色光点 + 云雾
        [typeof(DuGod)] = new()
        {
            Cast = Skill(GasSelf(MilkWhite), AtSelf((m, f) =>
            {
                DuduVfx.Flash(Gold, 0.25f, 0.35f);
                DuduVfx.EdgeGlow(Gold, 0.7f, 1.0f);
                DuduVfx.Rays(m, Gold, 360, 1.0f, 16);
                DuduVfx.GroundGlow(f, Gold, 240, 1.0f);
                DuduVfx.Pillar(f, Gold, 220, 1100, 0.8f);
                DuduVfx.Burst(m, Gold, 30, 200, 0.9f, 1f, -150, emitRadius: 120, damping: 40);
            }), Pause(0.3f)),
        },
        [typeof(PoisonDudu)] = new() { Cast = Skill(Vignette(new Color(0.8f, 0.8f, 0.3f, 0.66f), new Color(0f, 4f, 0f, 0.33f)), PuffSelf(NSmokePuffVfx.SmokePuffColor.Green), Pulse(PoisonGreen, 1f)) },
        [typeof(GambleDudu)] = new() { Cast = Skill(OnSelf(CoinsJumbo), Sfx(SfxRelic), Pulse(Gold, 0.9f)) },
        [typeof(DuPork)] = new() { Cast = Skill(OnSelfBase(Sandy), Pulse(Brown, 0.8f)) },
        // C：打印机吐纸——白纸片喷出后飘落；升变「嘟群意志」：白闪 + 满屏纸片雨
        [typeof(PrintDu)] = new()
        {
            Cast = Skill(Sfx(SfxMulti), AtSelf((m, _) =>
                DuduVfx.Burst(m, MilkWhite, 28, 900, 1.1f, 1.4f, 900, dir: Vector2.Up, spread: 55, square: true, endColor: new Color(MilkWhite, 0f), damping: 40)), Pause(0.2f)),
            Ascend = new()
            {
                Cast = Skill(Sfx(SfxSummon), AtSelf((m, _) =>
                {
                    DuduVfx.Flash(HolyWhite, 0.3f, 0.35f);
                    DuduVfx.EdgeGlow(HolyWhite, 0.6f, 1.0f);
                    DuduVfx.Burst(m, MilkWhite, 40, 1000, 1.1f, 1.4f, 900, dir: Vector2.Up, spread: 60, square: true, endColor: new Color(MilkWhite, 0f), damping: 40);
                    var sz = DuduVfx.ScreenSize;
                    DuduVfx.Rain(new Vector2(sz.X / 2, -20), new Vector2(sz.X / 2, 10), MilkWhite, 70, 1.2f, 500, false, square: true, size: 1.3f, sway: 60);
                }), Pause(0.35f)),
            },
        },
        [typeof(FootDu)] = new() { Cast = Skill(OnSelfBase(Sandy), Mp3(Mp3Blunt), AtSelf((_, f) => DuduVfx.Ring(f, Brown, 220, 0.4f, 0.12f, 0.3f))) },
        [typeof(FearDu)] = new() { Cast = Skill(OnSelf(SpookyScream), Sfx(SfxDebuff), Pulse(Violet, 0.9f)) },
        [typeof(DuHead)] = new() { Cast = Skill(HitSparkSelf, Mp3(Mp3Blunt), Do((c, _) => { if (DuduVfx.Head(Self(c)) is { } h) DuduVfx.Glow(h, HolyWhite, 90, 0.35f); })) },
        [typeof(AladduMagic)] = new() { Cast = Skill(PuffSelf(NSmokePuffVfx.SmokePuffColor.Purple), Sfx(SfxEnchant), Pulse(Violet, 0.9f)) },
        // C：蛋壳破裂复活——蛋黄光由小变大，然后爆开光点 + 绿色治疗环 + 十字治疗光
        [typeof(RevivalDuEgg)] = new()
        {
            Cast = Skill(ChargeSelf(Yolk, 180, 0.3f), Sfx(SfxHeal), OnSelf(CrossHeal), AtSelf((m, f) =>
            {
                DuduVfx.Star(m, Yolk, 120, 0);
                DuduVfx.Rays(m, Yolk, 280, 0.8f, 12);
                DuduVfx.Distort(m, 240, 0.45f, 0.03f);
                DuduVfx.GroundGlow(f, Green, 200, 0.8f);
                DuduVfx.Burst(m, Yolk, 36, 650, 0.7f, 1.2f, 600);
                DuduVfx.Burst(m, Colors.White, 14, 800, 0.4f, 1f, 0, streak: true);
                DuduVfx.Ring(f, Green, 260, 0.6f, 0.12f, 0.3f);
            })),
        },
        [typeof(EmptyRoomDu)] = new() { Cast = Skill(Vignette(new Color(0.2f, 0.25f, 0.5f, 0.66f), new Color(0f, 0f, 2f, 0.33f)), Pulse(Blue, 0.7f)) },
        // C：残缺——只有半边的灰白幻影；升变「双生嘟嘟」：左右两团光汇合 + 金闪 + 金环
        [typeof(TwinDuduBroken)] = new()
        {
            Cast = Skill(GhostlyVfx, AtSelf((m, _) => { DuduVfx.Glow(m + new Vector2(-70, 0), Smoke, 130, 0.7f); DuduVfx.Burst(m + new Vector2(-70, 0), Smoke, 14, 150, 0.6f, 1f, -100, emitRadius: 60); })),
            Ascend = new()
            {
                Cast = Skill(Sfx(SfxBuff), AtSelf((m, _) =>
                {
                    DuduVfx.Projectile(m + new Vector2(-260, -40), m, Gold, 90, 0.3f, 80);
                    DuduVfx.Projectile(m + new Vector2(260, -40), m, HolyWhite, 90, 0.3f, 80);
                }), Pause(0.3f), PowerUpVfx, GhostlyVfx, AtSelf((m, f) =>
                {
                    DuduVfx.Flash(Gold, 0.3f, 0.35f);
                    DuduVfx.Star(m, Gold, 130, 45);
                    DuduVfx.Rays(m, Gold, 320, 0.8f, 14);
                    DuduVfx.Distort(m, 260, 0.45f, 0.03f);
                    DuduVfx.Ring(m, Gold, 280, 0.5f);
                    DuduVfx.Glow(m, Gold, 200, 0.5f);
                })),
            },
        },
        // C：钟表法阵——12 刻度的金棕色表盘在身后倒转 + 怀旧暗角 + 时间线音效
        [typeof(LonelyOldDu)] = new()
        {
            Cast = Skill(Vignette(new Color(0.7f, 0.55f, 0.3f, 0.66f), new Color(2f, 1f, 0f, 0.33f)), Sfx(SfxEpoch),
                AtSelf((m, f) => { DuduVfx.Circle(m, Sepia, 210, 1.1f, 1f, 12, -1f); DuduVfx.EdgeGlow(Sepia, 0.5f, 1.1f); DuduVfx.Embers(m, Sepia, 16, 200, 1.4f); DuduVfx.GroundGlow(f, Sepia, 200, 1.0f); }), Pause(0.35f)),
        },
        [typeof(DuTopRank)] = new() { Cast = Skill(LineBurstSelf, Sfx(SfxRelic), Pulse(Gold, 1f)) },
        [typeof(JkDudu)] = new() { Cast = Skill(Sfx(SfxJoy), StarrySelf, Pulse(Pink, 0.8f)) },
        [typeof(DuduFish)] = new() { Cast = Skill(SplashSelf(SeaBlue), LiquidSelf(SeaBlue), Pulse(SeaBlue, 0.8f)) },
        [typeof(DuduSon)] = new() { Cast = Skill(GasSelf(MilkWhite), Sfx(SfxSummon), Pulse(Gold, 0.8f)) },
        [typeof(DuTarot)] = new() { Cast = Seq(AnimCast, StarrySelf, Sfx(SfxEnchant), Overlay(VfxColor.Purple), Pulse(Violet, 1f)) },
        // C：九把飞剑在身后排成扇形旋转后射出 + 原版刀扇
        [typeof(DuguNineSwords)] = new()
        {
            Cast = Skill(ChargeSelf(Cyan, 170, 0.2f), FanOfKnives, AtSelf((m, _) =>
            {
                DuduVfx.Swords(m + new Vector2(0, -20), 9, Cyan, 170, 0.9f);
                DuduVfx.EdgeGlow(Cyan, 0.5f, 0.9f);
                DuduVfx.Circle(m + new Vector2(0, -20), Cyan, 200, 0.9f, 1f, 9, 0.3f);
            }), Pause(0.35f)),
        },
        [typeof(IronPotStew)] = new() { Cast = Skill(FireBurning(0.5f), Sfx(SfxFire), Pulse(Orange, 0.7f)) },
        // C：存档——蓝色法阵 + 淡白速度线 + 蓝闪 + 时间线解锁音
        [typeof(DuSave)] = new()
        {
            Cast = Skill(Lines(new Color("FFFFFF60"), 0.6), Sfx(SfxTimelineUnlock), AtSelf((m, f) =>
            {
                DuduVfx.Flash(Blue, 0.2f, 0.3f);
                DuduVfx.EdgeGlow(Blue, 0.6f, 0.8f);
                DuduVfx.Star(m, Colors.White, 80, 45);
                DuduVfx.Circle(f, Blue, 230, 0.9f, 0.35f, 36, 1f);
                DuduVfx.Ring(m, Blue, 220, 0.5f);
            }), Pause(0.25f)),
        },
        [typeof(SpeedDu)] = new() { Cast = Skill(FullScreen(Adrenaline), Pulse(Gold, 0.8f)) },
        [typeof(DuBanner)] = new() { Cast = Skill(LineBurstSelf, Sfx(SfxWa), Pulse(Red, 1f)) },

        // ===== 能力（全部 PowerUp 动作 + 强化光，再加下面这些）=====
        [typeof(MilkDu)] = new() { Cast = Power(LiquidSelf(MilkWhite), Pulse(MilkWhite, 0.8f)) },
        [typeof(BadWaterDu)] = new() { Cast = Power(LiquidSelf(new Color("6b2fa0")), PuffSelf(NSmokePuffVfx.SmokePuffColor.Purple), Pulse(Violet, 0.8f)) },
        // C：鹅毛乱飞 + 鸟叫
        [typeof(Jidu)] = new()
        {
            Cast = Power(GasSelf(MilkWhite), Sfx(SfxBird), AtSelf((m, _) =>
            { DuduVfx.Burst(m, MilkWhite, 30, 450, 1.1f, 1.6f, 160, damping: 180, emitRadius: 40); DuduVfx.Ring(m, MilkWhite, 200, 0.45f); })),
        },
        [typeof(Madu)] = new() { Cast = Power(OnSelfBase(Sandy), Lines(new Color(1f, 0.85f, 0.6f, 0.5f), 0.6), Pulse(Brown, 0.8f)) },
        [typeof(DubaOut)] = new() { Cast = Power(Overlay(VfxColor.Purple), Pulse(Violet, 0.9f)) },
        // C：天雷劈身——三道紫色闪电从屏幕顶劈到自己 + 紫闪 + 紫环；升变「嘟劫飞升」：六道紫白闪电 + 暗角 + 中震
        [typeof(DuCalamity)] = new()
        {
            Cast = Power(Sfx(SfxLightning), AtSelf((m, f) =>
            {
                DuduVfx.Flash(Violet, 0.3f, 0.3f);
                DuduVfx.EdgeGlow(Violet, 0.7f, 0.8f);
                for (int i = 0; i < 3; i++) DuduVfx.Lightning(new Vector2(m.X - 120 + i * 120, -40), m + new Vector2(-30 + i * 30, 0), Violet, 0.4f, 3, 5);
                DuduVfx.Star(m, Violet, 100, 0);
                DuduVfx.Distort(m, 240, 0.4f, 0.03f);
                DuduVfx.GroundGlow(f, Violet, 200, 0.7f);
                DuduVfx.Ring(f, Violet, 260, 0.5f, 0.12f, 0.3f);
            }), Pause(0.25f)),
            Ascend = new()
            {
                Cast = Power(Sfx(SfxLightningEvoke), Vignette(new Color(0.8f, 0.3f, 0.8f, 0.66f), new Color(0f, 0f, 4f, 0.33f)), AtSelf((m, f) =>
                {
                    DuduVfx.Flash(HolyWhite, 0.4f, 0.35f);
                    for (int i = 0; i < 6; i++) DuduVfx.Lightning(new Vector2(m.X - 300 + i * 120, -40), m + new Vector2(-50 + i * 20, 0), i % 2 == 0 ? Violet : HolyWhite, 0.5f, 4, 6);
                    DuduVfx.Ring(f, Violet, 380, 0.6f, 0.1f, 0.3f);
                    DuduVfx.Pillar(f, Violet, 200, 700, 0.7f);
                    DuduVfx.Star(m, HolyWhite, 140, 0);
                    DuduVfx.Spikes(m, Violet, 16, 220);
                    DuduVfx.Distort(m, 340, 0.55f, 0.045f);
                    DuduVfx.Embers(m, Violet, 18, 150);
                    ShakeMedium();
                }), Pause(0.35f)),
            },
        },
        // C：大地变成嘟嘟——原版隆重登场 + 席卷全场的地面冲击波 + 尘土 + 中震
        [typeof(UntilEarthDudu)] = new()
        {
            Cast = Power(FullScreen(DramaticEntrance), Sfx(SfxSummon), AtSelf((m, f) =>
            {
                DuduVfx.Ring(f, Gold, 1100, 0.9f, 0.06f, 0.25f);
                DuduVfx.Distort(f, 700, 0.8f, 0.03f);
                DuduVfx.EdgeGlow(Gold, 0.6f, 1.0f);
                DuduVfx.GroundGlow(f, Gold, 400, 1.0f);
                DuduVfx.Burst(f, Brown, 30, 700, 0.8f, 1.6f, 900, dir: Vector2.Up, spread: 80, damping: 60);
                ShakeMedium();
            }), Pause(0.3f)),
        },
        [typeof(DulunEye)] = new() { Cast = Power(OnSelf(Gaze), Overlay(VfxColor.Red), Do((c, _) => { if (DuduVfx.Head(Self(c)) is { } h) { DuduVfx.Glow(h, Red, 90, 0.5f); DuduVfx.Circle(h, Red, 70, 0.6f, 1f, 3, 1f); } })) },
        // C：粉色花瓣雨 + 粉环 + 粉雾
        [typeof(DuLoveFlowers)] = new()
        {
            Cast = Power(GasSelf(Pink), Sfx(SfxBuff), AtSelf((m, f) =>
            {
                DuduVfx.Rain(m + new Vector2(0, -300), new Vector2(320, 10), Pink, 40, 1.1f, 220, false, size: 1.4f, sway: 80);
                DuduVfx.EdgeGlow(Pink, 0.6f, 1.0f);
                DuduVfx.GroundGlow(f, Pink, 220, 0.9f);
                DuduVfx.Ring(f, Pink, 280, 0.6f, 0.12f, 0.3f);
            }), Pause(0.25f)),
        },
        [typeof(Hajidu)] = new() { Cast = Power(Sfx(SfxCho), Pulse(Yolk, 0.9f)) },
        // C：代码雨——绿色暗角 + 满屏绿色光条落下 + 绿色速度线
        [typeof(DuMatrix)] = new()
        {
            Cast = Power(Vignette(new Color(0.2f, 0.8f, 0.3f, 0.5f), new Color(0f, 4f, 0f, 0.33f)), Lines(MatrixGreen, 0.8), Do((_, _) =>
            {
                var sz = DuduVfx.ScreenSize;
                DuduVfx.Rain(new Vector2(sz.X / 2, -30), new Vector2(sz.X / 2, 10), MatrixGreen, 120, 1.1f, 1500, true, size: 1.2f);
                DuduVfx.EdgeGlow(MatrixGreen, 0.6f, 1.0f);
            }), Pause(0.3f)),
        },
        [typeof(SpringNightDu)] = new() { Cast = Power(Vignette(new Color(1f, 0.5f, 0.75f, 0.5f), new Color(4f, 0f, 2f, 0.33f)), Sfx(SfxJoy), Pulse(Pink, 0.9f)) },
        [typeof(CityManhunt)] = new() { Cast = Power(Overlay(VfxColor.Red), LineBurstSelf, Sfx(SfxDebuff), Pulse(Red, 0.9f)) },
        // C：唯我独尊——原版气势 + 金色光柱 + 金环 + 轻震
        [typeof(OnlyMeDu)] = new()
        {
            Cast = Power(Sfx(SfxKi), AtSelf((m, f) =>
            {
                DuduVfx.Pillar(f, Gold, 230, 750, 0.8f);
                DuduVfx.Rays(m, Gold, 340, 0.9f, 14);
                DuduVfx.EdgeGlow(Gold, 0.6f, 0.9f);
                DuduVfx.Distort(m, 260, 0.45f, 0.03f);
                DuduVfx.Ring(f, Gold, 320, 0.6f, 0.1f, 0.3f);
                DuduVfx.Burst(f, Gold, 26, 700, 0.7f, 1f, 0, streak: true, dir: Vector2.Up, spread: 20, emitRadius: 80);
                DuduVfx.Shake();
            }), KiSelf),
        },
        // C：度量衡法阵——36 刻度蓝色法阵；升变：金色法阵 + 金闪 + 星光
        [typeof(UnifiedMeasure)] = new()
        {
            Cast = Power(Overlay(VfxColor.Blue), Sfx(SfxForge), AtSelf((m, f) => { DuduVfx.Circle(f, Blue, 260, 1.0f, 0.35f, 36, 0.5f); DuduVfx.GroundGlow(f, Blue, 220, 0.9f); DuduVfx.Embers(m, Blue, 10, 100); }), Pause(0.25f)),
            Ascend = new()
            {
                Cast = Power(Sfx(SfxRefine), StarrySelf, AtSelf((m, f) =>
                {
                    DuduVfx.Flash(Gold, 0.3f, 0.35f);
                    DuduVfx.EdgeGlow(Gold, 0.6f, 1.0f);
                    DuduVfx.Rays(m, Gold, 320, 0.9f, 12);
                    DuduVfx.Circle(f, Gold, 300, 1.0f, 0.35f, 36, 0.75f);
                    DuduVfx.Circle(m, Gold, 160, 1.0f, 1f, 12, -0.5f);
                }), Pause(0.3f)),
            },
        },
        // C：过载——全身燃烧 + 红橙光柱 + 身上乱窜的短闪电 + 放血
        [typeof(OverloadDu)] = new()
        {
            Cast = Power(FireBurning(1f), OnSelf(Bloody), Sfx(SfxEnergy), AtSelf((m, f) =>
            {
                DuduVfx.Pillar(f, Orange, 190, 600, 0.7f);
                DuduVfx.EdgeGlow(Orange, 0.7f, 0.9f);
                DuduVfx.Distort(m, 240, 0.5f, 0.03f);
                DuduVfx.Embers(m, Ember, 14, 100);
                for (int i = 0; i < 4; i++)
                {
                    var a = m + new Vector2(-90 + i * 60, -120 + (i % 2) * 80);
                    DuduVfx.Lightning(a, a + new Vector2(70, 90 - (i % 2) * 140), Cyan, 0.35f, 2, 3);
                }
                DuduVfx.Shake();
            }), Pause(0.25f)),
        },
        // C：护盾泡（六边形纹理）；升变「大嘟能容」：金闪 + 金色大护盾 + 金色法阵
        [typeof(ImmuneDu)] = new()
        {
            Cast = Power(OnSelf(BlockVfx), Sfx(SfxBlock), AtSelf((m, f) => { DuduVfx.Bubble(m, Cyan, 180, 0.9f); DuduVfx.Ring(m, Cyan, 240, 0.4f); DuduVfx.GroundGlow(f, Cyan, 200, 0.8f); }), Pause(0.2f)),
            Ascend = new()
            {
                Cast = Power(OnSelf(BlockVfx), Sfx(SfxBlock), GhostlyVfx, AtSelf((m, f) =>
                {
                    DuduVfx.Flash(Gold, 0.3f, 0.35f);
                    DuduVfx.EdgeGlow(Gold, 0.6f, 0.9f);
                    DuduVfx.Rays(m, Gold, 300, 0.9f, 12);
                    DuduVfx.Ring(m, Gold, 280, 0.45f);
                    DuduVfx.Bubble(m, Gold, 220, 1.0f);
                    DuduVfx.Circle(f, Gold, 260, 1.0f);
                }), Pause(0.3f)),
            },
        },
        [typeof(ReadRead)] = new() { Cast = Power(Sfx(SfxRefine), Pulse(Gold, 0.8f)) },
        [typeof(DuLeadTrend)] = new() { Cast = Power(LineBurstSelf, Sfx(SfxJoy), Pulse(Gold, 0.9f)) },
        // C：百毒不侵——青绿暗角 + 青绿护盾泡 + 脚下法阵
        [typeof(Invulnerable)] = new()
        {
            Cast = Power(Vignette(new Color(0.3f, 0.9f, 0.7f, 0.5f), new Color(0f, 4f, 2f, 0.33f)), OnSelf(BlockVfx), AtSelf((m, f) =>
            {
                DuduVfx.Bubble(m, Green, 190, 1.0f);
                DuduVfx.Ring(m, Green, 250, 0.45f);
                DuduVfx.GroundGlow(f, Green, 220, 0.9f);
                DuduVfx.Circle(f, Green, 240, 1.0f);
            }), Pause(0.25f)),
        },

        // ===== 塔罗（统一特效：卡图浮现 → 各自特效）=====
        [typeof(TarotFool)] = Tarot(Sfx(SfxJoy)),
        [typeof(TarotMagician)] = Tarot(LineBurstSelf),
        [typeof(TarotHighPriestess)] = Tarot(PuffSelf(NSmokePuffVfx.SmokePuffColor.Purple)),
        [typeof(TarotEmpress)] = Tarot(GasSelf(Gold), Sfx(SfxHeal)),
        [typeof(TarotEmperor)] = Tarot(PowerUpVfx, Sfx(SfxBuff)),
        [typeof(TarotHierophant)] = Tarot(OnSelf(CrossHeal), Sfx(SfxGuidingStar)),
        [typeof(TarotLovers)] = Tarot(GasSelf(Pink)),
        [typeof(TarotChariot)] = Tarot(Lines(new Color(1f, 0.85f, 0.4f, 0.5f), 0.8), Sfx(SfxWhirlwind)),
        [typeof(TarotStrength)] = Tarot(PowerUpVfx, GroundFire()),
        [typeof(TarotHermit)] = Tarot(FireBurning(0.5f, Gold)),
        [typeof(TarotWheel)] = Tarot(OnSelf(CoinsSmall), Sfx(SfxRelic)),
        [typeof(TarotJustice)] = Tarot(OnSelf(FlyingSlash), Mp3(Mp3Slash)),
        [typeof(TarotHangedMan)] = Tarot(GhostlyVfx),
        [typeof(TarotDeath)] = Tarot(Vignette(new Color(0.2f, 0.1f, 0.25f, 0.7f), new Color(1f, 0f, 2f, 0.33f)), Sfx(SfxDoomKill)),
        [typeof(TarotDevil)] = Tarot(GroundFire(VfxColor.Purple), Sfx(SfxFire)),
        [typeof(TarotTemperance)] = Tarot(SplashSelf(SeaBlue), LiquidSelf(SeaBlue)),
        [typeof(TarotTower)] = Tarot(OnSelf(Lightning), Sfx(SfxLightningEvoke)),
        [typeof(TarotStar)] = Tarot(StarrySelf, Sfx(SfxGuidingStar)),
        [typeof(TarotMoon)] = Tarot(Vignette(new Color(0.4f, 0.5f, 0.9f, 0.6f), new Color(0f, 1f, 4f, 0.33f))),
        [typeof(TarotSun)] = Tarot(Overlay(VfxColor.Gold), FireBurstSelf(1f, Gold)),
        [typeof(TarotJudgement)] = Tarot(FullScreen(DramaticEntrance)),
        [typeof(TarotWorld)] = Tarot(PowerUpVfx, Overlay(VfxColor.Green)),
    };

    /// 表里没有的牌（以后新加的牌）按类型兜底
    private static readonly CardFx FallbackAttack = new() { Hit = [Fx(Blunt, Mp3Blunt)] };
    private static readonly CardFx FallbackSkill = new() { Cast = AnimCast };
    private static readonly CardFx FallbackPower = new() { Cast = Power() };

    public static bool Has(Type t) => Table.ContainsKey(t);
    public static IEnumerable<Type> Covered => Table.Keys;

    private static CardFx For(DuduModCard card)
    {
        var fx = Table.TryGetValue(card.GetType(), out var f) ? f : card.Type switch
        {
            CardType.Attack => FallbackAttack,
            CardType.Power => FallbackPower,
            _ => FallbackSkill,
        };
        return card.IsAscendedNow && fx.Ascend != null ? fx.Ascend : fx;
    }

    /// <summary>非攻击牌出牌演出。</summary>
    public static Task PlayCast(DuduModCard card, CardPlay play)
    {
        var fx = For(card);
        return fx.Cast?.Invoke(card, play) ?? Task.CompletedTask;
    }

    /// <summary>对 play.Target 的单体攻击，带本牌的特效。</summary>
    public static async Task Attack(DuduModCard card, PlayerChoiceContext ctx, CardPlay play, decimal damage)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");
        var fx = For(card);
        if (fx.Before != null) await fx.Before(card, play);
        var attack = DamageCmd.Attack(damage).FromCard(card, play).Targeting(play.Target);
        foreach (var mod in fx.Hit) attack = mod(attack, card, play);
        await attack.Execute(ctx);
    }

    /// <summary>预加载：原版没有放进全局预载表、但这里用到的场景。</summary>
    public static readonly string[] Assets =
    [
        SceneHelper.GetScenePath(DramaticEntrance),
        .. NGroundFireVfx.AssetPaths, .. NSmokePuffVfx.AssetPaths, .. NFanOfKnivesVfx.AssetPaths, .. NKiVfx.AssetPaths,
        .. NLineBurstVfx.AssetPaths, .. NSmokyVignetteVfx.AssetPaths, .. NHitSparkVfx.AssetPaths, .. NPowerUpVfx.AssetPaths,
        .. NThinSliceVfx.AssetPaths, .. NHorizontalLinesVfx.AssetPaths, .. NBolasVfx.AssetPaths,
    ];
}
