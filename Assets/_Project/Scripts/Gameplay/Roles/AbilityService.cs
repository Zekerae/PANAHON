using System.Collections.Generic;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Cards;
using Panahon.V2.Gameplay.Paradox;

namespace Panahon.V2.Gameplay.Roles
{
    public struct TileModifierEntryResult
    {
        public bool TriggeredCommandPost;
        public bool TriggeredTrap;
        public int ModifierOwnerId;
        public string Summary;
    }

    /// <summary>
    /// Executes all 6 Operative active/passive abilities, Command Posts, Temporal Traps, Reverse Time, Rest, and Trade.
    /// </summary>
    public class AbilityService
    {
        private readonly GameBalanceConfigSO balance;

        public AbilityService(GameBalanceConfigSO balanceConfig)
        {
            balance = balanceConfig;
        }

        public int GetTimeGateCost(OperativeMatchState operative)
        {
            if (operative != null && operative.RoleId == OperativeRoleId.Explorer)
            {
                return balance != null ? balance.TimeGateCostExplorer : 1;
            }
            return balance != null ? balance.TimeGateCost : 2;
        }

        public bool TryUseHistorianClueDecipher(OperativeMatchState op, DeckService decks, ParadoxSystem paradox, out List<ClueCardSO> offered)
        {
            offered = new List<ClueCardSO>();
            if (!CanActivate(op, OperativeRoleId.Historian, 2)) return false;

            offered = decks.PeekTopClues(op.CurrentEra, 3);
            if (offered.Count == 0) return false;

            paradox.ModifyEnergy(op, -2);
            op.UsedAbilityThisTurn = true;
            op.ActiveCooldown = 3;
            return true;
        }

        public bool TryUseExplorerMomentum(OperativeMatchState op, ParadoxSystem paradox)
        {
            if (!CanActivate(op, OperativeRoleId.Explorer, 2)) return false;
            paradox.ModifyEnergy(op, -2, momentumActive: true);
            op.Stranded = op.Health <= 0;
            op.UsedAbilityThisTurn = true;
            op.ActiveCooldown = 2;
            return true;
        }

        public bool TryUseGuardianTemporalRepair(MatchStateSnapshot match, OperativeMatchState op, bool reduceParadoxMode, ParadoxSystem paradox)
        {
            if (op == null || op.RoleId != OperativeRoleId.Guardian || op.UsedAbilityThisTurn || op.ActiveCooldown > 0) return false;
            if (reduceParadoxMode)
            {
                if (op.Energy < 2) return false;
                paradox.ModifyEnergy(op, -2);
                paradox.ModifyParadox(match, op, -1);
            }
            else
            {
                paradox.ModifyEnergy(op, 1);
            }
            op.UsedAbilityThisTurn = true;
            op.ActiveCooldown = 3;
            return true;
        }

        public bool TryUseStrategistCommandPost(MatchStateSnapshot match, OperativeMatchState op, ParadoxSystem paradox)
        {
            if (match == null || !CanActivate(op, OperativeRoleId.Strategist, 2)) return false;

            var existing = FindModifier(match, op.CurrentEra, op.TileIndex, isTrap: false);
            if (existing != null && existing.OwnerPlayerId == op.PlayerId) return false;
            if (existing != null) match.TileModifiers.Remove(existing);

            paradox.ModifyEnergy(op, -2);
            match.TileModifiers.Add(new TileModifierState
            {
                Era = op.CurrentEra,
                TileIndex = op.TileIndex,
                OwnerPlayerId = op.PlayerId,
                OwnerName = op.PlayerName,
                IsCommandPost = true,
                IsTrap = false
            });
            op.UsedAbilityThisTurn = true;
            op.ActiveCooldown = 2;
            return true;
        }

        public bool TryUseRogueTemporalTrap(MatchStateSnapshot match, OperativeMatchState op, ParadoxSystem paradox)
        {
            if (match == null || !CanActivate(op, OperativeRoleId.Rogue, 2)) return false;

            var existing = FindModifier(match, op.CurrentEra, op.TileIndex, isTrap: true);
            if (existing != null) match.TileModifiers.Remove(existing);

            paradox.ModifyEnergy(op, -2);
            match.TileModifiers.Add(new TileModifierState
            {
                Era = op.CurrentEra,
                TileIndex = op.TileIndex,
                OwnerPlayerId = op.PlayerId,
                OwnerName = op.PlayerName,
                IsTrap = true,
                IsCommandPost = false
            });
            op.UsedAbilityThisTurn = true;
            op.ActiveCooldown = 2;
            return true;
        }

