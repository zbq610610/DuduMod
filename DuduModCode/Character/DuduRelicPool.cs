using BaseLib.Abstracts;
using DuduMod.DuduModCode.Extensions;
using Godot;

namespace DuduMod.DuduModCode.Character;

public class DuduRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => Dudu.Color;

    public override string BigEnergyIconPath => "charui/big_energy.png".ImagePath();
    public override string TextEnergyIconPath => "charui/text_energy.png".ImagePath();
}