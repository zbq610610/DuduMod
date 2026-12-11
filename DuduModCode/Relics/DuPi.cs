using MegaCrit.Sts2.Core.Entities.Relics;

namespace DuduMod.DuduModCode.Relics;

/// <summary>嘟皮：用户设计的遗物，表格里暂无效果。只作为初始遗物占位。升级版“奥特嘟皮”暂未接入。</summary>
public sealed class DuPi : DuduModRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;
}
