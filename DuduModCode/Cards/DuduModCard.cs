using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using DuduMod.DuduModCode.Character;
using DuduMod.DuduModCode.Extensions;
using DuduMod.DuduModCode.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace DuduMod.DuduModCode.Cards;

/// <summary>
/// 嘟嘟所有卡牌的基类。
/// - 默认不可升级（表格里没有写升级效果）；需要升级的卡覆盖 Upgradable。
/// - CanAscend = 带“升变”词条：嘟嘟处于【变身】时，显示升变名字/卡图，相关能力使用升变数值。
/// </summary>
[Pool(typeof(DuduCardPool))]
public abstract class DuduModCard(int cost, CardType type, CardRarity rarity, TargetType target) :
    CustomCardModel(cost, type, rarity, target)
{
    protected virtual bool Upgradable => false;
    protected virtual bool CanAscend => false;
    protected virtual bool HasAscendArt => false;

    public override int MaxUpgradeLevel => Upgradable ? 1 : 0;

    /// <summary>此牌当前是否处于升变状态（战斗中且主人正在变身）。</summary>
    public bool IsAscendedNow
    {
        get
        {
            if (!CanAscend || !IsMutable || !IsInCombat) return false;
            return Owner?.Creature?.HasPower<DuduFormPower>() == true;
        }
    }

    public override string Title
    {
        get
        {
            if (IsAscendedNow)
            {
                var key = Id.Entry + ".ascendTitle";
                if (LocString.Exists("cards", key)) return new LocString("cards", key).GetFormattedText();
            }
            return base.Title;
        }
    }

    private string Slug => Id.Entry.RemovePrefix().ToLowerInvariant();
    private string ArtFile => (IsAscendedNow && HasAscendArt ? Slug + "_ascend" : Slug) + ".png";

    //Image size: Normal art 1000x760, small 250x190
    public override string CustomPortraitPath => ArtFile.BigCardImagePath();
    public override string PortraitPath => ArtFile.CardImagePath();
    public override string BetaPortraitPath => ArtFile.CardImagePath();

    // 出牌特效：具体选哪个特效集中写在 DuduCardFx.cs（变身升变时自动换成更强的版本）
    protected override IEnumerable<string> ExtraRunAssetPaths => DuduCardFx.Assets;

    /// <summary>非攻击牌：播放本牌的出牌演出（动作 + 特效 + 音效）。</summary>
    protected Task PlayCardFx(CardPlay cardPlay) => DuduCardFx.PlayCast(this, cardPlay);

    /// <summary>对 cardPlay.Target 造成 damage 点伤害，带本牌的命中特效。</summary>
    protected Task DuduAttack(PlayerChoiceContext choiceContext, CardPlay cardPlay, decimal damage) =>
        DuduCardFx.Attack(this, choiceContext, cardPlay, damage);
}

/// <summary>
/// 待定牌（表格里还没有效果的牌），2026-12-07 用户指定的临时效果，卡面仍写“效果待定”：
/// - 攻击牌：1 费，对一个敌人造成 1000 点伤害，不消耗。
/// - 技能牌：0 费，不做任何事，消耗。
/// - 能力牌：1 费，将 2 张随机原版角色能力牌加入手牌，本场战斗耗能变为 0
///   （写法照抄官方 Metamorphosis：CardFactory.GetForCombat + SetToFreeThisCombat）。
/// </summary>
public abstract class DuduPlaceholderCard(CardType type, CardRarity rarity) :
    DuduModCard(type == CardType.Skill ? 0 : 1, type, rarity, type == CardType.Attack ? TargetType.AnyEnemy : TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        Type == CardType.Skill ? [CardKeyword.Exhaust] : [];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        Type == CardType.Attack ? [new DamageVar(1000m, ValueProp.Move)] : [];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Type == CardType.Attack)
        {
            await DuduAttack(choiceContext, cardPlay, DynamicVars.Damage.BaseValue);
            return;
        }
        await PlayCardFx(cardPlay);
        if (Type == CardType.Power)
        {
            // 原版角色 = ModelDb.AllCharacters 里不是模组角色的那些
            var pool = ModelDb.AllCharacters
                .Where(c => c is not CustomCharacterModel)
                .SelectMany(c => c.CardPool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
                .Where(c => c.Type == CardType.Power)
                // 其他模组会把自己的牌塞进官方卡池（实测抽到过别的模组的“涡轮”），只留游戏本体程序集里的牌
                .Where(c => c.GetType().Assembly == typeof(CardModel).Assembly);
            foreach (var card in CardFactory.GetForCombat(Owner, pool, 2, Owner.RunState.Rng.CombatCardGeneration))
            {
                card.SetToFreeThisCombat();
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
            }
        }
    }
}
