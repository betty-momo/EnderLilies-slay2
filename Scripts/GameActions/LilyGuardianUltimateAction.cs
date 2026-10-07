using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Orbs;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.GameActions;

public sealed class LilyGuardianUltimateAction : GameAction
{
    public Player Player { get; }
    public int OrbSlotIndex { get; }
    public ModelId ExpectedOrbModelId { get; }
    public IReadOnlyList<uint> UltimateTargetIds { get; }

    public override ulong OwnerId => Player.NetId;
    public override GameActionType ActionType => GameActionType.CombatPlayPhaseOnly;

    public LilyGuardianUltimateAction(Player player, int orbSlotIndex)
    {
        Player = player;
        OrbSlotIndex = orbSlotIndex;
        ExpectedOrbModelId = GetOrbModelIdAtSlot(player, orbSlotIndex);
        UltimateTargetIds = [];
    }

    public LilyGuardianUltimateAction(
        Player player,
        int orbSlotIndex,
        ModelId expectedOrbModelId,
        IReadOnlyList<uint>? ultimateTargetIds = null)
    {
        Player = player;
        OrbSlotIndex = orbSlotIndex;
        ExpectedOrbModelId = expectedOrbModelId;
        UltimateTargetIds = ultimateTargetIds?.ToArray() ?? [];
    }

    protected override async Task ExecuteAction()
    {
        try
        {
            var context = new GameActionPlayerChoiceContext(this);
            await ExecuteCore(Player, OrbSlotIndex, ExpectedOrbModelId, UltimateTargetIds, context);
        }
        finally
        {
            UltimateManager.ReleaseUltimateReservation(Player);
        }
    }

    public static async Task ExecuteCore(
        Player player,
        int orbSlotIndex,
        ModelId expectedOrbModelId,
        IReadOnlyList<uint> ultimateTargetIds,
        GameActionPlayerChoiceContext context)
    {
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
        {
            Log.Warn($"[EnderLilies] GuardianUltimate skipped: combat not in progress (owner={player.NetId}, slot={orbSlotIndex}).");
            return;
        }
        if (player.PlayerCombatState == null)
        {
            Log.Warn($"[EnderLilies] GuardianUltimate skipped: PlayerCombatState null (owner={player.NetId}, slot={orbSlotIndex}).");
            return;
        }
        var combatState = player.Creature.CombatState;
        if (combatState == null)
        {
            Log.Warn($"[EnderLilies] GuardianUltimate skipped: Creature.CombatState null (owner={player.NetId}, slot={orbSlotIndex}).");
            return;
        }
        if (orbSlotIndex < 0 || orbSlotIndex >= player.PlayerCombatState.OrbQueue.Orbs.Count)
        {
            Log.Warn($"[EnderLilies] GuardianUltimate skipped: slot {orbSlotIndex} out of range (count={player.PlayerCombatState.OrbQueue.Orbs.Count}, owner={player.NetId}).");
            return;
        }

        var orb = player.PlayerCombatState.OrbQueue.Orbs[orbSlotIndex];
        if (orb is not AbstractGuardianOrb guardianOrb)
        {
            Log.Warn($"[EnderLilies] GuardianUltimate skipped: orb at slot {orbSlotIndex} is not a GuardianOrb (actual={orb?.GetType().Name ?? "null"}, owner={player.NetId}).");
            return;
        }
        if (expectedOrbModelId != ModelId.none && orb.Id != expectedOrbModelId)
        {
            Log.Warn($"[EnderLilies] GuardianUltimate skipped: orb model mismatch at slot {orbSlotIndex} (expected={expectedOrbModelId}, actual={orb.Id}, owner={player.NetId}).");
            return;
        }

        UltimateManager.RestorePersistedGauge(player);
        if (!UltimateManager.IsFullFor(player))
        {
            Log.Warn($"[EnderLilies] GuardianUltimate skipped: gauge is no longer full (owner={player.NetId}, slot={orbSlotIndex}).");
            return;
        }
        UltimateManager.ConsumeGauge(player);

        context.PushModel(orb);
        IEnumerable<Creature> targets;
        try
        {
            targets = await guardianOrb.EvokeUltimate(context, ultimateTargetIds);
            orb.InvokeExecutionFinished();
        }
        finally
        {
            context.PopModel(orb);
        }

        await Hook.AfterOrbEvoked(context, combatState, orb, targets);
    }

    public override INetAction ToNetAction()
    {
        throw new NotSupportedException("Use LilyGuardianUltimateNet.Request for synchronized guardian ultimates.");
    }

    public override string ToString()
    {
        return $"LilyGuardianUltimateAction slot {OrbSlotIndex} model {ExpectedOrbModelId}";
    }

    private static ModelId GetOrbModelIdAtSlot(Player player, int orbSlotIndex)
    {
        if (player.PlayerCombatState == null) return ModelId.none;
        if (orbSlotIndex < 0 || orbSlotIndex >= player.PlayerCombatState.OrbQueue.Orbs.Count) return ModelId.none;
        return player.PlayerCombatState.OrbQueue.Orbs[orbSlotIndex].Id;
    }
}
