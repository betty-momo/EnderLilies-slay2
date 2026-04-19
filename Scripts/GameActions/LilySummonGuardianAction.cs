using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace EnderLilies.Scripts.GameActions;

public sealed class LilySummonGuardianAction : GameAction
{
    private const int GuardianSlotCount = 3;
    private CardModel? _card;

    public Player Player { get; }
    public NetCombatCard NetCombatCard { get; }
    public ModelId CardModelId { get; }

    public override ulong OwnerId => Player.NetId;
    public override GameActionType ActionType => GameActionType.CombatPlayPhaseOnly;

    public LilySummonGuardianAction(CardModel card)
    {
        Player = card.Owner;
        NetCombatCard = NetCombatCard.FromModel(card);
        CardModelId = card.Id;
    }

    public LilySummonGuardianAction(Player player, NetCombatCard netCombatCard, ModelId cardModelId)
    {
        Player = player;
        NetCombatCard = netCombatCard;
        CardModelId = cardModelId;
    }

    protected override async Task ExecuteAction()
    {
        if (!CombatManager.Instance.IsInProgress || !CombatManager.Instance.IsPlayPhase) return;

        _card = NetCombatCard.ToCardModelOrNull();
        if (_card is not LilyCard lily || !lily.CanBeSummoned) return;
        if (_card.Owner != Player) return;
        if (_card.Pile?.Type != PileType.Hand) return;
        if (!_card.CanPlay()) return;
        if (Player.PlayerCombatState == null) return;

        var context = new GameActionPlayerChoiceContext(this);
        context.PushModel(_card);
        try
        {
            var orbQueue = Player.PlayerCombatState.OrbQueue;
            if (orbQueue.Capacity < GuardianSlotCount)
            {
                await OrbCmd.AddSlots(Player, GuardianSlotCount - orbQueue.Capacity);
            }
            await _card.SpendResources();
            await lily.OnSummonEffect(context);
            lily.InvokeExecutionFinished();
            await CardCmd.Exhaust(context, _card);
            await CombatManager.Instance.CheckForEmptyHand(context, Player);
        }
        finally
        {
            context.PopModel(_card);
        }
    }

    protected override void CancelAction()
    {
        _card ??= NetCombatCard.ToCardModelOrNull();
    }

    public override INetAction ToNetAction()
    {
        return new NetLilySummonGuardianAction
        {
            card = NetCombatCard,
            modelId = CardModelId
        };
    }

    public override string ToString()
    {
        return $"LilySummonGuardianAction {CardModelId.Entry} ({NetCombatCard})";
    }
}

public struct NetLilySummonGuardianAction : INetAction, IPacketSerializable
{
    public NetCombatCard card;
    public ModelId modelId;

    public GameAction ToGameAction(Player player)
    {
        return new LilySummonGuardianAction(player, card, modelId);
    }

    public void Serialize(PacketWriter writer)
    {
        writer.Write(card);
        writer.WriteModelEntry(modelId);
    }

    public void Deserialize(PacketReader reader)
    {
        card = reader.Read<NetCombatCard>();
        modelId = reader.ReadModelIdAssumingType<CardModel>();
    }

    public override string ToString()
    {
        return $"NetLilySummonGuardianAction ({card})";
    }
}
