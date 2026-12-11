using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using DuduMod.DuduModCode.Character;
using DuduMod.DuduModCode.Extensions;

namespace DuduMod.DuduModCode.Potions;

[Pool(typeof(DuduPotionPool))]
public abstract class DuduModPotion : CustomPotionModel
{
	public override string? CustomPackedImagePath =>
		$"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".PotionImagePath();
	public override string? CustomPackedOutlinePath =>
		$"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".PotionOutlineImagePath();
}