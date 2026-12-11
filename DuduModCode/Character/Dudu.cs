using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using DuduMod.DuduModCode.Cards;
using DuduMod.DuduModCode.Extensions;
using DuduMod.DuduModCode.Relics;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;

namespace DuduMod.DuduModCode.Character;

/// <summary>
/// 嘟嘟。数值依据：
/// - 61 血：用户指定（官方 5 名角色为 66–80，见缺口文档）。
/// - 初始牌组 4 打击 + 4 防御 + 2 特色：与官方铁甲战士/静默猎手的 10 张结构一致，用户指定。
/// - 金币 99 / 能量 3：沿用官方默认值（不覆盖）。
/// </summary>
public class Dudu : PlaceholderCharacterModel
{
    public const string CharacterId = "DuduMod";

    public static readonly Color Color = new("f2c14e");

    public override Color NameColor => Color;
    public override CharacterGender Gender => CharacterGender.Neutral;
    public override int StartingHp => 61;

    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<StrikeDudu>(), ModelDb.Card<StrikeDudu>(), ModelDb.Card<StrikeDudu>(), ModelDb.Card<StrikeDudu>(),
        ModelDb.Card<DefendDudu>(), ModelDb.Card<DefendDudu>(), ModelDb.Card<DefendDudu>(), ModelDb.Card<DefendDudu>(),
        ModelDb.Card<Gilgamedu>(),
        ModelDb.Card<DuEggMan>()
    ];

    // 官方每个角色都有 1 件初始遗物（盲斗模式直接读取第 0 件），所以这里挂上用户设计的“嘟皮”，暂无效果。
    public override IReadOnlyList<RelicModel> StartingRelics => [ModelDb.Relic<DuPi>()];

    public override CardPoolModel CardPool => ModelDb.CardPool<DuduCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<DuduRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<DuduPotionPool>();

    public override Control CustomIcon
    {
        get
        {
            var icon = NodeFactory<Control>.CreateFromResource(CustomIconTexturePath);
            icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            return icon;
        }
    }
    public override string CustomIconTexturePath => "character_icon_char_name.png".CharacterUiPath();
    public override string CustomIconOutlineTexturePath => "character_icon_char_name_outline.png".CharacterUiPath();
    // 战斗骨骼动画（Skeleton2D + AnimationPlayer），由 tools/char_rig/3_build_rig.gd 生成；动作名与 BaseLib 的触发名一致
    public override string CustomVisualPath => MainFile.ResPath + "/scenes/character/dudu_combat.tscn";
    public override string CustomCharacterSelectIconPath => "char_select_char_name.png".CharacterUiPath();
    public override string CustomCharacterSelectLockedIconPath => "char_select_char_name_locked.png".CharacterUiPath();
    // 选角背景：视频播完后定格 + 循环特效，见 DuduCharSelectBg.cs
    public override string CustomCharacterSelectBg => MainFile.ResPath + "/scenes/char_select/dudu_bg.tscn";
    public override string CustomMapMarkerPath => "map_marker_char_name.png".CharacterUiPath();
}
