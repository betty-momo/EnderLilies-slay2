using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Monsters;
using EnderLilies.Scripts.Powers;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace EnderLilies.Scripts.Commands;

public static class MadKnightWolfCmd
{
    private static readonly Vector2 LocalPlayerOffset = new(210f, -35f);

    public static Creature? FindWolf(Player owner)
    {
        return owner.Creature.CombatState!.Allies
            .FirstOrDefault(c => c.Monster is MadKnightWolfPet && c.PetOwner == owner);
    }

    public static Creature? FindLivingWolf(Player owner)
    {
        var wolf = FindWolf(owner);
        return wolf?.IsAlive == true ? wolf : null;
    }

    public static async Task<Creature> Summon(PlayerChoiceContext choiceContext, Player owner, int startingHp)
    {
        startingHp = startingHp < 1 ? 1 : startingHp;
        Creature? wolf = FindWolf(owner);

        if (wolf?.IsAlive == true)
        {
            await CreatureCmd.GainMaxHp(wolf, startingHp);
            return wolf;
        }

        bool isReviving = wolf != null;
        if (isReviving)
        {
            Creature revivingWolf = wolf!;
            owner.PlayerCombatState!.AddPetInternal(revivingWolf);
            wolf = revivingWolf;
        }
        else
        {
            wolf = await PlayerCmd.AddPet<MadKnightWolfPet>(owner);
            await PowerCmd.Apply<MadKnightWolfGuardPower>(choiceContext, wolf, 1m, null, null);
        }

        await CreatureCmd.SetMaxHp(wolf!, startingHp);
        await CreatureCmd.Heal(wolf!, startingHp, isReviving);
        SyncVisuals(owner, wolf!);
        return wolf!;
    }

    public static void SyncVisuals(Player owner, Creature wolf)
    {
        var room = NCombatRoom.Instance;
        if (room == null) return;

        var ownerNode = room.GetCreatureNode(owner.Creature);
        var wolfNode = room.GetCreatureNode(wolf);
        if (ownerNode == null || wolfNode == null) return;

        wolfNode.SetIsInteractable(wolf.IsAlive, changeVisibilityImmediately: true);
        wolfNode.Position = ownerNode.Position + LocalPlayerOffset;
        wolfNode.Visuals.Scale = new Vector2(Mathf.Abs(wolfNode.Visuals.Scale.X), Mathf.Abs(wolfNode.Visuals.Scale.Y));
        wolfNode.Call("UpdateBounds", wolfNode.Visuals);
    }
}
