using System.Reflection;
using DuduMod.DuduModCode.Cards;
using DuduMod.DuduModCode.Character;
using DuduMod.DuduModCode.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.Timeline;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Timeline.Scaffolding;

namespace DuduMod.DuduModCode.Timeline;

// 嘟嘟的时间线（用 RitsuLib 的时间线接口）。
// 解锁规则照官方角色：用嘟嘟第一次击败第一/二/三幕 Boss，分别获得第一/二/三章。
// 获得并在时间线上揭示之前，对应的牌和遗物不会出现在奖励里。

public sealed class DuduStory : ModStoryTemplate
{
    protected override string StoryKey => "dudumod_dudu"; // 会被转成 DUDUMOD_DUDU；写成大写会被拆成 D_UD_U...
}

public abstract class DuduEpoch : ModEpochTemplate
{
    public override string? StoryId => "dudumod_dudu"; // 游戏会 Slugify 成 DUDUMOD_DUDU 去找故事

    // 配图还没有，先统一用问号占位图。
    private static readonly string Placeholder = MainFile.ResPath + "/images/timeline/epoch_placeholder.png";
    public override EpochAssetProfile AssetProfile => new(Placeholder, Placeholder);

    protected abstract IReadOnlyList<CardModel> UnlockCards { get; }
    protected virtual IReadOnlyList<RelicModel> UnlockRelics => [];

    public override void QueueUnlocks()
    {
        if (UnlockCards.Count > 0) NTimelineScreen.Instance.QueueCardUnlock(UnlockCards);
        if (UnlockRelics.Count > 0) NTimelineScreen.Instance.QueueRelicUnlock(UnlockRelics.ToList());
    }
}

/// <summary>第一章-迷雾：毒毒、百嘟不侵、被巧克力弄脏的裤子。</summary>
public sealed class DuduChapter1Epoch : DuduEpoch
{
    public override string Id => "DUDUMOD_DUDU_CH1_EPOCH";
    protected override IReadOnlyList<CardModel> UnlockCards => [ModelDb.Card<PoisonDudu>(), ModelDb.Card<Invulnerable>()];
    protected override IReadOnlyList<RelicModel> UnlockRelics => [ModelDb.Relic<ChocolateStainedPants>()];
}

/// <summary>第二章-城堡：嘟行侠、孤嘟の演奏家。</summary>
public sealed class DuduChapter2Epoch : DuduEpoch
{
    public override string Id => "DUDUMOD_DUDU_CH2_EPOCH";
    protected override IReadOnlyList<CardModel> UnlockCards => [ModelDb.Card<DuRanger>(), ModelDb.Card<LonelyPerformer>()];
}

/// <summary>第三章-魔镜：双生嘟嘟(残缺)、打印嘟。</summary>
public sealed class DuduChapter3Epoch : DuduEpoch
{
    public override string Id => "DUDUMOD_DUDU_CH3_EPOCH";
    protected override IReadOnlyList<CardModel> UnlockCards => [ModelDb.Card<TwinDuduBroken>(), ModelDb.Card<PrintDu>()];
}

public static class DuduTimeline
{
    public static void Register()
    {
        RitsuLibFramework.CreateContentPack(MainFile.ModId)
            .Story<DuduStory>()
            .Epoch<DuduChapter1Epoch>()
            .Epoch<DuduChapter2Epoch>()
            .Epoch<DuduChapter3Epoch>()
            .StoryEpoch<DuduStory, DuduChapter1Epoch>()
            .StoryEpoch<DuduStory, DuduChapter2Epoch>()
            .StoryEpoch<DuduStory, DuduChapter3Epoch>()
            // 时间线上的位置（我的选择，没有官方规定）：借用静默猎手第 2/3/4 个节点所在的三列，
            // 按时代先后 Blight1 < Flourish0 < Flourish3 排，让三章从左到右依次出现。
            .ModEpochAutoTimelineSlotInColumn<DuduChapter1Epoch>(EpochEra.Blight1)
            .ModEpochAutoTimelineSlotInColumn<DuduChapter2Epoch>(EpochEra.Flourish0)
            .ModEpochAutoTimelineSlotInColumn<DuduChapter3Epoch>(EpochEra.Flourish3)
            .RequireEpoch<PoisonDudu, DuduChapter1Epoch>()
            .RequireEpoch<Invulnerable, DuduChapter1Epoch>()
            .RequireEpoch<ChocolateStainedPants, DuduChapter1Epoch>()
            .RequireEpoch<DuRanger, DuduChapter2Epoch>()
            .RequireEpoch<LonelyPerformer, DuduChapter2Epoch>()
            .RequireEpoch<TwinDuduBroken, DuduChapter3Epoch>()
            .RequireEpoch<PrintDu, DuduChapter3Epoch>()
            .Apply();
    }

    public static string? ChapterEpochIdForAct(int act) => act switch
    {
        0 => "DUDUMOD_DUDU_CH1_EPOCH",
        1 => "DUDUMOD_DUDU_CH2_EPOCH",
        2 => "DUDUMOD_DUDU_CH3_EPOCH",
        _ => null,
    };
}

/// <summary>
/// 官方在击败某幕 Boss 时调用 ObtainCharUnlockEpoch 发放角色节点，但 BaseLib 对自定义角色直接跳过了它
/// （BaseLib UnknownCharacterPatches.SkipCharUnlockEpoch）。这里用后置补丁给嘟嘟补上。
/// </summary>
[HarmonyPatch(typeof(ProgressSaveManager), "ObtainCharUnlockEpoch")]
public static class DuduActBossEpochPatch
{
    private static readonly MethodInfo TryObtainMidRun = AccessTools.Method(typeof(ProgressSaveManager), "TryObtainEpochMidRun");

    [HarmonyPostfix]
    public static void Postfix(ProgressSaveManager __instance, Player localPlayer, int act)
    {
        if (localPlayer?.Character is not Dudu) return;
        var id = DuduTimeline.ChapterEpochIdForAct(act);
        if (id == null) return;
        bool got = (bool)TryObtainMidRun.Invoke(__instance, [EpochModel.Get(id), localPlayer])!;
        if (got) MainFile.Logger.Info($"嘟嘟时间线：击败第 {act + 1} 幕 Boss，获得 {id}");
    }
}
