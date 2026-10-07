using System;
using System.Collections.Generic;
using System.Linq;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Orbs;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Networking.ManagedActions;

namespace EnderLilies.Scripts.GameActions;

public static class LilyGuardianUltimateNet
{
    private const string ActionModuleId = "EnderLilies";
    private const string ActionKey = "guardian_ultimate";

    private static readonly RitsuLibManagedNetActionDescriptor<Payload> Descriptor = new(
        ActionModuleId,
        ActionKey,
        SerializePayload,
        DeserializePayload,
        ExecuteManaged,
        GameActionType.CombatPlayPhaseOnly);

    public static void Register()
    {
        RitsuLibManagedNetActions.Register(Descriptor);
    }

    public static bool Request(
        Player player,
        int orbSlotIndex,
        ModelId expectedOrbModelId,
        IReadOnlyList<uint> targetIds)
    {
        Register();
        var payload = new Payload(orbSlotIndex, expectedOrbModelId, targetIds.ToArray());
        return RitsuLibManagedNetActions.Request(RunManager.Instance, Descriptor, payload, player.NetId);
    }

    private static byte[] SerializePayload(Payload payload)
    {
        var writer = new PacketWriter { WarnOnGrow = false };
        writer.WriteInt(payload.OrbSlotIndex, 4);
        writer.WriteFullModelId(payload.ExpectedOrbModelId);
        writer.WriteInt(payload.TargetIds.Count, 4);
        foreach (uint targetId in payload.TargetIds)
        {
            writer.WriteUInt(targetId, 6);
        }
        writer.ZeroByteRemainder();
        return writer.Buffer.AsSpan(0, writer.BytePosition).ToArray();
    }

    private static Payload DeserializePayload(ReadOnlySpan<byte> bytes)
    {
        var reader = new PacketReader();
        reader.Reset(bytes.ToArray());
        int orbSlotIndex = reader.ReadInt(4);
        ModelId expectedOrbModelId = reader.ReadFullModelId();
        int count = reader.ReadInt(4);
        var targetIds = new uint[count];
        for (int i = 0; i < count; i++)
        {
            targetIds[i] = reader.ReadUInt(6);
        }
        return new Payload(orbSlotIndex, expectedOrbModelId, targetIds);
    }

    private static async System.Threading.Tasks.Task ExecuteManaged(
        RitsuLibManagedNetActionContext<Payload> context)
    {
        try
        {
            await LilyGuardianUltimateAction.ExecuteCore(
                context.Player,
                context.Message.OrbSlotIndex,
                context.Message.ExpectedOrbModelId,
                context.Message.TargetIds,
                context.PlayerChoiceContext);
        }
        finally
        {
            UltimateManager.ReleaseUltimateReservation(context.Player);
        }
    }

    private readonly record struct Payload(
        int OrbSlotIndex,
        ModelId ExpectedOrbModelId,
        IReadOnlyList<uint> TargetIds);
}
