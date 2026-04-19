using System.Collections.Generic;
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
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace EnderLilies.Scripts.GameActions;

public sealed class LilyGuardianUltimateAction : GameAction
{
    public Player Player { get; }
    public int OrbSlotIndex { get; }
    public ModelId ExpectedOrbModelId { get; }

    public override ulong OwnerId => Player.NetId;
    public override GameActionType ActionType => GameActionType.CombatPlayPhaseOnly;

    public LilyGuardianUltimateAction(Player player, int orbSlotIndex)
    {
        Player = player;
        OrbSlotIndex = orbSlotIndex;
        ExpectedOrbModelId = GetOrbModelIdAtSlot(player, orbSlotIndex);
    }

    public LilyGuardianUltimateAction(Player player, int orbSlotIndex, ModelId expectedOrbModelId)
    {
        Player = player;
        OrbSlotIndex = orbSlotIndex;
        ExpectedOrbModelId = expectedOrbModelId;
    }

    protected override async Task ExecuteAction()
    {
        if (!CombatManager.Instance.IsInProgress || !CombatManager.Instance.IsPlayPhase) return;
        if (!UltimateManager.IsFullFor(Player)) return;
        if (Player.PlayerCombatState == null) return;
        var combatState = Player.Creature.CombatState;
        if (combatState == null) return;
        if (OrbSlotIndex < 0 || OrbSlotIndex >= Player.PlayerCombatState.OrbQueue.Orbs.Count) return;

        var orb = Player.PlayerCombatState.OrbQueue.Orbs[OrbSlotIndex];
        if (orb is not CustomOrbModel) return;
        if (ExpectedOrbModelId != ModelId.none && orb.Id != ExpectedOrbModelId) return;

        UltimateManager.ConsumeGauge(Player);

        var context = new GameActionPlayerChoiceContext(this);
        context.PushModel(orb);
        IEnumerable<Creature> targets;
        try
        {
            targets = await orb.Evoke(context);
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
        return new NetLilyGuardianUltimateAction
        {
            orbSlotIndex = (uint)OrbSlotIndex,
            modelId = ExpectedOrbModelId
        };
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

public struct NetLilyGuardianUltimateAction : INetAction, IPacketSerializable
{
    public uint orbSlotIndex;
    public ModelId modelId;

    public GameAction ToGameAction(Player player)
    {
        return new LilyGuardianUltimateAction(player, (int)orbSlotIndex, modelId);
    }

    public void Serialize(PacketWriter writer)
    {
        writer.WriteUInt(orbSlotIndex, 4);
        writer.WriteModelEntry(modelId);
    }

    public void Deserialize(PacketReader reader)
    {
        orbSlotIndex = reader.ReadUInt(4);
        modelId = reader.ReadModelIdAssumingType<OrbModel>();
    }

    public override string ToString()
    {
        return $"NetLilyGuardianUltimateAction slot {orbSlotIndex} model {modelId}";
    }
}
