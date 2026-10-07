using System;
using System.Threading;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Vfx;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace EnderLilies.Scripts.Utils;
public static class LilyAnimationHelper
{
    public const string IdleAnimation = "locomotion/idle";
    public const string CastAnimation = "ACTION/wire";
    public const string HurtAnimation = "REACTION/damage_end";
    public const string DeathAnimation = "REACTION/death";

    internal static readonly string[] AttackAnimations =
    [
        "ATTACKS/attack_DEFAULT_A",
        "ATTACKS/attack_DEFAULT_B",
        "ATTACKS/attack_DEFAULT_C"
    ];

    private static readonly AsyncLocal<CardAnimationScope?> CurrentCardPlay = new();

    /// <summary>一次出牌只启动一次动作；嵌套自动出牌和重放各自有独立作用域。</summary>
    public static IDisposable? BeginCardPlay(CardModel card, CardPlay cardPlay)
    {
        Creature? creature = card.Owner?.Creature;
        if (creature?.Player?.Character is not LilyCharacter) return null;

        var scope = new CardAnimationScope(card, creature, cardPlay.Target, CurrentCardPlay.Value);
        CurrentCardPlay.Value = scope;
        try
        {
            string? trigger = card.Type switch
            {
                CardType.Skill => "Cast",
                CardType.Power => "PowerUp",
                _ => null
            };

            if (trigger != null)
            {
                NCombatRoom.Instance?.GetCreatureNode(creature)?.SetAnimationTrigger(trigger);
            }

            if (card.Type != CardType.Attack && card.GainsBlock)
            {
                GuardianFormationManager.PlayBlackKnightOwnerAnimation(creature.Player, BlackKnightOwnerAnimationTrigger.Defend);
            }

            return scope;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    internal static bool TryStartCardAnimation(Creature creature, string trigger)
    {
        if (trigger is not ("Attack" or "Cast" or "PowerUp")) return true;

        var scope = CurrentCardPlay.Value;
        if (scope == null || !ReferenceEquals(scope.Creature, creature)) return true;
        if (scope.AnimationStarted) return false;

        scope.AnimationStarted = true;
        return true;
    }

    internal static void StartCardAttackAnimation(CardModel card)
    {
        if (card.Type != CardType.Attack) return;
        if (CurrentCardPlay.Value is not { } scope || !ReferenceEquals(scope.Card, card)) return;
        if (scope.AnimationStarted) return;

        NCombatRoom.Instance?.GetCreatureNode(scope.Creature)?.SetAnimationTrigger("Attack");
    }

    internal static Creature? GetCardTarget(Creature creature)
    {
        var scope = CurrentCardPlay.Value;
        return scope != null && ReferenceEquals(scope.Creature, creature) ? scope.Target : null;
    }

    // 动画随机不使用战斗 RNG，避免改变抽牌、选敌和联机结果。
    internal static string ChooseAttackTrigger() => AttackAnimations[Random.Shared.Next(AttackAnimations.Length)];

    internal static bool IsAttackTrigger(string trigger) => trigger == "Attack" || Array.IndexOf(AttackAnimations, trigger) >= 0;

    private sealed class CardAnimationScope(CardModel card, Creature creature, Creature? target, CardAnimationScope? parent) : IDisposable
    {
        public CardModel Card { get; } = card;
        public Creature Creature { get; } = creature;
        public Creature? Target { get; } = target;
        public bool AnimationStarted { get; set; }
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CurrentCardPlay.Value = parent;
        }
    }
}
