using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using EnderLilies.Scripts.Patches;
using EnderLilies.Scripts.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace EnderLilies.Scripts.Utils;

// Display-only, bounded value-flow analysis. Never invokes OnPlay, a helper,
// a choice or RNG. Unproven uses retain their original display value.
internal static class SpiritEffectPreview
{
    private enum Kind { Pending, Unknown, Null, State, Card, Play, Vars, Variable, Amount, SelfPlayer, SelfCreature, Target, Opponent, Combat, Text, Power, AppliedPower, ExternalVars, ExternalVariable, Derived, Attack, Result, Method, Callback }
    private sealed record Value(Kind Kind, string? Name = null, Type? PowerType = null, string[]? Dependencies = null,
        Value? AttackAmount = null, Value? AttackRecipient = null, Value? AttackSource = null, bool Nullable = false, bool IntegerRead = false,
        MethodInfo? CallbackMethod = null, Value? CallbackReceiver = null)
    {
        internal IEnumerable<string> Keys => Kind is Kind.Variable or Kind.Amount ? [Name!]
            : Kind == Kind.Attack ? AttackAmount?.Keys ?? [] : Kind == Kind.AppliedPower ? [] : Dependencies ?? [];
        internal IEnumerable<string> StateKeys => Kind == Kind.AppliedPower ? Dependencies ?? [] : Keys;
    }
    private static readonly Value Unknown = new(Kind.Unknown);
    private static readonly Value Pending = new(Kind.Pending);
    private static readonly Value Card = new(Kind.Card);
    private static readonly Value Play = new(Kind.Play);
    private sealed record Use(Value Amount, Value Recipient, Value Source, SpiritBenefitCommandPatch.Rule Rule, Type? Power);
    private sealed record Plan(
        IReadOnlyDictionary<string, Use[]> UsesByName,
        IReadOnlySet<string> Unsafe,
        bool Complete,
        IReadOnlyCollection<MethodInfo> Methods);
    private static readonly ConcurrentDictionary<Type, Plan> Plans = new();
    private sealed record PreviewValidation(bool HasUnprovenPatches);
    // A refresh checks each method once, rather than once per DynamicVar.
    // The next refresh checks again so late foreign patches still invalidate it.
    private static readonly ConditionalWeakTable<SpiritReinforcement.EffectScope, PreviewValidation> PreviewChecks = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo> PreviewImplementations = new();
    private static readonly ConcurrentDictionary<(MethodInfo Method, bool Postfix), bool> PatchInputWriters = new();
    private static readonly ConcurrentDictionary<MethodInfo, string> AccessorKeys = new();
    private static readonly ConditionalWeakTable<DynamicVar, PreviewWrite> Writes = new();
    private sealed record PreviewWrite(decimal Base, decimal Before, decimal After);

    internal static void UpdateVariable(DynamicVar variable, CardModel card, CardPreviewMode mode, Creature? target, bool runGlobalHooks)
    {
        var previous = SpiritReinforcement.Current;
        if (previous is not { IsPreview: true } || previous.Card != card)
        { variable.UpdateCardPreview(card, mode, target, runGlobalHooks); return; }
        try
        {
            decimal? value = AdjustedValue(card, target, variable);
            var implementation = PreviewImplementation(variable);
            // Custom preview overrides may perform arbitrary calculations. Leave
            // their original hooks intact without injecting an unproven bonus.
            bool official = implementation?.DeclaringType?.Assembly == typeof(DynamicVar).Assembly;
            SpiritReinforcement.Current = previous with
            {
                IsVariablePreview = true,
                PreviewAdjustment = official && value != null ? value.Value - variable.BaseValue : 0m
            };
            variable.UpdateCardPreview(card, mode, target, runGlobalHooks);
        }
        finally { SpiritReinforcement.Current = previous; }
    }

    internal static void ClearOwnPreview(DynamicVarSet vars)
    {
        foreach (var variable in vars.Values)
        {
            if (!Writes.TryGetValue(variable, out var write)) continue;
            if (variable.BaseValue == write.Base && variable.PreviewValue == write.After) variable.PreviewValue = write.Before;
            Writes.Remove(variable);
        }
    }

    internal static void Apply(CardModel card, Creature? target, DynamicVarSet vars)
    {
        var scope = SpiritReinforcement.Current;
        if (scope is not { IsPreview: true, Bonus: > 0 } || scope.Card != card) return;
        foreach (var pair in vars)
        {
            var variable = pair.Value;
            // Standard damage/block/power vars already run the official hooks.
            // A mod override owns its preview too; never apply a second modifier.
            var preview = PreviewImplementation(variable);
            if (preview?.DeclaringType != typeof(DynamicVar)) continue;
            decimal? displayed = AdjustedValue(card, target, variable);
            if (displayed == null || displayed == variable.BaseValue) continue;
            // Another preview owner changed this field without a native hook.
            if (variable.PreviewValue != variable.BaseValue) continue;
            Writes.AddOrUpdate(variable, new PreviewWrite(variable.BaseValue, variable.PreviewValue, displayed.Value));
            variable.PreviewValue = displayed.Value;
        }
    }

    private static decimal? AdjustedValue(CardModel card, Creature? target, DynamicVar variable)
    {
        var plan = Plans.GetOrAdd(card.GetType(), Analyze);
        if (!plan.Complete || plan.Unsafe.Contains(variable.Name)) return null;
        if (!plan.UsesByName.TryGetValue(variable.Name, out var uses)) return null;
        if (uses.Length == 0 || uses.Any(u => u.Amount.Kind != Kind.Amount)) return null;
        var scope = SpiritReinforcement.Current;
        if (scope == null || PreviewChecks.GetValue(scope, static current =>
            new PreviewValidation(Plans.GetOrAdd(current.Card.GetType(), Analyze).Methods.Any(HasUnprovenPatches)))
            .HasUnprovenPatches) return null;
        decimal? result = null;
        foreach (var use in uses)
        {
            if (use.Amount.IntegerRead && decimal.Truncate(variable.BaseValue) != variable.BaseValue) return null;
            decimal? next;
            try { next = PreviewAmount(card, target, variable.BaseValue, use); }
            catch (Exception error) when (error is not OutOfMemoryException) { return null; }
            if (next == null || result != null && result != next) return null;
            result = next;
        }
        return result;
    }

