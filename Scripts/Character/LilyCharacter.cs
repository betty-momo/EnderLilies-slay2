using System;
using System.Collections.Generic;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.Pools;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Characters;
using STS2RitsuLib.Scaffolding.Characters;

namespace EnderLilies.Scripts;

public class LilyCharacter : ModCharacterTemplate<LilyCardPool, LilyRelicPool, LilyPotionPool>
{
    public const string CharacterId = "ENDER_LILIES_CHARACTER_LILY_CHARACTER";

    private const string SpineCombatVisualPath = "res://EnderLilies/scenes/lily_visuals.tscn";
    private const string FallbackCombatVisualPath = "res://EnderLilies/scenes/lily_visuals_fallback.tscn";

    public override Color NameColor => new(0.8f, 0.7f, 1f);
    public override CharacterGender Gender => CharacterGender.Feminine;
    public override int StartingHp => 60;
    public override int StartingGold => 99;
    public override float AttackAnimDelay => 0.15f;
    public override float CastAnimDelay => 0.25f;

    public override string? CustomVisualsPath => ShouldUseSpineCombatVisuals()
        ? SpineCombatVisualPath
        : FallbackCombatVisualPath;

    public override string? CustomCharacterSelectBgPath => "res://EnderLilies/scenes/lily_select_bg.tscn";
    public override string? CustomCharacterSelectIconPath => "res://EnderLilies/images/ui/char_select_icon.png";
    public override string? CustomIconTexturePath => "res://EnderLilies/images/ui/top_panel/character_icon_enderlilies-lily_character.png";
    public override string? CustomIconOutlineTexturePath => "res://EnderLilies/images/ui/top_panel/character_icon_enderlilies-lily_character_outline.png";
    public override string? CustomIconPath => "res://EnderLilies/images/ui/top_panel/character_icon_enderlilies-lily_character.png";
    public override string? CustomEnergyCounterPath => LilyAssetPaths.EnergyCounterPath;
    public override Color EnergyLabelOutlineColor => new(0.3f, 0.2f, 0.5f);
    public override string? CustomMerchantAnimPath => "res://EnderLilies/scenes/lily_merchant.tscn";
    public override string? CustomRestSiteAnimPath => "res://EnderLilies/scenes/lily_rest_site.tscn";

    public override List<string> GetArchitectAttackVfx()
    {
        return
        [
            "vfx/vfx_attack_blunt",
            "vfx/vfx_heavy_blunt",
            "vfx/vfx_attack_slash",
            "vfx/vfx_bloody_impact",
            "vfx/vfx_rock_shatter"
        ];
    }

    private static bool ShouldUseSpineCombatVisuals()
    {
        try
        {
            return string.Equals(OS.GetName(), "Windows", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    protected override CreatureAnimator? SetupCustomCreatureAnimator(MegaSprite controller)
    {
        AnimState idle = new("locomotion/idle", true);
        AnimState attack = new("ATTACKS/attack_SP/attack_SP_5060", false);
        AnimState hurt = new("EVENTS/event_pain", false);
        AnimState die = new("REACTION/death", false);

        attack.NextState = idle;
        hurt.NextState = idle;

        CreatureAnimator animator = new(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Attack", attack);
        animator.AddAnyState("Hit", hurt);
        animator.AddAnyState("Dead", die);
        animator.AddAnyState("Relaxed", idle);

        return animator;
    }
}
