using BaseLib.Abstracts;
using DuduMod.DuduModCode.Character;
using DuduMod.DuduModCode.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace DuduMod.DuduModCode;

/// <summary>
/// 嘟嘟的角色机制（一直接收战斗钩子，只对嘟嘟玩家生效）：
/// 1. 嘟嘟能量：每个回合开始 +1。
/// 2. 变身：回合开始时若嘟嘟能量 ≥ 5，进入变身 1 回合；该回合结束时移除变身，嘟嘟能量 -5。
/// 3. 记录本场战斗嘟嘟受到的伤害（小鸡嘟肠用）。
/// </summary>
public sealed class DuduMechanics() : CustomSingletonModel(HookType.Combat)
{
    private static readonly Dictionary<Creature, int> DamageTaken = new();

    public static int DamageTakenThisCombat(Creature c) => DamageTaken.TryGetValue(c, out var v) ? v : 0;

    private static bool IsDudu(Player? p) => p?.Character is Dudu;

    public override Task BeforeCombatStart()
    {
        DamageTaken.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (IsDudu(target.Player) && result.UnblockedDamage > 0)
            DamageTaken[target] = DamageTakenThisCombat(target) + result.UnblockedDamage;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (!IsDudu(player) || player.Creature.IsDead) return;
        var c = player.Creature;
        await PowerCmd.Apply<DuduEnergyPower>(choiceContext, c, 1, c, null);
        var energy = c.GetPower<DuduEnergyPower>();
        if (energy != null && energy.Amount >= 5 && !c.HasPower<DuduFormPower>())
            await PowerCmd.Apply<DuduFormPower>(choiceContext, c, 1, c, null);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        foreach (var c in participants.ToList())
        {
            if (!IsDudu(c.Player) || c.Side != side) continue;
            var form = c.GetPower<DuduFormPower>();
            if (form == null) continue;
            await PowerCmd.Remove(form);
            var energy = c.GetPower<DuduEnergyPower>();
            if (energy != null)
                await PowerCmd.ModifyAmount(choiceContext, energy, -Math.Min(5, energy.Amount), c, null);
        }
    }
}