    private static MethodInfo PreviewImplementation(DynamicVar variable)
        => PreviewImplementations.GetOrAdd(variable.GetType(), static type =>
            type.GetMethod(nameof(DynamicVar.UpdateCardPreview))!);

    private static decimal? PreviewAmount(CardModel card, Creature? target, decimal amount, Use use)
    {
        if (use.Source.Kind is not (Kind.Card or Kind.Null)) return null;
        var recipient = use.Recipient.Kind switch
        {
            Kind.SelfPlayer or Kind.SelfCreature => card.Owner.Creature,
            Kind.Target => target,
            _ => null
        };
        bool? friendly = use.Recipient.Kind == Kind.Opponent ? false : recipient != null ? recipient.Side == card.Owner.Creature.Side
            : use.Recipient.Kind == Kind.Target ? card.TargetType switch
            {
                TargetType.Self or TargetType.AnyAlly => true,
                TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy => false,
                _ => null
            } : null;
        if (friendly == null) return null;
        if (use.Rule.Kind == SpiritBenefitCommandPatch.EffectKind.Power)
        {
            var power = use.Rule.Power?.Invoke();
            if (power == null && use.Power != null)
            {
                var factory = AccessTools.Method(typeof(ModelDb), nameof(ModelDb.Power), Type.EmptyTypes);
                power = factory?.MakeGenericMethod(use.Power).Invoke(null, null) as PowerModel;
            }
            if (power == null) return null;
            return SpiritReinforcement.ReinforcedPowerAmount(amount, power, friendly.Value, SpiritReinforcement.Current!.Bonus);
        }
        if (use.Rule.Kind == SpiritBenefitCommandPatch.EffectKind.Damage)
            return amount > 0 && !friendly.Value ? amount + SpiritReinforcement.Current!.Bonus : amount;
        return amount > 0 && friendly.Value ? amount + SpiritReinforcement.Current!.Bonus : amount;
    }

