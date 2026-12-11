using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace DuduMod.DuduModCode.Cards;

public static class DuduCardHelper
{
    public static List<CardModel> CanonicalTarots() =>
    [
        ModelDb.Card<TarotFool>(),
        ModelDb.Card<TarotMagician>(),
        ModelDb.Card<TarotHighPriestess>(),
        ModelDb.Card<TarotEmpress>(),
        ModelDb.Card<TarotEmperor>(),
        ModelDb.Card<TarotHierophant>(),
        ModelDb.Card<TarotLovers>(),
        ModelDb.Card<TarotChariot>(),
        ModelDb.Card<TarotStrength>(),
        ModelDb.Card<TarotHermit>(),
        ModelDb.Card<TarotWheel>(),
        ModelDb.Card<TarotJustice>(),
        ModelDb.Card<TarotHangedMan>(),
        ModelDb.Card<TarotDeath>(),
        ModelDb.Card<TarotDevil>(),
        ModelDb.Card<TarotTemperance>(),
        ModelDb.Card<TarotTower>(),
        ModelDb.Card<TarotStar>(),
        ModelDb.Card<TarotMoon>(),
        ModelDb.Card<TarotSun>(),
        ModelDb.Card<TarotJudgement>(),
        ModelDb.Card<TarotWorld>(),
    ];

    public static async Task AddToHand<T>(Player owner, ICombatState combatState) where T : CardModel
    {
        if (CombatManager.Instance.IsOverOrEnding) return;
        var card = combatState.CreateCard<T>(owner);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, owner);
    }

    public static async Task AddRandomTarotToHand(Player owner, ICombatState combatState)
    {
        if (CombatManager.Instance.IsOverOrEnding) return;
        var canonical = CanonicalTarots();
        var pick = owner.RunState.Rng.CombatCardGeneration.NextItem(canonical);
        if (pick == null) return;
        var card = combatState.CreateCard(pick, owner);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, owner);
    }
}
