using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using EnderLilies.Scripts.Vfx;
using STS2RitsuLib.Scaffolding.Content;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.HealthBars;

namespace EnderLilies.Scripts.Powers;

public class FilthPower : ModPowerTemplate, IHealthBarForecastSource
{
    private static ShaderMaterial? _healthBarMaterial;
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomIconPath => "res://EnderLilies/images/powers/filth.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/filth.png";

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("OutgoingDamagePenalty", 0m),
        new DynamicVar("IncomingDamageBonus", 0m)
    };

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshDescriptionValues();
        FilthExecutionOverlay.SyncCreature(base.Owner);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power == this)
        {
            RefreshDescriptionValues();
            FilthExecutionOverlay.SyncCreature(base.Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == base.Owner)
        {
            FilthExecutionOverlay.SyncCreature(base.Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        FilthExecutionOverlay.SyncCreature(oldOwner);
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (base.Owner != dealer) return 0m;
        if (!props.IsPoweredAttack()) return 0m;
        return -GetTiers();
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != base.Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;

        int tiers = GetTiers();
        return tiers <= 0 ? 1m : 1m + 0.1m * tiers;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (base.Amount <= 0) return;
        if (side != base.Owner.Side) return;

        if (base.Amount >= base.Owner.CurrentHp && base.Owner.IsAlive)
        {
            await LilyVfx.ExecuteWithPurification(base.Owner);
        }
    }

    public IEnumerable<HealthBarForecastSegment> GetHealthBarForecastSegments(HealthBarForecastContext context)
    {
        if (context.Creature != base.Owner || base.Amount <= 0 || !base.Owner.IsAlive) yield break;

        yield return new HealthBarForecastSegment(
            base.Amount,
            new Color("FF6570"),
            HealthBarForecastGrowthDirection.FromLeft,
            Order: 40,
            OverlayMaterial: GetHealthBarMaterial(),
            OverlaySelfModulate: new Color(0.38f, 0.018f, 0.025f, 0.95f),
            LeftOriginLayout: HealthBarForecastLeftOriginLayout.Chained,
            LeftExclusiveZGroup: 40,
            AffectsHpLabel: true);
    }

    private static ShaderMaterial? GetHealthBarMaterial()
    {
        if (_healthBarMaterial != null && GodotObject.IsInstanceValid(_healthBarMaterial)) return _healthBarMaterial;
        var texture = ResourceLoader.Load<Texture2D>("res://EnderLilies/images/vfx/healthbars/filth_veins.png");
        if (texture == null) return null;

        var shader = new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform sampler2D vein_texture;
                uniform vec4 vein_tint : source_color = vec4(0.42, 0.015, 0.025, 0.95);

                void fragment() {
                    vec4 base = texture(TEXTURE, UV);
                    vec4 veins = texture(vein_texture, UV);
                    float vein_mask = smoothstep(0.06, 0.55, dot(veins.rgb, vec3(0.299, 0.587, 0.114)));
                    vec3 dark_red = mix(vec3(0.12, 0.004, 0.008), vein_tint.rgb, vein_mask);
                    COLOR = vec4(dark_red, base.a * vein_tint.a);
                }
                """
        };
        _healthBarMaterial = new ShaderMaterial { Shader = shader };
        _healthBarMaterial.SetShaderParameter("vein_texture", texture);
        return _healthBarMaterial;
    }

    public void RefreshDescriptionValues()
    {
        int tiers = GetTiers();
        if (base.DynamicVars.TryGetValue("OutgoingDamagePenalty", out var outgoing))
        {
            outgoing.BaseValue = tiers;
        }
        if (base.DynamicVars.TryGetValue("IncomingDamageBonus", out var incoming))
        {
            incoming.BaseValue = tiers * 10;
        }
        InvokeDisplayAmountChanged();
    }

    private int GetTiers()
    {
        return base.Amount / 10;
    }
}