        public bool TryUseChronomancerTimeStop(OperativeMatchState caster, OperativeMatchState target, ParadoxSystem paradox)
        {
            if (target == null || caster == target || !CanActivate(caster, OperativeRoleId.Chronomancer, 3)) return false;
            paradox.ModifyEnergy(caster, -3);
            target.SkipNextTurn = true;
            caster.UsedAbilityThisTurn = true;
            caster.ActiveCooldown = 3;
            return true;
        }

        public bool TryUseChronomancerForesight(OperativeMatchState op, ref int movesRemaining, int delta)
        {
            if (op == null || op.RoleId != OperativeRoleId.Chronomancer) return false;
            if (op.TemporalForesightCooldown > 0 || op.UsedForesightThisTurn) return false;
            if (delta != 1 && delta != -1) return false;

            int adjusted = movesRemaining + delta;
            if (adjusted < 1 || adjusted > 6) return false;

            movesRemaining = adjusted;
            op.TemporalForesightCooldown = 3;
            op.UsedForesightThisTurn = true;
            return true;
        }

        public bool TryReverseTime(OperativeMatchState op, ParadoxSystem paradox)
        {
            if (op == null || op.ReverseTimeCooldown > 0) return false;
            int cost = balance != null ? balance.ReverseTimeCost : 3;
            int cd = balance != null ? balance.ReverseTimeCooldown : 2;
            if (op.Energy < cost) return false;

            paradox.ModifyEnergy(op, -cost);
            op.ReverseTimeCooldown = cd;
            return true;
        }

        public bool TryRest(OperativeMatchState op, ParadoxSystem paradox)
        {
            if (op == null || op.SkipNextTurn) return false;
            int rec = balance != null ? balance.RestEnergyRecovery : 3;
            paradox.ModifyEnergy(op, rec);
            paradox.ModifyHealth(op, 1);
            return true;
        }

        public bool TryTradeEnergy(OperativeMatchState from, OperativeMatchState to, int amount, ParadoxSystem paradox)
        {
            if (from == null || to == null || from == to) return false;
            if (from.CurrentEra != to.CurrentEra || from.TileIndex != to.TileIndex) return false;
            if (amount < 1 || amount > 2 || from.Energy < amount) return false;

            paradox.ModifyEnergy(from, -amount);
            paradox.ModifyEnergy(to, amount);
            return true;
        }

        public bool IsTrapImmune(OperativeMatchState operative, TileModifierState trap)
        {
            if (operative == null || trap == null || !trap.IsTrap) return true;
            if (operative.PlayerId == trap.OwnerPlayerId) return true;
            if (operative.RoleId == OperativeRoleId.Rogue) return true;
            return false;
        }

        public TileModifierEntryResult ResolveTileModifiersOnEntry(MatchStateSnapshot match, OperativeMatchState entering, ParadoxSystem paradox)
        {
            var result = new TileModifierEntryResult();
            if (match == null || entering == null || paradox == null) return result;

            var post = FindModifier(match, entering.CurrentEra, entering.TileIndex, isTrap: false);
            if (post != null)
            {
                result.TriggeredCommandPost = true;
                result.ModifierOwnerId = post.OwnerPlayerId;
                if (entering.PlayerId == post.OwnerPlayerId)
                {
                    paradox.ModifyEnergy(entering, 2);
                    result.Summary = $"{entering.PlayerName} resupplied at Command Post (+2 Energy).";
                }
                else
                {
                    paradox.ModifyEnergy(entering, -1);
                    result.Summary = $"{entering.PlayerName} paid 1 Energy Command Post toll to {post.OwnerName}.";
                }
            }

            var trap = FindModifier(match, entering.CurrentEra, entering.TileIndex, isTrap: true);
            if (trap != null && !IsTrapImmune(entering, trap))
            {
                match.TileModifiers.Remove(trap);
                result.TriggeredTrap = true;
                result.ModifierOwnerId = trap.OwnerPlayerId;
                var owner = match.Operatives.Find(o => o.PlayerId == trap.OwnerPlayerId);
                if (owner != null) paradox.ModifyEnergy(owner, 1);
                result.Summary = $"{entering.PlayerName} triggered {trap.OwnerName}'s Temporal Trap!";
            }

            return result;
        }

        private static bool CanActivate(OperativeMatchState op, OperativeRoleId expectedRole, int energyCost)
        {
            return op != null
                   && op.RoleId == expectedRole
                   && !op.UsedAbilityThisTurn
                   && op.ActiveCooldown <= 0
                   && op.Energy >= energyCost;
        }

        private static TileModifierState FindModifier(MatchStateSnapshot match, EraId era, int tileIndex, bool isTrap)
        {
            for (int i = 0; i < match.TileModifiers.Count; i++)
            {
                var mod = match.TileModifiers[i];
                if (mod.Era == era && mod.TileIndex == tileIndex && (isTrap ? mod.IsTrap : mod.IsCommandPost))
                {
                    return mod;
                }
            }
            return null;
        }
    }
}
