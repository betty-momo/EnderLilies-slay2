using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using EnderLilies.Scripts.Commands;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards;
using OfficialCardPileCmd = MegaCrit.Sts2.Core.Commands.CardPileCmd;
using OfficialPowerCmd = MegaCrit.Sts2.Core.Commands.PowerCmd;

namespace EnderLilies.Scripts.Patches;

// One boundary per primitive command. Suppression prevents forwarding overloads,
// gain-max-HP healing and power callbacks from receiving the bonus a second time.
[HarmonyPatch]
internal static class SpiritBenefitCommandPatch
{
    internal enum EffectKind { Benefit, Damage, Power }
    internal sealed record Rule(MethodInfo Method, int Amount, int Recipient, EffectKind Kind, int Source = -1,
        Func<PowerModel>? Power = null, int DamageModifiers = -1);
    private static readonly Dictionary<MethodBase, Rule> Rules = CreateRules().ToDictionary(r => (MethodBase)r.Method);

    private static IEnumerable<Rule> CreateRules()
    {
        yield return RuleFor(typeof(CreatureCmd), nameof(CreatureCmd.Damage), EffectKind.Damage, "amount", "targetData", "cardSource",
            typeof(PlayerChoiceContext), typeof(IEnumerable<DamageTargetData>), typeof(decimal), typeof(ValueProp), typeof(Creature), typeof(CardModel), typeof(CardPlay), typeof(ModifyDamageHookType));
        yield return RuleFor(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock), EffectKind.Benefit, "amount", "creature", "cardPlay",
            typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool));
        yield return RuleFor(typeof(CreatureCmd), nameof(CreatureCmd.Heal), EffectKind.Benefit, "amount", "creature", null,
            typeof(Creature), typeof(decimal), typeof(bool));
        yield return RuleFor(typeof(CreatureCmd), nameof(CreatureCmd.GainMaxHp), EffectKind.Benefit, "amount", "creature", null,
            typeof(Creature), typeof(decimal));
        yield return RuleFor(typeof(OfficialCardPileCmd), "DrawInternal", EffectKind.Benefit, "count", "player", null,
            typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool));
        yield return RuleFor(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy), EffectKind.Benefit, "amount", "player", null, typeof(decimal), typeof(Player));
        yield return RuleFor(typeof(PlayerCmd), nameof(PlayerCmd.GainStars), EffectKind.Benefit, "amount", "player", null, typeof(decimal), typeof(Player));
        yield return RuleFor(typeof(PlayerCmd), nameof(PlayerCmd.GainGold), EffectKind.Benefit, "amount", "player", null, typeof(decimal), typeof(Player), typeof(bool));
        yield return RuleFor(typeof(OrbCmd), nameof(OrbCmd.AddSlots), EffectKind.Benefit, "amount", "player", null, typeof(Player), typeof(int));
        // PowerCmd is the direct card-command boundary. The official power
        // hook is also patched below for effects that reach it through another
        // game command or a custom mod command.
        yield return RuleFor(typeof(OfficialPowerCmd), nameof(OfficialPowerCmd.Apply), EffectKind.Power, "amount", "target", "cardSource",
            typeof(PlayerChoiceContext), typeof(PowerModel), typeof(Creature), typeof(decimal), typeof(Creature), typeof(CardModel), typeof(bool));
        yield return RuleFor(typeof(OfficialPowerCmd), nameof(OfficialPowerCmd.ModifyAmount), EffectKind.Power, "offset", "power", "cardSource",
            typeof(PlayerChoiceContext), typeof(PowerModel), typeof(decimal), typeof(Creature), typeof(CardModel), typeof(bool));
        yield return RuleFor(typeof(ForgeCmd), nameof(ForgeCmd.Forge), EffectKind.Benefit, "amount", "player", "source",
            typeof(decimal), typeof(Player), typeof(AbstractModel));
        yield return RuleFor(typeof(OstyCmd), nameof(OstyCmd.Summon), EffectKind.Benefit, "amount", "summoner", "source",
            typeof(PlayerChoiceContext), typeof(Player), typeof(decimal), typeof(AbstractModel));
        yield return RuleFor(typeof(ScryCmd), nameof(ScryCmd.Scry), EffectKind.Benefit, "amount", "player", null,
            typeof(PlayerChoiceContext), typeof(Player), typeof(int));
        yield return RuleFor(typeof(LilyCombatMechanics), nameof(LilyCombatMechanics.ApplyResidue), EffectKind.Benefit, "amount", "target", "cardSource",
            typeof(Creature), typeof(decimal), typeof(Creature), typeof(CardModel));
        yield return RuleFor(typeof(LilyCombatMechanics), nameof(LilyCombatMechanics.ApplyFilth), EffectKind.Power, "amount", "target", "cardSource",
            typeof(Creature), typeof(decimal), typeof(Creature), typeof(CardModel), typeof(PlayerChoiceContext))
            with { Power = () => ModelDb.Power<FilthPower>() };
    }

    private static Rule RuleFor(Type type, string method, EffectKind kind, string amount, string recipient, string? source, params Type[] parameters)
    {
        var target = AccessTools.Method(type, method, parameters)
            ?? throw new MissingMethodException(type.FullName, method);
        var names = target.GetParameters().Select(p => p.Name).ToList();
        int amountIndex = names.IndexOf(amount);
        int recipientIndex = names.IndexOf(recipient);
        int sourceIndex = source == null ? -1 : names.IndexOf(source);
        if (amountIndex < 0 || recipientIndex < 0 || source != null && sourceIndex < 0)
        {
            throw new InvalidOperationException($"Unexpected parameters on {type.Name}.{method}.");
        }
        return new Rule(target, amountIndex, recipientIndex, kind, sourceIndex,
            DamageModifiers: names.IndexOf("modifyDamageHookType"));
    }

    internal static IEnumerable<MethodBase> TargetMethods() => Rules.Keys;

    internal static Rule? PreviewRule(MethodInfo method)
    {
        if (Rules.TryGetValue(method, out var rule)) return rule;
        if (method.DeclaringType == typeof(CreatureCmd) && method.Name == nameof(CreatureCmd.GainBlock)
            && method.GetParameters().Any(p => p.ParameterType == typeof(MegaCrit.Sts2.Core.Localization.DynamicVars.BlockVar)))
        {
            var parameters = method.GetParameters();
            return new Rule(method, Array.FindIndex(parameters, p => p.Name == "blockVar"),
                Array.FindIndex(parameters, p => p.Name == "creature"), EffectKind.Benefit,
                Array.FindIndex(parameters, p => p.Name == "cardPlay"));
        }
        // These public entry points forward unchanged amounts to the patched
        // primitive. This is an API contract, not a card/variable-name table.
        if (method.DeclaringType == typeof(CreatureCmd) && method.Name == nameof(CreatureCmd.Damage))
        {
            var parameters = method.GetParameters();
            int amount = Array.FindIndex(parameters, p => p.Name == "amount" && p.ParameterType == typeof(decimal));
            int target = Array.FindIndex(parameters, p => p.Name is "target" or "targets");
            int source = Array.FindIndex(parameters, p => p.Name == "cardSource");
            if (amount >= 0 && target >= 0 && source >= 0)
                return new Rule(method, amount, target, EffectKind.Damage, source,
                    DamageModifiers: Array.FindIndex(parameters, p => p.Name == "modifyDamageHookType"));
        }
        if ((method.DeclaringType == typeof(OfficialPowerCmd) || method.DeclaringType == typeof(Compatibility.LilyPowerCmd))
            && method.Name == nameof(OfficialPowerCmd.Apply)
            && method.IsGenericMethod && method.GetGenericArguments().Length == 1)
        {
            var parameters = method.GetParameters();
            int amount = Array.FindIndex(parameters, p => p.Name == "amount");
            int target = Array.FindIndex(parameters, p => p.Name is "target" or "targets");
            int source = Array.FindIndex(parameters, p => p.Name == "cardSource");
            if (amount >= 0 && target >= 0 && source >= 0)
                return new Rule(method, amount, target, EffectKind.Power, source);
        }
        if ((method.DeclaringType == typeof(OfficialCardPileCmd) || method.DeclaringType == typeof(Compatibility.LilyCardPileCmd))
            && method.Name == nameof(OfficialCardPileCmd.Draw))
        {
            var parameters = method.GetParameters();
            int amount = Array.FindIndex(parameters, p => p.Name == "amount");
            int player = Array.FindIndex(parameters, p => p.Name == "player");
            if (amount >= 0 && player >= 0)
                return new Rule(method, amount, player, EffectKind.Benefit);
        }
        return null;
    }

    internal static void Prefix(MethodBase __originalMethod, object[] __args, out SpiritReinforcement.EffectScope? __state)
    {
        __state = SpiritReinforcement.Current;
        if (__state == null || __state.IsPreview) return;
        var scope = __state;
        try
        {
            var rule = Rules[__originalMethod];
            object? origin = rule.Source < 0 ? null : __args[rule.Source];
            var source = origin is CardPlay play ? play.Card : origin as CardModel;
            if (origin != null && source != __state.Card) return;

            decimal amount = Convert.ToDecimal(__args[rule.Amount]);
            object? target = __args[rule.Recipient];
            decimal modified = amount;
            if (rule.Kind == EffectKind.Damage && target is IEnumerable<DamageTargetData> targets)
            {
                // A mixed-side custom damage command must not increase friendly damage.
                var list = targets.ToList();
                __args[rule.Recipient] = list;
                bool applyAdditive = rule.DamageModifiers < 0
                    || ((ModifyDamageHookType)__args[rule.DamageModifiers]).HasFlag(ModifyDamageHookType.Additive);
                if (applyAdditive && list.Count > 0 && list.All(t => t.target.Side != scope.Card.Owner.Creature.Side))
                    modified = SpiritReinforcement.ModifyDamage(amount, list[0].target, source ?? __state.Card);
            }
            else if (rule.Kind == EffectKind.Power)
            {
                var power = rule.Power?.Invoke() ?? __args.OfType<PowerModel>().FirstOrDefault()
                    ?? CreateGenericPower(__originalMethod);
                if (power != null)
                {
                    var creatures = target is IEnumerable<Creature> enumerable
                        ? enumerable.ToList()
                        : null;
                    var recipient = target as Creature
                        ?? (creatures is { Count: > 0 } ? creatures[0] : power.Owner);
                    if (recipient != null
                        && (creatures == null || creatures.All(c => c.Side == recipient.Side)))
                    {
                        modified = SpiritReinforcement.ModifyPower(
                            amount, power, recipient, source ?? scope.Card);
                    }
                }
            }
            else if (target is Creature || target is Player)
            {
                var recipient = target is Player player ? player.Creature : (Creature)target;
                modified = SpiritReinforcement.ModifyBenefit(amount, recipient, source);
            }
            __args[rule.Amount] = __args[rule.Amount] is int ? (object)checked((int)modified) : modified;
        }
        finally
        {
            SpiritReinforcement.Current = null;
        }
    }

    private static PowerModel? CreateGenericPower(MethodBase method)
    {
        if (method is not MethodInfo { IsGenericMethod: true } genericMethod) return null;

        var genericArguments = genericMethod.GetGenericArguments();
        if (genericArguments.Length != 1 || !typeof(PowerModel).IsAssignableFrom(genericArguments[0]))
            return null;

        var factory = AccessTools.Method(typeof(ModelDb), nameof(ModelDb.Power), Type.EmptyTypes);
        return factory?.MakeGenericMethod(genericArguments[0]).Invoke(null, null) as PowerModel;
    }

    internal static void Postfix(SpiritReinforcement.EffectScope? __state) => SpiritReinforcement.Current = __state;
    internal static void Finalizer(SpiritReinforcement.EffectScope? __state) => SpiritReinforcement.Current = __state;
}

