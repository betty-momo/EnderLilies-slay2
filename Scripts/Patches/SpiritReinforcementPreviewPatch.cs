using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using EnderLilies.Scripts.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(CardModel), nameof(CardModel.UpdateDynamicVarPreview))]
internal static class SpiritReinforcementPreviewScopePatch
{
    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var preview = AccessTools.Method(typeof(DynamicVar), nameof(DynamicVar.UpdateCardPreview));
        var wrapper = AccessTools.Method(typeof(SpiritEffectPreview), nameof(SpiritEffectPreview.UpdateVariable));
        int count = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(preview))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = wrapper;
                count++;
            }
            yield return instruction;
        }
        if (count != 1) throw new InvalidOperationException($"Expected one dynamic variable preview invocation; found {count}.");
    }
    internal static void Prefix(CardModel __instance, DynamicVarSet dynamicVarSet,
        out SpiritReinforcement.EffectScope? __state)
    {
        __state = SpiritReinforcement.Current;
        SpiritEffectPreview.ClearOwnPreview(dynamicVarSet);
        SpiritReinforcement.Current = SpiritReinforcement.UsesEffectReinforcement(__instance)
            && ReferenceEquals(dynamicVarSet, __instance.DynamicVars)
            ? new SpiritReinforcement.EffectScope(__instance, LilyCombatMechanics.GetSpiritResidueBonus(__instance), true)
            : null;
    }
    internal static void Postfix(CardModel __instance, Creature? target, DynamicVarSet dynamicVarSet,
        SpiritReinforcement.EffectScope? __state)
    {
        try { SpiritEffectPreview.Apply(__instance, target, dynamicVarSet); }
        finally { SpiritReinforcement.Current = __state; }
    }
    internal static void Finalizer(SpiritReinforcement.EffectScope? __state) => SpiritReinforcement.Current = __state;
}

[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
internal static class SpiritDamagePreviewPatch
{
    internal static void Prefix(Creature? target, CardModel? cardSource, ModifyDamageHookType modifyDamageHookType, ref decimal damage)
    {
        var scope = SpiritReinforcement.Current;
        if (scope is not { IsPreview: true } || cardSource != scope.Card
            || !modifyDamageHookType.HasFlag(ModifyDamageHookType.Additive)) return;
        if (scope.IsVariablePreview) { damage += scope.PreviewAdjustment; return; }
        if (target != null)
            damage = SpiritReinforcement.ModifyDamage(damage, target, cardSource);
        else if (damage > 0m && cardSource.TargetType is TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy)
            damage += scope.Bonus;
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyBlock))]
internal static class SpiritBlockPreviewPatch
{
    internal static void Prefix(Creature target, CardModel? cardSource, ref decimal block)
    {
        var scope = SpiritReinforcement.Current;
        if (scope is { IsPreview: true, IsVariablePreview: true } && cardSource == scope.Card)
        { block += scope.PreviewAdjustment; return; }
        if (scope is { IsPreview: true } && cardSource == scope.Card && block > 0m
            && target.Side == scope.Card.Owner.Creature.Side)
            block += scope.Bonus;
    }
}

// The official power pipeline calls this hook both while previewing a card
// and while applying a power during combat. Keep both paths on one rule.
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyPowerAmountGiven))]
internal static class SpiritPowerAmountPatch
{
    internal static void Prefix(PowerModel power, Creature? target, CardModel? cardSource, ref decimal amount)
    {
        var scope = SpiritReinforcement.Current;
        if (scope == null || cardSource != scope.Card) return;
        if (scope is { IsPreview: true, IsVariablePreview: true })
        { amount += scope.PreviewAdjustment; return; }
        var recipient = target ?? (cardSource.TargetType == TargetType.Self ? cardSource.Owner.Creature : null);
        if (recipient != null)
            amount = SpiritReinforcement.ModifyPower(amount, power, recipient, cardSource);
    }
}

// Unknown localization fields stay as the author's base values. A separate
// amount states the effect bonus without guessing which placeholders are costs.
[HarmonyPatch(typeof(CardModel), nameof(CardModel.GetDescriptionForPile), typeof(PileType), typeof(Creature))]
internal static class SpiritReinforcementDescriptionPatch
{
    // NCard normally refreshes DynamicVars immediately before asking for the
    // description. Some hand/targeting views request the description directly,
    // though, and can reuse a stale PreviewValue. Refresh at the formatting
    // boundary so the text and the value used by the card effect agree.
    internal static void Prefix(CardModel __instance, PileType pileType, Creature? target)
    {
        if (SpiritReinforcement.UsesEffectReinforcement(__instance))
            __instance.UpdateDynamicVarPreview(CardPreviewMode.Normal, target, __instance.DynamicVars);
    }

    internal static void Postfix(CardModel __instance, ref string __result)
    {
        if (!SpiritReinforcement.UsesEffectReinforcement(__instance)) return;
        int amount = LilyCombatMechanics.GetSpiritResidueBonus(__instance);
        if (amount <= 0) return;
        var text = new LocString("cards", "ENDER_LILIES_SPIRIT_REINFORCEMENT.description");
        text.Add("Amount", amount);
        __result += "\n" + text.GetFormattedText();
    }
}