    private static Plan Analyze(Type type)
    {
        var analyzer = new Analyzer(type);
        try
        {
            var onPlay = AccessTools.Method(type, "OnPlay", [typeof(MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext), typeof(CardPlay)]);
            // LilyCard's wrapper only animates and awards the native Spirit
            // passive, which is excluded from this attached-keyword algorithm.
            if (onPlay?.DeclaringType == typeof(LilyCard)) onPlay = AccessTools.Method(type, "OnPlayEffect");
            if (onPlay == null) return new Plan(
                new Dictionary<string, Use[]>(), new HashSet<string>(), false, Array.Empty<MethodInfo>());
            analyzer.Visit(onPlay, [Card, Unknown, Play], 0);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Unavailable/unsupported IL is not permission to invent a preview.
            analyzer.Complete = false;
        }
        var usesByName = new Dictionary<string, List<Use>>();
        foreach (var use in analyzer.Uses)
        {
            foreach (string key in use.Amount.Keys.Distinct(StringComparer.Ordinal))
            {
                if (!usesByName.TryGetValue(key, out var uses))
                {
                    uses = [];
                    usesByName[key] = uses;
                }
                uses.Add(use);
            }
        }

        return new Plan(
            usesByName.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal),
            analyzer.Unsafe,
            analyzer.Complete,
            analyzer.Methods.ToArray());
    }

    private static bool HasUnprovenPatches(MethodInfo method)
    {
        var patches = Harmony.GetPatchInfo(method);
        if (patches == null) return false;
        static bool Foreign(Patch patch) => patch.PatchMethod.DeclaringType?.Assembly != typeof(SpiritEffectPreview).Assembly;
        // Patch signatures are immutable; patch presence is deliberately not cached.
        static bool InputWriter(Patch patch, bool postfix) => PatchInputWriters.GetOrAdd(
            (patch.PatchMethod, postfix), static key =>
        {
            var implementation = key.Method;
            if (implementation.ReturnType != typeof(void)) return true;
            foreach (var parameter in implementation.GetParameters())
            {
                string? name = parameter.Name;
                var type = parameter.ParameterType;
                // A command observer may keep state and append a completion
                // notification to Task. Neither rewrites its numeric operand.
                if (name == "__state") continue;
                if (name == "__result" && key.Postfix && type == typeof(System.Threading.Tasks.Task).MakeByRefType()) continue;
                if (name == "__result" && type != typeof(System.Threading.Tasks.Task)) return true;
                if (type.IsByRef || name is "__args" or "__instance" || name?.StartsWith("___", StringComparison.Ordinal) == true) return true;
                // Passing the source model to a patch can expose every field.
                if (type.IsAssignableTo(typeof(AbstractModel)) || type == typeof(CardPlay)
                    || type == typeof(DynamicVarSet) || type.IsAssignableTo(typeof(DynamicVar))) return true;
            }
            return false;
        });
        // At a known effect boundary we prove the operand supplied by OnPlay,
        // not the command's callbacks. Opaque card/helper patches still void the
        // proof; command patches that rewrite inputs/body/control flow do too.
        foreach (var patch in patches.Transpilers)
            if (Foreign(patch)) return true;
        foreach (var patch in patches.Finalizers)
            if (Foreign(patch)) return true;
        bool boundary = SpiritBenefitCommandPatch.PreviewRule(method) != null;
        foreach (var patch in patches.Prefixes)
            if (Foreign(patch) && (!boundary || InputWriter(patch, false))) return true;
        foreach (var patch in patches.Postfixes)
            if (Foreign(patch) && (!boundary || InputWriter(patch, true))) return true;
        return false;
    }

    private sealed class Frame
    {
        internal readonly List<Value> Stack = [];
        internal readonly Dictionary<int, Value> Locals = [];
        internal Frame Clone()
        {
            var copy = new Frame();
            copy.Stack.AddRange(Stack);
            foreach (var pair in Locals) copy.Locals.Add(pair.Key, pair.Value);
            return copy;
        }
        internal Value Pop()
        {
            if (Stack.Count == 0) throw new InvalidOperationException("Invalid abstract IL stack.");
            var value = Stack[^1];
            Stack.RemoveAt(Stack.Count - 1);
            return value;
        }
        internal bool Merge(Frame other)
        {
            if (Stack.Count != other.Stack.Count) throw new InvalidOperationException("Inconsistent abstract IL stack.");
            bool changed = false;
            for (int i = 0; i < Stack.Count; i++)
            {
                var value = Join(Stack[i], other.Stack[i]);
                if (!Same(value, Stack[i])) { Stack[i] = value; changed = true; }
            }
            foreach (int key in Locals.Keys.Union(other.Locals.Keys).ToArray())
            {
                var left = Locals.GetValueOrDefault(key, Unknown);
                var value = Join(left, other.Locals.GetValueOrDefault(key, Unknown));
                if (!Same(value, left)) { Locals[key] = value; changed = true; }
            }
            return changed;
        }
    }

    private sealed class Analyzer(Type cardType)
    {
        internal readonly List<Use> Uses = [];
        internal readonly HashSet<string> Unsafe = [];
        internal readonly HashSet<MethodInfo> Methods = [];
        internal bool Complete = true;
        private readonly HashSet<MethodInfo> active = [];
        private int instructionsLeft = 20000;

        internal Value Visit(MethodInfo method, Value[] arguments, int depth)
        {
            if (depth > 8 || !active.Add(method)) { Complete = false; return Derived(arguments); }
            try
            {
                Methods.Add(method);
                if (HasUnprovenPatches(method)) { Complete = false; return Unknown; }
                if (method.GetMethodBody()?.GetILAsByteArray()?.Length > 131072) { Complete = false; return Unknown; }
                var body = method.GetOriginalIl();
                if (body.BodyMethod is MethodInfo bodyMethod)
                {
                    Methods.Add(bodyMethod);
                    if (HasUnprovenPatches(bodyMethod)) { Complete = false; return Unknown; }
                }
                var graph = HarmonyIlControlFlowGraph.Build(body);
                if (!graph.IsComplete || graph.Blocks.Count == 0) { Complete = false; return Unknown; }
                var fields = new Dictionary<FieldInfo, Value>();
                var callbackCaches = new Dictionary<FieldInfo, Value>();
                bool CompilerCacheType(Type? type)
                {
                    if (type?.IsDefined(typeof(CompilerGeneratedAttribute), false) != true) return false;
                    for (var parent = type.DeclaringType; parent != null; parent = parent.DeclaringType)
                        if (parent == cardType) return true;
                    return false;
                }
                // C# caches non-capturing lambdas in a generated static field.
                // Infer that cache only from stores in this very method; an
                // arbitrary external delegate field remains opaque.
                var localCallbackCaches = body.Instructions.Where(i => i.opcode == OpCodes.Stsfld)
                    .Select(i => (FieldInfo)i.operand).Where(f => CompilerCacheType(f.DeclaringType)
                        && typeof(Delegate).IsAssignableFrom(f.FieldType)).ToHashSet();
                // C# reuses an awaiter field for separate awaits. Resume loads
                // belong to the preceding store site, not every use of that
                // field in the whole method (draw and selection can share it).
                var awaiterValues = new Dictionary<int, Value>();
                var awaiterLoads = new Dictionary<int, int>();
                var lastAwaiterStores = new Dictionary<FieldInfo, int>();
                var writtenFields = body.Instructions.Where(i => i.opcode == OpCodes.Stfld).Select(i => (FieldInfo)i.operand).ToHashSet();
                bool IsAwaiter(FieldInfo field) => field.FieldType.Namespace == "System.Runtime.CompilerServices"
                    && field.FieldType.Name.Contains("Awaiter", StringComparison.Ordinal);
                for (int i = 0; i < body.Instructions.Count; i++)
                {
                    var instruction = body.Instructions[i];
                    if (instruction.operand is not FieldInfo field || !IsAwaiter(field)) continue;
                    if (instruction.opcode == OpCodes.Stfld) lastAwaiterStores[field] = i;
                    else if (instruction.opcode == OpCodes.Ldfld && lastAwaiterStores.TryGetValue(field, out int store)) awaiterLoads[i] = store;
                }
                if (body.IsAsyncStateMachineBody)
                {
                    if (!method.IsStatic)
                    {
                        var self = AccessTools.Field(body.BodyMethod.DeclaringType, "<>4__this");
                        if (self != null) fields[self] = arguments[0];
                    }
                    foreach (var parameter in method.GetParameters())
                    {
                        var field = AccessTools.Field(body.BodyMethod.DeclaringType, parameter.Name);
                        if (field != null) fields[field] = arguments[parameter.Position + (method.IsStatic ? 0 : 1)];
                    }
                }
                var frames = new Frame?[graph.Blocks.Count];
                frames[0] = new Frame();
                var pending = new Queue<int>();
                var queued = new HashSet<int>();
                void Enqueue(int index) { if (queued.Add(index)) pending.Enqueue(index); }
                Enqueue(0);
                // Exception handlers are possible execution paths too. Their
                // entry stack differs from normal control-flow successors.
                foreach (var block in graph.Blocks)
                {
                    var markers = body.Instructions[block.StartInstructionIndex].blocks;
                    if (!markers.Any(m => m.blockType is ExceptionBlockType.BeginCatchBlock or ExceptionBlockType.BeginFinallyBlock or ExceptionBlockType.BeginFaultBlock)) continue;
                    frames[block.Index] = new Frame();
                    if (markers.Any(m => m.blockType == ExceptionBlockType.BeginCatchBlock)) frames[block.Index]!.Stack.Add(Unknown);
                    Enqueue(block.Index);
                }
                Value? result = null;
                var callResults = new Dictionary<(int, string), (Value Result, Use[] Uses)>();
                var siteUses = new Dictionary<int, Use[]>();
                var pendingCalls = new HashSet<int>();
                while (pending.TryDequeue(out int index))
                {
                    queued.Remove(index);
                    var frame = frames[index]!.Clone();
                    var block = graph.Blocks[index];
                    bool? branchTaken = null;
                    for (int i = block.StartInstructionIndex; i < block.EndInstructionIndexExclusive; i++)
                    {
                        if (--instructionsLeft <= 0) { Complete = false; return Unknown; }
                        var instruction = body.Instructions[i];
                        var op = instruction.opcode;
                        if (instruction.IsLdarg())
                        {
                            int arg = ArgumentIndex(instruction);
                            frame.Stack.Add(body.IsAsyncStateMachineBody ? new Value(Kind.State) : arguments[arg]);
                        }
                        else if (instruction.IsLdloc()) frame.Stack.Add(frame.Locals.GetValueOrDefault(LocalIndex(instruction), Unknown));
                        else if (instruction.IsStloc())
                        {
                            var value = frame.Pop();
                            if (value.Kind == Kind.Attack) Reject(value);
                            frame.Locals[LocalIndex(instruction)] = value;
                        }
                        else if (op == OpCodes.Ldloca || op == OpCodes.Ldloca_S) frame.Stack.Add(frame.Locals.GetValueOrDefault(LocalIndex(instruction), Unknown));
                        else if (op == OpCodes.Ldarga || op == OpCodes.Ldarga_S) frame.Stack.Add(Unknown);
                        else if (op == OpCodes.Ldstr) frame.Stack.Add(new Value(Kind.Text, (string)instruction.operand));
                        else if (op == OpCodes.Ldnull) frame.Stack.Add(new Value(Kind.Null));
                        else if (op == OpCodes.Ldfld || op == OpCodes.Ldflda)
                        {
                            var owner = frame.Pop();
                            var field = (FieldInfo)instruction.operand;
                            if (owner.Kind != Kind.State && (owner.Kind is Kind.Card or Kind.Vars or Kind.Variable
                                || field.DeclaringType?.Assembly != typeof(CardModel).Assembly)) Complete = false;
                            frame.Stack.Add(owner.Kind == Kind.State
                                ? awaiterLoads.TryGetValue(i, out int store) ? awaiterValues.GetValueOrDefault(store, Pending)
                                    : fields.GetValueOrDefault(field, writtenFields.Contains(field) ? Pending : Unknown)
                                : Derived([owner]));
                        }
                        else if (op == OpCodes.Stfld)
                        {
                            var value = frame.Pop();
                            var owner = frame.Pop();
                            var field = (FieldInfo)instruction.operand;
                            if (owner.Kind == Kind.State)
                            {
                                if (value.Kind == Kind.Attack) Reject(value);
                                bool awaiter = IsAwaiter(field);
                                Value? previous = awaiter ? awaiterValues.GetValueOrDefault(i) : fields.GetValueOrDefault(field);
                                var next = previous != null ? Join(previous, value) : value;
                                if (previous == null || !Same(previous, next))
                                {
                                    if (awaiter) awaiterValues[i] = next;
                                    else fields[field] = next;
                                    for (int n = 0; n < frames.Length; n++) if (frames[n] != null) Enqueue(n);
                                }
                            }
                            else { RejectState(value); if (value.Kind is Kind.Card or Kind.Vars or Kind.Variable) Complete = false; }
                        }
                        else if (op == OpCodes.Dup) { var value = frame.Pop(); frame.Stack.Add(value); frame.Stack.Add(value); }
                        else if (op == OpCodes.Ldsfld || op == OpCodes.Ldsflda)
                        {
                            var field = (FieldInfo)instruction.operand;
                            bool numericConstant = op == OpCodes.Ldsfld && field.DeclaringType == typeof(decimal) && field.IsInitOnly;
                            bool singleton = op == OpCodes.Ldsfld && field.IsInitOnly && field.FieldType == field.DeclaringType
                                && CompilerCacheType(field.DeclaringType);
                            if (op == OpCodes.Ldsfld && localCallbackCaches.Contains(field))
                                frame.Stack.Add(callbackCaches.TryGetValue(field, out var callback) ? callback with { Nullable = true } : Pending);
                            else
                            {
                                if (field.DeclaringType?.Assembly != typeof(DynamicVar).Assembly && !numericConstant && !singleton) Complete = false;
                                frame.Stack.Add(Unknown);
                            }
                        }
                        else if (op == OpCodes.Stsfld)
                        {
                            var field = (FieldInfo)instruction.operand;
                            var value = frame.Pop();
                            if (localCallbackCaches.Contains(field))
                            {
                                var next = callbackCaches.TryGetValue(field, out var previous) ? Join(previous, value) : value;
                                if (previous == null || !Same(previous, next))
                                {
                                    callbackCaches[field] = next;
                                    for (int n = 0; n < frames.Length; n++) if (frames[n] != null) Enqueue(n);
                                }
                            }
                            else { RejectState(value); Complete = false; }
                        }
                        else if (op == OpCodes.Ldftn)
                        {
                            frame.Stack.Add(new Value(Kind.Method, CallbackMethod: (MethodInfo)instruction.operand));
                        }
                        else if (op == OpCodes.Call || op == OpCodes.Callvirt || op == OpCodes.Newobj)
                        {
                            var called = (MethodBase)instruction.operand;
                            int count = called.GetParameters().Length + (op != OpCodes.Newobj && !called.IsStatic ? 1 : 0);
                            var inputs = new Value[count];
                            for (int n = count - 1; n >= 0; n--) inputs[n] = frame.Pop();
                            // One call summary per symbolic input prevents loops
                            // and compiler async resumption edges from exploding.
                            string signature = string.Concat(inputs.Select(v => Pack(Fingerprint(v))));
                            if (!callResults.TryGetValue((i, signature), out var summary))
                            {
                                int start = Uses.Count;
                                var value = Call(called, inputs, depth);
                                summary = (value, Uses.Skip(start).ToArray());
                                Uses.RemoveRange(start, Uses.Count - start);
                                callResults[(i, signature)] = summary;
                            }
                            siteUses[i] = summary.Uses;
                            if (summary.Result.Kind == Kind.Pending) pendingCalls.Add(i);
                            else pendingCalls.Remove(i);
                            if (op == OpCodes.Newobj || called is MethodInfo { ReturnType: var returnType } && returnType != typeof(void)) frame.Stack.Add(summary.Result);
                        }
                        else if (op == OpCodes.Ret)
                        {
                            if (!body.IsAsyncStateMachineBody && method.ReturnType != typeof(void))
                            {
                                var value = frame.Pop();
                                result = result == null ? value : Join(result, value);
                            }
                        }
                        else if (op == OpCodes.Leave || op == OpCodes.Leave_S) frame.Stack.Clear();
                        else if (op == OpCodes.Pop)
                        {
                            var discarded = frame.Pop();
                            if (discarded.Kind == Kind.Attack) Reject(discarded);
                        }
                        else if (op == OpCodes.Initobj) frame.Pop();
                        else if (op == OpCodes.Brtrue || op == OpCodes.Brtrue_S || op == OpCodes.Brfalse || op == OpCodes.Brfalse_S)
                        {
                            var condition = frame.Pop();
                            Reject(condition);
                            bool? truth = condition.Kind == Kind.Null ? false : !condition.Nullable && condition.Kind is (Kind.Card or Kind.Play or Kind.Vars
                                or Kind.Variable or Kind.SelfPlayer or Kind.SelfCreature or Kind.State) ? true : null;
                            if (truth != null) branchTaken = (op == OpCodes.Brtrue || op == OpCodes.Brtrue_S) == truth.Value;
                        }
                        else if (op == OpCodes.Nop || op == OpCodes.Endfinally || op == OpCodes.Rethrow) { }
                        else if (op == OpCodes.Castclass || op == OpCodes.Box || op == OpCodes.Unbox_Any) { }
                        else
                        {
                            int pop = PopCount(op.StackBehaviourPop);
                            var inputs = new Value[pop];
                            for (int n = 0; n < pop; n++) inputs[n] = frame.Pop();
                            // Conditions, arithmetic and unknown instructions are
                            // not identity forwarding of a displayed amount.
                            foreach (var input in inputs) Reject(input);
                            if (inputs.Any(v => v.Kind is Kind.Card or Kind.Vars or Kind.Variable)) Complete = false;
                            int push = PushCount(op.StackBehaviourPush);
                            for (int n = 0; n < push; n++) frame.Stack.Add(Derived(inputs));
                        }
                    }
                    foreach (var edge in block.OutgoingEdges)
                    {
                        if (branchTaken != null && (edge.Kind == HarmonyIlFlowEdgeKind.Branch) != branchTaken.Value) continue;
                        int destination = edge.TargetBlockIndex;
                        if (frames[destination] == null) { frames[destination] = frame.Clone(); Enqueue(destination); }
                        else if (frames[destination]!.Merge(frame)) Enqueue(destination);
                    }
                }
                Uses.AddRange(siteUses.Values.SelectMany(v => v));
                if (pendingCalls.Count > 0) Complete = false;
                return result ?? Unknown;
            }
            finally { active.Remove(method); }
        }

        private Value Call(MethodBase called, Value[] inputs, int depth)
        {
            // An async resume edge may be visited before the corresponding
            // store. This is unresolved dataflow, not an opaque game value;
            // reprocess the call when its hoisted inputs become available.
            if (inputs.Any(v => v.Kind == Kind.Pending)) return Pending;
            if (called is not MethodInfo method)
            {
                if (called is ConstructorInfo constructor && typeof(Delegate).IsAssignableFrom(constructor.DeclaringType)
                    && inputs.Length == 2 && inputs[1] is { Kind: Kind.Method, CallbackMethod: not null } pointer)
                    return new Value(Kind.Callback, CallbackMethod: pointer.CallbackMethod, CallbackReceiver: inputs[0]);
                foreach (var value in inputs) RejectState(value);
                if (inputs.Any(v => v.Kind is Kind.Card or Kind.Vars or Kind.Variable)) Complete = false;
                return Derived(inputs);
            }
            var type = method.DeclaringType;
            Methods.Add(method);
            if (HasUnprovenPatches(method)) { Complete = false; return Derived(inputs); }
            if (type == typeof(CardModel) && inputs.FirstOrDefault()?.Kind == Kind.Card)
            {
                if (method.Name == "get_DynamicVars") return new Value(Kind.Vars);
                if (method.Name == "get_Owner") return new Value(Kind.SelfPlayer);
                if (method.Name == "get_CombatState") return new Value(Kind.Combat, Nullable: true);
                if (method.Name == "get_RunState") return Unknown;
            }
            if (type == typeof(ICombatState) && inputs[0].Kind == Kind.Combat
                && method.Name is "get_HittableEnemies" or "get_Enemies") return new Value(Kind.Opponent);
            if (type == typeof(Player) && method.Name == "get_Creature" && inputs[0].Kind == Kind.SelfPlayer) return new Value(Kind.SelfCreature);
            if (type == typeof(Creature) && method.Name == "get_Player")
            {
                if (inputs[0].Kind == Kind.Target) return new Value(Kind.Target);
                if (inputs[0].Kind == Kind.SelfCreature) return new Value(Kind.SelfPlayer);
            }
            if (type == typeof(CardPlay))
            {
                if (method.Name == "get_Target" && inputs[0].Kind == Kind.Play) return new Value(Kind.Target);
                if (method.Name == "get_Card" && inputs[0].Kind == Kind.Play) return Card;
            }
            if (inputs.FirstOrDefault() is { Kind: Kind.AppliedPower } applied)
            {
                if (type == typeof(AbstractModel) && method.Name is nameof(AbstractModel.AssertMutable) or "get_IsMutable") return Unknown;
                if (type == typeof(PowerModel) && method.Name == "get_Amount")
                    return new Value(Kind.Result, Dependencies: applied.Dependencies);
                if (type == typeof(PowerModel) && method.Name == "get_DynamicVars")
                {
                    // The power's fields belong to a separate model. Check its
                    // initializer for amount-dependent values before separating
                    // them from the card's displayed variables.
                    var canonical = AccessTools.PropertyGetter(applied.PowerType, "CanonicalVars");
                    if (canonical != null) Visit(canonical, [applied], depth + 1);
                    return new Value(Kind.ExternalVars);
                }
            }
            if (type == typeof(DynamicVarSet) && inputs[0].Kind == Kind.ExternalVars)
                return method.ReturnType.IsAssignableTo(typeof(DynamicVar)) ? new Value(Kind.ExternalVariable) : Unknown;
            if (type == typeof(DynamicVar) && inputs[0].Kind == Kind.ExternalVariable)
            {
                foreach (var input in inputs.Skip(1)) RejectState(input);
                return Unknown;
            }
            if (type == typeof(DynamicVarSet) && inputs[0].Kind == Kind.Vars)
            {
                string? key = method.Name == "get_Item" && inputs[1].Kind == Kind.Text ? inputs[1].Name : null;
                if (key == null && method.ReturnType.IsAssignableTo(typeof(DynamicVar)))
                {
                    key = AccessorKeys.GetOrAdd(method, accessor =>
                    {
                        var strings = accessor.GetOriginalIl(false).Instructions.Where(i => i.opcode == OpCodes.Ldstr).Select(i => (string)i.operand).Distinct().ToArray();
                        return strings.Length == 1 ? strings[0] : "";
                    });
                }
                if (string.IsNullOrEmpty(key)) { Complete = false; return Unknown; }
                return new Value(Kind.Variable, key);
            }
            if (type == typeof(DynamicVar) && method.Name is "get_BaseValue" or "get_IntValue" && inputs[0].Kind == Kind.Variable)
                return new Value(Kind.Amount, inputs[0].Name, IntegerRead: method.Name == "get_IntValue");
            if (type == typeof(decimal) && method.Name == "op_Implicit" && inputs.Length == 1) return inputs[0];
            if (type == typeof(ModelDb) && method.Name == nameof(ModelDb.Power) && method.IsGenericMethod)
                return new Value(Kind.Power, PowerType: method.GetGenericArguments()[0]);
            if (type == typeof(PlayerCmd) && method.Name == nameof(PlayerCmd.LoseEnergy))
            {
                foreach (var input in inputs) Reject(input);
                return Unknown;
            }
            if (type == typeof(CardSelectCmd) && method.Name is nameof(CardSelectCmd.FromHand) or nameof(CardSelectCmd.FromHandForDiscard))
            {
                // Selection uses the card as attribution. It does not execute
                // its OnPlay. Keep its UI/network implementation out of value
                // inference; selection counts are not scaled benefits.
                foreach (var input in inputs) Reject(input);
                // An arbitrary filter may capture/read any card variable.
                if (inputs[3].Kind != Kind.Null) Complete = false;
                // The discard wrapper forwards to FromHand. A foreign patch
                // on either async implementation invalidates this contract.
                foreach (var selection in new[] { method, AccessTools.Method(typeof(CardSelectCmd), nameof(CardSelectCmd.FromHand)) })
                {
                    Methods.Add(selection);
                    var state = selection.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
                    if (state != null && AccessTools.Method(state, "MoveNext") is { } selectionBody) Methods.Add(selectionBody);
                }
                return Unknown;
            }
            if (type == typeof(DamageCmd) && method.Name == nameof(DamageCmd.Attack) && inputs.Length == 1)
                return new Value(Kind.Attack, AttackAmount: inputs[0]);
            if (type == typeof(AttackCommand) && inputs[0].Kind == Kind.Attack)
            {
                var attack = inputs[0];
                if (method.Name == nameof(AttackCommand.FromCard)) return attack with { AttackSource = inputs[1] };
                if (method.Name == nameof(AttackCommand.Targeting)) return attack with { AttackRecipient = inputs[1] };
                if (method.Name is nameof(AttackCommand.TargetingAllOpponents) or nameof(AttackCommand.TargetingRandomOpponents))
                    return attack with { AttackRecipient = new Value(Kind.Opponent) };
                if (method.Name == nameof(AttackCommand.Execute))
                {
                    Uses.Add(new Use(attack.AttackAmount!, attack.AttackRecipient ?? Unknown, attack.AttackSource ?? Unknown,
                        new SpiritBenefitCommandPatch.Rule(method, 0, 0, SpiritBenefitCommandPatch.EffectKind.Damage), null));
                    return new Value(Kind.Result, Dependencies: attack.AttackAmount!.Keys.ToArray());
                }
                // These callbacks run as part of Execute. Analyze their bodies
                // instead of discarding the entire attack or assuming every
                // visual callback is harmless. Costs/shared fields still reject
                // a preview, and unknown captured state remains unsupported.
                if (inputs.Length == 2 && inputs[1].Kind == Kind.Callback)
                {
                    if (method.Name is nameof(AttackCommand.WithAttackerFx) or nameof(AttackCommand.BeforeDamage))
                    { VisitCallback(inputs[1], [], depth); return attack; }
                    if (method.Name == nameof(AttackCommand.WithHitVfxNode))
                    { VisitCallback(inputs[1], [attack.AttackRecipient ?? Unknown], depth); return attack; }
                }
                // Only verified configuration calls preserve damage.
                if (method.Name is nameof(AttackCommand.WithHitCount) or nameof(AttackCommand.WithHitFx)
                    or nameof(AttackCommand.WithNoAttackerAnim) or nameof(AttackCommand.OnlyPlayAnimOnce)
                    or nameof(AttackCommand.WithAttackerAnim) or nameof(AttackCommand.WithWaitBeforeHit)
                    or nameof(AttackCommand.SpawningHitVfxOnEachCreature) or nameof(AttackCommand.WithHitVfxSpawnedAtBase)
                    || method.Name == nameof(AttackCommand.WithAttackerFx) && method.GetParameters().All(p => p.ParameterType == typeof(string)))
                { foreach (var input in inputs.Skip(1)) Reject(input); return attack; }
                Complete = false;
                return Unknown;
            }
            var rule = SpiritBenefitCommandPatch.PreviewRule(method);
            if (rule != null)
            {
                Type? power = method.IsGenericMethod && method.GetGenericArguments().Length == 1 ? method.GetGenericArguments()[0] : inputs.FirstOrDefault(v => v.Kind == Kind.Power)?.PowerType;
                var source = rule.Source < 0 ? Card : inputs[rule.Source];
                if (source.Kind == Kind.Play) source = Card;
                var amount = inputs[rule.Amount];
                if (amount.Kind == Kind.Variable) amount = new Value(Kind.Amount, amount.Name);
                Uses.Add(new Use(amount, inputs[rule.Recipient], source, rule, power));
                foreach (var input in inputs.Where((_, n) => n != rule.Amount)) Reject(input);
                if (amount.Kind != Kind.Amount) Reject(amount);
                if (method.DeclaringType == typeof(MegaCrit.Sts2.Core.Commands.PowerCmd)
                    && method.Name == nameof(MegaCrit.Sts2.Core.Commands.PowerCmd.ModifyAmount))
                    RejectState(inputs[rule.Recipient]);
                // Task<TPower> returns an object, not the number passed to
                // Apply. Null tests and unrelated configuration do not read
                // its Amount; reading Amount explicitly restores dependencies.
                if (rule.Kind == SpiritBenefitCommandPatch.EffectKind.Power && power != null
                    && method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(System.Threading.Tasks.Task<>)
                    && method.ReturnType.GetGenericArguments()[0] == power)
                    return new Value(Kind.AppliedPower, PowerType: power, Dependencies: amount.Keys.ToArray(), Nullable: true);
                return method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(System.Threading.Tasks.Task<>)
                    ? new Value(Kind.Result, Dependencies: amount.Keys.ToArray()) : Unknown;
            }
            // Async plumbing has no game effects. Values cannot become new
            // numerical benefits by travelling through an awaiter.
            if (type?.Namespace?.StartsWith("System.Runtime.CompilerServices", StringComparison.Ordinal) == true)
            {
                if (method.Name == "GetResult") return inputs[0];
                if (method.Name == "SetResult") foreach (var input in inputs) RejectState(input);
                return Unknown;
            }
            if (type != null && (type == typeof(System.Threading.Tasks.Task) || type.IsGenericType && type.GetGenericTypeDefinition() == typeof(System.Threading.Tasks.Task<>)))
            {
                if (method.Name is "GetAwaiter" or "ConfigureAwait") return inputs[0];
                if (method.Name is "get_CompletedTask" or "Yield") return Unknown;
            }
            bool relevant = inputs.Any(v => v.Keys.Any() || v.Kind is Kind.Card or Kind.Vars or Kind.AppliedPower);
            bool custom = type != null && type.Assembly != typeof(object).Assembly && type.Assembly != typeof(Enumerable).Assembly
                && type.Assembly != typeof(CardModel).Assembly;
            if ((relevant || custom) && type != null && type.Assembly != typeof(object).Assembly && method.GetMethodBody() != null)
            {
                if (method.IsVirtual && !method.IsFinal && inputs.FirstOrDefault()?.Kind is not (Kind.Card or Kind.AppliedPower))
                {
                    foreach (var value in inputs) Reject(value);
                    return Derived(inputs);
                }
                if (method.IsVirtual && inputs.FirstOrDefault()?.Kind == Kind.Card)
                    method = AccessTools.Method(cardType, method.Name, method.GetParameters().Select(p => p.ParameterType).ToArray()) ?? method;
                if (method.IsVirtual && inputs.FirstOrDefault()?.Kind == Kind.AppliedPower)
                    method = AccessTools.Method(inputs[0].PowerType, method.Name, method.GetParameters().Select(p => p.ParameterType).ToArray()) ?? method;
                return Visit(method, inputs, depth + 1);
            }
            foreach (var value in inputs) RejectState(value);
            // Passing the card/var container to opaque code could read any key.
            if (inputs.Any(v => v.Kind is Kind.Card or Kind.Vars or Kind.Variable)) Complete = false;
            if (custom || type?.IsAssignableTo(typeof(Delegate)) == true) Complete = false;
            return Derived(inputs);
        }

        private void VisitCallback(Value callback, Value[] arguments, int depth)
        {
            var method = callback.CallbackMethod;
            if (method == null || method.GetParameters().Length != arguments.Length)
            { Complete = false; return; }
            Visit(method, method.IsStatic ? arguments : [callback.CallbackReceiver ?? Unknown, .. arguments], depth + 1);
        }

        private void Reject(Value value) { foreach (string key in value.Keys) Unsafe.Add(key); }
        private void RejectState(Value value) { foreach (string key in value.StateKeys) Unsafe.Add(key); }
    }

    private static Value Derived(IEnumerable<Value> values)
    {
        var inputs = values.ToArray();
        if (inputs.Any(v => v.Kind == Kind.Pending)) return Pending;
        var keys = inputs.SelectMany(v => v.StateKeys).Distinct().Order(StringComparer.Ordinal).ToArray();
        return keys.Length == 0 ? Unknown : new Value(Kind.Derived, Dependencies: keys);
    }
    private static bool Same(Value a, Value b) => a.Kind == b.Kind && a.Name == b.Name && a.PowerType == b.PowerType
        && a.Nullable == b.Nullable && a.IntegerRead == b.IntegerRead && a.StateKeys.SequenceEqual(b.StateKeys) && Equals(a.AttackAmount, b.AttackAmount)
        && Equals(a.AttackRecipient, b.AttackRecipient) && Equals(a.AttackSource, b.AttackSource)
        && a.CallbackMethod == b.CallbackMethod && Equals(a.CallbackReceiver, b.CallbackReceiver);
    private static Value Join(Value a, Value b)
    {
        if (a.Kind == Kind.Pending) return b;
        if (b.Kind == Kind.Pending) return a;
        if (Same(a, b)) return a;
        bool Reference(Value value) => value.Kind is Kind.Card or Kind.Play or Kind.Vars or Kind.Variable
            or Kind.SelfPlayer or Kind.SelfCreature or Kind.Target or Kind.Opponent or Kind.Combat or Kind.Power or Kind.AppliedPower or Kind.ExternalVars or Kind.ExternalVariable or Kind.Attack or Kind.Callback;
        if (a.Kind == Kind.Null && Reference(b)) return b with { Nullable = true };
        if (b.Kind == Kind.Null && Reference(a)) return a with { Nullable = true };
        if (Reference(a) && Reference(b) && Same(a with { Nullable = false }, b with { Nullable = false }))
            return a with { Nullable = a.Nullable || b.Nullable };
        return Derived([a, b]);
    }
    private static string Pack(string? value) => value == null ? "-1:" : value.Length + ":" + value;
    private static string Fingerprint(Value value) => (int)value.Kind + ":" + value.Nullable + ":" + value.IntegerRead
        + Pack(value.Name) + Pack(value.PowerType?.AssemblyQualifiedName) + Pack(string.Concat(value.StateKeys.Select(Pack)))
        + Pack(value.CallbackMethod?.ToString()) + Pack(value.CallbackMethod?.DeclaringType?.AssemblyQualifiedName)
        + (value.CallbackReceiver == null ? "" : Pack(Fingerprint(value.CallbackReceiver)))
        + (value.AttackAmount == null ? "" : Pack(Fingerprint(value.AttackAmount)) + Pack(Fingerprint(value.AttackRecipient ?? Unknown)) + Pack(Fingerprint(value.AttackSource ?? Unknown)));
    private static int ArgumentIndex(CodeInstruction instruction) => instruction.opcode.Value switch
    {
        2 => 0, 3 => 1, 4 => 2, 5 => 3,
        _ => Convert.ToInt32(instruction.operand)
    };
    private static int LocalIndex(CodeInstruction instruction)
    {
        if (instruction.operand is LocalBuilder builder) return builder.LocalIndex;
        if (instruction.operand is LocalVariableInfo info) return info.LocalIndex;
        return instruction.opcode.Value switch
        {
            6 or 10 => 0, 7 or 11 => 1, 8 or 12 => 2, 9 or 13 => 3,
            _ => Convert.ToInt32(instruction.operand)
        };
    }
    private static int PopCount(StackBehaviour behaviour) => behaviour switch
    {
        StackBehaviour.Pop0 => 0,
        StackBehaviour.Pop1 or StackBehaviour.Popi or StackBehaviour.Popref => 1,
        StackBehaviour.Pop1_pop1 or StackBehaviour.Popi_pop1 or StackBehaviour.Popi_popi or StackBehaviour.Popi_popi8
            or StackBehaviour.Popi_popr4 or StackBehaviour.Popi_popr8 or StackBehaviour.Popref_pop1 or StackBehaviour.Popref_popi => 2,
        StackBehaviour.Popi_popi_popi or StackBehaviour.Popref_popi_pop1 or StackBehaviour.Popref_popi_popi
            or StackBehaviour.Popref_popi_popi8 or StackBehaviour.Popref_popi_popr4 or StackBehaviour.Popref_popi_popr8
            or StackBehaviour.Popref_popi_popref => 3,
        _ => throw new NotSupportedException("Unsupported IL stack behaviour.")
    };
    private static int PushCount(StackBehaviour behaviour) => behaviour switch
    {
        StackBehaviour.Push0 => 0,
        StackBehaviour.Push1 or StackBehaviour.Pushi or StackBehaviour.Pushi8 or StackBehaviour.Pushr4 or StackBehaviour.Pushr8 or StackBehaviour.Pushref => 1,
        StackBehaviour.Push1_push1 => 2,
        _ => throw new NotSupportedException("Unsupported IL stack behaviour.")
    };
}