// Hook callbacks belong to their own models, even when triggered inside a card.
[HarmonyPatch]
internal static class SpiritHookIsolationPatch
{
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var method in typeof(Hook).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => typeof(Task).IsAssignableFrom(m.ReturnType) && !m.ContainsGenericParameters))
            yield return method;

        // Reinforcement notifications (such as Soul Evocation draws) are passive
        // effects, even when the current card explicitly reinforces another card.
        yield return AccessTools.Method(typeof(LilyCombatMechanics), nameof(LilyCombatMechanics.ReinforceSpiritCard));

        // Nested plays must not pass their parent's bonus to Ritsu listeners.
        // RunCardEffect creates the child's scope only for its original OnPlay.
        yield return AccessTools.Method(typeof(CardOnPlayHook), nameof(CardOnPlayHook.RunCardOnPlayHooks));

        // Channeling creates its first slot implicitly and can evoke an orb.
        // Those internal effects belong to the orb, not the card's slot gain.
        foreach (var method in typeof(OrbCmd).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.Name == nameof(OrbCmd.Channel) && !m.ContainsGenericParameters))
            yield return method;
    }

    internal static void Prefix(out SpiritReinforcement.EffectScope? __state)
    {
        __state = SpiritReinforcement.Current;
        SpiritReinforcement.Current = null;
    }
    internal static void Postfix(SpiritReinforcement.EffectScope? __state) => SpiritReinforcement.Current = __state;
    internal static void Finalizer(SpiritReinforcement.EffectScope? __state) => SpiritReinforcement.Current = __state;
}

