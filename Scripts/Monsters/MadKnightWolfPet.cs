using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace EnderLilies.Scripts.Monsters;

public class MadKnightWolfPet : ModMonsterTemplate
{
    private static readonly string[] SkinNames = { "Hair_A", "Hair_B", "s5070_Killer" };

    public override int MinInitialHp => 1;
    public override int MaxInitialHp => 1;
    public override bool IsHealthBarVisible => Creature.IsAlive;
    public override bool CanChangeScale => false;
    public override bool ShouldShowInCompendium => false;
    public override string? CustomVisualsPath => null;

    protected override NCreatureVisuals? TryCreateCreatureVisuals()
    {
        return RitsuGodotNodeFactories.CreateFromScenePath<NCreatureVisuals>(
            "res://EnderLilies/scenes/mad_knight_wolf_pet_visuals.tscn");
    }

    public override void SetupSkins(MegaSprite spine, MegaSkeleton skeleton)
    {
        MegaSkeletonDataResource data = skeleton.GetData();
        MegaSkin skin = spine.NewSkin("mad-knight-wolf-combined");
        int appliedCount = 0;
        foreach (string skinName in SkinNames)
        {
            appliedCount += AddSkinIfPresent(data, skin, skinName);
        }

        if (appliedCount == 0)
        {
            GD.PrintErr($"[EnderLilies] MadKnightWolfPet: no wolf skins were found. Available skins: {string.Join(", ", GetSkinNames(data))}");
            return;
        }

        skeleton.SetSkin(skin);
        skeleton.SetSlotsToSetupPose();
    }

    private static int AddSkinIfPresent(MegaSkeletonDataResource data, MegaSkin combinedSkin, string skinName)
    {
        MegaSkin? sourceSkin = data.FindSkin(skinName);
        if (sourceSkin == null)
        {
            GD.PrintErr($"[EnderLilies] MadKnightWolfPet: skin not found: {skinName}");
            return 0;
        }

        combinedSkin.AddSkin(sourceSkin);
        return 1;
    }

    private static IEnumerable<string> GetSkinNames(MegaSkeletonDataResource data)
    {
        foreach (GodotObject skin in data.GetSkins())
        {
            yield return skin.Call("get_name").AsString();
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState moveState = new("NOTHING_MOVE", (IReadOnlyList<Creature> _) => Task.CompletedTask);
        moveState.FollowUpState = moveState;
        return new MonsterMoveStateMachine(new[] { moveState }, moveState);
    }

    protected override CreatureAnimator? SetupCustomCreatureAnimator(MegaSprite controller)
    {
        return ModAnimStateMachines.Standard(
            controller,
            idleName: "s5070_Killer/idle",
            deadName: null,
            hitName: "s5070_Killer/charge_A_release_max",
            attackName: "s5070_Killer/attack_A",
            castName: "s5070_Killer/attack_SP_Lv3");
    }
}
