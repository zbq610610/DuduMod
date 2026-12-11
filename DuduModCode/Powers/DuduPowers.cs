using DuduMod.DuduModCode.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace DuduMod.DuduModCode.Powers;

// ========== 核心机制 ==========

/// <summary>嘟嘟能量：每回合自动 +1；≥5 时变身。</summary>
public sealed class DuduEnergyPower : DuduModPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}

/// <summary>变身：持续 1 回合；期间“升变”牌强化；回合结束时嘟嘟能量 -5。</summary>
public sealed class DuduFormPower : DuduModPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
}

// ========== 能力牌对应的状态 ==========

/// <summary>嘟巴 out：打出攻击牌时，将一张肘击加入手牌。</summary>
public sealed class DubaOutPower : DuduModPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player || cardPlay.Card.Type != CardType.Attack || !cardPlay.IsLastInSeries) return;
        if (cardPlay.Card is ElbowDu) return; // 防止肘击自己无限触发
        Flash();
        for (int i = 0; i < Amount; i++)
            await DuduCardHelper.AddToHand<ElbowDu>(Owner.Player!, CombatState);
    }
}

/// <summary>
/// 嘟劫：回合结束时对所有敌人造成 15 点伤害，对自己造成一半（向下取整）；
/// 若自己没有掉血则获得 1 点嘟嘟能量。升变：30 点，自身 25%。
/// 注：表格写“所有人”，这里只算敌人和自己，不伤害联机队友。
/// </summary>
public sealed class DuCalamityPower : DuduModPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Owner.IsDead) return;
        bool asc = Owner.HasPower<DuduFormPower>();
        for (int i = 0; i < Amount; i++)
        {
            if (Owner.IsDead || CombatManager.Instance.IsOverOrEnding) return;
            int dmg = asc ? 30 : 15;
            int self = asc ? dmg / 4 : dmg / 2;
            Flash();
            await CreatureCmd.Damage(choiceContext, CombatState.HittableEnemies, dmg, ValueProp.Unpowered, Owner);
            var results = await CreatureCmd.Damage(choiceContext, Owner, self, ValueProp.Unpowered, Owner);
            if (results.Sum(r => r.UnblockedDamage) <= 0 && !Owner.IsDead)
                await PowerCmd.Apply<DuduEnergyPower>(choiceContext, Owner, 1, Owner, null);
        }
    }
}

/// <summary>嘟客帝国：每回合在 1 状态（力量 3）与 0 状态（敏捷 3）间切换，初始为 1。</summary>
public sealed class DuMatrixPower : DuduModPower
{
    private class Data { public bool stateOne = true; }
    protected override object InitInternalData() => new Data();

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power != this || amount <= 0) return;
        if (GetInternalData<Data>().stateOne)
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, 3 * amount, Owner, null);
        else
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, 3 * amount, Owner, null);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;
        var d = GetInternalData<Data>();
        int n = 3 * Amount;
        Flash();
        if (d.stateOne)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, -n, Owner, null);
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, n, Owner, null);
        }
        else
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, -n, Owner, null);
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, n, Owner, null);
        }
        d.stateOne = !d.stateOne;
    }
}

/// <summary>
/// 统一嘟量衡：每回合打出的第一张攻击牌所造成的伤害，额外加到第三张攻击牌的每段伤害上。
/// 升变：改为第二张。
/// </summary>
public sealed class UnifiedMeasurePower : DuduModPower
{
    private class Data
    {
        public int attacks;
        public CardModel? first;
        public CardModel? boosted;
        public int firstDamage;
    }
    protected override object InitInternalData() => new Data();

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player)
        {
            var d = GetInternalData<Data>();
            d.attacks = 0; d.first = null; d.boosted = null; d.firstDamage = 0;
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player || cardPlay.Card.Type != CardType.Attack || !cardPlay.IsFirstInSeries)
            return Task.CompletedTask;
        var d = GetInternalData<Data>();
        d.attacks++;
        if (d.attacks == 1) d.first = cardPlay.Card;
        int target = Owner.HasPower<DuduFormPower>() ? 2 : 3;
        if (d.attacks == target && d.firstDamage > 0)
        {
            d.boosted = cardPlay.Card;
            Flash();
        }
        return Task.CompletedTask;
    }

    public override Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        var d = GetInternalData<Data>();
        if (dealer == Owner && cardSource != null && cardSource == d.first && d.boosted == null)
            d.firstDamage += result.TotalDamage;
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var d = GetInternalData<Data>();
        if (cardPlay.Card == d.boosted && cardPlay.IsLastInSeries) d.boosted = null;
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        var d = GetInternalData<Data>();
        if (dealer == Owner && cardSource != null && cardSource == d.boosted) return d.firstDamage;
        return 0m;
    }
}

/// <summary>负荷过嘟：回合开始时失去 1 点生命，获得 1 点能量（表格写“可以”，这里按自动触发实现）。</summary>
public sealed class OverloadDuPower : DuduModPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Owner.IsDead) return;
        Flash();
        await CreatureCmd.Damage(choiceContext, Owner, Amount, ValueProp.Unblockable | ValueProp.Unpowered, Owner);
        if (!Owner.IsDead) await PlayerCmd.GainEnergy(Amount, player);
    }
}

/// <summary>
/// 置之嘟外：如果本回合没有出牌，回合结束时获得“本轮有效”的一次伤害免疫（到你下回合开始失效）。
/// 升变（大嘟能容）：改为获得 1 层官方【缓冲】（一直保留到被触发）。
/// </summary>
public sealed class ImmuneDuPower : DuduModPower
{
    private class Data { public bool played; }
    protected override object InitInternalData() => new Data { played = true }; // 打出本牌的这回合不算

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player) GetInternalData<Data>().played = false;
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner.Player) GetInternalData<Data>().played = true;
        return Task.CompletedTask;
    }

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || GetInternalData<Data>().played) return;
        Flash();
        if (Owner.HasPower<DuduFormPower>())
            await PowerCmd.Apply<BufferPower>(choiceContext, Owner, 1, Owner, null);
        else
            await PowerCmd.Apply<DuImmuneOncePower>(choiceContext, Owner, 1, Owner, null);
    }
}

/// <summary>一次伤害免疫（本轮有效）：抵消下一次生命损失；你的下个回合开始时移除。仿照官方 BufferPower。</summary>
public sealed class DuImmuneOncePower : DuduModPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
        => target == Owner ? 0m : amount;

    public override async Task AfterModifyingHpLostAfterOsty() => await PowerCmd.Decrement(this);

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player) await PowerCmd.Remove(this);
    }
}

/// <summary>百嘟不侵：免疫所有负面状态（仿照官方 ArtifactPower，但不消耗层数；自己给自己的不拦）。</summary>
public sealed class InvulnerablePower : DuduModPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        if (target != Owner || applier == Owner) return false;
        if (canonicalPower.GetTypeForAmount(amount) != PowerType.Debuff || !canonicalPower.IsVisible) return false;
        modifiedAmount = 0m;
        return true;
    }

    public override Task AfterModifyingPowerAmountReceived(PowerModel power)
    {
        Flash();
        return Task.CompletedTask;
    }
}