[HarmonyPatch(typeof(AbstractModel), nameof(AbstractModel.MutableClone))]
internal static class SpiritReinforcementClonePatch
{
    internal static void Postfix(AbstractModel __instance, AbstractModel __result)
    {
        if (__instance is CardModel original && __result is CardModel clone)
            LilyCombatMechanics.CopySpiritReinforcement(original, clone);
    }
}

[HarmonyPatch]
internal static class SpiritCardEffectScopePatch
{
    internal static MethodBase TargetMethod()
    {
        var method = AccessTools.Method(typeof(CardOnPlayHook), nameof(CardOnPlayHook.RunCardOnPlayHooks));
        var stateMachine = method?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
        return AccessTools.Method(stateMachine, "MoveNext")
            ?? throw new MissingMethodException(typeof(CardOnPlayHook).FullName, "RunCardOnPlayHooks.MoveNext");
    }

    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var delegateType = AccessTools.Inner(typeof(CardOnPlayHook), "CardOnPlayDelegate");
        var invoke = AccessTools.Method(delegateType, "Invoke")
            ?? throw new MissingMethodException(typeof(CardOnPlayHook).FullName, "CardOnPlayDelegate.Invoke");
        var wrapper = AccessTools.Method(typeof(SpiritReinforcement), nameof(SpiritReinforcement.RunCardEffect));
        int calls = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(invoke))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = wrapper;
                calls++;
            }
            yield return instruction;
        }
        if (calls != 1)
            throw new InvalidOperationException($"Expected one Ritsu card effect invocation; found {calls}.");
    }
}
